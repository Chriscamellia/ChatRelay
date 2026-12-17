using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class MiniHistory
{
    public sealed class Message
    {
        public string Type,
            Text;

        public Message(string type, string text)
        {
            Type = type;
            Text = text;
        }
    }

    public sealed class Round
    {
        public string Id,
            Stamp,
            State;
        public long Ord;
        public int Number;
        public List<Message> Items = new List<Message>();
    }

    public List<Round> Turns = new List<Round>();
    public ActivityFeed Feed;
    public string Version = "";
    public bool More;
    public long Boundary;
    public int Total;
    public bool Running
    {
        get { return Turns.Count > 0 && Turns.Last().State == "inProgress"; }
    }

    static string Clean(string text)
    {
        text = text.Replace("\r", "").Trim();
        if (text.StartsWith("# Files mentioned by the user:") && text.Contains("## My request:"))
            text = text.Substring(text.IndexOf("## My request:") + 14).Trim();
        if (text.StartsWith("<") || text.StartsWith("# AGENTS.md") || text.StartsWith("Automation:"))
            return "";
        text = Regex.Replace(
            text,
            @"(?i)(?:\bsk-[\w-]{12,}|\bBearer\s+[-\w.]{12,}|(?:密码|password|api[_-]?key|access[_-]?token)\s*[:=：]\s*\S+|https?://\S+\?\S+)",
            Ui.T("[已隐藏]", "[hidden]")
        );
        text = Regex.Replace(text, @"\uE200.*?\uE201|<oai-mem-citation>[\s\S]*$", "");
        text = Regex.Replace(text, @"!?\[([^\]\n]{1,400})\]\([^\n)]*\)", "$1");
        text = Regex.Replace(text, @"</?image\b[^>]*>|<image[^>]*>.*?</image>", "", RegexOptions.IgnoreCase);
        return text.Trim();
    }

    static Round Load(TipStore db, string chat, string[] turn)
    {
        long sec;
        var r = new Round
        {
            Id = turn[0],
            State = turn[1],
            Ord = long.Parse(turn[2]),
            Stamp = "",
        };
        if (long.TryParse(turn[3], out sec) && sec > 0 && sec < 253402300800L)
            r.Stamp = DateTimeOffset.FromUnixTimeSeconds(sec).ToLocalTime().ToString("MM/dd  HH:mm");
        var messages = db.Query(
            @"SELECT item_type,json_extract(item_json,'$.phase'),
       CASE WHEN item_type='userMessage' THEN substr(json_extract(item_json,'$.content[0].text'),1,65536)
       ELSE substr(json_extract(item_json,'$.text'),1,65536) END,
       substr(json_extract(item_json,'$.questions[0].title'),1,1500),json_extract(item_json,'$.delivery')
       FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type IN ('userMessage','agentMessage') ORDER BY rollout_ordinal",
            chat,
            r.Id
        );
        // A mid-turn notification can have phase=final_answer while execution continues.
        bool final =
            r.State == "completed"
            && messages.Any(m => m[1] == "final_answer" && m[4] != "async" && m[2].Length > 0);
        for (int j = 0; j < messages.Count; j++)
        {
            var m = messages[j];
            bool user = m[0] == "userMessage",
                question = m[3] != "",
                progress = m[1] == "commentary" || m[4] == "async";
            if (progress && final && !question)
                continue;
            string clean = Clean(question ? m[3] : m[2]);
            if (clean == "")
                continue;
            if (m[2].Length == 65536)
                clean += Ui.T(
                    "\n（消息较长，请在原聊天查看余下部分）",
                    "\n(Open the chat to read the rest.)"
                );
            bool pending =
                question && r.State == "inProgress" && !messages.Skip(j + 1).Any(l => l[0] == "userMessage");
            r.Items.Add(
                new Message(
                    user ? "user"
                        : pending ? "question"
                        : question ? "asked"
                        : progress ? "progress"
                        : "answer",
                    clean
                )
            );
        }
        return r;
    }

    public static MiniHistory Read(BubbleInfo info, MiniHistory prior, bool older)
    {
        if (info.OwnerKey.Length != 64 || ChatData.Owner() != info.OwnerKey)
            return null;
        string id = info.ChatId;
        using (var db = new TipStore(ClientFiles.History))
        {
            var head = db.Query(
                @"SELECT t.turn_id,t.status,t.rollout_ordinal,t.started_at,
       (SELECT max(updated_at_ordinal) FROM thread_items WHERE thread_id=t.thread_id),
       (SELECT item_id||':'||length(item_json)||':'||ifnull(completed_at_ms,'') FROM thread_items
         WHERE thread_id=t.thread_id AND turn_id=t.turn_id AND item_type IN
          ('commandExecution','fileChange','webSearch','mcpToolCall','imageView','collabAgentToolCall','agentMessage','userMessage')
         ORDER BY rollout_ordinal DESC LIMIT 1)
       FROM thread_turns t WHERE t.thread_id=? ORDER BY t.rollout_ordinal DESC LIMIT 1",
                id
            );
            if (head.Count == 0)
                return null;
            string version = String.Join(":", head[0]);
            bool sameTurn = prior != null && prior.Turns.Count > 0 && prior.Turns.Last().Id == head[0][0];
            bool changed = prior == null || prior.Version != version;
            var feed =
                older && prior != null ? prior.Feed
                : head[0][1] == "inProgress"
                    ? ActivityFeed.Read(db, id, head[0][0], head[0][3], sameTurn ? prior.Feed : null, changed)
                : null;
            if (!older && !changed)
            {
                if (feed == prior.Feed)
                    return prior;
                return ChatData.Owner() == info.OwnerKey
                    ? new MiniHistory
                    {
                        Version = version,
                        Feed = feed,
                        Boundary = prior.Boundary,
                        Total = prior.Total,
                        More = prior.More,
                        Turns = prior.Turns,
                    }
                    : null;
            }
            if (!older && sameTurn)
            {
                var active = db.Query(
                    "SELECT turn_id,status,rollout_ordinal,started_at FROM thread_turns WHERE thread_id=? AND turn_id=?",
                    id,
                    head[0][0]
                );
                if (active.Count != 0)
                {
                    var latest = Load(db, id, active[0]);
                    latest.Number = prior.Turns.Last().Number;
                    if (latest.Items.Count > 0 || latest.State == "inProgress")
                    {
                        var live = new MiniHistory
                        {
                            Version = version,
                            Feed = feed,
                            Boundary = prior.Boundary,
                            Total = prior.Total,
                            More = prior.More,
                            Turns = new List<Round>(prior.Turns),
                        };
                        live.Turns[live.Turns.Count - 1] = latest;
                        return ChatData.Owner() == info.OwnerKey ? live : null;
                    }
                }
            }
            var result = new MiniHistory { Version = version, Feed = feed };
            var from = older && prior != null ? prior.Boundary : long.MaxValue;
            var turns = db.Query(
                @"SELECT turn_id,status,rollout_ordinal,started_at FROM thread_turns WHERE thread_id=? AND rollout_ordinal<CAST(? AS INTEGER)
       ORDER BY rollout_ordinal DESC LIMIT 9",
                id,
                from.ToString()
            );
            result.Total = int.Parse(
                db.Query("SELECT count(*) FROM thread_turns WHERE thread_id=?", id)[0][0]
            );
            if (turns.Count == 0)
                return prior;
            result.More = turns.Count > 8;
            result.Boundary = long.Parse(turns[Math.Min(7, turns.Count - 1)][2]);
            int number = int.Parse(
                db.Query(
                    "SELECT count(*) FROM thread_turns WHERE thread_id=? AND rollout_ordinal<CAST(? AS INTEGER)",
                    id,
                    result.Boundary.ToString()
                )[0][0]
            );
            foreach (var turn in turns.Take(8).Reverse())
            {
                var round = Load(db, id, turn);
                round.Number = ++number;
                if (round.Items.Count != 0 || round.State == "inProgress")
                    result.Turns.Add(round);
            }
            if (prior != null)
            {
                if (older)
                {
                    result.Turns.AddRange(prior.Turns);
                    result.Version = prior.Version;
                }
                else if (prior.Boundary < result.Boundary)
                {
                    result.Turns.InsertRange(0, prior.Turns.Where(r => r.Ord < result.Boundary));
                    result.More = prior.More;
                    result.Boundary = prior.Boundary;
                }
            }
            return ChatData.Owner() == info.OwnerKey ? result : null;
        }
    }
}

