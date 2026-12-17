using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

// Local, short-lived, read-only connections. No transcript or question is cached on disk.
sealed class TipStore : IDisposable
{
    const string Lib = "winsqlite3.dll";

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int len, out IntPtr st, IntPtr tail);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_step(IntPtr st);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr sqlite3_column_text(IntPtr st, int i);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_column_bytes(IntPtr st, int i);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_column_count(IntPtr st);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_finalize(IntPtr st);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_bind_text(IntPtr st, int i, byte[] v, int len, IntPtr destroy);

    IntPtr db;

    static byte[] Bytes(string s)
    {
        return Encoding.UTF8.GetBytes(s + (char)0);
    }

    public TipStore(string file)
    {
        string path = ClientFiles.Database(file);
        if (sqlite3_open_v2(Bytes(path), out db, 1, IntPtr.Zero) != 0)
        {
            Dispose();
            throw new IOException(Ui.T("只读连接不可用", "Read-only store unavailable"));
        }
    }

    public List<string[]> Query(string sql, params string[] pars)
    {
        IntPtr st;
        var all = new List<string[]>();
        if (sqlite3_prepare_v2(db, Bytes(sql), -1, out st, IntPtr.Zero) != 0)
            throw new IOException(Ui.T("查询不可用", "Query unavailable"));
        try
        {
            for (int i = 0; i < pars.Length; i++)
                if (sqlite3_bind_text(st, i + 1, Bytes(pars[i]), -1, new IntPtr(-1)) != 0)
                    throw new IOException();
            int step;
            while ((step = sqlite3_step(st)) == 100)
            {
                var row = new string[sqlite3_column_count(st)];
                for (int i = 0; i < row.Length; i++)
                {
                    IntPtr ptr = sqlite3_column_text(st, i);
                    int n = sqlite3_column_bytes(st, i);
                    if (n == 0 || ptr == IntPtr.Zero)
                    {
                        row[i] = "";
                        continue;
                    }
                    byte[] data = new byte[n];
                    Marshal.Copy(ptr, data, 0, n);
                    row[i] = Encoding.UTF8.GetString(data);
                }
                all.Add(row);
            }
            if (step != 101)
                throw new IOException(Ui.T("查询忙", "Busy"));
            return all;
        }
        finally
        {
            sqlite3_finalize(st);
        }
    }

    public void Dispose()
    {
        if (db != IntPtr.Zero)
        {
            sqlite3_close(db);
            db = IntPtr.Zero;
        }
    }
}

sealed class BubbleInfo
{
    public string ChatId = "",
        OwnerKey = "",
        SceneTitle = "";
    public bool SharedTitle;
    public MiniHistory History;
    public string Title = "",
        Text = "",
        State = "",
        Key = "",
        Source = "",
        Detail = "";
    public bool Alert;

    public static string Clean(string s, int max)
    {
        s = Regex.Replace(s ?? "", @"\s+", " ").Trim();
        if (s.StartsWith("<") || s.StartsWith("# AGENTS.md") || s.StartsWith("Automation:"))
            return "";
        s = Regex.Replace(
            s,
            @"(?i)(?:\bsk-[\w-]{12,}|\bBearer\s+[-\w.]{12,}|(?:密码|password|api[_-]?key|access[_-]?token)\s*[:=：]\s*\S+|https?://\S+\?\S+)",
            Ui.T("[已隐藏]", "[hidden]")
        );
        s = Regex.Replace(s, @"\[([^\]]+)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "");
        return s.Length > max ? s.Substring(0, max - 1) + "…" : s;
    }

    public static string Kind(string question)
    {
        if (
            Regex.IsMatch(
                question,
                @"键鼠|控制鼠标|操作鼠标|鼠标.{0,8}键盘|键盘.{0,8}鼠标|控制电脑|操作电脑|computer use|control your computer|mouse and keyboard",
                RegexOptions.IgnoreCase
            )
        )
            return Ui.T("键鼠请求", "Input control");
        if (
            Regex.IsMatch(
                question,
                @"授权|权限|许可|需要批准|允许我|申请访问|可以让我|permission|allow me|approve",
                RegexOptions.IgnoreCase
            )
        )
            return Ui.T("权限确认", "Permission");
        return Ui.T("等你回复", "Your turn");
    }
}

static class ChatData
{
    public static string Normalize(string s)
    {
        return Regex.Replace(s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(), @"[^\p{L}\p{Nd}]", "");
    }

