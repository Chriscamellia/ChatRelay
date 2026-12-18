using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// PrintWindow reads only the verified ChatGPT window, without the preview itself
// or windows covering it. Never copy the surrounding desktop for a mirror frame.
sealed class SceneSource
{
    [DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);

    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr hwnd);

    [DllImport("user32.dll")]
    static extern bool IsHungAppWindow(IntPtr hwnd);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, StringBuilder buf, int n);

    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int key, out int value, int size);

    delegate bool Visit(IntPtr w, IntPtr arg);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(Visit call, IntPtr arg);

    public readonly IntPtr Handle;
    readonly string title,
        owner;
    readonly int pid;
    string previous = "";
    int edge;
    static readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);

    public SceneSource(IntPtr w, BubbleInfo msg)
    {
        Handle = w;
        pid = Native.Pid(w);
        owner = msg.OwnerKey;
        title = ChatData.Normalize(msg.SceneTitle.Length > 0 ? msg.SceneTitle : msg.Title);
    }

    public static bool IsAppWindow(IntPtr w, int id)
    {
        if (w == IntPtr.Zero || Native.Pid(w) != id || !IsWindowVisible(w))
            return false;
        var cls = new StringBuilder(90);
        GetClassName(w, cls, cls.Capacity);
        if (cls.ToString() != "Chrome_WidgetWin_1")
            return false;
        var rect = Native.Rect(w);
        if (rect.Width < 380 || rect.Height < 310)
            return false;
        int cloaked;
        return (DwmGetWindowAttribute(w, 14, out cloaked, 4) != 0 || cloaked == 0) && Native.IsChat(w);
    }

    public static List<IntPtr> Windows(IntPtr host)
    {
        int id = Native.Pid(host);
        var handles = new List<IntPtr>();
        if (id != 0)
            EnumWindows(
                (w, arg) =>
                {
                    if (IsAppWindow(w, id))
                        handles.Add(w);
                    return true;
                },
                IntPtr.Zero
            );
        if (handles.Remove(host))
            handles.Insert(0, host);
        return handles;
    }

    public bool Ready()
    {
        return pid != 0 && !Native.IsIconic(Handle) && IsAppWindow(Handle, pid) && !IsHungAppWindow(Handle);
    }

    static string Stamp(Bitmap b)
    {
        var bits = b.LockBits(
            new Rectangle(Point.Empty, b.Size),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppRgb
        );
        try
        {
            var bytes = new byte[bits.Stride * b.Height];
            Marshal.Copy(bits.Scan0, bytes, 0, bytes.Length);
            using (var sha = SHA256.Create())
                return b.Width + "-" + b.Height + "-" + Convert.ToBase64String(sha.ComputeHash(bytes));
        }
        finally
        {
            b.UnlockBits(bits);
        }
    }

    static Bitmap Capture(IntPtr w, Size size)
    {
        var bmp = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppRgb);
        try
        {
            using (var g = Graphics.FromImage(bmp))
            {
                var dc = g.GetHdc();
                try
                {
                    if (!PrintWindow(w, dc, 2))
                        throw new InvalidOperationException(Ui.T("窗口暂时无法读取", "Window unavailable"));
                }
                finally
                {
                    g.ReleaseHdc(dc);
                }
            }
            return bmp;
        }
        catch
        {
            bmp.Dispose();
            throw;
        }
    }

    async Task<int> Header(Bitmap screen, float dpi)
    {
        var box = new Rectangle(
            0,
            (int)(39 * dpi),
            Math.Min(screen.Width, (int)(1160 * dpi)),
            (int)(40 * dpi)
        );
        using (var band = screen.Clone(box, PixelFormat.Format32bppRgb))
        {
            string hash = Stamp(band);
            if (hash == previous)
                return edge;
            foreach (int z in new[] { 1, 2 })
            {
                using (var argb = new Bitmap(band, band.Width * z, band.Height * z))
                {
                    var words = await TipVision.Read(argb).ConfigureAwait(false);
                    foreach (var line in words)
                    {
                        if (Math.Abs(line.Y - argb.Height / 2) > 16 * dpi * z)
                            continue;
                        string name = ChatData.Normalize(line.Text);
                        if (name != title || name.Length == 0)
                            continue;
                        float x = line.X / (dpi * z);
                        if (x < 115 && (name == "codex" || name == "chatgpt"))
                            continue;
                        if (x > 600 || x > 95 && x < 155)
                            continue;
                        int left = Math.Max(0, (int)Math.Round(line.X / (double)z - 20 * dpi));
                        if (screen.Width - left < 250 * dpi)
                            continue;
                        edge = left;
                        previous = hash;
                        return edge;
                    }
                }
            }
        }
        return -1;
    }

    public async Task<Bitmap> Read(CancellationToken cancel)
    {
        if (!await gate.WaitAsync(800, cancel).ConfigureAwait(false))
            return null;
        try
        {
            return await Task.Run(
                    async () =>
                    {
                        if (
                            cancel.IsCancellationRequested
                            || !Ready()
                            || owner.Length != 64
                            || owner != ChatData.Owner()
                        )
                            return null;
                        Size size = Native.Rect(Handle).Size;
                        if (
                            size.Width > 8192
                            || size.Height > 8192
                            || (long)size.Width * size.Height > 18000000L
                        )
                            return null;
                        float scale = Math.Max(1f, Native.GetDpiForWindow(Handle) / 96f);
                        using (var frame = Capture(Handle, size))
                        {
                            if (cancel.IsCancellationRequested || !Ready())
                                return null;
                            int x = await Header(frame, scale).ConfigureAwait(false);
                            if (
                                x < 0
                                || cancel.IsCancellationRequested
                                || Native.Rect(Handle).Size != size
                                || owner != ChatData.Owner()
                            )
                                return null;
                            int top = (int)(36 * scale);
                            if (size.Height - top < 150)
                                return null;
                            return frame.Clone(
                                Rectangle.FromLTRB(x, top, size.Width - 1, size.Height - 1),
                                PixelFormat.Format32bppRgb
                            );
                        }
                    },
                    cancel
                )
                .ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }
}