sealed partial class TipCard
{
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    static extern int Style(IntPtr h, int index, int value);

    public bool Interactive
    {
        get { return info != null && info.History != null && info.History.Turns.Count != 0; }
    }

    public bool Matches(BubbleInfo value)
    {
        return Interactive && value != null && value.ChatId == info.ChatId && value.OwnerKey == info.OwnerKey;
    }

    public const int MiniWidth = 440;
    const int TopBar = 65,
        Foot = 43;

    sealed class Block
    {
        public string Type,
            Text;
        public ActivityFeed.Step Operation;
        public float X,
            Y,
            W,
            H,
            S;
        public bool Bold;
    }

    readonly List<Block> parts = new List<Block>();
    readonly List<float> jumps = new List<float>();
    float cursorY,
        offset,
        page;
    float Limit
    {
        get { return Math.Max(jumps.LastOrDefault(), cursorY - page); }
    }
    bool reading,
        moreWanted,
        jumpOlder;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    long nextRead;
    int serial;

    void ClearMini()
    {
        ClearScene();
        serial++;
        parts.Clear();
        jumps.Clear();
        reading = moreWanted = jumpOlder = false;
        nextRead = 0;
        cursorY = offset = 0;
    }

    void SetupMini(int maxHeight)
    {
        ClearMini();
        int ex = Native.GetWindowLong(Handle, -20);
        Style(Handle, -20, Interactive ? ex & ~32 : ex | 32);
        if (!Interactive)
            return;
        int h = Math.Min(526, maxHeight == 0 ? 526 : (int)(maxHeight / k) - 34);
        Size = new Size((int)((MiniWidth + 32) * k), (int)((h + 34) * k));
        page = Height / k - 34 - TopBar - Foot;
        LayoutStory();
        offset = info.History.Running ? Limit : Math.Min(Limit, jumps.LastOrDefault());
        nextRead = clock.ElapsedMilliseconds + 420;
    }

