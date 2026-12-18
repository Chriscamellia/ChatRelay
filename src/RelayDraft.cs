using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Text and receipt are built inside the same SQLite read transaction.
// A later message arriving during drag-out can never be acknowledged by it.
sealed class RelayDraft
{
    internal const int Max=8*1024*1024;
    internal string Text,Title;
    internal ChatRef Source;
    internal ChatRef Context {get;set;}
    internal ShareKind Kind;
    internal Receipt Mark;
    internal SharedLink Shared {get;set;}
    internal int Turns;
    internal bool Restricted {get {return (Source!=null && Source.Local) || (Context!=null && Context.Local);}}
    internal bool IsLink {get{return Kind==ShareKind.Link;}}
    internal static RelayDraft Snippet(string title,string text)
    {
        if(String.IsNullOrWhiteSpace(text) || text.Length>Max || text.IndexOf('\0')>=0)
            throw new InvalidOperationException(Ui.T("请选取较短的有效文本","Choose a shorter text selection"));
        return new RelayDraft{Title=BubbleInfo.Clean(title,120),Text=text,Kind=ShareKind.Markdown};
    }

    internal static RelayDraft Read(ChatRef row, ShareKind mode,bool permit)
    {
        var changed=Ui.T("来源已改变，请重选聊天","Source changed. Choose the chat again.");
        if(!Catalog.Valid(row,permit)) throw new InvalidOperationException(changed);
        var draft=new RelayDraft{Source=row,Title=BubbleInfo.Clean(row.Title,240),Kind=mode};
        if(mode==ShareKind.Link)
        {
            draft.Text=row.Link;
            if(row.Owner!=ChatData.Owner()) throw new InvalidOperationException(changed);
            return draft;
        }
        bool incremental=mode==ShareKind.Delta;
        string key=Library.Source(row);
        var sent=incremental?Library.Seen(key):null;
        var hashes=new List<string>();
        var blocks=new List<string>();
        var brief=mode==ShareKind.Handoff?new Brief():null;
        int size=0;
        using(var db=new TipStore(ClientFiles.History))
        {
            db.Query("BEGIN");
            var turns=db.Query(@"SELECT turn_id,status FROM thread_turns WHERE thread_id=?
                ORDER BY rollout_ordinal DESC",row.Id);
            for(int i=0;i<turns.Count;i++)
            {
                var turn=turns[i];
                if(mode==ShareKind.Files)
                {
                    var names=Handoff.Files(db,row.Id,turn[0]);
                    if(names!="") blocks.Add(names);
                    break;
                }
                // Include the original request even after a long string of
                // continuation messages. The recent window supplies updates.
                if(brief!=null && i>=16 && i<turns.Count-12) continue;
                var parts=db.Query(@"SELECT item_type,"+Transcript.Body+@",
                    json_extract(item_json,'$.phase'),json_extract(item_json,'$.delivery'),
                    json_array_length(item_json,'$.questions'),item_id,rollout_ordinal
                    FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type IN ('userMessage','agentMessage')
                    AND json_valid(item_json) ORDER BY rollout_ordinal,item_id",row.Id,turn[0]);
                var messages=new List<string>();
                foreach(var p in parts)
                {
                    string text=Transcript.Visible(p[1]);
                    if(text=="") continue;
                    if(brief!=null) {brief.Add(i,turn[1],p,text);continue;}
                    if(incremental || mode==ShareKind.Markdown)
                    {
                        string hash=Library.Hash(turn[0]+"\n"+(p[5]==""?p[6]:p[5])+"\n"+p[0]+"\n"+text);
                        if(incremental && sent.Contains(hash)) continue;
                        hashes.Add(hash);
                    }
                    messages.Add("### "+(p[0]=="userMessage"?Ui.T("用户","User"):"Codex")+"\n\n"+text);
                }
                if(brief!=null)
                {
                    if(i<16) brief.Events(db,row.Id,turn[0],turn[1]);
                    continue;
                }
                if(messages.Count==0) continue;
                string block=String.Join("\n\n",messages);
                size+=block.Length+7;
                if(size>Max) throw new InvalidOperationException(Ui.T("正文过长，请选最近五轮","History too long. Choose the last five turns."));
                blocks.Add(block);
                if(mode==ShareKind.Last || (mode==ShareKind.Five && blocks.Count>=5)) break;
            }
            if(brief!=null && brief.Count>0) blocks.Add(brief.Compose());
        }
        if(!Catalog.Valid(row,permit)) throw new InvalidOperationException(changed);
        if(blocks.Count==0) throw new InvalidOperationException(mode==ShareKind.Files?
            Ui.T("本轮暂无已记录的文件修改","No recorded file changes this turn"):
            incremental && sent.Count>0?Ui.T("自上次确认后没有新增消息","No new messages since confirmation"):
            Ui.T("本机没有这条聊天的正文","No local messages for this chat"));
        if(hashes.Count>0) draft.Mark=new Receipt{Key=key,Seen=hashes.ToArray()};
        blocks.Reverse();
        draft.Turns=brief!=null?brief.Count:blocks.Count;
        draft.Text=("# "+draft.Title+"\n\n"+String.Join("\n\n---\n\n",blocks)).Replace("\r","").Replace("\n",Environment.NewLine);
        return draft;
    }
}

sealed class Brief
{
    sealed class Line
    {
        internal int Age;
        internal string Text,State;
        internal bool User,Reply,Question;
    }
    static readonly Regex Filler=new Regex(@"^\s*(?:(?:please\s+)?(?:continue|go on|go ahead|keep going|ok(?:ay)?|yes|thanks)|继续(?:吧|做|执行|下一步)?|接着(?:做|来)?|嗯|好的?|可以|行|没问题|收到)[。.!！\s]*$",RegexOptions.IgnoreCase);
    static readonly Regex Trouble=new Regex(@"失败|未通过|报错|未能|无法|不支持|没成功|未验证|失败原因|\b(?:fail(?:ed|ure|s)?|error|blocked|unable|could not|not verified)\b",RegexOptions.IgnoreCase);
    static readonly Regex Next=new Regex(@"^\s*[-*]\s*\[ \]|下一步|还需|待办|尚需|接下来|\b(?:next step|todo|remaining|need to)\b",RegexOptions.IgnoreCase);
    static readonly Regex Done=new Regex(@"已(?:经|完成|实现|修复|通过|修改|验证|测试)|测试通过|\b(?:passed|implemented|completed|fixed|verified|added|updated)\b",RegexOptions.IgnoreCase);
    readonly List<Line> lines=new List<Line>();
    readonly List<string> files=new List<string>(),errors=new List<string>(),tests=new List<string>();
    internal int Count {get {return lines.Select(l=>l.Age).Distinct().Count();}}
    internal void Add(int age,string state,string[] p,string text)
    {
        bool user=p[0]=="userMessage",ask=!user && p[4]!="" && p[4]!="0";
        lines.Add(new Line { Age=age,State=state,User=user,Text=Transcript.Abbreviate(text,4800),
            Reply=!user && !ask && p[2]!="commentary" && p[3]!="async",Question=ask});
    }
    internal void Events(TipStore db,string chat,string turn,string state)
    {
        string list=Handoff.Files(db,chat,turn);
        if(list!="") files.AddRange(list.Split('\n'));
        // No command strings, command output or diffs are copied. Only use
        // closed activity labels and the recorded exit status.
        var jobs=db.Query(@"SELECT json_extract(item_json,'$.command'),json_extract(item_json,'$.status'),
            json_extract(item_json,'$.exitCode') FROM thread_items WHERE thread_id=? AND turn_id=?
            AND item_type='commandExecution' AND json_valid(item_json) ORDER BY rollout_ordinal DESC LIMIT 24",chat,turn);
        foreach(var job in jobs)
        {
            if(!Regex.IsMatch(job[0],@"(?i)\b(test|pytest|jest|build|check|lint|测试|构建)\b")) continue;
            string label=Regex.IsMatch(job[0],@"(?i)\b(build|构建)\b")?Ui.T("构建","Build"):Ui.T("测试或检查","Test or check");
            if(job[1]=="failed" || (job[2]!="" && job[2]!="0")) errors.Add(label+Ui.T("返回错误"," returned an error"));
            else if(job[1]=="completed" && job[2]=="0") tests.Add(label+Ui.T("命令返回 0"," command exited with 0"));
        }
        if(state=="failed" || state=="interrupted") errors.Add(Ui.T("有一轮未正常结束","A turn did not finish normally"));
    }
    static string Short(string text,int max)
    {
        return Transcript.Abbreviate(Regex.Replace(text,@"\s+"," ").Trim(),max);
    }
    static void Section(StringBuilder sb,string title,IEnumerable<string> source,int limit)
    {
        var selected=source.Where(x=>!String.IsNullOrWhiteSpace(x)).Distinct().Take(limit).ToArray();
        if(selected.Length==0) return;
        sb.AppendLine("## "+title+"\n");
        foreach(string item in selected) sb.AppendLine("- "+Short(item.TrimStart('-',' '),430));
        sb.AppendLine();
    }
    internal string Compose()
    {
        var ordered=lines.OrderByDescending(l=>l.Age).ToList();
        var newest=ordered.Last();
        var requests=ordered.Where(l=>l.User && !Filler.IsMatch(l.Text)).Select(l=>l.Text).ToList();
        var goal=requests.FirstOrDefault();
        var reply=ordered.LastOrDefault(l=>l.Reply);
        var ask=ordered.SkipWhile(l=>l.Age!=newest.Age).Reverse().TakeWhile(l=>!l.User).FirstOrDefault(l=>l.Question);
        var parts=ordered.Where(l=>!l.User && !l.Question).Reverse()
            .SelectMany(l=>l.Text.Split('\n')).Where(s=>s.Trim().Length>0).Take(140).ToList();
        var sb=new StringBuilder();
        sb.AppendLine(Ui.T("> 本机摘录 · 原始目标与近期记录如有冲突，以用户最新要求为准。","> Local excerpts. Prefer the latest user instructions if the goal has changed.")+"\n");
        Section(sb,Ui.T("原始目标","Original goal"),new[]{goal},1);
        Section(sb,Ui.T("用户要求与决定（最新在前）","Requests and decisions · latest first"),
            requests.Skip(1).Reverse(),6);
        string status=newest.State=="inProgress"?Ui.T("执行中，请核实进度后继续","In progress. Check progress before continuing."):
            newest.State=="completed"?Ui.T("本轮已结束","Turn finished"):Ui.T("未完成，请检查最后一步","Incomplete. Check the last step.");
        Section(sb,Ui.T("当前状态与最近回复","Status and latest reply"),new[]{status,reply==null?null:reply.Text},2);
        Section(sb,Ui.T("完成记录与检查","Work and checks"),tests.Concat(parts.Where(x=>Done.IsMatch(x) && !Trouble.IsMatch(x) && !Next.IsMatch(x))),5);
        Section(sb,Ui.T("近期修改文件","Recent file changes"),files,14);
        Section(sb,Ui.T("失败尝试与待核实项","Failures and open issues"),errors.Concat(parts.Where(x=>Trouble.IsMatch(x))),4);
        Section(sb,Ui.T("待答问题与下一步","Questions and next steps"),
            new[]{newest.State=="inProgress" && ask!=null?ask.Text:null}.Concat(parts.Where(x=>Next.IsMatch(x))),5);
        return sb.ToString().Trim();
    }
}
