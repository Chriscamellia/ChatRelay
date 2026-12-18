using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

static class Native
{
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    public delegate void ForegroundEvent(
        IntPtr hook,
        uint what,
        IntPtr hwnd,
        int obj,
        int child,
        uint thread,
        uint time
    );

    [DllImport("user32.dll")]
    public static extern IntPtr SetWinEventHook(
        uint first,
        uint last,
        IntPtr module,
        ForegroundEvent callback,
        uint pid,
        uint thread,
        uint flags
    );

    [DllImport("user32.dll")]
    public static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr w, out uint p);

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr w, out RECT r);

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int k);

    [DllImport("user32.dll")]
    public static extern void mouse_event(uint f, int x, int y, int d, int v);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr h);

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr c);

    [DllImport("user32.dll")]
    public static extern uint GetDpiForWindow(IntPtr h);

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    [StructLayout(LayoutKind.Sequential)]
    struct CursorInfo
    {
        public int size,
            flags;
        public IntPtr shape;
        public Point point;
    }

    [DllImport("user32.dll")]
    static extern bool GetCursorInfo(ref CursorInfo ci);

    public static bool OverText()
    {
        var info = new CursorInfo();
        info.size = Marshal.SizeOf(info);
        return GetCursorInfo(ref info) && info.shape == Cursors.IBeam.Handle;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetClipboardOwner();

    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(Point point);

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr h, int f);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint f);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    public static extern int GetWindowLong(IntPtr w, int n);

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int left,
            top,
            right,
            bottom;
    }

    public static Rectangle Rect(IntPtr h)
    {
        RECT r;
        GetWindowRect(h, out r);
        return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
    }

    public static int Pid(IntPtr h)
    {
        uint pid;
        GetWindowThreadProcessId(h, out pid);
        return (int)pid;
    }

    public static bool Down(int k)
    {
        return GetAsyncKeyState(k) < 0;
    }

    public static bool IsChat(IntPtr h)
    {
        try
        {
            using (var p = Process.GetProcessById(Pid(h)))
            {
                string name = p.ProcessName;
                if (
                    !name.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase)
                    && !name.Equals("Codex", StringComparison.OrdinalIgnoreCase)
                )
                    return false;
                return ClientFiles.IsDesktopClient(name, p.MainModule.FileName);
            }
        }
        catch
        {
            return false;
        }
    }

    public static void Escape()
    {
        SendKeys.SendWait("{ESC}");
    }

    public static bool CloseTo(Point a, Point b)
    {
        return Math.Abs(a.X - b.X) < 9 && Math.Abs(a.Y - b.Y) < 9;
    }

    public static void Click(uint f)
    {
        mouse_event(f, 0, 0, 0, 0);
    }
}

// Only plain text and the common presentation formats are kept temporarily.
sealed class Scrap : IDisposable
{
    DataObject saved;
    Image image;
    uint seq;

    public Scrap()
    {
        seq = Native.GetClipboardSequenceNumber();
        var d = Clipboard.GetDataObject();
        if (d == null)
            return;
        saved = new DataObject();
        if (d.GetDataPresent(DataFormats.UnicodeText))
            saved.SetText((string)d.GetData(DataFormats.UnicodeText), TextDataFormat.UnicodeText);
        foreach (var f in new[] { DataFormats.Html, DataFormats.Rtf })
        {
            if (d.GetDataPresent(f, false))
            {
                var v = d.GetData(f, false) as string;
                if (v != null)
                    saved.SetData(f, v);
            }
        }
        if (Clipboard.ContainsImage())
        {
            using (var img = Clipboard.GetImage())
            {
                if (img != null)
                {
                    image = new Bitmap(img);
                    saved.SetImage(image);
                }
            }
        }
        if (Clipboard.ContainsFileDropList() || saved.GetFormats().Length == 0 && d.GetFormats().Length > 0)
            throw new InvalidOperationException(
                Ui.T("剪贴板有文件或特殊内容，请先处理", "Clipboard contains unsupported data")
            );
        if (saved.GetFormats().Length == 0)
            saved = null;
    }

    public bool Changed
    {
        get { return seq != Native.GetClipboardSequenceNumber(); }
    }

    public void Restore(uint token)
    {
        if (token == 0 || token != Native.GetClipboardSequenceNumber())
            return;
        if (saved == null)
            Clipboard.Clear();
        else
            Clipboard.SetDataObject(saved, true, 4, 35);
    }

    public void Dispose()
    {
        if (image != null)
            image.Dispose();
    }
}

partial class Relay : Form
{
    readonly System.Windows.Forms.Timer heartbeat = new System.Windows.Forms.Timer();
    IntPtr host;
    Rectangle bounds;
    Point anchor,
        initial,
        delta,
        lastMouse;
    ShareKind dragKind;
    bool pressed,
        picking,
        moving,
        busy,
        fold,
        dragTarget,
        active,
        previewing;
    bool dropCandidate,
        fromSidebar,
        manualMode = Preferences.Flag("PasteOnDrop");
    string payload = "",
        banner = Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar");
    const string Key = ClientFiles.Settings;
    bool link = true,
        alternate,
        readingLink = true;
    string url = "",
        body = "",
        rowHash = "",
        rowTitle = "";
    readonly RecentReceipt lastLink = new RecentReceipt(),
        lastBody = new RecentReceipt();

    internal sealed class RecentReceipt
    {
        string digest = "",
            title = "",
            pixels = "";

        static string Hash(string v)
        {
            using (var sha = SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(v)));
        }

