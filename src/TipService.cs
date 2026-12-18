using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class TipService : IDisposable
{
    readonly Timer clock = new Timer();
    readonly Stopwatch elapsed = Stopwatch.StartNew();
    readonly TipCard card = new TipCard();
    bool hover=Preferences.Flag("HoverEnabled",true), alerts=Preferences.Flag("TipsEnabled"),
        local=Preferences.Flag("LocalPreview"), crossAlerts=Preferences.Flag("OtherAlerts"),
        autoScene=Preferences.Flag("AutoScene");
    internal bool HoverEnabled {get{return hover;}}
    internal bool Alerts {get{return alerts;}}
    internal bool OtherAlerts {get{return crossAlerts;}}
    internal bool Live {get{return autoScene;}}
    internal DeskCompanion Desktop {get{return desktop;}}
    string theme = "auto";
    int lineY;
    SidebarRow knownRow;
    int failedReads;
    long retryAt;
    TitleReader fallback = new TitleReader();
    long leaveAt;
    bool insideMini;
    bool hasLine;
    internal readonly AttentionBook Inbox=new AttentionBook();
    internal event Action<int> InboxChanged;
    internal event Action<BubbleInfo> PinRequested;
    internal event Action LocalAccessChanged;
    internal string Theme { get {return theme;} }
    readonly DeskCompanion desktop;
    bool polling;
    string showingKey="";
    readonly Func<bool> blocked;
    IntPtr host;
    Rectangle area;
    Point still;
    int generation;
    bool hoverBusy,
        checking,
        checkedHere,
        alertView,
        disposed;
    long pause,
        expires,
        nextScan,
        nextInbox,
        checkAt;
    long nextBackground;
    float dpi = 1;
    int side;
    long lastRowCheck;
    int previousFrame,
        rowSignature,
        previousList;
    long nextSide;
    string scope = "";

    public bool PermitLocal { get { return local; } }
    public int SidebarWidth(IntPtr window,int width,float zoom)
    {
        int max=Math.Min(width/2,(int)(545*zoom));
        return window==host && side>0 ? Math.Min(side,max) : max;
    }
    string hoveredTitle="";
    int hoveredY;
    IntPtr hoveredWindow;
    long hoveredAt;
    public bool Corroborates(IntPtr window,Point origin,string text)
    {
        return hoveredWindow==window && Math.Abs(origin.Y-hoveredY)<D(13) && elapsed.ElapsedMilliseconds-hoveredAt<1700 &&
            String.Equals(hoveredTitle,text,StringComparison.Ordinal);
    }
    int D(int value)
    {
        return (int)(value * dpi);
    }

    public TipService(Func<bool> isBlocked,Action openTasks)
    {
        blocked=isBlocked;
        card.PinAction=msg=>{var pin=PinRequested; if(pin!=null)pin(msg);};
        desktop=new DeskCompanion(openTasks,()=>{nextBackground=nextInbox=0;});
        theme=Preferences.Text("BubbleTheme","auto");
        if(theme!="dark" && theme!="light") theme="auto";
        clock.Interval=80;
        clock.Tick+=Tick;
#if !RELAY_TESTS
        clock.Start();
#endif
    }

    internal void SetTheme(string value)
    {
        theme=value;
        Preferences.SetText("BubbleTheme",value);
        card.RefreshTheme(TipCard.DarkMode(theme));
        nextBackground=0;
    }

    internal void SetOption(string key,bool value)
    {
        switch(key)
        {
            case "HoverEnabled":hover=value;break;
            case "TipsEnabled":alerts=value;break;
            case "AutoScene":autoScene=value;break;
            case "LocalPreview":local=value;break;
            case "OtherAlerts":crossAlerts=value;break;
            default:throw new ArgumentException("Unknown option");
        }
        Preferences.Set(key,value);
        if(key=="HoverEnabled" || key=="AutoScene") {Cancel();return;}
        if(key=="LocalPreview" && LocalAccessChanged!=null) LocalAccessChanged();
        ChangedFilter();
    }

    void Cancel()
    {
        generation++;
        card.Dismiss();
        alertView = false;
        checkedHere = false;
        hasLine = false;
        insideMini = false;
        leaveAt = 0;
        knownRow = null;
        failedReads = 0;
        retryAt = 0;
        pause = elapsed.ElapsedMilliseconds + 230;
    }

    bool Good(IntPtr w)
    {
        return !disposed
            && w == host
            && Native.GetForegroundWindow() == w
            && !Native.IsIconic(w)
            && !blocked()
            && !Native.Down(1)
            && !Native.Down(2)
            && !Native.Down(27);
    }

    bool Uncovered(Point p)
    {
        return Native.GetAncestor(Native.WindowFromPoint(p), 2) == host;
    }

    static Bitmap Capture(Rectangle box)
    {
        var b = new Bitmap(box.Width, box.Height);
        try
        {
            using (var g = Graphics.FromImage(b))
                g.CopyFromScreen(box.Location, Point.Empty, box.Size);
            return b;
        }
        catch
        {
            b.Dispose();
            throw;
        }
    }

    static int Signature(Bitmap frame, int stride)
    {
        unchecked
        {
            int s = 23;
            for (int y = 3; y < frame.Height; y += stride)
            for (int x = 5; x < frame.Width; x += stride + 2)
                s = (s * 31) + frame.GetPixel(x, y).G;
            return s;
        }
    }

    Rectangle Row(Point p)
    {
        return new Rectangle(area.Left + D(5), p.Y - D(30), side - D(19), D(60));
    }

    // Compare only the title ink, ignoring the spinner, menu dots and background fade.
    int TitleSignature(Bitmap row)
    {
        unchecked
        {
            int code = 37;
            for (int y = row.Height / 4; y < row.Height * 3 / 4; y += 3)
            for (int x = D(8); x < row.Width - D(40); x += 4)
            {
                int a = row.GetPixel(x, y).G,
                    b = row.GetPixel(x + 3, y).G;
                code = code * 31 + (Math.Abs(a - b) > 58 ? 1 : 0);
            }
            return code;
        }
    }

    bool InList(Point p)
    {
        return p.X > area.Left + D(6)
            && p.X < area.Left + side - D(6)
            && p.Y > area.Top + D(64)
            && p.Y < area.Bottom - D(45);
    }

    // Use the ink around the pointer, independent of group labels, scrolling and indentation.
    int TextCenter(Bitmap frame)
    {
        int mid = frame.Height / 2,
            chosen = -1,
            first = -1,
            last = -1;
        for (int y = 0; y <= frame.Height; y++)
        {
            int edges = 0;
            if (y < frame.Height)
                for (int x = D(8); x < frame.Width - D(39); x += 2)
                {
                    if (Math.Abs(frame.GetPixel(x, y).G - frame.GetPixel(x + 2, y).G) > 38 && ++edges >= 3)
                        break;
                }
            if (edges >= 3)
            {
                if (first < 0)
                    first = y;
                last = y;
            }
            if (first >= 0 && (y == frame.Height || y - last > D(2)))
            {
                int center = (first + last) / 2;
                if (
                    last - first >= D(5)
                    && Math.Abs(center - mid) <= D(16)
                    && (chosen == -1 || Math.Abs(center - mid) < Math.Abs(chosen - mid))
                )
                    chosen = center;
                first = -1;
            }
        }
        return chosen;
    }

    IEnumerable<Rectangle> TitleBoxes(Bitmap frame, int center)
    {
        int w = frame.Width,
            h = frame.Height,
            mid = center < 0 ? h / 2 : center;
        int safe = w - D(38),
            first = w,
            last = -1,
            gap = 0,
            afterIcon = 0;
        for (int x = D(6); x < safe; x++)
        {
            bool ink = false;
            for (int y = Math.Max(0, mid - D(9)); y <= Math.Min(h - 1, mid + D(9)); y += 2)
            {
                if (Math.Abs(frame.GetPixel(x, y).G - frame.GetPixel(x + 2, y).G) > 42)
                {
                    ink = true;
                    break;
                }
            }
            if (!ink)
            {
                gap++;
                continue;
            }
            if (first == w)
                first = x;
            else if (gap >= D(6) && last - first < D(22) && x < D(65) && afterIcon == 0)
                afterIcon = x;
            gap = 0;
            last = x;
        }
        if (first == w || first > D(87))
            yield break;
        int left = Math.Max(D(3), first - D(9)),
            right = last >= safe - D(9) ? w : safe;
        int top = Math.Max(0, mid - D(14)),
            bottom = Math.Min(h, mid + D(14));
        yield return Rectangle.FromLTRB(left, top, right, bottom);
        if (afterIcon != 0)
            yield return Rectangle.FromLTRB(afterIcon - D(4), top, right, bottom);
        yield return Rectangle.FromLTRB(D(4), Math.Max(0, mid - D(22)), right, Math.Min(h, mid + D(22)));
        if (right == w)
            yield return Rectangle.FromLTRB(left, top, safe, bottom);
    }

    sealed class ReadResult
    {
        public BubbleInfo Message;
        public int Center;
        public SidebarRow Row;
    }

    Rectangle SidebarBounds
    {
        get { return new Rectangle(area.Left, area.Top, side, area.Height); }
    }

    async Task<ReadResult> ReadRow(Bitmap frame, bool permit, Func<bool> valid, Point point)
    {
        var row = await SidebarRow.Lookup(host, SidebarBounds, point, dpi);
        if (!valid())
            return null;
        if (row!=null && row.CloudOnly) return null;
        if (row != null)
        {
            var data = await Task.Run(() => ChatData.Hover(row.Name, permit, false, true, row.ChatId));
            if (!valid())
                return null;
            if (data != null)
                return new ReadResult
                {
                    Message = data,
                    Center = row.Center - Row(point).Top,
                    Row = row,
                };
        }
        var attempted = new HashSet<string>();
        var observed = new List<string>();
        int center = TextCenter(frame);
        var boxes = TitleBoxes(frame, center).ToList();
        foreach (var rect in boxes)
        {
            using (var region = frame.Clone(rect, frame.PixelFormat))
            {
                foreach (int z in new[] { 1, 2 })
                {
                    if (!valid())
                        return null;
                    using (var bmp = new Bitmap(region, region.Width * z, region.Height * z))
                    {
                        var lines = await TipVision.Read(bmp);
                        if (!valid())
                            return null;
                        var line = lines
                            .Where(v => Math.Abs(v.Y - bmp.Height / 2) <= D(12) * z && v.X < D(86) * z)
                            .OrderBy(v => Math.Abs(v.Y - bmp.Height / 2))
                            .ThenBy(v => v.X)
                            .FirstOrDefault();
                        if (line == null)
                            continue;
                        string title = Regex.Replace(line.Text, @"[\s·•○◯…]+$", "").Trim();
                        observed.Add(title);
                        bool clipped =
                            line.Text.EndsWith("…")
                            || line.Text.EndsWith("...")
                            || line.Right >= bmp.Width - D(4) * z;
                        if (!attempted.Add(ChatData.Normalize(title) + (clipped ? "?" : "!")))
                            continue;
                        var message = await Task.Run(() => ChatData.Hover(title, permit, clipped, true));
                        if (message != null)
                            return new ReadResult
                            {
                                Message = message,
                                Center = center < 0 ? rect.Top + line.Y / z : center,
                            };
                    }
                }
            }
        }
        if (valid() && center >= 0 && boxes.Count > 0)
        {
            float scale = dpi;
            var reader = fallback;
            var result = await Task.Run(() =>
            {
                foreach (var box in boxes.GroupBy(b => b.Left).Select(g => g.First()))
                {
                    var match = reader.Match(frame, box, center, scale, permit, observed);
                    if (match != null)
                        return match;
                }
                return null;
            });
            if (result != null && valid())
                return new ReadResult { Message = result, Center = center };
        }
        return null;
    }

    // Estimate sidebar width from the vertical divider. Bound the scan to the chat list.
    int Sidebar()
    {
        int width = Math.Min(D(545), area.Width / 2);
        if (width < D(170))
            return 0;
        using (var img = Capture(new Rectangle(area.Left, area.Top + D(67), width, D(180))))
        {
            int best = 0,
                score = 0;
            for (int x = D(175); x < width - 8; x++)
            {
                int votes = 0;
                for (int y = 1; y < img.Height; y += 11)
                {
                    int a = img.GetPixel(x - 4, y).G,
                        b = img.GetPixel(x, y).G,
                        c = img.GetPixel(x + 5, y).G;
                    if (
                        Math.Abs(a - c) >= 3
                        && Math.Abs(b - a) >= 2
                        && Math.Abs(a - img.GetPixel(x + Math.Min(D(15), width - 1 - x), y).G) >= 3
                    )
                        votes++;
                }
                if (votes > score || votes == score && x - best <= D(15))
                {
                    best = x;
                    score = votes;
                }
            }
            return score >= img.Height / 18 ? best : Math.Min(width, D(292));
        }
    }

    void Tick(object sender, EventArgs args)
    {
        if (disposed)
            return;
        try
        {
            long t = elapsed.ElapsedMilliseconds;
            if(card.Editing)
            {
                if(Preferences.Privacy) {Cancel();return;}
                card.Pulse();
                if(alerts && !polling && t>=nextInbox) {nextInbox=t+2400;Poll(host);}
                return;
            }
            IntPtr w = Native.GetForegroundWindow();
            if (w != host)
            {
                Cancel();
                host = w;
                area = Rectangle.Empty;
                side = 0;
                previousFrame = previousList = 0;
                fallback = new TitleReader();
                if (!Native.IsChat(w))
                {
                    clock.Interval = 320;
                    if(w==IntPtr.Zero) desktop.Hide();
                    return;
                }
                desktop.Hide();
                nextBackground=0;
                clock.Interval = 65;
                nextScan = t + 900;
                nextInbox = t + 600;
                checkAt = t;
            }
            if (clock.Interval == 320 || w == IntPtr.Zero)
            {
                if((alerts || desktop.Enabled) && !polling && t>=nextBackground)
                {
                    nextBackground=t+(desktop.Enabled?(desktop.Selected!=""?1050:1800):4200);
                    Poll(IntPtr.Zero);
                }
                return;
            }
            if(card.Handling) return;
            bool inMini =
                card.Visible
                && card.Interactive
                && (card.MovingScene || card.Bounds.Contains(Cursor.Position));
            if (
                (
                    !Good(w)
                    && !(inMini && Native.Down(1) && !blocked() && !Native.Down(27) && !Native.IsIconic(w))
                ) || (!hover && !alerts)
            )
            {
                if (card.Visible || checkedHere)
                    Cancel();
                return;
            }
            if (card.Visible && Rectangle.Intersect(Native.Rect(w), Screen.FromHandle(w).Bounds) != area)
            {
                Cancel();
                checkAt = 0;
                return;
            }
            if (t >= checkAt)
            {
                checkAt = t + 1150;
                var r = Rectangle.Intersect(Native.Rect(w), Screen.FromHandle(w).Bounds);
                if (r.Width < 520 || r.Height < 360)
                {
                    area = Rectangle.Empty;
                    Cancel();
                    return;
                }
                float nextDpi = Math.Max(1f, Native.GetDpiForWindow(w) / 96f);
                if (r != area || dpi != nextDpi)
                {
                    area = r;
                    dpi = nextDpi;
                    Cancel();
                }
                if (!card.Visible)
                {
                    int measured = Sidebar();
                    Diagnostics.Observe(w,measured,dpi);
                    if (measured != side)
                    {
                        side = measured;
                        generation++;
                        checkedHere = hasLine = false;
                    }
                }
                else
                    card.RefreshTheme(TipCard.DarkMode(theme));
            }
            if (area.IsEmpty || side == 0)
                return;
            Point p = Cursor.Position;
            if (card.Visible && card.Interactive)
            {
                if (card.MovingScene || card.Bounds.Contains(p))
                {
                    if (!insideMini)
                    {
                        generation++;
                        insideMini = true;
                    }
                    leaveAt = 0;
                    card.Pulse();
                    if (alerts && t >= nextInbox && !polling && !hoverBusy)
                    {
                        nextInbox = t + 2400;
                        Poll(w);
                    }
                    return;
                }
                if (insideMini)
                {
                    insideMini = false;
                    still = p;
                    checkedHere = false;
                    pause = t + 245;
                    leaveAt = t + 340;
                }
                card.Pulse();
            }
            if(card.Visible && alertView && card.Bounds.Contains(p)) expires=Math.Max(expires,t+2300);
            if (card.Visible && alertView && t >= expires)
            {
                card.Dismiss();
                alertView = false;
            }
            bool sameLine =
                hasLine
                && InList(p)
                && (knownRow != null ? knownRow.Contains(p.Y) : Math.Abs(p.Y - lineY) <= D(16));
            if (card.Visible && card.Interactive)
            {
                if (sameLine || card.Returning)
                    leaveAt = 0;
                else if (leaveAt == 0)
                    leaveAt = t + 390;
                else if (t >= leaveAt)
                {
                    card.Dismiss();
                    leaveAt = 0;
                    hasLine = false;
                }
            }
            if (!sameLine && (!Native.CloseTo(p, still) || hasLine))
            {
                still = p;
                pause = t + 215;
                generation++;
                checkedHere = false;
                hasLine = false;
                knownRow = null;
                failedReads = 0;
                retryAt = 0;
                if (!alertView && card.Visible && !card.Interactive)
                    card.Dismiss();
            }
            if (checkedHere && !hoverBusy && !alertView && retryAt > 0 && t >= retryAt && InList(p))
            {
                checkedHere = false;
                retryAt = 0;
            }
            if (checkedHere && !hoverBusy && !alertView && t >= lastRowCheck && InList(p))
            {
                lastRowCheck = t + 400;
                using (var row = Capture(Row(still)))
                    if (TitleSignature(row) != rowSignature)
                    {
                        generation++;
                        checkedHere = false;
                        pause = t + 75;
                        failedReads = 0;
                        retryAt = 0;
                    }
            }
            if (alerts && t >= nextInbox && !polling && !hoverBusy)
            {
                nextInbox = t + 2400;
                Poll(w);
                return;
            }
            if (!card.Visible && !hoverBusy && alerts && Inbox.Waiting>0 && !AttentionBook.Muted() && !polling)
            {
                var message=Inbox.Next();
                if(message!=null && message.OwnerKey==scope && ChatData.Owner()==scope)
                {
                    Show(message,area.Bottom-D(170),true);
                    if(card.Visible)
                    {
                        showingKey=message.Key;
                        Inbox.MarkShown(showingKey);
                    }
                }
                return;
            }
            if (alertView)
                return;
            if (!Preferences.Privacy && hover && !checkedHere && t >= pause && !hoverBusy && InList(p) && Uncovered(p))
            {
                still = p;
                checkedHere = true;
                Hover(w, p, generation);
            }
            if (alerts && t >= nextScan && !checking && !card.Visible && !hoverBusy)
            {
                nextScan = t + 3700;
                Scan(w);
            }
            if (alerts && t >= nextSide && !checking && !card.Visible && !hoverBusy)
            {
                nextSide = t + 5400;
                ScanSidebar(w);
            }
        }
        catch
        {
            if (!disposed)
                Cancel();
        }
    }

    async void Hover(IntPtr w, Point p, int token)
    {
        hoverBusy = true;
        try
        {
            var box = Row(p);
            using (var frame = Capture(box))
            {
                rowSignature = TitleSignature(frame);
                lastRowCheck = elapsed.ElapsedMilliseconds + 470;
                var result = await ReadRow(
                    frame,
                    local,
                    () => Good(w) && token == generation && hover,
                    p
                );
                if (!Good(w) || token != generation || !hover)
                    return;
                if (result != null)
                {
                    using (var check = Capture(box))
                    {
                        int next = TitleSignature(check);
                        if (next != rowSignature)
                        {
                            var stable =
                                result.Row == null ? null : await SidebarRow.Lookup(w, SidebarBounds, p, dpi);
                            if (!Good(w) || token != generation || !hover)
                                return;
                            if (
                                stable == null
                                || stable.Name != result.Row.Name
                                || Math.Abs(stable.Center - result.Row.Center) > D(2)
                            )
                            {
                                checkedHere = false;
                                pause = elapsed.ElapsedMilliseconds + 90;
                                return;
                            }
                            rowSignature = next;
                        }
                    }
                    lineY = box.Top + result.Center;
                    if (
                        !InList(Cursor.Position)
                        || (
                            result.Row != null
                                ? !result.Row.Contains(Cursor.Position.Y)
                                : Math.Abs(Cursor.Position.Y - lineY) > D(16)
                        )
                    )
                    {
                        checkedHere = false;
                        pause = elapsed.ElapsedMilliseconds + 100;
                        return;
                    }
                    failedReads = 0;
                    retryAt = 0;
                    if (
                        hasLine
                        && knownRow != null
                        && result.Row != null
                        && card.Interactive
                        && card.Visible
                        && knownRow.Name == result.Row.Name
                        && knownRow.Center == result.Row.Center
                        && card.Matches(result.Message)
                    )
                        return;
                    hoveredTitle=result.Message.SceneTitle;
                    hoveredWindow=w;
                    hoveredY=lineY;
                    hoveredAt=elapsed.ElapsedMilliseconds;
                    knownRow = result.Row;
                    hasLine = true;
                    Show(result.Message, lineY, false);
                    return;
                }
                if (token == generation && !alertView)
                {
                    if (card.Visible)
                        card.Dismiss();
                    hasLine = false;
                    knownRow = null;
                    Diagnostics.Miss();
                    if (failedReads < 2)
                        retryAt = elapsed.ElapsedMilliseconds + (++failedReads == 1 ? 430 : 1380);
                }
            }
        }
        catch
        {
            if (token == generation)
            {
                checkedHere = false;
                pause = elapsed.ElapsedMilliseconds + 600;
            }
        }
        finally
        {
            hoverBusy = false;
        }
    }

    void Show(BubbleInfo message, int y, bool notification)
    {
        if (disposed || card.Editing || !Good(host))
            return;
        if(Preferences.Privacy && notification)
            message=new BubbleInfo{Title="MewRelay",Alert=true,State=message.State,
                Source=Ui.T("隐私模式","Privacy mode"),Text=Ui.T("请在原聊天查看","Review in the original chat")};
        bool mini = message.History != null && message.History.Turns.Count > 0;
        float zoom = notification
            ? dpi
            : Math.Min(dpi, Math.Max(.74f, (area.Width - side - 6) / (mini ? 472f : 388f)));
        if (mini)
            zoom = Math.Min(zoom, (area.Height - 12) / 360f);
        card.Prepare(message, zoom, TipCard.DarkMode(theme), area.Height - 12);
        leaveAt = 0;
        insideMini = false;
        int x = notification ? area.Left + D(4) : area.Left + side;
        int top = notification ? area.Bottom - D(76) - card.Height : y - card.Height / 2;
        x = Math.Max(area.Left + 4, Math.Min(x, area.Right - card.Width - 4));
        top = Math.Max(area.Top + D(47), Math.Min(top, area.Bottom - card.Height - D(18)));
        if (!notification)
        {
            int padTop = (int)Math.Ceiling(48 * zoom),
                padBottom = (int)Math.Ceiling(56 * zoom);
            top = Math.Min(top, y - padTop);
            top = Math.Max(top, y - card.Height + padBottom);
            top = Math.Max(area.Top, Math.Min(top, area.Bottom - card.Height));
        }
        Rectangle r = new Rectangle(x, top, card.Width, card.Height);
        if (notification && r.Contains(Cursor.Position))
            top = area.Top + D(86);
        if (!notification && r.Contains(Cursor.Position))
        {
            top =
                y < area.Top + area.Height / 2
                    ? Math.Min(area.Bottom - card.Height, y + D(16))
                    : Math.Max(area.Top, y - card.Height - D(16));
        }
        else if (!notification)
            card.PointAt(y - top);
        alertView = notification;
        expires = elapsed.ElapsedMilliseconds + 7800;
        card.Present(new Point(x, top));
        if (mini && !notification && autoScene && !Preferences.Privacy)
        {
            var target = host;
            card.TryScene(
                target,
                area,
                y,
                () =>
                    !disposed
                    && autoScene
                    && Good(target)
                    && (
                        card.Bounds.Contains(Cursor.Position)
                        || InList(Cursor.Position) && Math.Abs(Cursor.Position.Y - y) <= D(16)
                    )
            );
        }
    }

    public void ResetPreview()
    {
        desktop.Reset();
        Cancel();
        previousFrame=previousList=0;
        nextInbox=nextBackground=0;
    }

    readonly HashSet<string> followedIds=new HashSet<string>();
    internal void ChangedFilter()
    {
        followedIds.Clear();
        Inbox.Clear();
        if(InboxChanged!=null) InboxChanged(0);
        ResetPreview();
    }

    void Enqueue(BubbleInfo note)
    {
        if(Preferences.Flag("FollowOnly") && (note==null || !followedIds.Contains(note.ChatId))) return;
        if(!alerts || scope=="" || note==null) return;
        Inbox.SeenOnScreen(note);
        if(InboxChanged!=null) InboxChanged(Inbox.Count);
    }

    bool CanDisplay()
    {
        return !disposed && clock.Interval==320 && host!=IntPtr.Zero && Native.GetForegroundWindow()==host && !blocked();
    }
    void ShowCounts(DeviceActivity counter)
    {
        if(disposed) return;
        if(desktop.Enabled && CanDisplay())
            desktop.Publish("",null,true,elapsed.ElapsedMilliseconds,theme,false,false,counter);
        else desktop.Reset();
    }

    async void Poll(IntPtr w)
    {
        DeviceActivity counter=null;
        bool client=false;
        polling=true;
        bool background=w==IntPtr.Zero;
        try
        {
            bool enabled=desktop.Enabled;
            if(background && enabled) counter=await Task.Run(()=>DeviceActivity.TryRead());
            client=!background || counter!=null && counter.Count>0 || await Task.Run(()=>TaskIndex.OpenClientExists(enabled));
            if(!client)
            {
                if(!disposed) desktop.Reset();
                return;
            }
            if(disposed || !alerts && !desktop.Enabled) return;
            var owner=await Task.Run(()=>ChatData.Owner());
            if(disposed || !alerts && !desktop.Enabled) return;
            if(owner!=scope)
            {
                desktop.Reset();
                Inbox.Clear();
                ServerPulse.Reset();
                fallback=new TitleReader();
                if(scope!="") Cancel();
                scope=owner;
                if(InboxChanged!=null) InboxChanged(0);
            }
            if(scope=="") {if(background) ShowCounts(counter);return;}
            bool include=(alerts || desktop.Enabled) && PermitLocal && crossAlerts;
            // Listing visible tasks on explicit request never turns on
            // other-account inbox notifications or question previews.
            bool list=desktop.ListTasks;
            bool localList=enabled && PermitLocal;
            bool activity=background && desktop.Details;
            string selected=background && list?desktop.Selected:"";
            var snapshot=await Task.Run(()=>enabled && background
                ? DeviceActivity.ReadForDesktop(owner,localList,activity,selected,counter)
                : TaskIndex.Read(owner,include || localList,true,activity,false,selected));
            if(disposed) return;
            if(snapshot==null || scope!=owner || await Task.Run(()=>ChatData.Owner())!=owner)
            {
                if(background) {ShowCounts(counter);nextBackground=0;}
                else if(!disposed) desktop.Reset();
                return;
            }
            if(disposed || include!=((alerts || desktop.Enabled) && PermitLocal && crossAlerts) ||
                enabled!=desktop.Enabled || list!=desktop.ListTasks || localList!=(enabled && PermitLocal) ||
                activity!=(background && desktop.Details)) return;
            if(background && selected!=desktop.Selected) {nextBackground=0;return;}
            followedIds.Clear();
            if(Preferences.Flag("FollowOnly"))
            {
                WatchFilter.Apply(snapshot,Library.Followed());
                foreach(var item in snapshot) if(include || !item.Row.Local) followedIds.Add(item.Row.Id);
            }
            if(alerts)
            {
                Inbox.Reconcile(owner,snapshot,Preferences.Flag("CompletionAlerts",true),include);
                if(alertView && !Inbox.History.Any(n=>n.Key==showingKey)) Cancel();
                if(InboxChanged!=null) InboxChanged(Inbox.Count);
            }
            if(desktop.Enabled)
            {
                bool display=background && CanDisplay();
                desktop.Publish(owner,snapshot,display,elapsed.ElapsedMilliseconds,theme,include,localList,counter);
            }
        }
        catch
        {
            // Drop titles and content immediately, but distinguish a failed
            // scan or changing login from a confirmed idle snapshot.
            if(background && client && !disposed) ShowCounts(counter);
            else if(!disposed) desktop.Hide();
        }
        finally { polling=false; }
    }

    async void Scan(IntPtr w)
    {
        checking = true;
        try
        {
            // Only inspect the ChatGPT approval area. Never save a frame or inspect other apps.
            int width = Math.Min(area.Width - side - D(12), D(935));
            if (width < D(330))
                return;
            int cx = area.Left + (area.Width + side) / 2;
            var region = new Rectangle(cx - width / 2, area.Bottom - D(295), width, D(267));
            if (!Uncovered(new Point(cx, region.Top + 10)) || !Uncovered(new Point(cx, region.Bottom - 10)))
                return;
            List<TipVision.Line> lines;
            using (var frame = Capture(region))
            {
                int hash = Signature(frame, 15);
                if (hash == previousFrame)
                    return;
                previousFrame = hash;
                lines = await TipVision.Read(frame);
            }
            if (!Good(w) || card.Visible || !alerts)
                return;
            string state;
            string text = TipVision.FindRequest(lines.Select(r => r.Text), out state);
            if (text.Length == 0)
                return;
            var titleRect = new Rectangle(
                area.Left + side + D(11),
                area.Top + D(39),
                Math.Min(area.Width - side - D(23), D(380)),
                D(39)
            );
            string title = Ui.T("当前聊天", "Current chat");
            using (var img = Capture(titleRect))
            {
                var heading = (await TipVision.Read(img)).FirstOrDefault(v => v.X < D(55));
                if (heading != null && heading.Text.Length >= 2)
                    title = BubbleInfo.Clean(heading.Text, 30);
            }
            if (Good(w) && !card.Visible)
                Enqueue(
                    new BubbleInfo
                    {
                        Title = title,
                        Alert = true,
                        Text = text,
                        State = state,
                        Source = Ui.T("当前窗口提示 · 请回原对话确认", "Review in the original chat"),
                        Key = title + "|" + state + "|" + text.GetHashCode(),
                    }
                );
        }
        catch { }
        finally
        {
            checking = false;
        }
    }

    async void ScanSidebar(IntPtr w)
    {
        checking = true;
        try
        {
            var r = new Rectangle(area.Left + D(8), area.Top + D(100), side - D(10), area.Height - D(170));
            if (
                !Uncovered(new Point(r.Left + r.Width / 2, r.Top + 12))
                || !Uncovered(new Point(r.Right - 16, r.Bottom - 10))
            )
                return;
            List<TipVision.Line> lines;
            using (var b = Capture(r))
            {
                int sig = Signature(b, 13);
                if (sig == previousList)
                    return;
                previousList = sig;
                lines = await TipVision.Read(b);
            }
            if (!Good(w) || !alerts)
                return;
            foreach (var line in lines)
            {
                var m = Regex.Match(
                    line.Text,
                    @"(?:等待批准|等待审批|等待授权|待批准|需要批准|等待输入|等待回复|需要输入|需要你回复|需要你确认|等待你确认|awaiting\s*approval|needs\s*input|input\s*required|waiting\s*for\s*input)\s*$",
                    RegexOptions.IgnoreCase
                );
                if (!m.Success)
                    continue;
                string label = line.Text.Substring(0, m.Index).Trim();
                if (label.Length < 2)
                {
                    var prev = lines
                        .Where(q => q.X < line.X && Math.Abs(q.Y - line.Y) < D(9))
                        .OrderBy(q => q.X)
                        .FirstOrDefault();
                    if (prev == null)
                        continue;
                    label = prev.Text;
                }
                var data = await Task.Run(() => ChatData.Hover(label));
                if (!Good(w) || data == null)
                    continue;
                if (data.Alert)
                {
                    Enqueue(data);
                    continue;
                }
                bool approval = Regex.IsMatch(
                    m.Value,
                    "批准|确认|审批|授权|approval",
                    RegexOptions.IgnoreCase
                );
                Enqueue(
                    new BubbleInfo
                    {
                        Title = BubbleInfo.Clean(label, 32),
                        Alert = true,
                        State = approval ? Ui.T("权限确认", "Permission") : Ui.T("等你回复", "Your turn"),
                        Source = Ui.T("来自左侧聊天列表", "From the sidebar"),
                        Key = label + "|" + m.Value,
                        Text = approval
                            ? Ui.T(
                                "有一步在等你确认。请点开这条对话查看请求。",
                                "Open the chat to review the request."
                            )
                            : Ui.T(
                                "我在等你回复，请点开这条对话查看问题。",
                                "Open the chat to answer the question."
                            ),
                    }
                );
            }
        }
        catch { }
        finally
        {
            checking = false;
        }
    }

    public void Dispose()
    {
        disposed = true;
        clock.Stop();
        clock.Dispose();
        card.Dispose();
        desktop.Dispose();
        Inbox.Clear();
    }
}
