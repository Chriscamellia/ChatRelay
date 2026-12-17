using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
using System.Threading;

// The only inputs to a text handoff are user-visible messages. The same
// allowlist applies to search, cards and exports. Never export tool arguments,
// environment/context blocks, hidden reasoning, image data, or session paths.
static class Transcript
{
    internal const string UserParts =
        @"(SELECT group_concat(part,char(10)) FROM
            (SELECT json_extract(p.value,'$.text') part
             FROM json_each(item_json,'$.content') p
             WHERE p.type='object' AND json_extract(p.value,'$.type') IN ('text','input_text')
             ORDER BY p.key))";
    internal const string Questions =
        @"(SELECT group_concat(json_extract(q.value,'$.title'),char(10))
              FROM json_each(item_json,'$.questions') q WHERE q.type='object')";
    internal const string Body =
        "CASE WHEN item_type='userMessage' THEN " + UserParts +
        " ELSE coalesce(nullif(" + Questions + ",''),json_extract(item_json,'$.text')) END";

    static readonly Regex Hidden = new Regex(
        @"^(?:# AGENTS\.md(?:\s|$)|Automation:|<(?:environment_context|user_instructions|permissions instructions|developer_instructions|system-reminder|app-context|turn_aborted|context|oai-mem-citation|skills_instructions)\b)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    static readonly Regex Mask = new Regex(
        @"(?ix)
        (?:-----BEGIN\s+(?:[A-Z0-9]+\s+)*PRIVATE\s+KEY-----[\s\S]*?(?:-----END\s+(?:[A-Z0-9]+\s+)*PRIVATE\s+KEY-----|\z))
        |\b(?:sk-[\w-]{10,}|gh[pousr]_[\w-]{10,}|github_pat_[\w-]{10,}|AKIA[A-Z0-9]{16}|Bearer\s+[a-z0-9._~+/=-]{6,})
        |(?<![\w])[""']?(?:密码|口令|密钥|password|passwd|passphrase|secret|(?:api|private)[_-]?key|(?:access|auth|refresh|id)[_-]?token|token|client[_-]?secret|authorization|cookie)[""']?\s*[:=：]\s*
            (?: ""(?:\\.|[^""\\])*?(?:""|\z) | '(?:\\.|[^'\\])*?(?:'|\z) | (?:Bearer\s+|Basic\s+)?[^\s,;}\]]+ )
        |(?:https?://[^\s/]+:[^\s/]+@[^\s]+|https?://[^\s?]+\?[^\s]+)",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(160));

    public static string Redact(string value)
    {
        string replacement = Ui.T("[已隐藏]", "[hidden]");
        try { return Mask.Replace(value ?? "", replacement); }
        catch (RegexMatchTimeoutException) { return replacement; }
    }

    public static string Visible(string raw)
    {
        string text = (raw ?? "").Replace("\r", "").Trim();
        if (text.Length == 0 || Hidden.IsMatch(text)) return "";
        // Separate text parts from a single user message may include a footer
        // supplied by a client. Never append those parts to a handoff.
        text = Regex.Replace(text, @"(?im)^\s*(?:# AGENTS\.md(?:\s|$)|<(?:environment_context|user_instructions|permissions instructions|developer_instructions|system-reminder|app-context|turn_aborted|context|oai-mem-citation|skills_instructions)\b)[\s\S]*\z", "",
            RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(140));
        if (text.StartsWith("# Files mentioned by the user:") && text.Contains("## My request:"))
            text = text.Substring(text.IndexOf("## My request:", StringComparison.Ordinal) + 14).Trim();
        if (text.StartsWith("<send_user_message_question_reply>"))
        {
            var replies = Regex.Matches(text, @"""answer""\s*:\s*""((?:\\.|[^""\\])*)""",
                RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(80));
            text = String.Join("\n", replies.Cast<Match>().Select(m => m.Groups[1].Value));
        }
        text = Regex.Replace(text, @"\uE200[^\uE201]*\uE201|<oai-mem-citation>[\s\S]*$|<image\b[^>]*>[\s\S]*?</image>|</?image\b[^>]*>", "",
            RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
        return Redact(text).Trim();
    }

    public static string Abbreviate(string s, int max)
    {
        if (max <= 0) return "";
        if (s.Length <= max) return s;
        return s.Substring(0, max > 1 && Char.IsHighSurrogate(s[max-2]) ? max-2 : max-1) + "…";
    }
}

sealed class ChatRef
{
    public string Id, Title, Owner, Workspace, Project, State = "", Turn = "", Started = "";
    public long Updated;
    public bool Local;
    public string Caption
    {
        get
        {
            string when = Updated > 0 && Updated < 253402300800L ?
                DateTimeOffset.FromUnixTimeSeconds(Updated).ToLocalTime().ToString("yyyy/MM/dd HH:mm") : "";
            string scope = Local ? Ui.T("本机其他工作区", "Other workspace") : Ui.T("当前工作区", "Current workspace");
            return String.Join("  ·  ", new[] {scope, Project, when, Id.Substring(Math.Max(0, Id.Length - 6))}
                .Where(s => !String.IsNullOrEmpty(s)));
        }
    }
    public string Link
    {
        get
        {
            Guid id;
            if (!Guid.TryParseExact(Id, "D", out id) || id == Guid.Empty)
                throw new InvalidOperationException(Ui.T("聊天 ID 不可用", "Missing chat ID"));
            return "codex://threads/" + id.ToString("D");
        }
    }
}

static class Catalog
{
    public static List<ChatRef> List(bool permit, string owner)
    {
        var rows = new List<ChatRef>();
        if (String.IsNullOrEmpty(owner) || owner.Length != 64 || owner != ChatData.Owner()) return rows;
        foreach (var r in ChatData.Chats(true))
        {
            bool local = !ChatData.Belongs(r, owner);
            if (local && !permit) continue;
            long at;
            long.TryParse(r[4], out at);
            string project = r[6].Replace('\\','/').TrimEnd('/');
            project = project.Substring(project.LastIndexOf('/') + 1);
            rows.Add(new ChatRef { Id=r[0], Title=r[1], Owner=owner, Updated=at, Local=local,
                Project=BubbleInfo.Clean(project, 72), Workspace=ChatData.Scope(r) });
        }
        if (ChatData.Owner() != owner) rows.Clear();
        return rows;
    }

    public static bool Valid(ChatRef row, bool permit)
    {
        if (row == null || (row.Local && !permit) || ChatData.Owner()!=row.Owner) return false;
        using (var db = new TipStore(ClientFiles.State))
        {
            var r=db.Query("SELECT id,name,creator_user_id,creator_account_id FROM threads WHERE id=? AND " + ChatData.VisibleChats,row.Id);
            return r.Count == 1 && ChatData.Scope(r[0])==row.Workspace &&
                (permit || ChatData.Belongs(r[0],row.Owner));
        }
    }

    public static List<ChatRef> Match(List<ChatRef> rows, string title, string exactId)
    {
        string target=(title??"").Trim();
        if (!String.IsNullOrEmpty(exactId))
            return rows.Where(r => r.Id.Equals(exactId,StringComparison.OrdinalIgnoreCase)).ToList();
        if(target.Length==0) return new List<ChatRef>();
        var same=rows.Where(r=>String.Equals(r.Title.Trim(),target,StringComparison.Ordinal)).ToList();
        if(same.Count>0) return same;
        string key=ChatData.Normalize(target.TrimEnd('…','.'));
        if (key.Length==0) return same;
        return rows.Where(r => ChatData.Normalize(r.Title)==key || (key.Length>=4 &&
            ChatData.Normalize(r.Title).StartsWith(key,StringComparison.Ordinal))).ToList();
    }

    public static List<ChatRef> Search(List<ChatRef> rows,string query,CancellationToken cancel)
    {
        var matches = new List<ChatRef>();
        query=(query??"").Trim();
        if(query.Length==0) return rows;
        using(var db=new TipStore(ClientFiles.History))
        {
            foreach(var r in rows)
            {
                cancel.ThrowIfCancellationRequested();
                if (new[]{BubbleInfo.Clean(r.Title,512),r.Project}.Any(s=>s.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))
                { matches.Add(r); continue; }
                var parts=db.Query(@"SELECT " + Transcript.Body + @" FROM thread_items
                     WHERE thread_id=?1 AND item_type IN ('userMessage','agentMessage')
                     AND json_valid(item_json) AND instr(lower(item_json),lower(?2))>0
                     UNION ALL SELECT json_extract(j.value,'$.path') FROM thread_items i,
                       json_each(i.item_json,'$.changes') j
                       WHERE i.thread_id=?1 AND i.item_type='fileChange' AND json_valid(i.item_json)
                         AND instr(lower(i.item_json),lower(?2))>0",r.Id,query);
                if(parts.Any(p=>Transcript.Visible(p[0]).IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0))
                    matches.Add(r);
            }
        }
        cancel.ThrowIfCancellationRequested();
        return matches;
    }
}

enum ShareKind { Link, Markdown, Last, Five, Handoff, Files }

static class Handoff
{
    public static string Label(ShareKind kind)
    {
        switch(kind)
        {
            case ShareKind.Link: return Ui.T("深度链接","Deep link");
            case ShareKind.Markdown: return Ui.T("完整正文","Full text");
            case ShareKind.Last: return Ui.T("最近一轮","Last turn");
            case ShareKind.Five: return Ui.T("最近五轮","Last five turns");
            case ShareKind.Handoff: return Ui.T("任务与待办","Task brief");
            default: return Ui.T("修改文件","Changed files");
        }
    }

    internal static bool Corroborates(ChatRef row,string text)
    {
        if(!Catalog.Valid(row,false)) return false;
        using(var db=new TipStore(ClientFiles.History))
        {
            var parts=db.Query("SELECT "+Transcript.Body+@" FROM thread_items WHERE thread_id=? AND
                item_type IN ('userMessage','agentMessage') AND json_valid(item_json) ORDER BY rollout_ordinal DESC LIMIT 16",row.Id);
            var snippets=parts.Select(p=>Transcript.Visible(p[0])).Where(p=>p.Length>=16)
                .Select(p=>p.Substring(0,Math.Min(64,p.Length))).Take(2).ToArray();
            return snippets.Length>0 && snippets.All(x=>text.Replace("\r","").Contains(x));
        }
    }

    static string Files(TipStore db,string id,string turn)
    {
        var rows=db.Query(@"SELECT DISTINCT json_extract(j.value,'$.path') FROM thread_items i,
              json_each(i.item_json,'$.changes') j WHERE i.thread_id=? AND i.turn_id=?
              AND i.item_type='fileChange' AND json_valid(i.item_json)
              AND json_extract(i.item_json,'$.status')='completed'",id,turn);
        return String.Join("\n",rows.Select(r=>ActivityFeed.Leaf(r[0])).Where(f=>f!="")
            .Distinct(StringComparer.OrdinalIgnoreCase).Select(f=>"- "+f));
    }

    // Stream one turn at a time. Stop explicitly on oversized local histories,
    // never label a partial or a silent truncation as "full text".
    public static string Create(ChatRef row, ShareKind mode,bool permit)
    {
        string changed=Ui.T("来源已改变，请重选聊天","Source changed. Choose the chat again.");
        if(!Catalog.Valid(row,permit)) throw new InvalidOperationException(changed);
        if(mode==ShareKind.Link)
        {
            string link=row.Link;
            if(row.Owner!=ChatData.Owner()) throw new InvalidOperationException(changed);
            return link;
        }
        var blocks=new List<string>();
        int size=0;
        using (var db=new TipStore(ClientFiles.History))
        {
            db.Query("BEGIN");
            var turns=db.Query("SELECT turn_id,status FROM thread_turns WHERE thread_id=? ORDER BY rollout_ordinal DESC",row.Id);
            foreach(var turn in turns)
            {
                if(mode==ShareKind.Files)
                {
                    string names=Files(db,row.Id,turn[0]);
                    if(names!="") blocks.Add(names);
                    break;
                }
                var parts=db.Query("SELECT item_type,"+Transcript.Body+
                    @",json_extract(item_json,'$.phase'),json_extract(item_json,'$.delivery'),json_array_length(item_json,'$.questions')
                      FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type IN ('userMessage','agentMessage')
                      AND json_valid(item_json) ORDER BY rollout_ordinal",row.Id,turn[0]);
                var messages=new List<string>();
                string request="",reply="",question="";
                foreach(var p in parts)
                {
                    var value=Transcript.Visible(p[1]);
                    if(String.IsNullOrWhiteSpace(value)) continue;
                    bool user=p[0]=="userMessage";
                    bool asking=p[4]!="" && p[4]!="0";
                    if(user){request=value; question="";}
                    else if(asking) question=value;
                    else if(p[2]!="commentary" && p[3]!="async") reply=value;
                    messages.Add("### "+(user?Ui.T("用户","User"):"Codex")+"\n\n"+value);
                }
                if(messages.Count==0) continue;
                if(mode==ShareKind.Handoff)
                {
                    var draft=new StringBuilder();
                    if(request!="") draft.AppendLine("## "+Ui.T("当前任务","Task")+"\n\n"+request);
                    if(reply!="") draft.AppendLine("\n## "+Ui.T("最近回复","Last reply")+"\n\n"+reply);
                    string status=turn[1]=="inProgress"?Ui.T("执行中，请核实进度后继续","In progress. Check progress before continuing."):
                        turn[1]=="completed"?Ui.T("本轮已结束","Turn finished"):Ui.T("未完成，请检查最后一步","Incomplete. Check the last step.");
                    draft.AppendLine("\n## "+Ui.T("进度与待办","Status and next steps")+"\n\n"+status);
                    if(question!="" && turn[1]=="inProgress") draft.AppendLine("\n"+question);
                    var todos=messages.SelectMany(m=>m.Split('\n')).Where(line=>Regex.IsMatch(line,@"^\s*[-*]\s+\[ \]\s+")).Distinct();
                    foreach(var todo in todos) draft.AppendLine(todo);
                    var files=Files(db,row.Id,turn[0]);
                    if(files!="") draft.AppendLine("\n## "+Label(ShareKind.Files)+"\n\n"+files);
                    blocks.Add(draft.ToString());
                    break;
                }
                string block=String.Join("\n\n",messages);
                size+=block.Length;
                if(size>8*1024*1024) throw new InvalidOperationException(Ui.T("正文过长，请选最近五轮","History too long. Choose the last five turns."));
                blocks.Add(block);
                if(mode==ShareKind.Last || (mode==ShareKind.Five && blocks.Count>=5)) break;
            }
        }
        if(!Catalog.Valid(row,permit)) throw new InvalidOperationException(changed);
        if(blocks.Count==0) throw new InvalidOperationException(mode==ShareKind.Files ?
            Ui.T("本轮暂无已记录的文件修改","No recorded file changes this turn") :
            Ui.T("本机没有这条聊天的正文","No local messages for this chat"));
        blocks.Reverse();
        return ("# "+BubbleInfo.Clean(row.Title,240)+"\n\n"+String.Join("\n\n---\n\n",blocks)).Replace("\n",Environment.NewLine);
    }
}
