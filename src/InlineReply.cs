using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

// Keep the exact same HWND, location, and history while composing. A passive
// layered popup cannot host a native IME text field. On a deliberate click,
// temporarily paint the same rounded card as a normal window with children.
sealed partial class TipCard
{
    InlineComposer editor;
    bool editing;
    int footer=77;
    int Foot {get{return footer;}}
    internal bool Editing {get{return editing;}}
    internal InlineComposer BeginComposer(Relay app,string owner,string chat)
    {
        if(!Interactive || !Visible || ShowingScene || owner!=Scope || info.ChatId!=chat || Preferences.Privacy)
            return null;
        if(editor==null || editor.IsDisposed)
        {
            editor=new InlineComposer(app,this,owner,chat){Visible=false};
            Controls.Add(editor);
        }
        if(!editing)
        {
            editing=true;
            candidate=null;
            choosing=false;
            picked.Clear();
            Style(Handle,-20,Native.GetWindowLong(Handle,-20)&~0x08080020);
            LayoutComposer();
            editor.Visible=true;
            editor.BringToFront();
            Invalidate();
        }
        Activate();
        editor.Begin();
        return editor;
    }
    void SetFooter(int next)
    {
        bool bottom=offset>=Limit-2;
        footer=next;
        page=Math.Max(1,Height/k-34-TopBar-Foot);
        offset=bottom?Limit:Math.Min(offset,Limit);
    }
    internal void LayoutComposer()
    {
        if(!editing || editor==null || editor.IsDisposed || IsDisposed) return;
        int h=(int)(Height/k-34);
        int desired=Math.Min(editor.IdealHeight,Math.Max(124,h-TopBar-30));
        SetFooter(desired+9);
        var bounds=new Rectangle((int)Math.Round(k*28),(int)Math.Round(k*(13+h-Foot+2)),
            (int)Math.Round(k*416),(int)Math.Round(k*desired));
        editor.Configure(k,dark,bounds);
        using(var shape=Box(.5f,.5f,MiniWidth-1,h-1,22,tip))
        using(var matrix=new Matrix(k,0,0,k,16*k,13*k))
        {
            shape.Transform(matrix);
            Region=new Region(shape);
        }
        Invalidate();
    }
    internal void ComposerSent()
    {
        nextRead=0;
        if(Visible && Interactive && !IsDisposed) Pulse();
    }
    internal void FoldComposer()
    {
        if(!editing || editor==null || editor.Sending) return;
        editing=false;
        editor.Visible=false;
        Region=null;
        SetFooter(77);
        Style(Handle,-20,Native.GetWindowLong(Handle,-20)|0x08080000);
        if(!editor.HasInput) CloseComposer();
        if(Visible && Interactive) Present(Location);
    }
    internal void CloseComposer()
    {
        var old=editor;
        editor=null;
        if(old==null) return;
        if(editing)
        {
            editing=false;
            if(!IsDisposed && !Disposing)
            {
                Region=null;
                if(IsHandleCreated) Style(Handle,-20,Native.GetWindowLong(Handle,-20)|0x08080000);
                SetFooter(77);
            }
        }
        old.Dispose();
        if(!IsDisposed && !Disposing && Visible && Interactive) Present(Location);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(editing && Interactive)
        {
            using(var frame=Render()) e.Graphics.DrawImageUnscaled(frame,Point.Empty);
            return;
        }
        base.OnPaint(e);
    }
}
