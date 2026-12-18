using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

sealed partial class TipCard : Form
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    struct Blend
    {
        public byte op,
            flags,
            alpha,
            format;
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool UpdateLayeredWindow(
        IntPtr h,
        IntPtr dc,
        ref Point p,
        ref Size size,
        IntPtr src,
        ref Point zero,
        uint key,
        ref Blend blend,
        uint flags
    );

    [DllImport("gdi32.dll")]
    static extern IntPtr CreateCompatibleDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern bool DeleteDC(IntPtr dc);

    [DllImport("gdi32.dll")]
    static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr obj);

    BubbleInfo info;
    float k = 1,
        tip;
    int lines;
    bool dark;

    public static bool DarkMode(string mode)
    {
        if (mode == "dark" || mode == "light")
            return mode == "dark";
        try
        {
            return Convert.ToInt32(
                    Registry.GetValue(
                        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                        "AppsUseLightTheme",
                        1
                    )
                ) == 0;
        }
        catch
        {
            return false;
        }
    }

    protected override bool ShowWithoutActivation
    {
        get { return !Editing; }
    }
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= Editing?0x80:0x080800a0;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84)
        {
            m.Result = new IntPtr(Interactive ? 1 : -1);
            return;
        }
        if (Interactive && (m.Msg == 0x20A || m.Msg == 0x20E))
        {
            if (m.Msg == 0x20A)
                Wheel(unchecked((short)(m.WParam.ToInt64() >> 16)));
            m.Result = IntPtr.Zero;
            return;
        }
        if (m.Msg == 0x21 && !Editing)
        {
            m.Result = new IntPtr(3);
            return;
        }
        base.WndProc(ref m);
    }

    public TipCard()
    {
        DoubleBuffered=true;
        Text = Ui.T("聊天来信", "MewRelay Preview");
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        ShowInTaskbar = false;
        TopMost = true;
    }

    static GraphicsPath Box(float x, float y, float w, float h, float r, float point = 0)
    {
        var path = new GraphicsPath();
        float d = r * 2;
        path.AddArc(x, y, d, d, 180, 90);
        path.AddArc(x + w - d, y, d, d, 270, 90);
        path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
        path.AddArc(x, y + h - d, d, d, 90, 90);
        if (point > 0)
        {
            float cy = Math.Max(y + r + 11, Math.Min(point, y + h - r - 11));
            path.AddBezier(x, cy + 11, x, cy + 7, x - 6, cy + 4, x - 10, cy + 1.5f);
            path.AddBezier(x - 10, cy + 1.5f, x - 11.5f, cy + .7f, x - 11.5f, cy - .7f, x - 10, cy - 1.5f);
            path.AddBezier(x - 10, cy - 1.5f, x - 6, cy - 4, x, cy - 7, x, cy - 11);
        }
        path.CloseFigure();
        return path;
    }

    public void PointAt(int fromTop)
    {
        tip = fromTop / k - 13;
    }

    static Font FontFor(float size, bool bold)
    {
        return new Font(Ui.FontFamily, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
    }

    static void Print(
        Graphics g,
        string text,
        Color c,
        float size,
        bool bold,
        float x,
        float y,
        float width,
        float h,
        bool wrap = false,
        bool right = false,
        bool center = false
    )
    {
        using (var f = FontFor(size, bold))
        using (var brush = new SolidBrush(c))
        using (
            var format = new StringFormat
            {
                Trimming = StringTrimming.EllipsisCharacter,
                Alignment = center ? StringAlignment.Center : right ? StringAlignment.Far : StringAlignment.Near,
                LineAlignment = wrap ? StringAlignment.Near : StringAlignment.Center,
                FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap,
            }
        )
        {
            g.DrawString(text, f, brush, new RectangleF(x, y, width, h), format);
        }
    }

    public void Prepare(BubbleInfo value, float scale, bool useDark, int maxHeight = 0)
    {
        info = value;
        k = scale;
        dark = useDark;
        tip = 0;
        SetupMini(maxHeight);
        if (Interactive)
            return;
        using (var b = new Bitmap(2, 2))
        using (var g = Graphics.FromImage(b))
        using (var f = FontFor(15, false))
        {
            lines = Math.Min(
                8,
                Math.Max(1, (int)Math.Ceiling(g.MeasureString(info.Text, f, 318).Height / 21.5))
            );
        }
        int h = 79 + lines * 23 + (info.Detail.Length > 0 ? 52 : 0);
        Size = new Size((int)(388 * k), (int)((h + 34) * k));
    }

    public Bitmap Render()
    {
        var bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(k, k);
            g.TranslateTransform(16, 13);
            float h = Height / k - 34;
            float w = Interactive ? PanelWidth : 356;
            Color ink = dark ? Color.FromArgb(250, 250, 252) : Color.FromArgb(24, 24, 27);
            Color muted = dark ? Color.FromArgb(190, 190, 196) : Color.FromArgb(97, 97, 103);
            for (int i = 15; i >= 1; i--)
            {
                using (var shadow = Box(-i, 4 - i, w + i * 2, h + 2 * i, 22 + i))
                using (
                    var fill = new SolidBrush(
                        Color.FromArgb(
                            (dark ? 2 : 1) + (int)((dark ? 14 : 7) * Math.Pow((16 - i) / 15.0, 2)),
                            0,
                            0,
                            0
                        )
                    )
                )
                    g.FillPath(fill, shadow);
            }
            using (var b = Box(.5f, .5f, w - 1, h - 1, 22, tip))
            using (
                var fill = new LinearGradientBrush(
                    new RectangleF(0, 0, w, h),
                    dark ? Color.FromArgb(248, 42, 48, 53) : Color.FromArgb(250, 255, 255, 255),
                    dark ? Color.FromArgb(245, 22, 25, 29) : Color.FromArgb(246, 244, 248, 251),
                    85f
                )
            )
            using (
                var pen = new Pen(dark ? Color.FromArgb(58, 255, 255, 255) : Color.FromArgb(30, 0, 0, 0), .8f)
            )
            {
                g.FillPath(fill, b);
                g.DrawPath(pen, b);
            }
            if(ListAction!=null && Interactive) DrawListBack(g,ink);
            else Brand.Draw(g, 17, 15, 36, k);
            if (info.Alert)
            {
                using (var badge = new SolidBrush(ink))
                using (var cut = new SolidBrush(dark ? Color.FromArgb(33, 33, 35) : Color.White))
                {
                    g.FillEllipse(cut, 38, 12, 18, 18);
                    g.FillEllipse(badge, 39.5f, 13.5f, 15, 15);
                    g.FillRectangle(cut, 46, 16.5f, 2, 5.5f);
                    g.FillEllipse(cut, 45.9f, 23.5f, 2.2f, 2.2f);
                }
            }
            if (ShowingScene)
            {
                DrawScene(g, ink, muted, dark ? Color.FromArgb(57, 57, 60) : Color.FromArgb(237, 237, 241));
                return bmp;
            }
            if (Interactive)
            {
                DrawMini(g, h, ink, muted);
                return bmp;
            }
            Print(g, info.Title, ink, 14.3f, true, 61, 11, 199, 24);
            Print(g, info.State, info.Alert ? ink : muted, 12, info.Alert, 260, 12, 79, 22, false, true);
            Print(g, info.Source, muted, 11.7f, false, 61, 32, 277, 21);
            float y = 62;
            if (info.Detail != "")
            {
                Print(g, info.Detail, muted, 13, false, 17, y, 322, 40, true);
                using (var pen = new Pen(Color.FromArgb(45, muted), .7f))
                    g.DrawLine(pen, 19, y + 42, 336, y + 42);
                y += 52;
            }
            Print(g, info.Text, ink, 15, false, 17, y, 322, lines * 23 + 3, true);
        }
        return bmp;
    }

    public void Present(Point loc)
    {
        if(Editing)
        {
            if(!Visible) Show();
            if(Location!=loc) Location=loc;
            Invalidate();
            return;
        }
        using (var bmp = Render()) PresentLayer(this,bmp,loc,true);
        // UpdateLayeredWindow may not send WM_WINDOWPOSCHANGED on a move.
        if(Pinned && Location!=loc) UpdateBounds();
    }

    // Per-pixel alpha on a non-activating window. Only the bitmap changes
    // during animation. Avoid reordering other topmost apps on each frame.
    internal static void PresentLayer(Form target,Bitmap bmp,Point loc,bool raise)
    {
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero), bitmap=IntPtr.Zero, old=IntPtr.Zero;
        try
        {
            bitmap=bmp.GetHbitmap(Color.FromArgb(0));
            old=SelectObject(dc,bitmap);
            Point zero=Point.Empty;
            Size dim=bmp.Size;
            var blend=new Blend {alpha=255,format=1};
            if(!UpdateLayeredWindow(target.Handle,IntPtr.Zero,ref loc,ref dim,dc,ref zero,0,ref blend,2))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            if(!target.Visible)
            {
                target.Show();
                raise=true;
            }
            if(raise) Native.SetWindowPos(target.Handle,new IntPtr(-1),loc.X,loc.Y,dim.Width,dim.Height,0x0050);
        }
        finally
        {
            if(old!=IntPtr.Zero) SelectObject(dc,old);
            if(bitmap!=IntPtr.Zero) DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    public void RefreshTheme(bool next)
    {
        if (Visible && info != null && dark != next)
        {
            dark = next;
            if(Editing) LayoutComposer();
            Present(Location);
        }
    }

    public void Dismiss()
    {
        if (Visible)
            Hide();
        info = null;
        ClearMini();
    }
}

