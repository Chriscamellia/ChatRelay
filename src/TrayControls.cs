using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

partial class Relay
{
    ControlCenter controls;
#if RELAY_TESTS
    // A desktop lab must never wake the installed copy on the user's desktop.
    static readonly string ShowName=@"Local\MewRelay.Tests.Controls."+Guid.NewGuid().ToString("N");
#else
    const string ShowName=@"Local\MewRelay.ShowControls.v1";
#endif
    RegisteredWaitHandle listener;

    internal static bool WantsControls(string[] args)
    {
        return args.Length==0 || (args.Length==1 && args[0]=="--controls");
    }

    static EventWaitHandle ControlRequests()
    {
        try {return new EventWaitHandle(false,EventResetMode.AutoReset,ShowName);}
        catch(WaitHandleCannotBeOpenedException) {return null;}
        catch(UnauthorizedAccessException) {return null;}
    }
    static void RequestControls(EventWaitHandle channel)
    {
        if(channel!=null) channel.Set();
    }
    void Listen(EventWaitHandle channel)
    {
        if(channel==null) return;
        listener=ThreadPool.RegisterWaitForSingleObject(channel,(o,t)=>
        {
            try {if(!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)ShowControls);}
            catch(InvalidOperationException) {}
        },null,-1,false);
    }
    void SetupControls()
    {
        Text=T("MewRelay for Codex · 喵传","MewRelay for Codex");
        tips=new TipService(()=>busy || picking || previewing || moving || bgMenu || dropCandidate,()=>OpenHub(0));
        ConnectHub();
        CreateFeatures();
        menu=new ContextMenuStrip();
        menu.ShowImageMargin=true;
        menu.Opening+=(s,e)=>{bgMenu=true;FillMenu();e.Cancel=false;};
        menu.Closed+=(s,e)=>bgMenu=false;
        FillMenu();
#if !RELAY_TESTS
        SetKey(Preferences.Flag("QuickKey"));
        tray.ContextMenuStrip=menu;
#endif
        UpdateTrayTitle();
    }
    void DisposeControls()
    {
        if(listener!=null) listener.Unregister(null);
        if(controls!=null && !controls.IsDisposed) controls.Close();
    }
    void TrayClicked(object sender,MouseEventArgs e)
    {
        if(e.Button==MouseButtons.Left) ShowControls();
    }
    void ShowControls()
    {
        if(IsDisposed || Disposing || dismiss) return;
        if(controls==null || controls.IsDisposed) controls=new ControlCenter(this);
        else controls.RefreshState();
        ShowRequestedTool(controls);
    }

    // For explicit user actions only. A process started with SW_HIDE may
    // report Form.Visible even though Windows hid its first top-level form.
    // Check the HWND too, including on the initial request. Never use this
    // activation path for passive previews, the kitten or the relay strip.
    static void ShowRequestedTool(Form tool)
    {
        if(tool.IsDisposed || tool.Disposing) return;
        if(!tool.Visible) tool.Show();
        if(tool.IsDisposed || !tool.IsHandleCreated) return;
        if(tool.WindowState==FormWindowState.Minimized || Native.IsIconic(tool.Handle))
            tool.WindowState=FormWindowState.Normal;
        if(tool.WindowState==FormWindowState.Normal)
        {
            var title=Native.Rect(tool.Handle);
            title.Height=Math.Min(title.Height,SystemInformation.CaptionHeight);
            if(!Screen.AllScreens.Any(s=>Rectangle.Intersect(s.WorkingArea,title).Width>=80 &&
                Rectangle.Intersect(s.WorkingArea,title).Height>=Math.Min(12,title.Height)))
            {
                var work=Screen.FromPoint(Cursor.Position).WorkingArea;
                var size=new Size(Math.Min(tool.Width,work.Width),Math.Min(tool.Height,work.Height));
                tool.Bounds=new Rectangle(work.Left+(work.Width-size.Width)/2,
                    work.Top+(work.Height-size.Height)/2,size.Width,size.Height);
            }
        }
        if(!Native.IsWindowVisible(tool.Handle))
        {
            const uint showInPlace=0x0040 | 0x0010 | 0x0004 | 0x0002 | 0x0001;
            Native.SetWindowPos(tool.Handle,IntPtr.Zero,0,0,0,0,showInPlace);
        }
        tool.BringToFront();
        tool.Activate();
    }
    internal bool InvokeFeature(Feature f,int choice=-1)
    {
        if(Locked || !Features.All.Contains(f) || !f.Run(choice)) return false;
        if(!IsDisposed) FeaturesEdited();
        return true;
    }
    void FeaturesEdited()
    {
        UpdateTrayTitle();
        if(controls!=null && !controls.IsDisposed) controls.RefreshState();
    }
    void UpdateTrayTitle()
    {
        string label=T("左键管理台 · 右键快捷操作","Click for controls · Right-click for shortcuts");
        if(Preferences.Privacy) label=T("隐私模式已开启","Privacy mode on");
        else if(tips.Inbox.Count>0) label=T("消息中心","Inbox")+" ("+tips.Inbox.Count+")";
        tray.Text=Transcript.Abbreviate("MewRelay  ·  "+label,62);
    }
    void FillMenu()
    {
        menu.SuspendLayout();
        try
        {
            while(menu.Items.Count>0) menu.Items[0].Dispose();
            menu.Renderer=new TrayPalette(Dark);
            var show=Entry("center",T("功能管理台","Control center"),ShowControls);
            show.ShortcutKeyDisplayString=T("左键","Click");
            menu.Items.Add(new ToolStripSeparator());
            if(HasTransfer && !Features.Has("reveal") && !Preferences.Privacy) QuickEntry(Features["reveal"]);
            foreach(var f in Features.Pinned) QuickEntry(f);
            if(menu.Items.Count>2) menu.Items.Add(new ToolStripSeparator());
            QuickEntry(Features["privacy"]);
            Entry("quit",T("退出 MewRelay","Quit MewRelay"),Quit).Enabled=!Locked;
        }
        finally {menu.ResumeLayout();}
    }
    ToolStripMenuItem Entry(string id,string text,Action run)
    {
        var item=new ToolStripMenuItem(text.Replace("&","&&")){Name=id,
            Padding=new Padding(2,5,4,5),ForeColor=Dark?Color.WhiteSmoke:Color.FromArgb(28,42,49)};
        item.Click+=(s,e)=>run();
        menu.Items.Add(item);
        return item;
    }
    void QuickEntry(Feature f)
    {
        var entry=Entry(f.Id,f.Name,()=>InvokeFeature(f));
        string why=f.Disabled;
        entry.ToolTipText=why==""?f.Caption:why;
        entry.Enabled=why=="" && !Locked;
        if(f.Switch)
        {
            entry.Checked=f.Value==1;
            entry.ShortcutKeyDisplayString=why!=""?T("暂停","Paused"):
                entry.Checked?T("已开","On"):T("已关","Off");
        }
        else if(f.Id=="find" && hotkey) entry.ShortcutKeyDisplayString="Ctrl+Alt+Space";
        else if(f.Badge!="" && f.Badge!="0") entry.ShortcutKeyDisplayString=f.Badge;
    }
}