    void Put(string type, string text, float x, float y, float w, float h, float size = 14, bool bold = false)
    {
        parts.Add(
            new Block
            {
                Type = type,
                Text = text,
                X = x,
                Y = y,
                W = w,
                H = h,
                S = size,
                Bold = bold,
            }
        );
    }

    static float Measure(Graphics g, string s, float width, float size, bool bold = false)
    {
        using (var f = FontFor(size, bold))
            return (float)Math.Ceiling(g.MeasureString(s, f, (int)width - 3).Height) + 4;
    }

    static string Inline(string s)
    {
        return s.Replace("**", "")
            .Replace("__", "")
            .Replace("&#x20;", " ")
            .Replace("&amp;", "&")
            .Replace("&lt;", "<")
            .Replace("&gt;", ">")
            .Replace("\u200b", "")
            .Replace("\u0060", "");
    }

    static string[] Cells(string s)
    {
        return s.Trim().Trim('|').Split('|').Select(q => Inline(q.Trim())).ToArray();
    }

    static bool Divider(string s)
    {
        return s.Contains("|") && Regex.IsMatch(s.Trim(), @"^[|: \-]+$") && s.Contains("--");
    }

    void Table(Graphics g, string[] rows, ref int index)
    {
        var head = Cells(rows[index]);
        int count = head.Length;
        int j = index + 2;
        var data = new List<string[]> { head };
        while (j < rows.Length && rows[j].Contains("|"))
        {
            var cells = Cells(rows[j]);
            if (cells.Length != count)
                break;
            data.Add(cells);
            j++;
        }
        index = j - 1;
        cursorY += 6;
        if (count > 3)
        {
            foreach (var row in data.Skip(1))
            {
                for (int c = 0; c < count; c++)
                    Paragraph(g, head[c] + "  ·  " + row[c], c == 0 ? "strong" : "body", 13);
                cursorY += 5;
            }
            return;
        }
        float[] widths =
            count == 2 ? new float[] { 132, 268 }
            : count == 3 ? new float[] { 112, 144, 144 }
            : new float[] { 400 };
        for (int i = 0; i < data.Count; i++)
        {
            float h = 0,
                x = 20;
            for (int c = 0; c < count; c++)
                h = Math.Max(h, Measure(g, data[i][c], widths[c] - 20, 13, i == 0) + 12);
            for (int c = 0; c < count; c++)
            {
                Put(
                    i == 0 ? "th"
                        : i % 2 == 1 ? "td"
                        : "alt",
                    data[i][c],
                    x,
                    cursorY,
                    widths[c],
                    h,
                    13,
                    i == 0
                );
                x += widths[c];
            }
            cursorY += h;
        }
        cursorY += 9;
    }

