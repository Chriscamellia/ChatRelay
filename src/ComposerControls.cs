using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

sealed class HintBox:TextBox
{
    internal string Hint {get;set;}
    internal Color HintColor {get;set;}
    internal HintBox() {BorderStyle=BorderStyle.None;}
    protected override void WndProc(ref Message message)
    {
        base.WndProc(ref message);
        if((message.Msg!=15 && message.Msg!=0x318) || TextLength!=0 || String.IsNullOrEmpty(Hint) || IsDisposed) return;
        using(var g=message.Msg==15 || message.WParam==IntPtr.Zero?CreateGraphics():Graphics.FromHdc(message.WParam))
        using(var brush=new SolidBrush(HintColor))
        using(var fmt=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap,
            LineAlignment=Multiline?StringAlignment.Near:StringAlignment.Center})
            g.DrawString(Hint,Font,brush,ClientRectangle,fmt);
    }
    protected override void OnTextChanged(EventArgs e) {base.OnTextChanged(e);Invalidate();}
}

sealed class ComposerPill:Button
{
    internal bool Selected {get;set;}
    internal bool Option {get;set;}
    internal bool Send {get;set;}
    internal bool Forward {get;set;}
    internal Color Surround {get;set;}
    internal Color Accent {get;set;}
    bool hover,down;
    internal ComposerPill()
    {
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint,true);
        FlatStyle=FlatStyle.Flat;
        UseVisualStyleBackColor=false;
        FlatAppearance.BorderSize=0;
        UseMnemonic=false;
        Cursor=Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);hover=true;Invalidate();}
    protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);hover=down=false;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e) {base.OnMouseDown(e);down=true;Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e) {base.OnMouseUp(e);down=false;Invalidate();}
    protected override void OnMouseCaptureChanged(EventArgs e) {base.OnMouseCaptureChanged(e);if(!Capture) down=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g=e.Graphics;
        g.Clear(Surround);
        if(Width<5 || Height<5) return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        int d=Math.Min(Math.Min(Height-2,Width-2),(int)(Font.Size*3.3f));
        Color text=Enabled?ForeColor:Color.FromArgb(142,ForeColor);
        using(var path=new GraphicsPath())
        {
            path.AddArc(1,1,d,d,180,90);path.AddArc(Width-1-d,1,d,d,270,90);
            path.AddArc(Width-1-d,Height-1-d,d,d,0,90);path.AddArc(1,Height-1-d,d,d,90,90);
            path.CloseFigure();
            using(var b=new SolidBrush(!Enabled && Send?Color.FromArgb(104,BackColor):BackColor)) g.FillPath(b,path);
            if(Enabled && (hover || down)) using(var b=new SolidBrush(Color.FromArgb(down?35:17,text))) g.FillPath(b,path);
            if(Selected || Focused && ShowFocusCues)
                using(var pen=new Pen(Accent,Math.Max(1,Font.Size*.09f))) g.DrawPath(pen,path);
        }
        if(Send)
        {
            float r=Height*.206f;
            g.TranslateTransform(Width*.5f,Height*.5f);
            if(Forward) g.RotateTransform(90);
            using(var p=new Pen(text,Math.Max(1.6f,r*.31f)){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
            {
                g.DrawLine(p,0,r,0,-r);
                g.DrawLines(p,new[]{new PointF(-r*.82f,-r*.16f),new PointF(0,-r),new PointF(r*.82f,-r*.16f)});
            }
            return;
        }
        using(var b=new SolidBrush(text))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,
            FormatFlags=Option?0:StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
        {
            float inset=Option?Font.Size*.85f:1;
            g.DrawString(Text,Font,b,new RectangleF(inset,0,Math.Max(1,Width-2*inset),Height),fmt);
        }
    }
}