sealed class TrayPalette : ToolStripProfessionalRenderer
{
    readonly bool night;
    internal TrayPalette(bool dark):base(new MenuColors(dark)) {night=dark;RoundedEdges=false;}
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        if(!e.Item.Enabled) e.TextColor=night?Color.FromArgb(153,165,171):Color.FromArgb(107,119,124);
        else if(night) e.TextColor=Color.WhiteSmoke;
        base.OnRenderItemText(e);
    }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var g=e.Graphics;
        var bounds=e.ImageRectangle;
        var state=g.Save();
        g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using(var p=new Pen(!e.Item.Enabled?Color.Gray:night?Color.FromArgb(98,230,198):Color.FromArgb(0,122,101),
            Math.Max(2f,bounds.Width/7f)))
        {
            p.StartCap=p.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            g.DrawLines(p,new[]{new PointF(bounds.Left+.16f*bounds.Width,bounds.Top+.5f*bounds.Height),
                new PointF(bounds.Left+.4f*bounds.Width,bounds.Top+.73f*bounds.Height),
                new PointF(bounds.Left+.84f*bounds.Width,bounds.Top+.24f*bounds.Height)});
        }
        g.Restore(state);
    }
    sealed class MenuColors:ProfessionalColorTable
    {
        readonly Color panel,line,highlight;
        internal MenuColors(bool dark)
        {
            panel=dark?Color.FromArgb(33,39,45):Color.White;
            line=dark?Color.FromArgb(68,75,82):Color.FromArgb(223,229,234);
            highlight=dark?Color.FromArgb(38,77,71):Color.FromArgb(218,244,237);
        }
        public override Color ToolStripDropDownBackground {get{return panel;}}
        public override Color ImageMarginGradientBegin {get{return panel;}}
        public override Color ImageMarginGradientMiddle {get{return panel;}}
        public override Color ImageMarginGradientEnd {get{return panel;}}
        public override Color MenuItemSelected {get{return highlight;}}
        public override Color MenuItemBorder {get{return highlight;}}
        public override Color MenuBorder {get{return line;}}
        public override Color SeparatorDark {get{return line;}}
        public override Color SeparatorLight {get{return line;}}
    }
}