    void Paragraph(Graphics g, string s, string type, float size)
    {
        bool bold = type == "strong";
        float inset = type == "code" || type == "progress" ? 13 : 0;
        float height = Measure(g, s, 400 - inset * 2, size, bold);
        if (type == "code")
            height += 14;
        Put(type, s, 20, cursorY, 400, height, size, bold);
        cursorY += height + 4;
    }

    void Body(Graphics g, MiniHistory.Message item)
    {
        string text = item.Text;
        if (item.Type == "user")
        {
            string msg = Inline(text);
            float w;
            using (var f = FontFor(14, false))
                w = Math.Min(336, Math.Max(60, (float)Math.Ceiling(g.MeasureString(msg, f).Width) + 31));
            float h = Measure(g, msg, w - 26, 14) + 14;
            Put("user", msg, 420 - w, cursorY, w, h);
            cursorY += h + 15;
            return;
        }
        if (item.Type == "question")
            Paragraph(g, Ui.T("等你回复", "Your turn"), "strong", 13);
        if (item.Type == "asked")
            Paragraph(g, Ui.T("对话提问", "Question"), "strong", 13);
        var rows = text.Split('\n');
        bool code = false;
        for (int i = 0; i < rows.Length; i++)
        {
            string s = rows[i].Trim();
            if (s.StartsWith(new string((char)96, 3)))
            {
                code = !code;
                continue;
            }
            if (code)
            {
                Paragraph(g, rows[i], "code", 12.5f);
                continue;
            }
            if (s == "")
            {
                cursorY += 4;
                continue;
            }
            if (s.Contains("|") && i + 1 < rows.Length && Divider(rows[i + 1]))
            {
                Table(g, rows, ref i);
                continue;
            }
            if (Divider(s) || s == "---")
                continue;
            bool bold = Regex.IsMatch(s, @"^#{1,6}\s") || s.StartsWith("**") && s.EndsWith("**");
            s = Regex.Replace(s, @"^#{1,6}\s+", "");
            s = Regex.Replace(s, @"^[-*+]\s+", "•  ");
            s = Inline(s);
            if (bold)
                cursorY += 4;
            Paragraph(
                g,
                s,
                bold ? "strong"
                    : item.Type == "progress" ? "progress"
                    : "body",
                bold ? 15
                    : item.Type == "progress" ? 13.5f
                    : 14.5f
            );
        }
        cursorY += 7;
    }

