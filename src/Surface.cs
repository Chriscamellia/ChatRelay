using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Common metrics and palette for the floating shelf, prompt editor and search.
class Surface : Form
{
    internal readonly Color ink,muted,card,tint,accent,warning;
    internal readonly Font normal,strong,small,heading;
    internal readonly float zoom;
    internal readonly bool night;
    readonly ToolTip help=new ToolTip {ShowAlways=true,InitialDelay=360};
    internal int D(float size) {return (int)Math.Round(size*zoom);}
    internal void Place(Control c,int x,int y,int w,int h)
    {
        c.SetBounds(D(x),D(y),Math.Max(1,D(w)),Math.Max(1,D(h)));
    }
    internal int W {get{return (int)(ClientSize.Width/zoom);}}
    internal int H {get{return (int)(ClientSize.Height/zoom);}}
    internal string T(string zh,string en) {return Ui.T(zh,en);}
    internal Surface(bool dark,string caption,int w,int h,int minW,int minH)
    {
        night=dark;
        AutoScaleMode=AutoScaleMode.None;
        StartPosition=FormStartPosition.CenterScreen;
        ShowInTaskbar=false;
        TopMost=true;
        MinimizeBox=MaximizeBox=false;
        Text="ChatRelay  ·  "+caption;
        Icon=Brand.Load(SystemInformation.IconSize.Width);
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        zoom=Math.Max(.8f,Math.Min(Math.Max(1,Native.GetDpiForWindow(Handle)/96f),
            Math.Min((work.Width-36)/(float)minW,(work.Height-88)/(float)minH)));
        BackColor=dark?Color.FromArgb(25,28,32):Color.FromArgb(243,246,248);
        ink=dark?Color.FromArgb(245,247,249):Color.FromArgb(26,34,40);
        muted=dark?Color.FromArgb(179,192,202):Color.FromArgb(80,96,107);
        card=dark?Color.FromArgb(38,43,48):Color.White;
        tint=dark?Color.FromArgb(31,68,64):Color.FromArgb(213,242,234);
        accent=dark?Color.FromArgb(103,230,193):Color.FromArgb(0,100,83);
        warning=dark?Color.FromArgb(255,198,113):Color.FromArgb(148,73,15);
        ForeColor=ink;
        normal=Face(13);strong=Face(13,true);small=Face(11.7f);heading=Face(18,true);
        Font=normal;
        DoubleBuffered=true;
        MinimumSize=SizeFromClientSize(new Size(D(minW),D(minH)));
        ClientSize=new Size(Math.Min(D(w),work.Width-32),Math.Min(D(h),work.Height-D(52)));
        KeyPreview=true;
    }
    internal Font Face(float size,bool bold=false)
    {
        return new Font(Ui.FontFamily,D(size),bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    internal TControl Attach<TControl>(TControl c) where TControl:Control
    {
        c.BackColor=card;c.ForeColor=ink;
        Controls.Add(c);
        return c;
    }
    internal void Explain(Control c,string detail) {help.SetToolTip(c,detail);c.AccessibleDescription=detail;}
    internal Label LabelFor(string value)
    {
        return Attach(new Label {Text=value,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true});
    }
    internal SurfaceButton ButtonFor(string label,Action action=null)
    {
        var result=Attach(new SurfaceButton {Text=label,AccessibleName=label,Font=strong,Cursor=Cursors.Hand});
        if(action!=null) result.Click+=(s,e)=>action();
        return result;
    }
    internal void Primary(Button button) {button.BackColor=Color.FromArgb(0,112,94);button.ForeColor=Color.White;}
    internal void Tab(Button button,bool chosen)
    {
        button.BackColor=chosen?tint:BackColor;
        button.ForeColor=chosen?accent:muted;
    }
    internal void Line(Graphics g,string s,Font f,Color color,int x,int y,int w,int h,bool right=false)
    {
        using(var b=new SolidBrush(color))
        using(var format=new StringFormat {Alignment=right?StringAlignment.Far:StringAlignment.Near,
            Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap,LineAlignment=StringAlignment.Center})
            g.DrawString(s,f,b,new RectangleF(x,y,w,h),format);
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing)
        {
            help.Dispose();
            if(heading!=null) {normal.Dispose();small.Dispose();strong.Dispose();heading.Dispose();}
        }
        base.Dispose(disposing);
    }
}

sealed class SurfaceButton : Button
{
    bool hot,pressed;
    internal SurfaceButton()
    {
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        UseVisualStyleBackColor=false;
    }
    protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);hot=false;pressed=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e) {base.OnMouseDown(e);pressed=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e) {pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnMouseCaptureChanged(EventArgs e) {base.OnMouseCaptureChanged(e);if(!Capture) pressed=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(Parent==null?BackColor:Parent.BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        int d=Math.Max(2,Math.Min(Width/2,Height/2));
        if(Width<6 || Height<6) return;
        using(var path=new GraphicsPath())
        {
            path.AddArc(0,0,d,d,180,90);path.AddArc(Width-1-d,0,d,d,270,90);
            path.AddArc(Width-1-d,Height-1-d,d,d,0,90);path.AddArc(0,Height-1-d,d,d,90,90);
            path.CloseFigure();
            using(var fill=new SolidBrush(BackColor)) g.FillPath(fill,path);
            if(Enabled && (hot || pressed || Focused))
                using(var fill=new SolidBrush(Color.FromArgb(pressed?44:20,ForeColor))) g.FillPath(fill,path);
            if(Focused && ShowFocusCues) using(var pen=new Pen(ForeColor,1.5f)) g.DrawPath(pen,path);
        }
        using(var b=new SolidBrush(Enabled?ForeColor:Color.FromArgb(172,ForeColor)))
        using(var format=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=StringAlignment.Center,
            Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
            g.DrawString(Text,Font,b,new RectangleF(2,0,Width-4,Height),format);
    }
}
