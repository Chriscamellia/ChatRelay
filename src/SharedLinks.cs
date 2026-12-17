using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// An existing official share URL is an opaque capability. Never turn a
// conversation ID into a share ID or visit the destination to test access.
sealed class SharedLink
{
    internal readonly string Address;
    internal readonly bool Workspace;
    SharedLink(string address,bool restricted) { Address=address;Workspace=restricted; }
    public string Label
    {
        get { return Workspace?Ui.T("工作区链接","Workspace link"):Ui.T("公开链接","Public link"); }
    }
    public string Audience
    {
        get { return Workspace?Ui.T("仅限原工作区的授权成员","Eligible workspace members only"):
            Ui.T("持有此链接的人都可查看","Anyone with this link can view it"); }
    }
    public static SharedLink Parse(string text)
    {
        if(String.IsNullOrWhiteSpace(text) || text.Length>256) return null;
        // Check the raw shape before Uri could fold escaped separators or dot segments.
        var match=Regex.Match(text.Trim(),@"\Ahttps://chatgpt\.com/share/(e/)?([0-9a-fA-F-]{36})/?\z",
            RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(60));
        Guid id;
        if(!match.Success || !Guid.TryParseExact(match.Groups[2].Value,"D",out id) || id==Guid.Empty)
            return null;
        return new SharedLink(text.Trim().TrimEnd('/'),match.Groups[1].Success);
    }
}

// The owner explicitly opens this drop zone. It has no access to chat records,
// sends no network requests and cannot create or change sharing permissions.
sealed partial class ShareReceiver : Form
{
    readonly Func<SharedLink,bool> accept;
    readonly float scale;
    readonly bool dark;
    bool over,invalid;
    readonly Timer expiry=new Timer{Interval=120000};
    readonly Timer polling=new Timer{Interval=160};
    readonly ShareCapture capture=new ShareCapture();
    readonly System.Diagnostics.Stopwatch elapsed=System.Diagnostics.Stopwatch.StartNew();
    readonly Button toggle=new Button();
    internal bool Listening {get{return capture.Armed;}}
    bool timedOut;
    readonly Font titleFont,bodyFont;
    int D(int n) {return (int)Math.Round(n*scale);}

    public ShareReceiver(Func<SharedLink,bool> stage,bool useDark,bool replace)
    {
        accept=stage;
        dark=useDark;
        replacing=replace;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedToolWindow;
        StartPosition=FormStartPosition.Manual;
        Text=Ui.T("接收云端分享链接","Receive a shared link");
        ShowInTaskbar=false;
        AllowDrop=true;
        DoubleBuffered=true;
        TopMost=true;
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        scale=Math.Max(1,Native.GetDpiForWindow(Handle)/96f);
        ClientSize=new Size(D(350),D(230));
        Location=new Point(Math.Max(work.Left,work.Right-Width-D(20)),work.Top+D(65));
        BackColor=dark?Color.FromArgb(30,34,39):Color.FromArgb(246,250,250);
        ForeColor=dark?Color.WhiteSmoke:Color.FromArgb(27,42,47);
        titleFont=new Font(Ui.FontFamily,D(15),FontStyle.Bold,GraphicsUnit.Pixel);
        bodyFont=new Font(Ui.FontFamily,D(12),FontStyle.Regular,GraphicsUnit.Pixel);
        toggle.SetBounds(D(16),D(175),D(318),D(39));
        toggle.FlatStyle=FlatStyle.Flat;
        toggle.FlatAppearance.BorderSize=0;
        toggle.BackColor=Color.FromArgb(0,105,89);
        toggle.ForeColor=Color.White;
        toggle.Font=bodyFont;
        toggle.Cursor=Cursors.Hand;
        toggle.Click+=(s,e)=>
        {
            invalid=timedOut=false;
            if(capture.Armed) StopCapture();
            else
            {
                expiry.Stop();
                expiry.Start();
                capture.Start(elapsed);
                polling.Start();
            }
            UpdateToggle();
            Invalidate();
        };
        polling.Tick+=(s,e)=>
        {
            if(!Visible || Preferences.Privacy) { StopCapture();Close();return; }
            try
            {
                var result=capture.Poll(elapsed);
                if(result!=null)
                {
                    StopCapture();
                    if(!Receive(result.Address)) { invalid=true;Invalidate(); }
                    return;
                }
                UpdateToggle();
                if(!capture.Armed) { timedOut=true;StopCapture();Invalidate(); }
            }
            catch { StopCapture();invalid=true;Invalidate(); }
        };
        Controls.Add(toggle);
        UpdateToggle();
        expiry.Tick+=(s,e)=>Close();
        Shown+=(s,e)=>expiry.Start();
    }