    void LayoutStory()
    {
        parts.Clear();
        jumps.Clear();
        cursorY = 6;
        using (var tmp = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(tmp))
        {
            foreach (var round in info.History.Turns)
            {
                jumps.Add(cursorY - 6);
                Put("date", round.Stamp, 20, cursorY, 400, 32, 11.5f);
                cursorY += 37;
                foreach (var msg in round.Items)
                    Body(g, msg);
                var feed = info.History.Feed;
                if (
                    round == info.History.Turns.Last()
                    && round.State == "inProgress"
                    && feed != null
                    && feed.Recent.Count > 0
                )
                {
                    cursorY += 4;
                    Put("ops", Ui.T("最近操作", "Recent activity"), 20, cursorY, 400, 25, 11.5f, true);
                    cursorY += 26;
                    foreach (var op in feed.Recent.AsEnumerable().Reverse())
                    {
                        Put("op", op.Label, 20, cursorY, 400, 26, 13);
                        parts.Last().Operation = op;
                        cursorY += 26;
                    }
                }
                cursorY += 10;
            }
        }
        cursorY += 5;
    }

    int Current()
    {
        if (offset >= Limit - .5f)
            return jumps.Count - 1;
        int idx = jumps.FindLastIndex(y => y <= offset + 12);
        return Math.Max(0, idx);
    }

