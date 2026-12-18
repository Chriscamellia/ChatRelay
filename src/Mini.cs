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
            Start="",
            State;
        public long Ord;
        public int Number;
        public bool LimitReached;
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
        text=Transcript.Visible(text);
        text = Regex.Replace(text, @"!?\[([^\]\n]{1,400})\]\([^\n)]*\)", "$1");
        return text.Trim();
    }

    static Round Load(TipStore db, string chat, string[] turn)
    {
        long sec;
        var r = new Round
        {
            Id = turn[0],
            Start=turn[3],
            State = turn[1],
            LimitReached=turn[1]=="failed" && TurnEvidence.LimitReached(db,chat,turn[0]),
            Ord = long.Parse(turn[2]),
            Stamp = "",
        };
        if (long.TryParse(turn[3], out sec) && sec > 0 && sec < 253402300800L)
            r.Stamp = DateTimeOffset.FromUnixTimeSeconds(sec).ToLocalTime().ToString("MM/dd  HH:mm");
        var messages = db.Query(
            @"SELECT item_type,json_extract(item_json,'$.phase'),
       substr(" + Transcript.Body + @",1,65536),
       substr(" + Transcript.Questions + @",1,2400),json_extract(item_json,'$.delivery')
       FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type IN ('userMessage','agentMessage')
       AND json_valid(item_json) ORDER BY rollout_ordinal",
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
                question && (r.State=="inProgress" && !messages.Skip(j+1).Any(l=>l[0]=="userMessage") ||
                    r.State=="completed" && j==messages.Count-1);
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
       (SELECT item_id||':'||length(item_json)||':'||ifnull(completed_at_ms,'')||
           CASE WHEN item_type IN ('agentMessage','userMessage') THEN substr(item_json,1,65536) ELSE '' END FROM thread_items
         WHERE thread_id=t.thread_id AND turn_id=t.turn_id AND item_type IN
          ('commandExecution','fileChange','webSearch','mcpToolCall','imageView','collabAgentToolCall','agentMessage','userMessage')
         ORDER BY rollout_ordinal DESC LIMIT 1)
       FROM thread_turns t WHERE t.thread_id=? ORDER BY t.rollout_ordinal DESC LIMIT 1",
                id
            );
            if (head.Count == 0)
                return null;
            string version;
            using(var sha=System.Security.Cryptography.SHA256.Create())
                version=Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(String.Join(":",head[0]))));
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
            result.Total = int.Parse(db.Query("SELECT count(*) FROM thread_turns WHERE thread_id=?",id)[0][0]);
            int number = older && prior!=null && prior.Turns.Count>0 ? prior.Turns.First().Number-1 : result.Total;
            // Page by row ordinal, skip invisible turns until an actual readable
            // page is found. Empty or interrupted turns must not strand the reader.
            do
            {
                var turns = db.Query(
                    @"SELECT turn_id,status,rollout_ordinal,started_at FROM thread_turns
                      WHERE thread_id=? AND rollout_ordinal<CAST(? AS INTEGER)
                      ORDER BY rollout_ordinal DESC LIMIT 9",id,from.ToString());
                if (turns.Count==0) { result.More=false; break; }
                result.More=turns.Count>8;
                foreach(var turn in turns.Take(8))
                {
                    var round=Load(db,id,turn);
                    result.Boundary=round.Ord;
                    round.Number=number--;
                    if(round.Items.Count>0 || round.State=="inProgress") result.Turns.Add(round);
                }
                from=result.Boundary;
            } while(result.More && result.Turns.Count==0);
            result.Turns.Reverse();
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
    const int TopBar = 65;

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
    long nextRead,lastTick;
    int serial;

    void ClearMini()
    {
        CloseComposer();
        ClearScene();
        ClearChoices();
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
        ReadFollowing(DeskTarget??info.Reference);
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

    internal static string[] Cells(string text)
    {
        string row=text.Trim();
        if(row.StartsWith("|")) row=row.Substring(1);
        if(row.EndsWith("|") && !row.EndsWith(@"\|")) row=row.Substring(0,row.Length-1);
        var result=new List<string>();
        var cell=new System.Text.StringBuilder();
        bool inCode=false;
        for(int i=0;i<row.Length;i++)
        {
            char c=row[i];
            if(c=='\\' && i+1<row.Length && row[i+1]=='|')
            {
                cell.Append('|');
                i++;
                continue;
            }
            if(c==(char)96) inCode=!inCode;
            if(c=='|' && !inCode)
            {
                result.Add(Inline(cell.ToString().Trim()));
                cell.Clear();
            }
            else cell.Append(c);
        }
        result.Add(Inline(cell.ToString().Trim()));
        return result.ToArray();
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
        {
            using(var font=new Font("Consolas",size,FontStyle.Regular,GraphicsUnit.Pixel))
                height=(float)Math.Ceiling(g.MeasureString(s,font,370).Height)+20;
        }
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
        for (int i = 0; i < rows.Length; i++)
        {
            string s = rows[i].Trim();
            if (s.StartsWith(new string((char)96,3)) || s.StartsWith("~~~"))
            {
                // Preserve blank lines, spaces and literal Markdown inside code.
                string fence=s.Substring(0,3);
                var block=new List<string>();
                while(++i<rows.Length && !rows[i].TrimStart().StartsWith(fence))
                    block.Add(rows[i].Replace("\t","    "));
                if(block.Count>0) Paragraph(g,String.Join("\n",block),"code",12.5f);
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
        slices.Clear();
        cursorY = 6;
        using (var tmp = new Bitmap(1, 1))
        using (var g = Graphics.FromImage(tmp))
        {
            foreach (var round in info.History.Turns)
            {
                jumps.Add(cursorY - 6);
                Put("date", round.Stamp, 20, cursorY, 400, 32, 11.5f);
                cursorY += 37;
                int pos=0;
                foreach (var msg in round.Items)
                {
                    var start=cursorY;
                    Body(g, msg);
                    AddSlice(round,msg,start,pos++);
                }
                var feed = info.History.Feed;
                if (
                    round == info.History.Turns.Last()
                    && round.State == "inProgress"
                    && feed != null
                    && (feed.Recent.Count > 0 || feed.Running.Count>0)
                )
                {
                    cursorY += 4;
                    Put("ops", Ui.T("最近操作", "Recent activity"), 20, cursorY, 400, 25, 11.5f, true);
                    cursorY += 26;
                    foreach (var op in feed.Recent.AsEnumerable().Reverse().Concat(feed.Running))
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
        picked.IntersectWith(slices.Select(s=>s.Key));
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
        bool asking = history.Turns.Last().Items.Any(m => m.Type == "question");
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
            : TurnEvidence.Paused(history.Turns.Last().State) ? Ui.T("已暂停", "Paused")
            : history.Turns.Last().LimitReached ? Ui.T("额度已用尽","Usage limit")
            : history.Turns.Last().State == "failed" ? Ui.T("未完成", "Failed")
            : Ui.T("聊天预览", "Preview");
        var highlight=dark?Color.FromArgb(102,234,203):Color.FromArgb(0,113,100);
        if(Pinned)
            using(var handle=Box(199,5,42,3,1.5f))
            using(var grip=new SolidBrush(Color.FromArgb(94,muted))) g.FillPath(grip,handle);
        Print(g, info.Title, ink, 15, true, 61, 11, 235, 24);
        Print(g, sub, feed != null && feed.Live != null ? highlight : muted, 12, false, 61, 33, 274, 20);
        Print(g, state, history.Running?highlight:muted, 12, true, 296, 12, 96, 23, false, true);
        long began;
        if(history.Running && long.TryParse(history.Turns.Last().Start,out began))
        {
            long elapsed=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-began;
            if(elapsed>=0 && elapsed<86400*366)
                Print(g,String.Format("{0:00}:{1:00}:{2:00}",elapsed/3600,elapsed/60%60,elapsed%60),
                    muted,10.8f,false,323,34,70,20,false,true);
        }
        using(var pill=Box(398,16,31,31,15))
        using(var fill=new SolidBrush(soft)) g.FillPath(fill,pill);
        if(Pinned) Print(g,"×",ink,19,false,406,15,21,31);
        else using(var pin=new Pen(ink,1.45f))
        {
            pin.LineJoin=LineJoin.Round;
            g.DrawLines(pin,new[]{new PointF(409,25),new PointF(418,25),new PointF(417,31),new PointF(420,34),
                new PointF(407,34),new PointF(410,31),new PointF(409,25)});
            g.DrawLine(pin,413.5f,34,413.5f,39);
        }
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
            // A clipped fragment of a timestamp looks like stray text
            // right under the live header. Only draw a legible divider.
            if (b.Type=="date" && (b.Y<offset-5 || b.Y+b.H>offset+page+5))
                continue;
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
                Color tone = op.State=="live" ? highlight : last || problem ? ink : muted;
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
                        op.State == "live" ? Ui.T("正在", "Now  ·  ")
                        : op.State == "failed" ? Ui.T("失败  ·  ", "Failed  ·  ")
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
                if(b.Type=="code")
                {
                    using(var f=new Font("Consolas",b.S,FontStyle.Regular,GraphicsUnit.Pixel))
                    using(var inkBrush=new SolidBrush(ink))
                        g.DrawString(b.Text,f,inkBrush,new RectangleF(x+13,y+7,w-26,bh-12));
                }
                else Print(g, b.Text, ink, b.S, false, x + 13, y + 7, w - 26, bh - 12, true);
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
        MarkSelection(g,highlight);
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
        if(Editing) return;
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
        Actions(g,h,ink,muted,highlight,soft,asking);
        if(Pinned) using(var edge=new Pen(muted,1.2f))
            for(int n=0;n<2;n++) g.DrawLine(edge,422+n*4,h-9,431,h-18+n*4);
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
        if (Logical(p).X>=399 && Logical(p).Y<TopBar) return 8;
        if (ListAction!=null && Logical(p).X<58 && Logical(p).Y<TopBar) return 9;
        if (Editing || p.Y / k - 13 < TopBar + page)
            return 0;
        float x = p.X / k - 16;
        if(Logical(p).Y>=TopBar+page+36 && Logical(p).Y<=TopBar+page+69 && x>=14 && x<422)
            return x<94?10:x<157?11:x<243?12:x<317?13:14;
        return x > 335 && x < 426 ? 3
            : x > 99 && x < 193 ? 2
            : x > 9 && x < 96 ? 1
            : 0;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(PinMove(e) || MoveText(e)) return;
        if (ShowingScene && draggingScene && e.Button == MouseButtons.Left)
        {
            MoveScene(e.Location);
            return;
        }
        Cursor =
            Grip(Logical(e.Location)) ? Cursors.SizeNWSE
            : ListAction!=null && Target(e.Location)==9 ? Cursors.Hand
            : Pinned && Logical(e.Location).Y<TopBar && Logical(e.Location).X<MiniWidth-42 ? Cursors.SizeAll
            : Target(e.Location) != 0 || choosing && AtText(e.Location)!=null ? Cursors.Hand
            : ShowingScene && factor > 1 && PreviewRect.Contains(Logical(e.Location)) ? Cursors.SizeAll
            : Cursors.Default;
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (e.Button != MouseButtons.Left || !Interactive)
            return;
        if(ignoreClick) {ignoreClick=false;return;}
        var line=AtText(e.Location);
        if(choosing && line!=null)
        {
            if(!picked.Add(line.Key)) picked.Remove(line.Key);
            if(Visible) Present(Location);
            return;
        }
        Navigate(Target(e.Location));
    }

    void Navigate(int target)
    {
        if(target>=10) {TipAction(target);return;}
        if(Editing && (target==8 || target==9)) {FoldComposer();return;}
        if (target==9) { if(ListAction!=null) ListAction();return; }
        if (target==8) { if(PinAction!=null) PinAction(info);return; }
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
        if(Handling) return;
        if(messageNote!="" && noteUntil<=clock.ElapsedMilliseconds && Interactive)
        {
            messageNote="";
            if(Visible) Present(Location);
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
            var target=DeskTarget;
            var updated = await Task.Run(() =>
            {
                if(target!=null && (Preferences.Privacy || !Catalog.Valid(target,target.Local))) return null;
                return MiniHistory.Read(message,old,older);
            });
            if (token != serial || IsDisposed || !Visible || info != message || ShowingScene)
                return;
            if(Handling && updated!=null) {moreWanted|=older;return;}
            if (updated == null)
            {
                Dismiss();
                return;
            }
            if(updated==old && old.Running && clock.ElapsedMilliseconds-lastTick>=1000)
            { lastTick=clock.ElapsedMilliseconds; Present(Location); }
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
        if (old.Turns == updated.Turns && old.Feed==updated.Feed)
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
