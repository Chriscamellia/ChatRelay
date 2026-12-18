using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// A normal resizable window. The relay strip and the kitten retain their
// independent no-activate windows. No keyboard hook or chat query is needed here.
sealed partial class ControlCenter : Form
{
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr window,int message,IntPtr param,string text);
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr w,int attribute,ref int value,int size);

    sealed class SmoothPanel:Panel
    {
        internal SmoothPanel() {DoubleBuffered=true;}
    }
    readonly Relay app;
    readonly DeskArt kittens=new DeskArt();
    readonly Panel pane=new SmoothPanel();
    readonly HintBox query=new HintBox {Name="feature-search",BorderStyle=BorderStyle.None,MaxLength=96,TabIndex=0};
    readonly Timer sync=new Timer{Interval=650};
    readonly List<Control> chrome=new List<Control>();
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly ToolTip helper=new ToolTip {InitialDelay=460,ReshowDelay=160,AutoPopDelay=7500};
    Section page=Section.Home;
    FeatureSet model;
    bool night,high,ready,drawing;
    float scale;
    readonly Bitmap textMetrics=new Bitmap(1,1);
    int rail,margin,top,column,y,slot,contentWidth;
    string signature="",heading="",message="";
    Rectangle search;
    Color ink,muted,paper,card,side,accent,tint,line,hover,warn;
    BoardButton clear;
    ContextMenuStrip popup;
    internal int D(float px) {return (int)Math.Round(px*scale);}
    static string T(string zh,string en) {return Ui.T(zh,en);}
    bool Searching {get{return query.Text.Trim().Length>0;}}
    internal ControlCenter(Relay owner,float targetScale=0)
    {
        app=owner;
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;
        KeyPreview=true;
        Icon=Brand.Load(SystemInformation.IconSize.Width);
        StartPosition=FormStartPosition.Manual;
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        Location=work.Location;
        scale=targetScale>0?targetScale:Math.Max(1,Native.GetDpiForWindow(Handle)/96f);
        LimitScale(work);
        SetMinimum();
        ClientSize=new Size(Math.Min(D(956),work.Width-D(36)),Math.Min(D(672),work.Height-D(62)));
        Location=new Point(work.Left+(work.Width-Width)/2,work.Top+(work.Height-Height)/2);
        Controls.Add(query);
        pane.Name="contents";
        pane.TabStop=false;
        Controls.Add(pane);
        query.TextChanged+=(s,e)=>{if(!drawing) Build(false);};
        query.GotFocus+=(s,e)=>Invalidate(search);
        query.LostFocus+=(s,e)=>Invalidate(search);
        Resize+=(s,e)=>{if(ready && !drawing && WindowState!=FormWindowState.Minimized) Build(true);};
        sync.Tick+=(s,e)=>{if(Visible && WindowState!=FormWindowState.Minimized && popup==null) RefreshState();};
        Shown+=(s,e)=>sync.Start();
        ready=true;
        Build(false);
    }
    void LimitScale(Rectangle work)
    {
        scale=Math.Max(.78f,Math.Min(scale,Math.Min((work.Width-30)/708f,(work.Height-70)/482f)));
    }
    void SetMinimum()
    {
        MinimumSize=SizeFromClientSize(new Size(D(708),D(482)));
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x02E0 && ready && !drawing)
        {
            scale=(m.WParam.ToInt32()&65535)/96f;
            var bounds=(Native.RECT)Marshal.PtrToStructure(m.LParam,typeof(Native.RECT));
            var zone=Rectangle.FromLTRB(bounds.left,bounds.top,bounds.right,bounds.bottom);
            var work=Screen.FromRectangle(zone).WorkingArea;
            LimitScale(work);
            drawing=true;
            try
            {
                SetMinimum();
                if(WindowState==FormWindowState.Normal) Bounds=DeskLayout.Fit(zone.Location,
                    new Size(Math.Min(work.Width,zone.Width),Math.Min(work.Height,zone.Height)),work);
            }
            finally {drawing=false;}
            Build(true);
            return;
        }
        base.WndProc(ref m);
    }
    protected override bool ProcessCmdKey(ref Message m,Keys keys)
    {
        if(popup!=null && popup.Visible) return base.ProcessCmdKey(ref m,keys);
        if(keys==(Keys.Control|Keys.F)) {query.Focus();query.SelectAll();return true;}
        if(keys==Keys.Escape)
        {
            if(query.TextLength>0) {query.Clear();query.Focus();}
            else Close();
            return true;
        }
        if(query.Focused && (keys==Keys.Down || keys==Keys.Enter))
        {
            // Focusing a result never changes settings or sends a prompt.
            var first=pane.Controls.OfType<BoardButton>().FirstOrDefault(c=>c.Enabled);
            if(first!=null) first.Focus();
            return true;
        }
        if(keys==(Keys.Control|Keys.Home)) {Navigate(Section.Home);return true;}
        return base.ProcessCmdKey(ref m,keys);
    }
    Font Face(float px,bool bold=false,bool control=false)
    {
        string key=D(px)+(bold?"b":"r")+(control?"c":"");
        Font font;
        if(!fonts.TryGetValue(key,out font))
            fonts.Add(key,font=new Font(Ui.FontFamily,Math.Max(9,D(px)),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel));
        return font;
    }
    internal static string SectionName(Section key)
    {
        switch(key)
        {
            case Section.Home:return T("常用功能","Essentials");
            case Section.Transfer:return T("聊天中转","Transfers");
            case Section.Preview:return T("预览与回复","Preview & reply");
            case Section.Alerts:return T("小猫与提醒","Desktop & alerts");
            case Section.Privacy:return T("隐私与账号","Privacy & accounts");
            case Section.General:return T("通用设置","General");
            case Section.Shortcuts:return T("托盘快捷项","Tray shortcuts");
            default:throw new ArgumentException();
        }
    }
    void Palette()
    {
        night=app.Dark;
        high=SystemInformation.HighContrast;
        ink=high?SystemColors.WindowText:night?C(240,245,248):C(25,40,48);
        muted=high?ink:night?C(170,186,197):C(86,103,114);
        paper=high?SystemColors.Window:night?C(24,29,34):C(246,248,250);
        side=high?paper:night?C(18,24,29):C(235,241,244);
        card=high?paper:night?C(35,43,49):Color.White;
        line=high?ink:night?C(54,67,76):C(223,229,233);
        accent=high?SystemColors.HotTrack:night?C(109,231,196):C(0,114,95);
        tint=high?card:night?C(30,68,65):C(209,239,230);
        hover=high?card:night?C(43,55,61):C(237,245,246);
        warn=high?ink:night?C(250,178,122):C(166,66,40);
        if(BackColor!=paper)
        {
            BackColor=paper;
            pane.BackColor=paper;
            query.BackColor=card;
            query.ForeColor=ink;
            try {int dark=night?1:0; DwmSetWindowAttribute(Handle,20,ref dark,sizeof(int));}catch(EntryPointNotFoundException){}
        }
    }
    static Color C(int r,int g,int b) {return Color.FromArgb(r,g,b);}
    internal static void Write(Graphics g,string text,Font font,Color color,Rectangle area,
        TextFormatFlags extra=TextFormatFlags.Default)
    {
        if(area.Width<1 || area.Height<1) return;
        var from=g.TextRenderingHint;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        bool multiline=(extra&TextFormatFlags.WordBreak)!=0;
        using(var b=new SolidBrush(color))
        using(var fmt=new StringFormat{Alignment=(extra&TextFormatFlags.Right)!=0?StringAlignment.Far:
            (extra&TextFormatFlags.HorizontalCenter)!=0?StringAlignment.Center:StringAlignment.Near,
            LineAlignment=StringAlignment.Center,FormatFlags=multiline?0:StringFormatFlags.NoWrap,
            Trimming=StringTrimming.EllipsisCharacter})
            g.DrawString(text,font,b,area,fmt);
        g.TextRenderingHint=from;
    }
    Size MeasureLine(string text,Font font,int width=10000)
    {
        using(var g=Graphics.FromImage(textMetrics))
        {
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            return Size.Ceiling(g.MeasureString(text,font,Math.Max(1,width)));
        }
    }
    int Span(string text,Font font) {return MeasureLine(text,font).Width;}
    void IconAt(Graphics g,string key,int x,int cy,int size,Color c)
    {
        ControlArt.Glyph(g,key,new Rectangle(x,cy-D(size)/2,D(size),D(size)),c);
    }
    static Color SurfaceColor(BoardButton b,Color normal,Color over,Color down)
    {
        return !b.Enabled?normal:b.Pressed?down:b.Hot?over:normal;
    }
    BoardButton Button(Control parent,string id,string name,Rectangle box,Action<BoardButton,Graphics> draw,
        Action<BoardButton> click)
    {
        var b=new BoardButton{Draw=draw,Name=id,AccessibleName=name,AccessibleRole=AccessibleRole.PushButton,
            Font=Face(13),ForeColor=accent,BackColor=parent.BackColor,Bounds=box,TabIndex=++slot};
        b.Click+=(s,e)=>click(b);
        parent.Controls.Add(b);
        if(parent==this) chrome.Add(b);
        return b;
    }
    void Navigate(Section to,string focus="")
    {
        page=to;
        drawing=true;
        query.Clear();
        drawing=false;
        Build(false);
        var next=focus!=""?pane.Controls.Find(focus,false).FirstOrDefault():Controls.Find("nav-"+to,false).FirstOrDefault();
        if(next!=null && next.CanFocus) next.Focus();
        if(next!=null && next.Parent==pane) pane.ScrollControlIntoView(next);
    }
    string State()
    {
        return String.Join("|",new[]{app.Dark.ToString(),SystemInformation.HighContrast.ToString(),Ui.Language,
            app.Locked.ToString(),app.HasTransfer.ToString(),app.Features.Order,QuietSchedule.Label,app.UpdateMessage}
            .Concat(app.Features.All.Select(f=>f.Value+"~"+f.Badge+"~"+f.Disabled+(f.Id=="quiet"?f.Caption:""))));
    }
    internal void RefreshState()
    {
        if(!IsDisposed && !drawing && ready && (app.Features!=model || State()!=signature)) Build(true);
    }
    void Build(bool keep)
    {
        if(drawing || !ready || IsDisposed || ClientSize.Width<10) return;
        drawing=true;
        int scroll=keep?Math.Max(0,-pane.AutoScrollPosition.Y):0;
        string focus=keep && ContainsFocus && ActiveControl!=null?ActiveControl.Name:"";
        SuspendLayout();
        pane.SuspendLayout();
        try
        {
            model=app.Features;
            signature=State();
            Palette();
            helper.RemoveAll();
            foreach(var c in chrome) c.Dispose();
            chrome.Clear();
            slot=0;
            pane.AutoScrollPosition=Point.Empty;
            pane.AutoScroll=false;
            pane.AutoScrollMinSize=Size.Empty;
            while(pane.Controls.Count!=0) pane.Controls[0].Dispose();
            rail=D(ClientSize.Width<D(834)?177:207);
            margin=D(ClientSize.Width<D(834)?18:29);
            top=D(134);
            column=rail+margin;
            int right=ClientSize.Width-Math.Max(margin,SystemInformation.VerticalScrollBarWidth+D(6));
            contentWidth=right-column;
            Text="MewRelay for Codex  ·  "+T("功能管理台","Control center");
            heading=Searching?T("搜索结果","Search results"):SectionName(page);
            Nav();
            SearchBox(right);
            pane.Bounds=new Rectangle(column,top,ClientSize.Width-column-D(3),Math.Max(D(100),ClientSize.Height-top-D(8)));
            pane.TabIndex=++slot;
            pane.AccessibleName=heading;
            Body();
            pane.AutoScrollMinSize=new Size(0,y+D(12));
            pane.AutoScroll=true;
            if(clear!=null) clear.Visible=query.TextLength!=0;
        }
        finally
        {
            pane.ResumeLayout(true);
            ResumeLayout(true);
            drawing=false;
        }
        if(scroll>0) pane.AutoScrollPosition=new Point(0,scroll);
        if(focus!="" && !query.Focused && ContainsFocus)
        {
            var c=Controls.Find(focus,true).FirstOrDefault();
            if(c!=null && c.Enabled && c.Visible) c.Focus();
        }
        Invalidate(true);
    }
    void Nav()
    {
        int i=0;
        foreach(Section tab in Enum.GetValues(typeof(Section)))
        {
            string name=SectionName(tab);
            int offset=tab==Section.Shortcuts?D(12):0;
            var rect=new Rectangle(D(12),D(92)+i*D(46)+offset,rail-D(24),D(40));
            var b=Button(this,"nav-"+tab,name,rect,(btn,g)=>
            {
                var fill=btn.Marked?tint:SurfaceColor(btn,side,card,tint);
                ControlArt.Round(g,btn.ClientRectangle,D(10),fill,high && btn.Marked?accent:Color.Transparent);
                var color=btn.Marked?accent:ink;
                IconAt(g,tab.ToString(),D(12),btn.Height/2,19,btn.Marked?accent:muted);
                var textRect=new Rectangle(D(41),0,btn.Width-D(45),btn.Height);
                Write(g,name,Face(Span(name,Face(14,true))>textRect.Width?12:14,btn.Marked),color,textRect);
            },btn=>Navigate(tab));
            b.AccessibleRole=AccessibleRole.PageTab;
            b.BackColor=side;
            b.Marked=!Searching && tab==page;
            i++;
        }
        var update=model["update"];
        var check=Button(this,"update-launch",update.Name,new Rectangle(D(13),ClientSize.Height-D(56),rail-D(26),D(42)),(btn,g)=>
        {
            ControlArt.Round(g,btn.ClientRectangle,D(10),SurfaceColor(btn,side,card,tint),Color.Transparent);
            IconAt(g,"update",D(9),btn.Height/2,18,muted);
            Write(g,update.Disabled==""?update.Name:update.Disabled,Face(12.5f),muted,
                new Rectangle(D(34),0,btn.Width-D(36),btn.Height));
        },btn=>Execute(update));
        check.Enabled=update.Disabled=="" && !app.Locked;
        check.BackColor=side;
    }
    void SearchBox(int right)
    {
        var shield=model["privacy"];
        int pw=Math.Max(D(128),Span(shield.Name,Face(13,true))+D(89));
        var p=Button(this,"top-privacy",shield.Name,new Rectangle(right-pw,D(23),pw,D(42)),(btn,g)=>
        {
            ControlArt.Round(g,btn.ClientRectangle,D(12),SurfaceColor(btn,btn.Marked?tint:card,hover,tint),line);
            IconAt(g,"privacy",D(12),btn.Height/2,18,btn.Marked?accent:muted);
            Write(g,shield.Name,Face(13,true),ink,new Rectangle(D(36),0,btn.Width-D(78),btn.Height));
            Switch(g,btn.Width-D(40),btn.Height/2,btn.Marked,true,true);
        },btn=>Execute(shield));
        p.Marked=Preferences.Privacy;
        p.Enabled=!app.Locked;
        p.AccessibleRole=AccessibleRole.CheckButton;
        p.AccessibleDescription=shield.Note;
        helper.SetToolTip(p,shield.Note);
        search=new Rectangle(column,D(23),contentWidth-pw-D(12),D(42));
        query.Font=Face(14,false,true);
        query.Bounds=new Rectangle(search.Left+D(40),search.Y+(search.Height-query.PreferredHeight)/2,search.Width-D(87),query.PreferredHeight);
        string hint=search.Width>D(350)?T("搜索功能，比如换号、免打扰","Find a feature, e.g. accounts or quiet hours"):T("搜索功能","Find a feature");
        query.AccessibleName=hint;
        query.Hint=hint;
        query.HintColor=muted;
        query.Invalidate();
        clear=Button(this,"clear-search",T("清除搜索","Clear search"),new Rectangle(search.Right-D(36),search.Top+D(7),D(28),D(28)),(btn,g)=>
            {IconAt(g,"cross",D(5),btn.Height/2,17,btn.Hot?accent:muted);},btn=>{query.Clear();query.Focus();});
        clear.BackColor=card;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(!ready || model==null) return;
        var g=e.Graphics;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var b=new SolidBrush(side)) g.FillRectangle(b,0,0,rail,ClientSize.Height);
        using(var b=new SolidBrush(line)) g.FillRectangle(b,rail-1,0,1,ClientSize.Height);
        Brand.Draw(g,D(21),D(23),D(41));
        Write(g,"MewRelay",Face(18,true),ink,new Rectangle(D(71),D(20),rail-D(74),D(26)));
        Write(g,"for Codex  ·  v"+Diagnostics.Version.ToString(3),Face(12),muted,new Rectangle(D(72),D(46),rail-D(75),D(20)));
        ControlArt.Round(g,search,D(12),card,query.Focused?accent:line);
        IconAt(g,"search",search.Left+D(13),search.Top+search.Height/2,18,muted);
        if(query.TextLength==0 && search.Width>D(380))
            Write(g,"Ctrl F",Face(11),muted,new Rectangle(search.Right-D(44),search.Top,D(38),search.Height));
        Write(g,heading,Face(23,true),ink,new Rectangle(column,D(79),contentWidth-D(124),D(43)));
        if(message!="") Write(g,message,Face(12),muted,new Rectangle(column+contentWidth/2,D(83),contentWidth/2,D(37)),TextFormatFlags.Right);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            ready=false;
            sync.Dispose();
            if(popup!=null) popup.Dispose();
            helper.Dispose();
            textMetrics.Dispose();
            kittens.Dispose();
        }
        base.Dispose(disposing);
        if(disposing)
        {
            foreach(var item in fonts.Values) item.Dispose();
            fonts.Clear();
        }
    }
}