    public static string Owner()
    {
        using (var db = new TipStore(ClientFiles.Owner))
        {
            var r = db.Query(
                "SELECT json_extract(value,'$') FROM settings WHERE scope='global' AND key='electron-renderer-content-owner' LIMIT 1"
            );
            if (r.Count == 1 && Regex.IsMatch(r[0][0], "^[0-9a-f]{64}$"))
                return r[0][0];
            return "";
        }
    }

    static bool Belongs(string[] row, string owner)
    {
        if (owner.Length != 64 || row[2].Length == 0 || row[3].Length == 0)
            return false;
        string pair = "[" + (char)34 + row[2] + (char)34 + "," + (char)34 + row[3] + (char)34 + "]";
        using (var sha = SHA256.Create())
            return BitConverter
                    .ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(pair)))
                    .Replace("-", "")
                    .ToLowerInvariant() == owner;
    }

    // Some sidebar rows have no separate name. Use the same short first-message
    // label only for a user-initiated preview. Do not expand background alerts.
    internal const string VisibleChats =
        @"archived=0 AND source='vscode' AND (thread_source IN ('user','chatgpt_handoff')
   OR (thread_source IS NULL AND agent_nickname IS NULL AND agent_role IS NULL
       AND creator_user_id IS NOT NULL AND creator_account_id IS NOT NULL))";

    static List<string[]> Chats(bool preview = false)
    {
        using (var db = new TipStore(ClientFiles.State))
        {
            if (!preview)
                return db.Query(
                    "SELECT id,name,creator_user_id,creator_account_id,updated_at FROM threads WHERE archived=0 AND source='vscode' AND thread_source='user' AND name IS NOT NULL ORDER BY updated_at DESC LIMIT 1500"
                );
            var rows = db.Query(
                @"SELECT id,coalesce(nullif(name,''),substr(title,1,300)),creator_user_id,creator_account_id,updated_at,
         coalesce(name,'')='' FROM threads WHERE "
                    + VisibleChats
                    + " ORDER BY updated_at DESC LIMIT 1500"
            );
            foreach (var row in rows)
                if (row[5] == "1")
                {
                    string s = Regex.Replace(row[1], @"\s+", " ").Trim();
                    if (s.Length > 80)
                        s = s.Substring(0, Char.IsHighSurrogate(s[78]) ? 78 : 79).TrimEnd() + "…";
                    row[1] = s;
                }
            return rows.Where(row => !String.IsNullOrWhiteSpace(row[1])).ToList();
        }
    }

    public static string[] PreviewTitles(bool permit, string scope)
    {
        if (scope == null || scope.Length != 64 || Owner() != scope)
            return new string[0];
        return Chats(true)
            .Where(r => permit || Belongs(r, scope))
            .Select(r => r[1])
            .Where(n => n.Length > 0)
            .Distinct()
            .ToArray();
    }

    // A unique visible title in this account is an independent check on native thread links.
    public static bool WrongThread(string title, string link)
    {
        try
        {
            string name = Normalize(title);
            if (name.Length < 2)
                return false;
            var id = Regex.Match(
                link,
                @"(?i)(?:^|/)(?:threads?|c)/([a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12})(?=[/?#]|$)"
            );
            if (!id.Success)
                return false;
            var matches = Chats().Where(r => Normalize(r[1]) == name).Take(2).ToList();
            return matches.Count == 1
                && Belongs(matches[0], Owner())
                && !String.Equals(matches[0][0], id.Groups[1].Value, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    static string QuestionSQL =
        @"SELECT i.item_id,substr(json_extract(i.item_json,'$.questions[0].title'),1,600),json_array_length(i.item_json,'$.questions'),i.created_at_ms
 FROM thread_items i WHERE i.thread_id=? AND i.turn_id=? AND i.item_type='agentMessage' AND json_array_length(i.item_json,'$.questions')>0
 AND NOT EXISTS(SELECT 1 FROM thread_items u WHERE u.thread_id=i.thread_id AND u.item_type='userMessage' AND u.rollout_ordinal>i.rollout_ordinal)
 ORDER BY i.rollout_ordinal DESC LIMIT 1";

    static BubbleInfo Pending(TipStore db, string[] row, string turn)
    {
        var result = db.Query(QuestionSQL, row[0], turn);
        if (result.Count == 0)
            return null;
        var q = result[0];
        string text = BubbleInfo.Clean(q[1], 190);
        if (text.Length == 0)
            return null;
        return new BubbleInfo
        {
            Title = row[1],
            State = BubbleInfo.Kind(text),
            Text = text,
            Key = row[0] + "#" + q[0],
            Alert = true,
            Source =
                q[2] == "1"
                    ? Ui.T("来自聊天的问题", "Question from chat")
                    : Ui.T("共 ", "First of ") + q[2] + Ui.T(" 个问题，显示第一个", " questions"),
        };
    }

    public static List<BubbleInfo> NewQuestions(long since)
    {
        var owner = Owner();
        var messages = new List<BubbleInfo>();
        if (owner == "")
            return messages;
        var recent = Chats().Where(r => Belongs(r, owner)).Take(18).ToList();
        if (recent.Count == 0)
            return messages;
        using (var db = new TipStore(ClientFiles.History))
        {
            foreach (var row in recent)
            {
                var turn = db.Query(
                    "SELECT turn_id,status,started_at FROM thread_turns WHERE thread_id=? ORDER BY rollout_ordinal DESC LIMIT 1",
                    row[0]
                );
                if (turn.Count == 0 || turn[0][1] != "inProgress")
                    continue;
                var q = Pending(db, row, turn[0][0]);
                if (q == null)
                    continue;
                long ts;
                var time = db.Query(
                    "SELECT created_at_ms FROM thread_items WHERE thread_id=? AND item_id=? LIMIT 1",
                    row[0],
                    q.Key.Substring(row[0].Length + 1)
                );
                if (time.Count > 0 && long.TryParse(time[0][0], out ts) && ts >= since)
                    messages.Add(q);
            }
        }
        if (Owner() != owner)
            messages.Clear();
        return messages;
    }

    static List<string[]> LastRound(TipStore db, string id)
    {
        return db.Query(
            @"SELECT i.turn_id, t.status, i.created_at_ms FROM thread_items i
      LEFT JOIN thread_turns t ON t.thread_id=i.thread_id AND t.turn_id=i.turn_id
      WHERE i.thread_id=? AND (
        (i.item_type='agentMessage' AND json_extract(i.item_json,'$.delivery') IS NOT 'async'
        AND length(json_extract(i.item_json,'$.text'))>0)
        OR (i.item_type='userMessage' AND json_extract(i.item_json,'$.content[0].type')='text'
        AND length(json_extract(i.item_json,'$.content[0].text'))>0 AND substr(json_extract(i.item_json,'$.content[0].text'),1,1)<>'<'))
      ORDER BY i.rollout_ordinal DESC LIMIT 1",
            id
        );
    }

    public static BubbleInfo Hover(
        string raw,
        bool allowLocal = false,
        bool clipped = false,
        bool manual = false
    )
    {
        if (String.IsNullOrWhiteSpace(raw))
            return null;
        string label = Normalize(raw);
        if (label.Length == 0 && (!manual || clipped))
            return null;
        var owner = Owner();
        var records = Chats(manual);
        var matches =
            manual && !clipped
                ? records
                    .Where(r => String.Equals(r[1].Trim(), raw.Trim(), StringComparison.Ordinal))
                    .ToList()
                : new List<string[]>();
        if (matches.Count == 0 && label.Length != 0)
            matches = records.Where(r => Normalize(r[1]) == label).ToList();
        if (clipped && label.Length >= 7)
            matches = records
                .Where(r => Normalize(r[1]).StartsWith(label, StringComparison.Ordinal))
                .ToList();
        if (matches.Count == 0)
            return null;
        bool repeated = matches.Count > 1;
        var info = new BubbleInfo
        {
            Title = BubbleInfo.Clean(raw, 80),
            State = Ui.T("聊天预览", "Preview"),
            Text = Ui.T("标题没有显示完整，请点开聊天查看。", "Open the chat to see the full title."),
            Source = Ui.T("多条标题相似", "Similar titles"),
        };
        if (repeated)
        {
            if (!manual)
                return null;
            if (matches.Select(r => Normalize(r[1])).Distinct().Count() != 1)
                return info;
            if (!allowLocal || owner.Length != 64)
                matches = matches.Where(r => Belongs(r, owner)).ToList();
            if (matches.Count == 0)
                return null;
        }
        var row = matches[0];
        bool local = !Belongs(row, owner);
        if (local && (!allowLocal || owner.Length != 64))
            return null;
        string stamp = "";
        long newest = -1;
        string answer = "",
            action = "";
        bool working = false;
        string state = Ui.T("聊天预览", "Preview");
        try
        {
            using (var db = new TipStore(ClientFiles.History))
            {
                string[] turn = null;
                foreach (var candidate in matches)
                {
                    var turns = LastRound(db, candidate[0]);
                    if (turns.Count == 0)
                        continue;
                    long when;
                    if (!long.TryParse(turns[0][2], out when) || when <= 0)
                    {
                        long updated;
                        when = long.TryParse(candidate[4], out updated) ? updated * 1000 : 0;
                    }
                    if (when <= newest)
                        continue;
                    newest = when;
                    row = candidate;
                    turn = turns[0];
                }
                local = !Belongs(row, owner);
                if (turn != null)
                {
                    if (newest > 0 && newest < 253402300800000L)
                        stamp = DateTimeOffset
                            .FromUnixTimeMilliseconds(newest)
                            .ToLocalTime()
                            .ToString("MM/dd HH:mm");
                    working = turn[1] == "inProgress";
                    var ask = !local && working && !repeated ? Pending(db, row, turn[0]) : null;
                    if (ask != null && !manual)
                        return Owner() == owner ? ask : null;
                    state =
                        working ? Ui.T("进行中", "Running")
                        : turn[1] == "completed" ? Ui.T("最近回复", "Latest reply")
                        : turn[1] == "failed" ? Ui.T("未完成", "Failed")
                        : Ui.T("已暂停", "Paused");
                    var last = db.Query(
                        @"SELECT substr(json_extract(item_json,'$.text'),1,740) FROM thread_items
           WHERE thread_id=? AND turn_id=? AND item_type='agentMessage' AND json_extract(item_json,'$.delivery') IS NOT 'async'
           AND length(json_extract(item_json,'$.text'))>0 ORDER BY rollout_ordinal DESC LIMIT 3",
                        row[0],
                        turn[0]
                    );
                    var request = db.Query(
                        @"SELECT substr(json_extract(item_json,'$.content[0].text'),1,540) FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type='userMessage'
           AND json_extract(item_json,'$.content[0].type')='text' AND substr(json_extract(item_json,'$.content[0].text'),1,1)<>'<' ORDER BY rollout_ordinal DESC LIMIT 4",
                        row[0],
                        turn[0]
                    );
                    action =
                        request.Select(r => BubbleInfo.Clean(r[0], 175)).FirstOrDefault(v => v != "") ?? "";
                    answer = last.Select(r => BubbleInfo.Clean(r[0], 212)).FirstOrDefault(v => v != "") ?? "";
                }
            }
        }
        catch (IOException) { }
        info.Title = BubbleInfo.Clean(row[1], 80);
        string section = local ? Ui.T("本机记录  ·  ", "Local  ·  ") : "";
        info.Text = Ui.T(
            "本机没有可预览的消息，请点开聊天查看。",
            "No messages on this device. Open the original chat."
        );
        info.Source = section + Ui.T("暂无正文", "No preview");
        if (action == "" && answer == "")
        {
            using (var db = new TipStore(ClientFiles.State))
            {
                var data = db.Query(
                    "SELECT substr(preview,1,540),substr(first_user_message,1,540) FROM threads WHERE id=? AND "
                        + VisibleChats,
                    row[0]
                );
                if (data.Count == 1)
                    action = data[0].Select(v => BubbleInfo.Clean(v, 175)).FirstOrDefault(v => v != "") ?? "";
            }
            state = Ui.T("本机摘要", "Local summary");
        }
        if (answer != "" || action != "")
        {
            info.State = local ? Ui.T("本机预览", "Local preview") : state;
            info.Text = answer != "" ? answer : action;
            info.Source =
                section
                + (
                    answer != "" ? Ui.T("最近消息", "Latest message")
                    : state == Ui.T("本机摘要", "Local summary") ? "聊天摘要"
                    : Ui.T("你的请求", "Your request")
                );
            if (repeated)
                info.Source =
                    state == Ui.T("本机摘要", "Local summary")
                        ? Ui.T("同名聊天  ·  本机摘要", "Same title  ·  Local summary")
                        : Ui.T("同名聊天  ·  最新一轮   ", "Same title  ·  Latest   ") + stamp;
            info.Detail =
                answer != "" && action != ""
                    ? Ui.T("你  ·  ", "You  ·  ") + BubbleInfo.Clean(action, 48)
                    : "";
        }
        if (manual && owner.Length == 64)
        {
            info.ChatId = row[0];
            info.OwnerKey = owner;
            info.SceneTitle = row[1];
            info.SharedTitle = repeated;
            try
            {
                info.History = MiniHistory.Read(info, null, false);
            }
            catch (IOException) { }
        }
        return Owner() == owner ? info : null;
    }
}