sealed partial class TipCard
{
    CancellationTokenSource probe;
    public bool ShowingScene
    {
        get { return frame != null; }
    }
    public bool MovingScene
    {
        get { return draggingScene; }
    }
    SceneSource source;
    CancellationTokenSource feed;
    Bitmap frame;
    Size recordSize;
    Point recordPoint;
    float recordTip;
    float factor = 1,
        panX = .5f,
        panY = .5f;
    float PanelWidth
    {
        get { return ShowingScene ? Width / k - 32 : MiniWidth; }
    }
    bool capturing,
        draggingScene;
    Point dragLast;
    long dueFrame,
        received;
    DateTime capturedAt;
    long returnUntil;
    public bool Returning
    {
        get { return Visible && clock.ElapsedMilliseconds < returnUntil; }
    }

    void CancelProbe()
    {
        var request = probe;
        probe = null;
        if (request != null)
            request.Cancel();
    }

    // Automatic mode is opt-in. No commands or navigation are sent to the source.
    public async void TryScene(IntPtr host, Rectangle area, int y, Func<bool> valid)
    {
        if (!Interactive || ShowingScene || info.SharedTitle || info.ChatId == "" || !Visible || !valid())
            return;
        CancelProbe();
        var request = new CancellationTokenSource();
        probe = request;
        var message = info;
        var anchor = Location;
        var token = request.Token;
        Bitmap found = null;
        try
        {
            await Task.Delay(155, token);
            if (probe != request || !Visible || !valid())
                return;
            var windows = SceneSource.Windows(host);
            foreach (var handle in windows)
            {
                if (probe != request || !Visible || !valid())
                    return;
                var camera = new SceneSource(handle, message);
                if (!camera.Ready())
                    continue;
                found = await camera.Read(token);
                if (found == null)
                    continue;
                if (
                    probe != request
                    || IsDisposed
                    || !Visible
                    || !valid()
                    || message != info
                    || !camera.Ready()
                )
                    return;
                SetScene(camera, found, area, y, anchor);
                found = null;
                return;
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            if (!IsDisposed && ShowingScene)
                BackToHistory();
        }
        finally
        {
            if (probe == request)
                probe = null;
            request.Dispose();
            if (found != null)
                found.Dispose();
        }
    }

    void SetScene(SceneSource stream, Bitmap bitmap, Rectangle area, int y, Point initial)
    {
        recordSize = Size;
        recordPoint = initial;
        recordTip = tip;
        source = stream;
        frame = bitmap;
        capturing = false;
        feed = new CancellationTokenSource();
        factor = 1;
        panX = panY = .5f;
        int w = Math.Max(Width, Math.Min((int)(619 * k), area.Right - initial.X - 6));
        int h = Math.Max(Height, Math.Min((int)(711 * k), area.Height - 12));
        int top = Math.Max(area.Top + 4, Math.Min(area.Bottom - h - 4, initial.Y - (h - Height) / 2));
        Size = new Size(w, h);
        PointAt(y - top);
        capturedAt = DateTime.Now;
        received = clock.ElapsedMilliseconds;
        dueFrame = received + 220;
        Present(new Point(initial.X, top));
    }

    void ClearScene()
    {
        CancelProbe();
        if (feed != null)
        {
            feed.Cancel();
            feed.Dispose();
            feed = null;
        }
        if (frame != null)
        {
            frame.Dispose();
            frame = null;
        }
        if (draggingScene)
        {
            draggingScene = false;
            Capture = false;
        }
        capturing = false;
        source = null;
        returnUntil = 0;
    }

    void BackToHistory()
    {
        if (!ShowingScene)
            return;
        ClearScene();
        Size = recordSize;
        tip = recordTip;
        nextRead = 0;
        returnUntil = clock.ElapsedMilliseconds + 1100;
        if (Visible)
            Present(recordPoint);
    }

    async void RefreshScene()
    {
        if (!Visible || !ShowingScene)
            return;
        long now = clock.ElapsedMilliseconds;
        if (now - received > 2300)
        {
            BackToHistory();
            return;
        }
        if (capturing || now < dueFrame)
            return;
        var batch = feed;
        var camera = source;
        capturing = true;
        dueFrame = now + 245;
        Bitmap next = null;
        try
        {
            if (!camera.Ready())
            {
                BackToHistory();
                return;
            }
            next = await camera.Read(batch.Token);
            if (feed != batch || !Visible || IsDisposed)
                return;
            if (next == null)
            {
                BackToHistory();
                return;
            }
            var old = frame;
            frame = next;
            next = null;
            old.Dispose();
            capturedAt = DateTime.Now;
            received = clock.ElapsedMilliseconds;
            Present(Location);
        }
        catch
        {
            if (feed == batch && Visible && !IsDisposed)
                BackToHistory();
        }
        finally
        {
            if (next != null)
                next.Dispose();
            if (feed == batch)
                capturing = false;
        }
    }

    void ModeBar(Graphics g, Color ink, Color muted, Color soft, string title, string status)
    {
        float x = PanelWidth - 105;
        Print(g, title, ink, 15, true, 61, 11, x - 66, 24);
        Print(g, status, muted, 11.6f, false, 61, 33, x - 65, 20);
        using (var track = Box(x, 17, 88, 32, 16))
        using (var fill = new SolidBrush(soft))
            g.FillPath(fill, track);
        Print(g, Ui.T("返回记录", "History"), ink, 12, true, x + 18, 19, 66, 27);
    }

    RectangleF PreviewRect
    {
        get { return new RectangleF(14, TopBar, PanelWidth - 28, Height / k - 34 - TopBar - 43); }
    }

    RectangleF ImageRect()
    {
        var box = PreviewRect;
        float fit = Math.Min(box.Width / frame.Width, box.Height / frame.Height);
        float w = frame.Width * fit * factor,
            h = frame.Height * fit * factor;
        float left = w <= box.Width ? box.X + (box.Width - w) / 2 : box.X - (w - box.Width) * panX;
        float top = h <= box.Height ? box.Y + (box.Height - h) / 2 : box.Y - (h - box.Height) * panY;
        return new RectangleF(left, top, w, h);
    }

    void DrawScene(Graphics g, Color ink, Color muted, Color soft)
    {
        var target = PreviewRect;
        ModeBar(
            g,
            ink,
            muted,
            soft,
            info.Title,
            Ui.T("只读实景   ·   ", "Live view   ·   ")
                + capturedAt.ToString("HH:mm:ss")
                + Ui.T(" 采集", " captured")
        );
        using (var clip = Box(target.X, target.Y, target.Width, target.Height, 12))
        {
            var save = g.Save();
            g.SetClip(clip);
            using (
                var fill = new SolidBrush(dark ? Color.FromArgb(15, 15, 17) : Color.FromArgb(240, 240, 243))
            )
                g.FillPath(fill, clip);
            var dest = ImageRect();
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(frame, dest, new RectangleF(0, 0, frame.Width, frame.Height), GraphicsUnit.Pixel);
            g.Restore(save);
            using (var pen = new Pen(Color.FromArgb(48, muted), .8f))
                g.DrawPath(pen, clip);
        }
        float fy = target.Bottom + 7;
        Print(
            g,
            Ui.T("滚轮缩放  ·  按住拖动", "Wheel zoom  ·  Drag to pan"),
            muted,
            11.5f,
            false,
            19,
            fy,
            158,
            27
        );
        float right = PanelWidth;
        Print(g, (factor * 100).ToString("0") + "%", ink, 12, true, right - 226, fy, 55, 27, false, true);
        using (var brush = new SolidBrush(soft))
        using (var a = Box(right - 156, fy, 62, 27, 13))
        using (var b = Box(right - 87, fy, 70, 27, 13))
        {
            g.FillPath(brush, a);
            g.FillPath(brush, b);
        }
        Print(g, Ui.T("全页", "Fit"), ink, 12, true, right - 139, fy, 43, 27);
        Print(g, Ui.T("看底部", "Bottom"), ink, 12, true, right - 72, fy, 55, 27);
    }

    PointF Logical(Point p)
    {
        return new PointF(p.X / k - 16, p.Y / k - 13);
    }

    static float Unit(float v)
    {
        return Math.Max(0, Math.Min(1, v));
    }

    void SceneZoom(int delta)
    {
        var box = PreviewRect;
        var old = ImageRect();
        var p = Logical(PointToClient(Cursor.Position));
        if (!box.Contains(p))
            p = new PointF(box.X + box.Width / 2, box.Y + box.Height / 2);
        float px = Unit((p.X - old.X) / old.Width),
            py = Unit((p.Y - old.Y) / old.Height);
        factor = Math.Max(1, Math.Min(4, factor * (float)Math.Pow(1.18, delta / 120.0)));
        var r = ImageRect();
        panX = r.Width <= box.Width ? .5f : Unit((px * r.Width - (p.X - box.X)) / (r.Width - box.Width));
        panY = r.Height <= box.Height ? .5f : Unit((py * r.Height - (p.Y - box.Y)) / (r.Height - box.Height));
        Present(Location);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(StartPinMove(e)) return;
        PickDown(e);
        if (
            ShowingScene
            && e.Button == MouseButtons.Left
            && factor > 1
            && PreviewRect.Contains(Logical(e.Location))
        )
        {
            dragLast = e.Location;
            draggingScene = true;
            Capture = true;
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        candidate=null;
        if(e.Button==MouseButtons.Left) StopPin();
        if (draggingScene)
        {
            draggingScene = false;
            Capture = false;
        }
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        if (!Capture)
            draggingScene = false;
        base.OnMouseCaptureChanged(e);
    }

    void MoveScene(Point p)
    {
        var r = ImageRect();
        var box = PreviewRect;
        if (r.Width > box.Width)
            panX = Unit(panX - (p.X - dragLast.X) / k / (r.Width - box.Width));
        if (r.Height > box.Height)
            panY = Unit(panY - (p.Y - dragLast.Y) / k / (r.Height - box.Height));
        dragLast = p;
        Present(Location);
    }

    int SceneTarget(Point p)
    {
        var at = Logical(p);
        float right = PanelWidth;
        if (!ShowingScene)
            return 0;
        if (at.Y >= 15 && at.Y <= 52 && at.X >= right - 105 && at.X <= right - 16)
            return 4;
        if (ShowingScene && at.Y > PreviewRect.Bottom && at.Y < PreviewRect.Bottom + 40)
        {
            if (at.X >= right - 156 && at.X <= right - 94)
                return 6;
            if (at.X >= right - 87 && at.X <= right - 17)
                return 7;
        }
        return 0;
    }

    void SceneAction(int target)
    {
        if (target == 4)
        {
            BackToHistory();
            return;
        }
        if (ShowingScene && (target == 6 || target == 7))
        {
            factor = target == 6 ? 1 : 1.65f;
            panX = .5f;
            panY = target == 6 ? .5f : 1;
            Present(Location);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopPin();
            CloseComposer();
            if(tracking!=null) {tracking.Dispose();tracking=null;}
            ClearScene();
        }
        base.Dispose(disposing);
    }
}