        public bool Accept(string text, string name, string fingerprint)
        {
            string next = Hash(text.Trim()),
                id = (name??"").Trim().Normalize(NormalizationForm.FormKC);
            string key = id.Length == 0 ? "" : Hash(id);
            if (next == digest)
            {
                bool same =
                    key != "" && title == key && fingerprint != "" && pixels == fingerprint;
                if (!same)
                    return false;
            }
            digest = next;
            title = key;
            pixels = fingerprint;
            return true;
        }
    }

    IntPtr rowWindow;
    Rectangle rowBounds;
    Point rowPoint;
    ToolStripMenuItem useLink,
        useMd;

    internal static bool IsDeepLink(string s)
    {
        if (
            String.IsNullOrWhiteSpace(s)
            || s.Length > 4096
            || s.Any(c => char.IsControl(c) || char.IsWhiteSpace(c))
        )
            return false;
        Uri u;
        if (!Uri.TryCreate(s, UriKind.Absolute, out u) || u.UserInfo.Length != 0)
            return false;
        if(!u.IsDefaultPort) return false;
        string id = u.AbsolutePath.Trim('/');
        Guid guid;
        if (u.Scheme == "codex" || u.Scheme == "chatgpt")
            return (u.Host=="threads" || u.Host=="thread" || (u.Scheme=="chatgpt" && u.Host=="c"))
                && Guid.TryParseExact(id,"D",out guid) && guid!=Guid.Empty;
        return u.Scheme=="https" && (u.Host=="chatgpt.com" || u.Host=="chat.openai.com") &&
            System.Text.RegularExpressions.Regex.IsMatch(id,@"^c/[0-9a-zA-Z_-]{1,100}$");
    }

    string FormatName(bool isLink)
    {
        return isLink ? Ui.T("深度链接", "Deep link") : "Markdown";
    }

    void SetMode(bool isLink)
    {
        link = isLink;
        useLink.Checked = link;
        useMd.Checked = !link;
#if !RELAY_TESTS
        try
        {
            Registry.SetValue(Key, "Format", link ? "link" : "md", RegistryValueKind.String);
        }
        catch { }
#endif
        payload = link ? url : body;
    }

    void SelectMode(bool want)
    {
        if (busy || previewing)
            return;
        if(waiting!=null) Reset();
        if (shared!=null)
        {
            Hint(want?shared.Label:Ui.T("分享链接不含正文，请从来源聊天拖入","For text, drag the original chat"));
            Reveal();
            return;
        }
        if (staged!=null && loaded==null && rowHash=="" && want!=link)
        {
            Hint(Ui.T("选区不含原聊天链接","Selections have no source link"));
            Reveal();
            return;
        }
        if (want == link)
        {
            Reveal();
            return;
        }
        if (loaded!=null)
        {
            LoadTransfer(null,loaded,want?ShareKind.Link:ShareKind.Markdown);
            return;
        }
        bool had = body.Length > 0 || url.Length > 0;
        SetMode(want);
        if (payload.Length > 0)
        {
            Hint(Ui.T("已切换到", "Using ") + FormatName(link));
            Reveal();
            return;
        }
        if (!had)
        {
            Hint(Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar"));
            Reveal();
            return;
        }
        if (
            rowHash.Length == 0
            || rowWindow != host
            || rowBounds != bounds
            || Native.GetForegroundWindow() != host
        )
        {
            Hint(Ui.T("请从原窗口重新拖入这条聊天", "Drag again from the original window"));
            Reveal();
            return;
        }
        Hide();
        Import(rowPoint, host, Cursor.Position, true);
    }

    async Task<string> ReadTitle(Point loc)
    {
        try
        {
            var sidebar = new Rectangle(
                bounds.Left,
                bounds.Top,
                tips.SidebarWidth(host,bounds.Width,scale),
                bounds.Height
            );
            var row = await SidebarRow.Lookup(host, sidebar, loc, scale);
            if (row != null)
                return row.Name;
            var box = Rectangle.Intersect(
                bounds,
                new Rectangle(bounds.Left + U(12), loc.Y - U(23), Math.Min(U(255), bounds.Width / 2), U(46))
            );
            using (var frame = Grab(box))
            {
                var lines = await TipVision.Read(frame);
                var title = lines
                    .Where(v => Math.Abs(v.Y - frame.Height / 2) <= U(16) && v.X < U(65))
                    .OrderBy(v => Math.Abs(v.Y - frame.Height / 2))
                    .FirstOrDefault();
                if (title != null)
                    return BubbleInfo.Clean(title.Text.TrimEnd(' ', '·', '•', '…'), 52);
            }
        }
        catch { }
        return "";
    }

    string Fingerprint(Point loc)
    {
        var box = Rectangle.Intersect(
            bounds,
            new Rectangle(bounds.Left + U(14), loc.Y - U(10), Math.Min(U(182), bounds.Width / 3), U(20))
        );
        if (box.Width < 95 || box.Height < 12)
            return "";
        using (var b = Grab(box))
        using (var h = SHA256.Create())
        {
            var bits = new byte[b.Width * b.Height];
            int count = 0;
            for (int y = 0; y < b.Height; y++)
            for (int x = 0; x < b.Width; x++)
            {
                byte k = b.GetPixel(x, y).G;
                bits[count++] = k;
            }
            if (bits.Max() - bits.Min() < 40)
                return "";
            return Convert.ToBase64String(h.ComputeHash(bits));
        }
    }

    Form preview;
    readonly NotifyIcon tray = new NotifyIcon();
    Native.ForegroundEvent changed;
    IntPtr hook;
    bool warmed;
    readonly Stopwatch session = Stopwatch.StartNew();
    long expandedUntil;
    bool dismiss,
        bgMenu;
    Point dropPos;

    void ClearItem()
    {
        if(loading) busy=loading=false;
        revision++;
        staged=null;
        StopWaiting();
        shared=null;
        loaded=null;
        choices=null;
        payload = url = body = rowHash = rowTitle = "";
        rowWindow = IntPtr.Zero;
        rowPoint = Point.Empty;
        rowBounds = Rectangle.Empty;
        dropCandidate = dragTarget = false;
        expandedUntil = 0;
        fold = false;
    }

    void Reset()
    {
        if(staged!=null) shelf.Remove(staged);
        ClearItem();
        ShelfChanged();
        offsetX = offsetY = 0;
        Hint(Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar"));
        if (!busy)
            Hide();
    }

    void CompleteDrop(DragDropEffects effect, bool confirmed)
    {
        if ((effect & DragDropEffects.Copy) != 0 && confirmed)
            Consumed();
        else
        {
            Diagnostics.Retry();
            Hint((effect & DragDropEffects.Copy)!=0?
                Ui.T("请核对输入框 · 中转已保留","Check the draft · Transfer kept"):
                Ui.T("未接收，点预览可选兼容拖出", "No drop. See View for paste mode."));
        }
    }

    void Consumed()
    {
        if(staged!=null && !Delivered(new[]{staged}))
        {
            staged.Pending=true;
            Hint(Ui.T("确认记录未保存 · 已保留","Receipt not saved · Retained"));
            return;
        }
        ClearItem();
        Hint(Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar"));
        Hide();
    }

    void Receive(string value, string title, string fingerprint, Point origin, IntPtr target)
    {
        string text = readingLink ? value.Trim() : value;
        if (String.IsNullOrWhiteSpace(text) || readingLink != IsDeepLink(text.Trim()))
            throw new InvalidOperationException(
                Ui.T("内容与所选格式不符，请重试", "Unexpected format. Try again.")
            );
        if (readingLink && ChatData.WrongThread(title, text))
            throw new InvalidOperationException(
                Ui.T("链接与标题不符，已拦截，请重拖", "Wrong chat link. Drag again.")
            );
        if(!readingLink)
        {
            var candidates=Catalog.Match(Catalog.List(false,ChatData.Owner()),title,"");
            if(candidates.Count!=1 || !Handoff.Corroborates(candidates[0],text))
                throw new InvalidOperationException(Ui.T("无法核实来源，请用后台接收","Cannot verify source. Use background import."));
            text=Transcript.Redact(text);
        }
        if (!(readingLink ? lastLink : lastBody).Accept(text, title, fingerprint))
            throw new InvalidOperationException(
                Ui.T("读到上次内容，已拦截，请重拖", "Previous item blocked. Drag again.")
            );
        StageDraft(new RelayDraft{Title=title,Kind=readingLink?ShareKind.Link:ShareKind.Markdown,Text=text},staged);
        rowHash = fingerprint;
        rowPoint = origin;
        rowWindow = target;
        rowBounds = bounds;
    }

    void Reveal()
    {
        expandedUntil = session.ElapsedMilliseconds + (waiting!=null && waiting.Passive?120000:5500);
        fold = false;
        if (!busy && active && Native.GetForegroundWindow() == host)
            Adjust();
        Invalidate();
    }

    void ForegroundChanged(IntPtr h, uint what, IntPtr window, int obj, int child, uint thread, uint time)
    {
        if (IsDisposed || Disposing || window == IntPtr.Zero)
            return;
        try
        {
            BeginInvoke(
                (MethodInvoker)(
                    () =>
                    {
                        if (!IsDisposed && Native.GetForegroundWindow() == window)
                            Tick(this, EventArgs.Empty);
                    }
                )
            );
        }
        catch (InvalidOperationException) { }
    }

    async void WarmReader()
    {
        warmed = true;
        try
        {
            using (var blank = new Bitmap(144, 90))
            {
                await MenuScan.Find(blank, false);
            }
        }
        catch { }
    }

    readonly int ownPid = Process.GetCurrentProcess().Id;
    DateTime nextRaise;
    float scale = 1;
    int offsetX = 0,
        offsetY = 0;
    DateTime nextCheck;
    readonly FontFamily fonts = new FontFamily(Ui.FontFamily);
    static readonly Color Ink = Color.FromArgb(29, 41, 50),
        Teal = Color.FromArgb(0, 111, 92);
    protected override bool ShowWithoutActivation
    {
        get { return true; }
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000080;
            return cp;
        }
    }
    TipService tips;
    ContextMenuStrip menu;

    void CreateMenu()
    {
        StopWaiting();
        CloseReceiver();
        var previous = menu;
        if (tips != null)
            tips.Dispose();
        menu = new ContextMenuStrip();
        Text = Ui.T("聊天中转窗", "ChatRelay");
        useLink = new ToolStripMenuItem(
            Ui.T("拖出深度链接", "Transfer a deep link"),
            null,
            (s, e) => SelectMode(true)
        )
        {
            Checked = link,
        };
        useMd = new ToolStripMenuItem(
            Ui.T("拖出 Markdown 正文", "Transfer Markdown text"),
            null,
            (s, e) => SelectMode(false)
        )
        {
            Checked = !link,
        };
        menu.Items.Add(useLink);
        menu.Items.Add(useMd);
        ShareMenu();
        TransferMenu();
        menu.Items.Add(new ToolStripSeparator());
        tips = new TipService(menu, () => busy || picking || previewing || moving || bgMenu || dropCandidate,
            () => OpenHub(0));
        BuildHubMenu();
        ShelfMenu();
        QuickMenu();
        var language = new ToolStripMenuItem("Language / 语言");
        foreach (var value in new[] { "auto", "zh", "zh-TW", "en", "ja", "ko" })
        {
            var item = new ToolStripMenuItem(
                value == "auto" ? "System / 跟随系统"
                : value == "zh" ? "简体中文"
                : value=="zh-TW" ? "繁體中文"
                : value=="ja" ? "日本語"
                : value=="ko" ? "한국어"
                : "English"
            )
            {
                Checked = Ui.Language == value,
            };
            item.Click += (s, e) =>
            {
                if (busy || previewing)
                    return;
                try
                {
                    Registry.SetValue(Key, "Language", value, RegistryValueKind.String);
                }
                catch
                {
                    return;
                }
                Locale.Code=Locale.Resolve(value);
                Ui.English = Ui.IsEnglish(value);
                BeginInvoke(
                    (MethodInvoker)(
                        () =>
                        {
                            if (IsDisposed)
                                return;
                            bgMenu = false;
                            CreateMenu();
                            Hint(
                                payload.Length == 0
                                    ? Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar")
                                    : Ui.T("拖出", "Drag ") + FormatName(link)
                            );
                        }
                    )
                );
            };
            language.DropDownItems.Add(item);
        }
        menu.Items.Add(language);
        menu.Items.Add(
            Ui.T("兼容性检查", "Compatibility check"),
            null,
            (s, e) => Diagnostics.Show()
        );
        menu.Items.Add(Ui.T("免打扰与运行状态","Quiet hours and activity"),null,(s,e)=>Diagnostics.Options());
        var update=menu.Items.Add(Ui.T("检查更新","Check for updates"));
        update.Click+=(s,e)=>Diagnostics.CheckUpdate(update);
        menu.Items.Add(
            Ui.T("使用说明与预览", "Guide and preview"),
            null,
            (s, e) =>
            {
                if (!busy && !previewing)
                    ShowPreview();
            }
        );
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(
            Ui.T("在 ChatGPT 中展开", "Show panel in ChatGPT"),
            null,
            (s, e) =>
            {
                if (!busy)
                    Reveal();
            }
        );
        menu.Items.Add(
            Ui.T("清空中转与暂存架", "Clear transfers and shelf"),
            null,
            (s, e) =>
            {
                if (!busy)
                    EmptyShelf();
            }
        );
        menu.Items.Add(
            Ui.T("退出中转窗", "Quit ChatRelay"),
            null,
            (s, e) =>
            {
                if (!busy)
                {
                    if((PromptDispatch.Busy || editors.Values.Any(w=>w.HasInput)) &&
                        MessageBox.Show(Ui.T("退出会中断由中转窗发起的任务，并清除尚未发送的草稿。仍要退出吗？",
                            "Quit and interrupt turns started here? Unsent drafts will be lost."),"ChatRelay",
                            MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                    dismiss = true;
                    Close();
                }
            }
        );
        menu.Opening += (s, e) =>
        {
            bgMenu = true;
            foreach (ToolStripItem item in menu.Items)
                item.Enabled = !busy;
        };
        menu.Closed += (s, e) =>
        {
            bgMenu = false;
        };
        tray.Text = Ui.T(
            "聊天中转 · 从 ChatGPT 左栏向右拖动唤醒",
            "ChatRelay · Drag right from the chat list"
        );
        tray.ContextMenuStrip = menu;
        if (previous != null)
            previous.Dispose();
    }

    public Relay()
    {
        Current=this;
        AutoScaleMode = AutoScaleMode.None;
        AllowDrop=true;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(249, 252, 251);
        Icon = Brand.Load(SystemInformation.IconSize.Width);
        var trayIcon = Brand.Load(SystemInformation.SmallIconSize.Width);
        tray.Icon = trayIcon;
        try
        {
            link = (string)Registry.GetValue(Key, "Format", "link") != "md";
        }
        catch { }
        CreateMenu();
        ServerPulse.Configure(Preferences.Number("ServerPort",0));
        tray.MouseClick += (s, e) =>
        {
            if(e.Button==MouseButtons.Left && !busy)
            {
                if(payload.Length>0 || choices!=null || waiting!=null) Reveal();
                else OpenHub(0);
            }
        };
        tray.Visible = true;
        try
        {
            if (Registry.GetValue(Key, "Introduced", null) == null)
            {
                tray.ShowBalloonTip(
                    5000,
                    "ChatRelay",
                    Ui.T(
                        "悬停聊天标题查看记录，向右拖动开始中转。右键托盘图标可查看说明。",
                        "Hover over a chat to preview it. Drag right to transfer. Right-click the tray icon for help."
                    ),
                    ToolTipIcon.Info
                );
                Registry.SetValue(Key, "Introduced", 1, RegistryValueKind.DWord);
            }
        }
        catch { }
        heartbeat.Interval = 10;
        heartbeat.Tick += Tick;
        heartbeat.Start();
        Shown += (s, e) => Invalidate();
        FormClosed += (s, e) =>
        {
            heartbeat.Stop();
            CloseWorkspaces();
            ClearKey();
            Current=null;
            PromptDispatch.StopAll();
            CloseReceiver();
            if(hub!=null && !hub.IsDisposed) hub.Close();
            if(pins!=null) pins.Dispose();
            ServerPulse.Configure(0);
            RestorePaste();
            tips.Dispose();
            if (hook != IntPtr.Zero)
                Native.UnhookWinEvent(hook);
            tray.Visible = false;
            tray.Dispose();
            trayIcon.Dispose();
            menu.Dispose();
            ClearItem();
            Application.ExitThread();
        };
        changed = ForegroundChanged;
        hook = Native.SetWinEventHook(3, 3, IntPtr.Zero, changed, 0, 0, 0);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!dismiss && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            if (!busy)
                Reset();
            return;
        }
        base.OnFormClosing(e);
    }

    static GraphicsPath Shape(RectangleF r, float a)
    {
        var p = new GraphicsPath();
        float d = 2 * a;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    int U(int i)
    {
        return (int)Math.Round(i * scale);
    }

    Point Units(Point p)
    {
        return new Point((int)(p.X / scale), (int)(p.Y / scale));
    }

    void Adjust()
    {
        var r = Rectangle.Intersect(bounds, Screen.FromHandle(host).WorkingArea);
        int w = U(fold ? 139 : 290),
            h = U(fold ? 38 : picking && !legacy ? 144 : 105);
        int left = Math.Max(r.Left, Math.Min(r.Right - w, r.Right - w - U(16) + offsetX));
        int top = Math.Max(r.Top, Math.Min(r.Bottom - h, r.Top + U(102) + offsetY));
        if (picking)
        {
            left = dropPos.X;
            top = dropPos.Y;
        }
        if (Width != w || Height != h)
        {
            Size = new Size(w, h);
            var prev = Region;
            using (var p = Shape(new RectangleF(0, 0, w, h), U(14)))
                Region = new Region(p);
            if (prev != null)
                prev.Dispose();
            Invalidate();
        }
        if (!Visible || Left != left || Top != top)
        {
            Native.SetWindowPos(Handle, new IntPtr(-1), left, top, w, h, 0x0010);
            if (!Visible)
            {
                Show();
                nextRaise = DateTime.MinValue;
            }
        }
        if (DateTime.UtcNow >= nextRaise && Native.GetForegroundWindow() == host)
        {
            nextRaise = DateTime.UtcNow.AddMilliseconds(460);
            if ((Native.GetWindowLong(Handle, -20) & 8) == 0)
            {
                Native.SetWindowPos(Handle, new IntPtr(-2), 0, 0, 0, 0, 0x0013);
                Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0053);
            }
        }
    }

    void Hint(string s)
    {
        banner = s;
        Invalidate();
    }

    void Tick(object sender, EventArgs args)
    {
        try
        {
            SweepShelf();
            if (bgMenu)
                return;
            if (previewing)
            {
                IntPtr fgNow = Native.GetForegroundWindow();
                if (preview != null && !preview.IsDisposed && fgNow != host && Native.Pid(fgNow) != ownPid)
                    preview.Close();
                return;
            }
            var fg = Native.GetForegroundWindow();
            if(waiting!=null) PollWaiting(fg);
            if (fg != host || DateTime.UtcNow > nextCheck)
            {
                if (fg != host || !active)
                    active = Native.IsChat(fg);
                if (fg != host)
                {
                    picking = false;
                    fromSidebar = false;
                    dragTarget = false;
                    pressed = false;
                    moving = false;
                    dropCandidate = false;
                }
                host = fg;
                nextCheck = DateTime.UtcNow.AddSeconds(1);
            }
            if (!active || fg == IntPtr.Zero || Native.IsIconic(fg))
            {
                int idle = hook == IntPtr.Zero ? 85 : 1800;
                if (heartbeat.Interval != idle)
                    heartbeat.Interval = idle;
                if (Visible)
                    Hide();
                return;
            }
            if (heartbeat.Interval != 10)
                heartbeat.Interval = 10;
            if (!warmed)
                WarmReader();
            if(showSelection>session.ElapsedMilliseconds && Ready)
            {
                bounds=Native.Rect(host);
                scale=Math.Max(1,Native.GetDpiForWindow(host)/96f);
                ShowSelectionPad(host);
                return;
            }
            if (
                !Visible
                && !busy
                && !moving
                && !fromSidebar
                && payload.Length == 0 && waiting==null && choices==null
                && session.ElapsedMilliseconds >= expandedUntil
                && !Native.Down(1)
            )
            {
                pressed = false;
                return;
            }
            bounds = Native.Rect(host);
            if (bounds.Width < 520 || bounds.Height < 360)
            {
                if (Visible)
                    Hide();
                return;
            }
            scale = Math.Max(1, Native.GetDpiForWindow(host) / 96f);
            if (busy || moving)
            {
                pressed = Native.Down(1);
                fromSidebar = false;
                return;
            }
            Point p = Cursor.Position;
            bool down = Native.Down(1);
            if (down && !pressed)
            {
                anchor = p;
                fromSidebar =
                    bounds.Contains(p)
                    && p.X - bounds.Left > U(7)
                    && p.X - bounds.Left < tips.SidebarWidth(host,bounds.Width,scale)
                    && p.Y > bounds.Top + U(65)
                    && (!Visible || !Bounds.Contains(p))
                    && Native.GetAncestor(Native.WindowFromPoint(p), 2) == host;
                picking = false;
                sourceRead=null;
                if(fromSidebar && !legacy)
                {
                    var sidebar=new Rectangle(bounds.Left,bounds.Top,tips.SidebarWidth(host,bounds.Width,scale),bounds.Height);
                    sourceRead=Snapshot(host,sidebar,anchor,scale);
                }
            }
            if (fromSidebar && down)
            {
                if (Native.Down(27))
                {
                    fromSidebar = picking = dragTarget = false;
                    expandedUntil = 0;
                }
                if (!picking && fromSidebar && p.X - anchor.X >= U(10))
                {
                    CloseReceiver();
                    ClearItem();
                    Hint(Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar"));
                    var r = Rectangle.Intersect(bounds, Screen.FromHandle(host).WorkingArea);
                    int x = Math.Max(bounds.Left + U(312), anchor.X + U(60));
                    int y = Math.Min(anchor.Y - U(53), r.Bottom - U(legacy ? 113 : 152));
                    dropPos = new Point(
                        Math.Max(r.Left, Math.Min(x, r.Right - U(297))),
                        Math.Max(r.Top + U(56), y)
                    );
                    picking = true;
                    fold = false;
                    dragTarget = false;
                    Adjust();
                    Invalidate();
                    Update();
                }
                if (picking)
                {
                    bool over = Bounds.Contains(p),
                        alt = over && p.X >= Left + U(194);
                    var hoverKind=DropKind(Units(PointToClient(p)).X,Units(PointToClient(p)).Y,MainLink);
                    if (dragTarget != over || alternate != alt || dragKind!=hoverKind)
                    {
                        dragKind=hoverKind;
                        dragTarget = over;
                        alternate = alt;
                        Invalidate();
                    }
                }
            }
            if (pressed && !down)
            {
                bool accept = fromSidebar && picking && Visible && Bounds.Contains(p) && !Native.Down(27);
                bool wasPicking = picking;
                fromSidebar = false;
                picking = false;
                dragTarget = false;
                if (wasPicking)
                {
                    if(!accept) sourceRead=null;
                    expandedUntil = 0;
                    Invalidate();
                }
                if (accept)
                {
                    var offset=Units(PointToClient(p));
                    if(legacy)
                    {
                        Hide();
                        SetMode(offset.X>=194?!link:link);
                        Import(anchor, host, p);
                    }
                    else SidebarDrop(sourceRead,DropKind(offset.X,offset.Y,MainLink),null);
                    sourceRead=null;
                }
                if(!wasPicking)sourceRead=null;
            }
            pressed = down;
            if (picking || busy)
                return;
            if(waiting!=null)
            {
                if(fg!=waiting.Window) { if(Visible) Hide();return; }
                fold=false;
                Adjust();
                return;
            }
            if (waiting==null && Visible && Bounds.Contains(p) && !fold && expandedUntil > 0)
                expandedUntil = session.ElapsedMilliseconds + 3000;
            if (payload.Length == 0 && choices==null && session.ElapsedMilliseconds >= expandedUntil)
            {
                if (Visible)
                    Hide();
                return;
            }
            bool small = choices==null && session.ElapsedMilliseconds >= expandedUntil;
            if (small != fold)
            {
                fold = small;
                Invalidate();
            }
            Adjust();
        }
        catch
        {
            active = false;
            if (Visible)
                Hide();
        }
    }

    static Bitmap Grab(Rectangle r)
    {
        var b = new Bitmap(r.Width, r.Height);
        using (var g = Graphics.FromImage(b))
            g.CopyFromScreen(r.Location, Point.Empty, r.Size);
        return b;
    }

    bool Valid(IntPtr target, Point expected)
    {
        return Native.GetForegroundWindow() == target
            && Native.Rect(target) == bounds
            && Native.CloseTo(Cursor.Position, expected)
            && !Native.Down(1)
            && !Native.Down(2)
            && !Native.Down(27);
    }

    async Task<Point> Search(IntPtr target, Point pos, bool sub,bool left)
    {
        Rectangle area = Rectangle.Intersect(
            Rectangle.Intersect(bounds, Screen.FromPoint(pos).Bounds),
            new Rectangle(
                pos.X + U(sub ? (left?-342:85) : -21),
                pos.Y - U(sub ? 148 : 525),
                U(sub ? (left?282:348) : 244),
                U(sub ? 296 : 1050)
            )
        );
        if (area.Width < 80 || area.Height < 70)
            return Point.Empty;
        using (var bitmap = Grab(area))
        {
            var pt = await MenuScan.Find(bitmap, sub, readingLink);
            if (pt.IsEmpty || !Valid(target, pos))
                return Point.Empty;
            pt.Offset(area.Location);
            if (sub && ((left ? pt.X>=pos.X-U(62) : pt.X<pos.X+U(105)) || Math.Abs(pt.Y - pos.Y) > U(115)))
                return Point.Empty;
            return pt;
        }
    }

    async Task<Point> WaitMenu(IntPtr target, Point pos, bool sub)
    {
        await Task.Delay(sub ? 112 : 72);
        for (int i = 0; i < (sub ? 6 : 4) && Valid(target, pos); i++)
        {
            bool left=sub && i>=2 && i%2==0 && pos.X>bounds.Left+U(235);
            Point item = await Search(target,pos,sub,left);
            if (!item.IsEmpty)
                return item;
            if (sub && i == 2 && Valid(target, pos))
            {
                // A slow first paint may swallow the hover event. Nudge within the same row once.
                Cursor.Position = new Point(pos.X + 4, pos.Y);
                await Task.Delay(24);
                if (!Valid(target, pos))
                    return Point.Empty;
                Cursor.Position = pos;
            }
            if (i < (sub ? 5 : 3))
                await Task.Delay(Math.Min(164, 52 + i * 35));
        }
        return Point.Empty;
    }

    async void Import(Point origin, IntPtr target, Point released, bool switching = false)
    {
        if (!switching)
            ClearItem();
        readingLink = link;
        busy = true;
        Hint(Ui.T("正在识别对话菜单…", "Reading chat menu…"));
        bool context = false;
        Point expected = released;
        var timer = Stopwatch.StartNew();
        try
        {
            await Task.Delay(22);
            if (!Valid(target, expected))
                throw new InvalidOperationException(
                    Ui.T("操作已取消，请拖入后稍等", "Drop, then hold still briefly")
                );
            var hit = Native.GetAncestor(Native.WindowFromPoint(origin), 2);
            if (hit != target)
                throw new InvalidOperationException(
                    Ui.T("左侧被遮挡，请重试", "Sidebar covered. Try again.")
                );
            Cursor.Position = expected = origin;
            await Task.Delay(switching ? 105 : 80);
            if (!Valid(target, expected))
                throw new InvalidOperationException(Ui.T("鼠标移动，已取消", "Pointer moved. Cancelled."));
            var fingerprint = Fingerprint(origin);
            if (switching && (string.IsNullOrEmpty(fingerprint) || rowHash != fingerprint))
                throw new InvalidOperationException(
                    Ui.T("原位置已变化，请重新拖入", "Row changed. Drag again.")
                );
            var title = await ReadTitle(origin);
            if (!Valid(target, expected))
                throw new InvalidOperationException(Ui.T("鼠标移动，已取消", "Pointer moved. Cancelled."));
            Native.Click(24);
            context = true;
            Point copy = await WaitMenu(target, expected, false);
            if (copy.IsEmpty)
                throw new InvalidOperationException(
                    Ui.T("未找到复制菜单，拖动标题重试", "Copy menu missing. Drag title.")
                );
            Cursor.Position = expected = copy;
            Point action = await WaitMenu(target, expected, true);
            if (action.IsEmpty)
                throw new InvalidOperationException(
                    readingLink
                        ? Ui.T("未找到复制深度链接", "Deep link action unavailable")
                        : Ui.T("未找到复制为 Markdown", "Markdown action unavailable")
                );
            RestorePaste();
            using (var backup = new Scrap())
            {
                if (!Valid(target, expected) || backup.Changed)
                    throw new InvalidOperationException(
                        Ui.T("状态变化，请重试", "State changed. Try again.")
                    );
                Cursor.Position = expected = action;
                await Task.Delay(15);
                if (
                    !Valid(target, expected)
                    || backup.Changed
                    || Native.GetAncestor(Native.WindowFromPoint(action), 2) != target
                )
                    throw new InvalidOperationException(
                        Ui.T("菜单已改变，请重试", "Menu changed. Try again.")
                    );
                Native.Click(6);
                context = false;
                Hint(Ui.T("正在接收", "Receiving ") + FormatName(readingLink));
                int source = Native.Pid(target);
                string value = null;
                uint token = 0;
                bool interrupted = false;
                while (timer.ElapsedMilliseconds < 14500)
                {
                    await Task.Delay(timer.ElapsedMilliseconds < 1700 ? 12 : 52);
                    if (Native.GetForegroundWindow() != target)
                        break;
                    if (Native.Down(1) || Native.Down(27))
                        interrupted = true;
                    if (!backup.Changed)
                        continue;
                    token = Native.GetClipboardSequenceNumber();
                    var owner = Native.GetClipboardOwner();
                    if (owner == IntPtr.Zero)
                        continue;
                    if (Native.Pid(owner) != source && !Native.IsChat(owner))
                        break;
                    try
                    {
                        value = Clipboard.GetText();
                        if (
                            value.Length > 0
                            && token == Native.GetClipboardSequenceNumber()
                            && owner == Native.GetClipboardOwner()
                        )
                            break;
                        value = null;
                    }
                    catch
                    {
                        value = null;
                    }
                }
                if (string.IsNullOrWhiteSpace(value))
                    throw new InvalidOperationException(
                        Ui.T("未收到", "Missing ") + FormatName(readingLink) + Ui.T("，请重试", ". Retry.")
                    );
                bool restored = true;
                try
                {
                    backup.Restore(token);
                }
                catch
                {
                    restored = false;
                }
                if (switching && title == "" && rowHash == fingerprint)
                    title = rowTitle;
                if (
                    interrupted
                    || Native.Down(1)
                    || Native.Down(27)
                    || Native.GetForegroundWindow() != target
                )
                    throw new InvalidOperationException(
                        Ui.T("操作中断，请重新拖入", "Interrupted. Drag again.")
                    );
                Receive(value, title, fingerprint, origin, target);
                Hint(
                    restored
                        ? (
                            Ui.T("拖出", "Drag ")
                            + (link ? Ui.T("链接", "Link") : "MD")
                            + "  ·  "
                            + (
                                title == ""
                                    ? timer.Elapsed.TotalSeconds.ToString("0.00") + Ui.T(" 秒", " s")
                                    : title
                            )
                        )
                        : Ui.T("已接收，剪贴板未还原", "Saved. Clipboard not restored.")
                );
            }
        }
        catch (InvalidOperationException ex)
        {
            Hint(
                ex.Message.Length < 48 ? ex.Message : Ui.T("导出未完成，请重试", "Export failed. Try again.")
            );
        }
        catch (Exception)
        {
            Hint(Ui.T("导出失败，请检查菜单和剪贴板", "Check menu and clipboard"));
        }
        finally
        {
            if (context && Native.GetForegroundWindow() == target && !Native.Down(1))
            {
                try
                {
                    Native.Escape();
                }
                catch { }
            }
            if (Valid(target, expected))
                Cursor.Position = released;
            pressed = Native.Down(1);
            busy = false;
            Reveal();
        }
    }

    void Label(
        Graphics g,
        string text,
        float size,
        float x,
        float y,
        float width,
        float height,
        Color color,
        bool bold = false
    )
    {
        using (
            var font = new Font(fonts, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel)
        )
        using (var brush = new SolidBrush(color))
        using (
            var f = new StringFormat
            {
                Trimming = StringTrimming.EllipsisCharacter,
                LineAlignment = StringAlignment.Center,
                FormatFlags = StringFormatFlags.NoWrap,
            }
        )
            g.DrawString(text, font, brush, new RectangleF(x, y, width, height), f);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        PaintPanel(e.Graphics);
    }
#if RELAY_TESTS
    // Never register hooks, timers or a tray icon in the isolated renderer.
    Relay(bool fixture)
    {
        picking = fixture;
        link = true;
        dragTarget = true;
        alternate = false;
        scale = 2;
    }

    internal static Bitmap DemoPanel(bool showWait=false)
    {
        using (var panel = new Relay(true))
        {
            if(showWait)
            {
                panel.picking=panel.dragTarget=false;
                panel.waiting=new PendingShare { Identified=true,Seconds=-1,
                    Title=Ui.T("优化搜索页面", "Search results") };
            }
            var b = new Bitmap(580, showWait?210:288);
            using (var g = Graphics.FromImage(b))
            {
                using (var p = Shape(new RectangleF(0, 0, b.Width, b.Height), 28))
                using (var brush = new SolidBrush(Color.FromArgb(249, 252, 251)))
                    g.FillPath(brush, p);
                panel.PaintPanel(g);
            }
            panel.StopWaiting();
            panel.fonts.Dispose();
            panel.heartbeat.Dispose();
            panel.tray.Dispose();
            return b;
        }
    }
#endif

    void PaintPanel(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(scale, scale);
        float w = fold ? 139 : 290,
            h = fold ? 38 : picking && !legacy ? 144 : 105;
        using (var p = Shape(new RectangleF(0.6f, 0.6f, w - 1.2f, h - 1.2f), 13))
        using (var pen = new Pen(dragTarget ? Teal : Color.FromArgb(167, 194, 186), 1.25f))
            g.DrawPath(pen, p);
        Brand.Draw(g, 10, 8, 21, scale);
        if(waiting!=null && !picking) {DrawWait(g);return;}
        Label(
            g,
            fold
                ? (
                    rowTitle != ""
                        ? rowTitle
                        : (link ? Ui.T("拖出链接", "Drag link") : Ui.T("拖出 MD", "Drag MD"))
                )
                : Ui.T("暂存 ","Shelf ")+shelf.Count,
            13,
            36,
            5,
            fold ? 71 : 86,
            26,
            Ink,
            true
        );
        if (fold)
        {
            Label(g, "＋", 16, 108, 5, 27, 27, Ink);
            return;
        }
        using (var p = Shape(new RectangleF(94, 6, 67, 25), 8))
        using (var b = new SolidBrush(Color.FromArgb(226, 235, 232)))
            g.FillPath(b, p);
        bool showLink=picking?MainLink:link;
        using (var p = Shape(new RectangleF(showLink ? 94 : 130, 6, showLink ? 36 : 31, 25), 8))
        using (var b = new SolidBrush(Teal))
            g.FillPath(b, p);
        Label(g, Ui.T("链接", "Link"), 11, 98, 6, 33, 25, showLink ? Color.White : Ink, true);
        Label(g, "MD", 11, 134, 6, 28, 25, !showLink ? Color.White : Ink, true);
        Label(
            g,
            payload.Length == 0 ? Ui.T("说明", "Help") : Ui.T("预览", "View"),
            12,
            166,
            5,
            36,
            26,
            Teal,
            true
        );
        Label(
            g,
            Ui.T("清空", "Clear"),
            Ui.English ? 10.5f : 12,
            204,
            5,
            37,
            26,
            payload.Length > 0 ? Ink : Color.Gray
        );
        Label(g, "−", 17, 241, 5, 20, 25, Ink);
        Label(g, "×", 17, 264, 5, 21, 25, Ink);
        if (picking)
        {
            for (int i = 0; i < 2; i++)
            {
                bool main = i == 0,
                    selected = dragTarget && (legacy || dragKind<=ShareKind.Markdown) && (alternate != main),
                    isLink = main ? MainLink : !MainLink;
                int x = main ? 9 : 195;
                using (var p = Shape(new RectangleF(x, 36, main ? 180 : 86, 60), 9))
                using (var b = new SolidBrush(selected ? Teal : Color.FromArgb(224, 243, 236)))
                    g.FillPath(b, p);
                Label(
                    g,
                    main
                        ? (selected ? Ui.T("松手接收", "Release") : isLink && !legacy?
                            Ui.T("本地 / 云端","Local / cloud"):Ui.T("拖到这里", "Drop here"))
                        : (selected ? Ui.T("松手接收", "Release") : Ui.T("换成", "Switch to")),
                    11,
                    x + 10,
                    40,
                    main ? 155 : 77,
                    21,
                    selected ? Color.White : Teal
                );
                Label(
                    g,
                    isLink
                        ? (legacy ? Ui.T("深度链接", "Deep link") : Ui.T("自动链接","Auto link"))
                        : (main ? Ui.T("Markdown 正文", "Markdown text") : Ui.T("MD 正文", "MD text")),
                    13,
                    x + 10,
                    61,
                    main ? 159 : 75,
                    28,
                    selected ? Color.White : Teal,
                    true
                );
            }
            if(!legacy)
            {
                string[] captions={Ui.T("一轮","Last"),Ui.T("五轮","Last 5"),Ui.T("待办","Brief"),Ui.T("文件","Files")};
                for(int i=0;i<4;i++)
                {
                    bool highlight=dragTarget && (int)dragKind==i+2;
                    int x=9+i*69;
                    using(var p=Shape(new RectangleF(x,103,65,32),8))
                    using(var b=new SolidBrush(highlight?Teal:Color.FromArgb(227,237,244)))
                        g.FillPath(b,p);
                    Label(g,captions[i],11,x+10,105,54,27,highlight?Color.White:Ink,true);
                }
            }
            return;
        }
        using (var p = Shape(new RectangleF(9, 36, 272, 60), 9))
        using (var b = new SolidBrush(dragTarget ? Teal : Color.FromArgb(228, 244, 239)))
            g.FillPath(b, p);
        Color c = dragTarget ? Color.White : Teal;
        using (var br = new SolidBrush(c))
            for (int x = 21; x <= 27; x += 6)
            for (int y = 58; y <= 70; y += 6)
                g.FillEllipse(br, x, y, 3, 3);
        Label(
            g,
            dragTarget ? Ui.T("松手接收这条聊天", "Release to import")
                : picking ? Ui.T("拖到这里接收聊天", "Drop a chat here")
                : banner,
            13,
            39,
            40,
            239,
            26,
            c,
            true
        );
        Label(
            g,
            busy ? (legacy ? Ui.T("菜单接收时请保持指针位置","Hold still for menu import") : Ui.T("本机读取 · 可自由移动鼠标","Local read · Move freely"))
                : staged!=null && staged.Pending ? Ui.T("在暂存架确认已送达","Confirm delivery on the shelf")
                : shared!=null ? shared.Audience
                : choices!=null ? Ui.T("核对日期后选择 · 不会自动发送","Check the date · Nothing is sent")
                : payload.Length > 0
                    ? (
                        link
                            ? Ui.T("仅传链接   ·   不授予访问权限", "Link only   ·   Access stays unchanged")
                            : "≈ "+(staged==null?Budget.Estimate(payload):staged.Check.Tokens).ToString("N0")
                                + Ui.T(" tokens  ·  点暂存可多选", " tokens  ·  Select on shelf")
                    )
                : Ui.T("当前格式 ", "Format   ·   ")
                    + FormatName(link)
                    + Ui.T("   ·   点上方切换", "   ·   Switch above"),
            11,
            39,
            65,
            235,
            24,
            dragTarget ? Color.White : Color.FromArgb(62, 96, 88)
        );
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (busy || e.Button != MouseButtons.Left)
            return;
        var p = Units(e.Location);
        if(WaitClick(p)) return;
        if (choices!=null && p.Y>34) { ChooseSource(); return; }
        if (fold)
        {
            if (p.X >= 104)
            {
                Reveal();
                return;
            }
            dropCandidate = payload.Length > 0;
            lastMouse = Cursor.Position;
            return;
        }
        if (p.Y < 35)
        {
            if (p.X >= 262)
            {
                Reset();
                return;
            }
            if (p.X >= 236)
            {
                expandedUntil = 0;
                fold = true;
                if (payload.Length == 0)
                    Hide();
                else
                    Adjust();
                Invalidate();
                return;
            }
            if (p.X >= 202)
            {
                Reset();
                return;
            }
            if (p.X >= 161)
            {
                ShowPreview();
                return;
            }
            if (p.X >= 94)
            {
                SelectMode(p.X < 130);
                return;
            }
            if(p.X>=28) {ShowShelf(staged);return;}
            moving = true;
            initial = Cursor.Position;
            delta = new Point(offsetX, offsetY);
            Capture = true;
        }
        else
        {
            dropCandidate = payload.Length > 0;
            lastMouse = Cursor.Position;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool open = fold && dropCandidate && !busy;
        moving = false;
        dropCandidate = false;
        Capture = false;
        if (open)
            Reveal();
    }

    protected override async void OnMouseMove(MouseEventArgs e)
    {
        if (busy)
            return;
        if(waiting!=null)
        {
            var spot=Units(e.Location);
            Cursor=waiting.Passive || spot.X>=250 || spot.X>=194 && spot.Y>=65 || waiting.Seconds==0?Cursors.Hand:Cursors.Default;
            return;
        }
        var pos = Cursor.Position;
        if (moving && Native.Down(1))
        {
            offsetX = delta.X + pos.X - initial.X;
            offsetY = delta.Y + pos.Y - initial.Y;
            Adjust();
            return;
        }
        Cursor = (fold || Units(e.Location).Y >= 35) && payload.Length > 0 ? Cursors.Hand : Cursors.Default;
        if (!dropCandidate || payload.Length == 0 || !Native.Down(1) || Native.CloseTo(pos, lastMouse))
            return;
        dropCandidate = false;
        Capture = false;
        if(staged!=null)
        {
            if(staged.NeedsReview){ShowShelf(staged);return;}
            if(!manualMode)
            {
                try {await Export(this,new[]{staged},staged.Text,true);}
                catch {Diagnostics.Retry();Hint(Ui.T("未接收 · 中转已保留","Not accepted · Transfer kept"));}
                return;
            }
        }
        busy = true;
        bool paste=manualMode;
        try
        {
            if (paste)
            {
                Compat();
                return;
            }
            var d = new DataObject();
            d.SetText(payload, TextDataFormat.UnicodeText);
            var text=payload;
            var effect=DoDragDrop(d,DragDropEffects.Copy);
            var target=Native.GetForegroundWindow();
            var point=Cursor.Position;
            bool confirmed=(effect & DragDropEffects.Copy)!=0 && await DropVisible(target,point,text);
            if(payload==text && !IsDisposed) CompleteDrop(effect,confirmed);
        }
        catch (Exception)
        {
            Diagnostics.Retry();
            Hint(Ui.T("请核对输入框 · 中转已保留","Check the draft · Transfer kept"));
        }
        finally
        {
            if (!paste && !IsDisposed)
            {
                busy = false;
                if(payload.Length>0) Reveal();
                pressed = Native.Down(1);
                Invalidate();
            }
        }
    }

    Scrap pendingPaste;
    uint pasteToken;

    void RestorePaste()
    {
        var saved = pendingPaste;
        if (saved == null)
            return;
        pendingPaste = null;
        try
        {
            saved.Restore(pasteToken);
        }
        catch
        {
            Hint(Ui.T("剪贴板未还原", "Clipboard not restored"));
        }
        finally
        {
            saved.Dispose();
        }
    }

    async void AfterPaste(Scrap saved, int delay)
    {
        await Task.Delay(delay);
        if (pendingPaste == saved)
            RestorePaste();
    }

    static uint StagePaste(string text)
    {
        if (String.IsNullOrEmpty(text))
            throw new InvalidOperationException();
        var data = new DataObject();
        data.SetText(text, TextDataFormat.UnicodeText);
        data.SetData("ExcludeClipboardContentFromMonitorProcessing", false, new MemoryStream(new byte[4]));
        Clipboard.SetDataObject(data, true, 4, 30);
        return Native.GetClipboardSequenceNumber();
    }

    static bool ReadyToPaste(uint seq, string text)
    {
        return seq != 0
            && Native.GetClipboardSequenceNumber() == seq
            && Clipboard.GetText() == text
            && Native.GetClipboardSequenceNumber() == seq;
    }

    async void Compat()
    {
        string text = payload;
        try
        {
            if (text.Length == 0)
                return;
            var target = host;
            Hint(Ui.T("在 ChatGPT 输入框上松开", "Release over the message box"));
            while (Native.Down(1))
            {
                if (Native.Down(27) || Native.GetForegroundWindow() != target)
                {
                    Hint(Ui.T("已取消", "Cancelled"));
                    return;
                }
                await Task.Delay(8);
            }
            Point p = Cursor.Position;
            if (!Valid(target, p))
            {
                Hint(Ui.T("已取消", "Cancelled"));
                return;
            }
            string before=await Task.Run(()=>Composer.Read(target,p));
            if (before==null || !Valid(target,p) || Bounds.Contains(p) ||
                Native.GetAncestor(Native.WindowFromPoint(p),2)!=target)
            {
                Hint(Ui.T("请先点入目标输入框，再拖出", "Focus the composer first, then drag"));
                return;
            }
            RestorePaste();
            var backup = new Scrap();
            uint seq = 0;
            try
            {
                if (!Valid(target,p) || backup.Changed || before!=Composer.Read(target,p))
                {
                    Hint(Ui.T("输入框已变动，保留中转", "Composer changed. Transfer kept."));
                    return;
                }
                seq = StagePaste(text);
                if (
                    !ReadyToPaste(seq, text)
                    || text != payload
                    || !Valid(target, p)
                    || Native.GetAncestor(Native.WindowFromPoint(p), 2) != target
                )
                {
                    Hint(Ui.T("粘贴已取消，请重试", "Paste cancelled. Try again."));
                    return;
                }
                SendKeys.SendWait("^v");
                pendingPaste = backup;
                pasteToken = seq;
                AfterPaste(backup, text.Length > 60000 ? 1100 : 650);
                bool verified=false;
                foreach(int pause in new[]{70,130,270,400})
                {
                    await Task.Delay(pause);
                    if(IsDisposed || Native.GetForegroundWindow()!=target || payload!=text) break;
                    if(Inserted(before,await Task.Run(()=>Composer.Read(target,p)),text))
                    { verified=true; break; }
                }
                if(verified) Consumed();
                else {Diagnostics.Retry();Hint(Ui.T("请核对输入框 · 中转已保留","Check the draft · Transfer kept"));}
            }
            finally
            {
                if (pendingPaste != backup)
                {
                    try
                    {
                        backup.Restore(seq);
                    }
                    finally
                    {
                        backup.Dispose();
                    }
                }
            }
        }
        catch
        {
            Hint(Ui.T("剪贴板忙，请重试", "Clipboard busy. Try again."));
        }
        finally
        {
            busy = false;
            pressed = Native.Down(1);
            if (payload.Length > 0)
                Reveal();
        }
    }

    void ShowPreview()
    {
        previewing = true;
        try
        {
            using (
                var dlg = new Form
                {
                    Text =
                        payload.Length > 0
                            ? (
                                link
                                    ? Ui.T("预览深度链接", "Preview deep link")
                                    : Ui.T("分享前检查 Markdown 正文", "Review Markdown before sharing")
                            )
                            : Ui.T("聊天中转 · 用法", "ChatRelay guide"),
                    StartPosition = FormStartPosition.CenterScreen,
                    Size = new Size(U(580), U(437)),
                    MinimumSize = new Size(370, 300),
                    Font = new Font(fonts, 10),
                    TopMost = true,
                    Icon = Icon,
                }
            )
            {
                preview = dlg;
                dlg.Shown += (s, e) => dlg.Activate();
                var editor = new TextBox
                {
                    Multiline = true,
                    ScrollBars = ScrollBars.Vertical,
                    AcceptsReturn = true,
                    WordWrap = true,
                    Dock = DockStyle.Fill,
                    MaxLength = 0,
                    ReadOnly = link || payload.Length == 0,
                };
                editor.Text =
                    payload.Length > 0
                        ? payload
                        : string.Join(
                            Environment.NewLine,
                            new[]
                            {
                                Ui.T(
                                    "1   从左侧拖到「自动链接」。本地聊天直接生成深度链接。",
                                    "1   Drop a sidebar chat on Auto link. Local chats use a deep link."
                                ),
                                "",
                                Ui.T(
                                    "2   云端聊天可拖入选中的正文，或选好文字后点「私密选文」。只有点「链接 60 秒」才会等待新复制的分享链接。",
                                    "2   Drop selected cloud text, or select it in the source window and click Selected text. Link · 60s is an optional share-link receiver."
                                ),
                                "",
                                Ui.T(
                                    "3   可先拖入 MD 再换号，也可以换号后开启允许的本机预览，搜索旧聊天再拖。点暂存架合并多条，拖到目标输入框后核对。",
                                    "3   Stage Markdown before switching accounts, or switch first and search allowed local history. Combine items on the shelf. Check the destination draft."
                                ),
                                "",
                                Ui.T(
                                    "链接不授予访问权。只中转有权分享的内容。拖动只填草稿，预览里的「发送」会真实提交给 Codex。",
                                    "Links do not grant access. Share only authorized material. Drags create drafts. Send in a preview submits to Codex."
                                ),
                            }
                        );
                editor.SelectionStart = 0;
                editor.SelectionLength = 0;
                var bar = new FlowLayoutPanel
                {
                    Dock = DockStyle.Bottom,
                    Height = U(48),
                    FlowDirection = FlowDirection.RightToLeft,
                    Padding = new Padding(3),
                };
                var save = new Button
                {
                    Text = payload.Length == 0 || link ? Ui.T("确定", "OK") : Ui.T("保留修改", "Save edits"),
                    DialogResult = DialogResult.OK,
                    AutoSize = true,
                };
                var compat = new CheckBox
                {
                    Text = Ui.T("兼容拖出（自动粘贴）", "Paste on drop"),
                    Checked = manualMode,
                    AutoSize = true,
                    Visible = payload.Length > 0,
                };
                bar.Controls.Add(save);
                bar.Controls.Add(compat);
                dlg.Controls.Add(editor);
                dlg.Controls.Add(bar);
                if (dlg.ShowDialog() == DialogResult.OK && payload.Length > 0)
                {
                    if (!link && editor.Text!=payload)
                    {
                        if(String.IsNullOrWhiteSpace(editor.Text)) Reset();
                        else try {StageDraft(RelayDraft.Snippet(rowTitle,editor.Text),staged);}
                        catch(InvalidOperationException ex){Hint(ex.Message);return;}
                    }
                    manualMode = compat.Checked;
                    Preferences.Set("PasteOnDrop",manualMode);
                    Hint(
                        payload.Length == 0
                            ? Ui.T("从左侧拖入一条聊天", "Drag a chat from the sidebar")
                            : shared!=null ? shared.Label : Ui.T("拖出", "Drag ") + FormatName(link)
                    );
                }
            }
        }
        finally
        {
            preview = null;
            previewing = false;
            Reveal();
        }
    }

    // Only the explicit installer finish action asks Windows to open the app.
    // Normal startup never changes the foreground application.
    internal static bool ClientAppId(string value)
    {
        return !String.IsNullOrEmpty(value)
            && System.Text.RegularExpressions.Regex.IsMatch(
                value,
                @"^OpenAI\.Codex_[a-z0-9]+!App\z",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase
            );
    }

    static void OpenClient()
    {
        if (Native.IsChat(Native.GetForegroundWindow()))
            return;
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic folder = shell.NameSpace("shell:AppsFolder");
            foreach (dynamic entry in folder.Items())
            {
                string id = entry.Path as string;
                if (!ClientAppId(id))
                    continue;
                string explorer = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                    "explorer.exe"
                );
                Process.Start(
                    new ProcessStartInfo(explorer, @"shell:AppsFolder\" + id) { UseShellExecute = true }
                );
                return;
            }
        }
        catch { }
        MessageBox.Show(
            Ui.T(
                "已启动 ChatRelay。请手动打开支持的 Windows 版 Codex 或 ChatGPT 客户端。",
                "ChatRelay is running. Open your supported Windows Codex or ChatGPT desktop client."
            ),
            "ChatRelay",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information
        );
    }

    [STAThread]
    static void Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool first;
        using (var one = new Mutex(true, @"Local\ChatRelay.SingleInstance.v1", out first))
        {
            bool launch = args.Length == 1 && args[0] == "--open-client";
            if (!first)
            {
                if (launch)
                    OpenClient();
                return;
            }
            using (var f = new Relay())
            {
                var h = f.Handle;
                if(args.Length==1) Upgrade.CleanRestart(args[0]);
                if (launch)
                    f.BeginInvoke((MethodInvoker)OpenClient);
                Application.Run();
            }
        }
    }
}