    void DrawMini(Graphics g, float h, Color ink, Color muted)
    {
        var history = info.History;
        Color soft = dark ? Color.FromArgb(57, 57, 60) : Color.FromArgb(237, 237, 241);
        Color rule = Color.FromArgb(52, muted);
        bool asking = history.Running && history.Turns.Last().Items.Any(m => m.Type == "question");
        var feed = history.Feed;
        string sub =
            history.Running ? (feed != null ? feed.Summary : Ui.T("等待操作记录", "Waiting for activity"))
            : info.Source.Contains(Ui.T("同名", "Same title"))
                ? Ui.T("同名聊天  ·  按最新一轮匹配", "Same title  ·  Latest conversation")
            : info.State == Ui.T("本机预览", "Local preview") ? Ui.T("本机聊天记录", "Local history")
            : Ui.T("聊天记录", "History");
        string state =
            asking ? Ui.T("等你回复", "Your turn")
            : history.Running ? Ui.T("进行中", "Running")
            : history.Turns.Last().State == "interrupted" ? Ui.T("已暂停", "Paused")
            : history.Turns.Last().State == "failed" ? Ui.T("未完成", "Failed")
            : Ui.T("只读预览", "Read only");
        Print(g, info.Title, ink, 15, true, 61, 11, 276, 24);
        Print(g, sub, feed != null && feed.Live != null ? ink : muted, 12, false, 61, 33, 293, 20);
        Print(g, state, ink, 12, true, 342, 14, 78, 30, false, true);
        if (history.Running)
            using (var dot = new SolidBrush(ink))
                g.FillEllipse(dot, Ui.English ? (asking ? 342 : 352) : (asking ? 350 : 362), 26, 6, 6);
        using (var pen = new Pen(rule, 1))
        {
            g.DrawLine(pen, 18, TopBar - 1, 422, TopBar - 1);
            g.DrawLine(pen, 18, h - Foot, 422, h - Foot);
        }
        var saved = g.Save();
        g.SetClip(new RectangleF(12, TopBar, 418, page));
        foreach (var b in parts)
        {
            if (b.Y + b.H < offset)
                continue;
            if (b.Y > offset + page)
                break;
            float x = b.X,
                y = TopBar + b.Y - offset,
                w = b.W,
                bh = b.H;
            if (b.Type == "ops")
            {
                float caption;
                using (var font = FontFor(b.S, b.Bold))
                    caption = (float)Math.Ceiling(g.MeasureString(b.Text, font).Width) + 8;
                Print(g, b.Text, muted, b.S, b.Bold, x, y, caption, bh);
                using (var pen = new Pen(rule, .8f))
                    g.DrawLine(pen, x + caption + 5, y + 13, x + w, y + 13);
                continue;
            }
            if (b.Type == "op")
            {
                var op = b.Operation;
                bool problem = op.State == "failed" || op.State == "cancelled";
                bool last = feed != null && feed.Recent.FirstOrDefault() == op;
                Color tone = last || problem ? ink : muted;
                using (var p = new Pen(tone, 1.3f))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    float cy = y + bh / 2;
                    if (op.State == "done")
                        g.DrawLines(
                            p,
                            new[]
                            {
                                new PointF(x + 3, cy),
                                new PointF(x + 6.2f, cy + 3.2f),
                                new PointF(x + 12.2f, cy - 3.2f),
                            }
                        );
                    else
                    {
                        g.DrawEllipse(p, x + 1.5f, cy - 6, 12, 12);
                        if (problem)
                            g.DrawLine(p, x + 4.5f, cy, x + 10.5f, cy);
                    }
                }
                string label =
                    (
                        op.State == "failed" ? Ui.T("失败  ·  ", "Failed  ·  ")
                        : op.State == "cancelled" ? Ui.T("已停止  ·  ", "Stopped  ·  ")
                        : ""
                    ) + b.Text;
                Print(g, label, tone, b.S, false, x + 22, y, 303, bh);
                Print(g, op.Time, muted, 11.5f, false, x + w - 73, y, 73, bh, false, true);
                continue;
            }
            if (b.Type == "date")
            {
                using (var pen = new Pen(rule, .8f))
                {
                    g.DrawLine(pen, 20, y + 16, 155, y + 16);
                    g.DrawLine(pen, 285, y + 16, 420, y + 16);
                }
                using (var f = FontFor(b.S, false))
                using (var brush = new SolidBrush(muted))
                using (
                    var fmt = new StringFormat
                    {
                        Alignment = StringAlignment.Center,
                        LineAlignment = StringAlignment.Center,
                    }
                )
                    g.DrawString(b.Text, f, brush, new RectangleF(x, y, w, bh), fmt);
                continue;
            }
            if (b.Type == "user" || b.Type == "code")
            {
                using (var rect = Box(x, y, w, bh, b.Type == "user" ? 16 : 7))
                using (var fill = new SolidBrush(soft))
                    g.FillPath(fill, rect);
                Print(g, b.Text, ink, b.S, false, x + 13, y + 7, w - 26, bh - 12, true);
                continue;
            }
            if (b.Type == "th" || b.Type == "alt" || b.Type == "td")
            {
                if (b.Type != "td")
                    using (var fill = new SolidBrush(b.Type == "th" ? soft : Color.FromArgb(16, muted)))
                        g.FillRectangle(fill, x, y, w, bh);
                using (var pen = new Pen(rule, .6f))
                    g.DrawRectangle(pen, x, y, w, bh);
                Print(g, b.Text, ink, b.S, b.Bold, x + 10, y + 6, w - 20, bh - 9, true);
                continue;
            }
            if (b.Type == "progress")
            {
                using (var pen = new Pen(Color.FromArgb(108, muted), 2))
                    g.DrawLine(pen, x + 2, y + 3, x + 2, y + bh - 5);
                Print(g, b.Text, muted, b.S, false, x + 12, y, w - 24, bh, true);
                continue;
            }
            Print(g, b.Text, ink, b.S, b.Bold, x, y, w, bh, true);
        }
        g.Restore(saved);
        if (Limit > 0)
        {
            float track = page - 14,
                thumb = Math.Max(23, track * page / (Limit + page)),
                y = TopBar + 7 + (track - thumb) * offset / Limit;
            using (var rect = Box(430, y, 3.6f, thumb, 1.8f))
            using (var fill = new SolidBrush(Color.FromArgb(115, muted)))
                g.FillPath(fill, rect);
        }
        int idx = Current();
        float fy = h - Foot + 6;
        Print(
            g,
            Ui.T("↑  上一轮", "↑  Previous"),
            idx > 0 || history.More ? ink : muted,
            12,
            true,
            20,
            fy,
            78,
            28
        );
        Print(
            g,
            Ui.T("↓  下一轮", "↓  Next"),
            idx < jumps.Count - 1 ? ink : muted,
            12,
            true,
            108,
            fy,
            79,
            28
        );
        Print(
            g,
            Ui.T("第 ", "Turn ") + history.Turns[idx].Number + " / " + history.Total + Ui.T(" 轮", ""),
            muted,
            11.5f,
            false,
            211,
            fy,
            120,
            28
        );
        using (var path = Box(338, fy, 83, 28, 14))
        using (var brush = new SolidBrush(soft))
            g.FillPath(brush, path);
        Print(g, Ui.T("回到最新", "Latest"), ink, 12, true, 353, fy, 66, 28);
    }

    void Go(float y)
    {
        float pos = Math.Max(0, Math.Min(Limit, y));
        if (offset != pos)
        {
            offset = pos;
            if (Visible)
                Present(Location);
        }
        if (y < 120 && info.History.More)
        {
            moreWanted = true;
            Pulse();
        }
    }

    void Wheel(int delta)
    {
        if (ShowingScene)
        {
            SceneZoom(delta);
            return;
        }
        CancelProbe();
        jumpOlder = false;
        Go(offset - delta * .57f);
    }

    int Target(Point p)
    {
        if (!Interactive)
            return 0;
        int scene = SceneTarget(p);
        if (scene != 0 || ShowingScene)
            return scene;
        if (p.Y / k - 13 < TopBar + page)
            return 0;
        float x = p.X / k - 16;
        return x > 335 && x < 426 ? 3
            : x > 99 && x < 193 ? 2
            : x > 9 && x < 96 ? 1
            : 0;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (ShowingScene && draggingScene && e.Button == MouseButtons.Left)
        {
            MoveScene(e.Location);
            return;
        }
        Cursor =
            Target(e.Location) != 0 ? Cursors.Hand
            : ShowingScene && factor > 1 && PreviewRect.Contains(Logical(e.Location)) ? Cursors.SizeAll
            : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || !Interactive)
            return;
        Navigate(Target(e.Location));
    }

    void Navigate(int target)
    {
        if (target >= 4)
        {
            SceneAction(target);
            return;
        }
        if (ShowingScene)
            return;
        if (target > 0)
            CancelProbe();
        int i = Current();
        jumpOlder = false;
        if (target == 3)
            Go(Limit);
        if (target == 2)
            Go(i + 1 < jumps.Count ? jumps[i + 1] : Limit);
        if (target == 1)
        {
            if (i == 0 && info.History.More)
            {
                jumpOlder = moreWanted = true;
                Pulse();
            }
            else
                Go(jumps[Math.Max(i - 1, 0)]);
        }
    }

    public async void Pulse()
    {
        if (ShowingScene)
        {
            RefreshScene();
            return;
        }
        if (!Interactive || reading || !Visible || (!moreWanted && clock.ElapsedMilliseconds < nextRead))
            return;
        var message = info;
        var old = message.History;
        int token = serial;
        bool older = moreWanted;
        moreWanted = false;
        reading = true;
        nextRead = clock.ElapsedMilliseconds + (old.Running ? 420 : 1550);
        try
        {
            var updated = await Task.Run(() => MiniHistory.Read(message, old, older));
            if (token != serial || IsDisposed || !Visible || info != message || ShowingScene)
                return;
            if (updated == null)
            {
                Dismiss();
                return;
            }
            if (updated == old || updated.Turns.Count == 0)
                return;
            ReplaceHistory(updated, older);
            Present(Location);
        }
        catch { }
        finally
        {
            if (token == serial)
                reading = false;
        }
    }

    void ReplaceHistory(MiniHistory updated, bool older)
    {
        var old = info.History;
        int idx = Current();
        string anchor = old.Turns[idx].Id;
        float relative = offset - jumps[idx];
        bool tail = offset >= Limit - 3;
        info.History = updated;
        if (old.Turns == updated.Turns)
            return;
        LayoutStory();
        int now = updated.Turns.FindIndex(t => t.Id == anchor);
        if (older && jumpOlder && now > 0)
            offset = jumps[now - 1];
        else if (tail && !older)
            offset = Limit;
        else if (now >= 0)
            offset = jumps[now] + relative;
        if (older)
            jumpOlder = false;
        offset = Math.Max(0, Math.Min(Limit, offset));
    }
}