    void UpdateToggle()
    {
        var seconds=capture.Remaining(elapsed.ElapsedMilliseconds);
        string text=seconds>0?Ui.T("取消接收","Stop listening")+"   ·   "+seconds+" s":
            Ui.T("接收 ChatGPT 新复制的分享链接 · 60 秒","Listen for a new ChatGPT share link · 60 s");
        if(toggle.Text!=text) toggle.Text=text;
    }
    void StopCapture()
    {
        polling.Stop();
        capture.Cancel();
        UpdateToggle();
    }
    readonly bool replacing;
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            capture.Cancel();
            polling.Dispose();
            expiry.Dispose();
            if(titleFont!=null) titleFont.Dispose();
            if(bodyFont!=null) bodyFont.Dispose();
        }
        base.Dispose(disposing);
    }
    internal static DragDropEffects Acceptable(DragEventArgs e)
    {
        if(e.Data==null || !e.Data.GetDataPresent(DataFormats.UnicodeText,false)) return DragDropEffects.None;
        return (e.AllowedEffect & DragDropEffects.Copy)!=0?DragDropEffects.Copy:
            (e.AllowedEffect & DragDropEffects.Link)!=0?DragDropEffects.Link:DragDropEffects.None;
    }
    protected override void OnDragEnter(DragEventArgs e)
    {
        try { e.Effect=Acceptable(e); }
        catch { e.Effect=DragDropEffects.None; }
        invalid=false;over=e.Effect!=DragDropEffects.None;Invalidate();
    }
    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effect=over?((e.AllowedEffect & DragDropEffects.Copy)!=0?DragDropEffects.Copy:
            e.AllowedEffect & DragDropEffects.Link):DragDropEffects.None;
    }
    protected override void OnDragLeave(EventArgs e)
    {
        over=false;
        Invalidate();
    }
    protected override void OnDragDrop(DragEventArgs e)
    {
        e.Effect=DragDropEffects.None;
        try
        {
            var allowed=Acceptable(e);
            if(allowed!=DragDropEffects.None)
            {
                string text=e.Data.GetData(DataFormats.UnicodeText,false) as string;
                if(Receive(text)) { e.Effect=allowed;return; }
            }
        }
        catch {}
        over=false;invalid=true;Invalidate();
    }
    bool Receive(string text)
    {
        var link=SharedLink.Parse(text);
        if(link==null || !accept(link)) return false;
        expiry.Stop();
        StopCapture();
        if(IsHandleCreated) BeginInvoke((MethodInvoker)(()=>Close()));
        return true;
    }
    static void Center(Graphics g,string text,Font font,Rectangle area,Color color)
    {
        using(var brush=new SolidBrush(color))
        using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            Trimming=StringTrimming.EllipsisCharacter})
            g.DrawString(text,font,brush,area,format);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Color ink=dark?Color.FromArgb(129,226,208):Color.FromArgb(0,105,89);
        Color fill=dark?Color.FromArgb(35,72,70):Color.FromArgb(220,244,238);
        if(over){fill=Color.FromArgb(0,110,96);ink=Color.White;}
        var box=new Rectangle(D(14),D(14),D(322),D(74));
        using(var path=new GraphicsPath())
        using(var brush=new SolidBrush(fill))
        {
            int d=D(30);
            path.AddArc(box.Left,box.Top,d,d,180,90);
            path.AddArc(box.Right-d,box.Top,d,d,270,90);
            path.AddArc(box.Right-d,box.Bottom-d,d,d,0,90);
            path.AddArc(box.Left,box.Bottom-d,d,d,90,90);
            path.CloseFigure();
            g.FillPath(brush,path);
        }
        Center(g,Ui.T("把已有的分享链接拖到这里","Drop an existing share link here"),
            titleFont,new Rectangle(D(16),D(20),D(318),D(30)),ink);
        Center(g,"https://chatgpt.com/share/…",bodyFont,
            new Rectangle(D(16),D(46),D(318),D(31)),ink);
        var note=capture.Armed?Ui.T("现在到 ChatGPT 的「分享」里点「复制链接」。","In ChatGPT, choose Share and copy the link now."):
            timedOut?Ui.T("接收已超时，未读取旧链接。","Time expired. Old links were ignored."):
            invalid?Ui.T("请使用 ChatGPT「分享」生成的完整链接。","Use the full link created by ChatGPT Share."):
            Ui.T("请先在原聊天确认分享范围。","Check the audience in the original chat first.");
        Center(g,note,bodyFont,new Rectangle(D(15),D(93),D(320),D(39)),
            invalid?(dark?Color.Salmon:Color.Firebrick):ForeColor);
        var footer=replacing?Ui.T("接收成功后将替换当前中转内容。","An accepted link replaces the staged item."):
            Ui.T("只接收链接，不会公开聊天。","This window cannot publish a chat.");
        Center(g,footer,bodyFont,new Rectangle(D(15),D(129),D(320),D(37)),ForeColor);
    }
}

partial class Relay
{
    SharedLink shared;
    ShareReceiver receiver;
    void CloseReceiver()
    {
        if(receiver!=null && !receiver.IsDisposed) receiver.Close();
        receiver=null;
    }
    void ShareMenu()
    {
        var command=new ToolStripMenuItem(Ui.T("接收云端分享链接","Receive a shared link"));
        command.Click+=(s,e)=>
        {
            if(busy || previewing || Preferences.Privacy) return;
            StopWaiting();
            CloseReceiver();
            receiver=new ShareReceiver(StageShared,TipCard.DarkMode(tips.Theme),payload.Length>0);
            receiver.Show();
        };
        menu.Opened+=(s,e)=>command.Enabled=!busy && !previewing && !Preferences.Privacy;
        menu.Items.Add(command);
    }
    bool StageShared(SharedLink linkValue)
    {
        if(linkValue==null || busy || previewing || picking || Preferences.Privacy || IsDisposed) return false;
        ClearItem();
        InstallShare(linkValue);
        Reveal();
        return true;
    }
    void InstallShare(SharedLink linkValue)
    {
        StopWaiting();
        shared=linkValue;
        payload=url=linkValue.Address;
        link=useLink.Checked=true;
        useMd.Checked=false;
        rowTitle=linkValue.Label;
        Hint(rowTitle);
        Diagnostics.Accepted();
    }
}