static class TipVision
{
    public sealed class Line
    {
        public string Text;
        public int X,
            Y,
            Right;
    }

    public static async Task<List<Line>> Read(Bitmap bmp)
    {
        var result = new List<Line>();
        var engine = OcrEngine.TryCreateFromUserProfileLanguages();
        if (engine == null)
            return result;
        var bits = bmp.LockBits(
            new Rectangle(0, 0, bmp.Width, bmp.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb
        );
        byte[] pixels = new byte[bits.Stride * bits.Height];
        try
        {
            Marshal.Copy(bits.Scan0, pixels, 0, pixels.Length);
        }
        finally
        {
            bmp.UnlockBits(bits);
        }
        using (var writer = new Windows.Storage.Streams.DataWriter())
        {
            writer.WriteBytes(pixels);
            using (
                var img = SoftwareBitmap.CreateCopyFromBuffer(
                    writer.DetachBuffer(),
                    BitmapPixelFormat.Bgra8,
                    bmp.Width,
                    bmp.Height,
                    BitmapAlphaMode.Ignore
                )
            )
            {
                var op = engine.RecognizeAsync(img);
                int count = 0;
                while (op.Status == Windows.Foundation.AsyncStatus.Started)
                {
                    if (++count > 130)
                    {
                        op.Cancel();
                        return result;
                    }
                    await Task.Delay(12);
                }
                foreach (var l in op.GetResults().Lines)
                {
                    if (l.Words.Count == 0)
                        continue;
                    var rect = l.Words[0].BoundingRect;
                    string line = Regex.Replace(l.Text, @"(?<=[\u3400-\u9fff])\s+(?=[\u3400-\u9fff])", "");
                    var last = l.Words[l.Words.Count - 1].BoundingRect;
                    result.Add(
                        new Line
                        {
                            Text = line.Trim(),
                            X = (int)rect.X,
                            Y = (int)(rect.Y + rect.Height / 2),
                            Right = (int)(last.X + last.Width),
                        }
                    );
                }
            }
        }
        return result;
    }

    public static string FindRequest(IEnumerable<string> lines, out string state)
    {
        state = "";
        string[] clean = lines.Select(s => Regex.Replace(s, @"\s+", "")).Where(s => s.Length > 1).ToArray();
        var all = String.Join(" ", clean);
        bool controls = Regex.IsMatch(
            all,
            @"允许一次|仅允许这一次|仅此一次|本次对话允许|允许此对话|始终允许|允许本次对话|仅这一次|本次允许|allowonce|alwaysallow|allowthisconversation|yes,proceed",
            RegexOptions.IgnoreCase
        );
        bool need = Regex.IsMatch(
            all,
            @"等待批准|等待审批|等待确认|等待授权|等待你批准|需要你确认|等待你确认|awaitingapproval|approvalrequired",
            RegexOptions.IgnoreCase
        );
        bool asks = Regex.IsMatch(
            all,
            @"等待你回复|需要你回复|等待你的回复|需要你回答|需要输入|needsinput|inputrequired|waitingforyourinput|selectanoption|waitingforinput",
            RegexOptions.IgnoreCase
        );
        bool mouse = Regex.IsMatch(
            all,
            @"键鼠|键盘.{0,8}鼠标|鼠标.{0,8}键盘|允许.{0,12}操作电脑|控制你的电脑|控制此电脑|control(your|the)computer|mouseandkeyboard",
            RegexOptions.IgnoreCase
        );
        bool pair =
            Regex.IsMatch(all, "拒绝|不允许|不批准|拒絕|decline|deny|don.tallow", RegexOptions.IgnoreCase)
            && Regex.IsMatch(all, "允许|同意|批准|allow|approve", RegexOptions.IgnoreCase);
        bool reply = Regex.IsMatch(
            all,
            "提交答案|提交回复|回答问题|submitanswer|sendanswer|跳过此问题",
            RegexOptions.IgnoreCase
        );
        if (controls && !pair && !need && !asks && !mouse &&
            !lines.Any(l=>Regex.IsMatch(l.Trim(),@"^(?:允许一次|始终允许|allow once|always allow|yes, proceed)$", RegexOptions.IgnoreCase)))
            controls=false;
        if (!controls && !need && !asks && !reply && !pair)
            return "";
        var q = lines
            .Select(s => s.Trim())
            .LastOrDefault(s => s.Length >= 5 && s.Length <= 200 && Regex.IsMatch(s, @"[？?]$"));
        if (!controls && !pair && !reply && q == null)
            return "";
        if (!controls && !pair && !need && !asks && !mouse && q == null)
            return "";
        state =
            mouse ? Ui.T("键鼠请求", "Input control")
            : (controls || pair || need) ? Ui.T("权限确认", "Permission")
            : Ui.T("等你回复", "Your turn");
        if (q != null)
            return BubbleInfo.Clean(q, 150);
        if (mouse)
            return Ui.T(
                "我需要你确认是否允许操作键盘或鼠标。请打开原对话核对。",
                "Open the chat to review a request to control your mouse or keyboard."
            );
        if (state == Ui.T("权限确认", "Permission"))
            return Ui.T(
                "我有一项操作在等你确认，请打开原对话查看。",
                "Open the chat to review a pending action."
            );
        return Ui.T("我在等你回复，请打开原对话查看问题。", "Open the chat to see the question.");
    }
}
