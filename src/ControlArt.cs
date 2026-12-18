using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// All glyphs are drawn from a 24-unit grid to remain sharp on mixed-DPI screens.
static class ControlArt
{
    internal static void Round(Graphics g,Rectangle rect,float radius,Color fill,Color stroke)
    {
        float x=rect.X+.5f,y=rect.Y+.5f,w=rect.Width-1,h=rect.Height-1;
        float d=Math.Min(Math.Min(w,h),radius*2);
        if(d<=0) return;
        using(var p=new GraphicsPath())
        {
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
            p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
            p.CloseFigure();
            if(fill.A>0) using(var b=new SolidBrush(fill)) g.FillPath(b,p);
            if(stroke.A>0) using(var pen=new Pen(stroke)) g.DrawPath(pen,p);
        }
    }
    internal static void Glyph(Graphics g,string key,Rectangle r,Color c)
    {
        if(r.Width<3) return;
        var state=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(r.X,r.Y);
        g.ScaleTransform(r.Width/24f,r.Height/24f);
        using(var p=new Pen(c,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
        using(var b=new SolidBrush(c))
        {
            Action<float[]> line=a=>
            {
                var points=new PointF[a.Length/2];
                for(int i=0;i<points.Length;i++) points[i]=new PointF(a[i*2],a[i*2+1]);
                g.DrawLines(p,points);
            };
            Action<float,float,float,float> box=(x,y,w,h)=>
            {
                using(var path=new GraphicsPath())
                {
                    float d=Math.Min(4,Math.Min(w,h));
                    path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
                    path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
                    path.CloseFigure();g.DrawPath(p,path);
                }
            };
            switch(key)
            {
                case "Home":
                    foreach(int i in new[]{3,14}) foreach(int j in new[]{3,14}) box(i,j,7,7);
                    break;
                case "find":case "filter":case "search":
                    g.DrawEllipse(p,3.5f,3.5f,13,13);g.DrawLine(p,15,15,21,21);break;
                case "Transfer":case "primary":case "reveal":
                    line(new float[]{3,7,20,7,16,3});line(new float[]{21,17,4,17,8,21});break;
                case "shelf":case "range":
                    line(new float[]{2,7,12,2,22,7,12,12,2,7});
                    line(new float[]{2,12,12,17,22,12});line(new float[]{2,17,12,22,22,17});break;
                case "Privacy":case "privacy":
                    line(new float[]{12,2,20,5,20,11});
                    g.DrawBezier(p,20,11,20,16,17,19,12,22);
                    g.DrawBezier(p,12,22,7,19,4,16,4,11);
                    line(new float[]{4,11,4,5,12,2});line(new float[]{8.6f,11.5f,11,14,15.6f,9.5f});break;
                case "Preview":case "hover":
                    g.DrawBezier(p,1.8f,12,7,2,17,2,22.2f,12);
                    g.DrawBezier(p,1.8f,12,7,22,17,22,22.2f,12);g.DrawEllipse(p,9,9,6,6);break;
                case "Alerts":case "alerts":case "finish":
                    g.DrawArc(p,5.5f,3,13,13,180,180);
                    line(new float[]{5.5f,9.5f,5,14,3,17,21,17,19,14,18.5f,9.5f});
                    g.DrawArc(p,9.5f,16,5,5,25,130);break;
                case "tasks":case "health":case "port":
                    line(new float[]{2,12,6.5f,12,10,3,14.5f,21,17.5f,12,22,12});break;
                case "inbox":case "reply":
                    box(2.5f,4.5f,19,15);
                    line(new float[]{3,6,12,13,21,6});break;
                case "local":case "other":
                    g.DrawEllipse(p,4,4,7,7);g.DrawArc(p,1.5f,14,12,11,181,178);
                    g.DrawArc(p,11.5f,4,7,7,280,160);g.DrawArc(p,11,14,11,10,275,83);break;
                case "linked":
                    g.DrawRectangle(p,2,3,20,14);
                    line(new float[]{8,21,16,21});
                    g.DrawLine(p,12,17,12,21);
                    line(new float[]{8,11,11,13,16,7});
                    break;
                case "desktop":case "style":case "scene":case "position":
                    box(2.5f,3.5f,19,13);g.DrawLine(p,12,17,12,20);g.DrawLine(p,8,20.5f,16,20.5f);break;
                case "Shortcuts":case "key":
                    box(2,4.5f,20,15);
                    for(int i=6;i<20;i+=4) {g.FillEllipse(b,i-1,8,1.9f,1.9f);g.FillEllipse(b,i-1,11.5f,1.9f,1.9f);}
                    g.DrawLine(p,8,16,16,16);break;
                case "General":
                    g.DrawLine(p,3,7,7,7);g.DrawLine(p,13,7,21,7);g.DrawEllipse(p,7,4,6,6);
                    g.DrawLine(p,3,17,12,17);g.DrawLine(p,18,17,21,17);g.DrawEllipse(p,12,14,6,6);break;
                case "quiet":
                    g.DrawBezier(p,11,2,1,4,0,17,9,21);g.DrawBezier(p,9,21,15,23,20,19,21,14);
                    g.DrawBezier(p,21,14,13,18,7,9,11,2);break;
                case "update":case "reset":
                    g.DrawArc(p,4,4,16,16,210,270);line(new float[]{4,3,4,9,10,9});break;
                case "saved":case "follow":case "unfollow":
                    line(new float[]{12,2,15,8.5f,22,9.7f,17,14.4f,18,21.3f,12,18,6,21.3f,7,14.4f,2,9.7f,9,8.5f,12,2});break;
                case "theme":
                    g.DrawEllipse(p,3,3,18,18);g.FillPie(b,6,6,12,12,-90,180);break;
                case "language":
                    g.DrawEllipse(p,3,3,18,18);g.DrawEllipse(p,8,3,8,18);g.DrawLine(p,3,12,21,12);break;
                case "clear":case "unpin":
                    line(new float[]{5,6,6.5f,21,17.5f,21,19,6});g.DrawLine(p,3,6,21,6);
                    g.DrawLine(p,9,3,15,3);g.DrawLine(p,10,10,10,17);g.DrawLine(p,14,10,14,17);break;
                case "share":
                    g.DrawEllipse(p,2,9,6,6);g.DrawEllipse(p,15,2,6,6);g.DrawEllipse(p,15,16,6,6);
                    g.DrawLine(p,8,11,15,6);g.DrawLine(p,8,13,15,18);break;
                case "pins":
                    line(new float[]{7,3,17,3,16,10,20,15,4,15,8,10,7,3});g.DrawLine(p,12,15,12,22);break;
                case "next":line(new float[]{9,5,16,12,9,19});break;
                case "up":line(new float[]{5,15,12,8,19,15});break;
                case "down":line(new float[]{5,9,12,16,19,9});break;
                case "plus":g.DrawLine(p,12,5,12,19);g.DrawLine(p,5,12,19,12);break;
                case "minus":g.DrawLine(p,5,12,19,12);break;
                case "cross":g.DrawLine(p,6,6,18,18);g.DrawLine(p,6,18,18,6);break;
                case "check":line(new float[]{4,12,10,18,20,6});break;
                default:
                    box(4,3,16,18);g.DrawLine(p,8,8,16,8);g.DrawLine(p,8,12,16,12);g.DrawLine(p,8,16,13,16);break;
            }
        }
        g.Restore(state);
    }
}

sealed class BoardButton : Button
{
    internal Action<BoardButton,Graphics> Draw;
    internal bool Hot, Pressed, Marked;
    internal BoardButton()
    {
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        UseVisualStyleBackColor=false;
        Cursor=Cursors.Hand;
        TabStop=true;
    }
    protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e); Hot=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);Hot=Pressed=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e) {base.OnMouseDown(e);Pressed=e.Button==MouseButtons.Left;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e) {Pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnMouseCaptureChanged(EventArgs e) {if(!Capture) Pressed=false;Invalidate();base.OnMouseCaptureChanged(e);}
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Draw(this,g);
        if(Focused && ShowFocusCues)
        {
            var r=Rectangle.Inflate(ClientRectangle,-2,-2);
            ControlArt.Round(g,r,8,Color.Transparent,ForeColor);
        }
    }
    protected override AccessibleObject CreateAccessibilityInstance() {return new StateInfo(this);}
    sealed class StateInfo:ControlAccessibleObject
    {
        readonly BoardButton button;
        internal StateInfo(BoardButton owner):base(owner){button=owner;}
        public override AccessibleRole Role {get{return button.AccessibleRole;}}
        public override AccessibleStates State
        {
            get{return base.State | (button.Marked?button.AccessibleRole==AccessibleRole.CheckButton?
                AccessibleStates.Checked:AccessibleStates.Selected:0);}
        }
        public override string DefaultAction {get{return Ui.T("选择","Select");}}
        public override void DoDefaultAction() {if(button.Enabled) button.PerformClick();}
    }
}
