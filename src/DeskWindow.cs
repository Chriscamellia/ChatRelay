using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed partial class DeskWindow : Form
{
    readonly DeskArt art=new DeskArt();
    readonly Timer clock=new Timer{Interval=160};
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    readonly Action open,disable,refresh;
    readonly DeskBoard board=new DeskBoard();
    string pressedKey="";
    internal string Selected {get{return board.Selected;}}
    Point corner,origin,initial;
    DeskStatus data;
    DeskMode mode;
    DeskLayout layout;
    bool dark,pressed,moved;
    long announceUntil,hoverAt,leaveAt,lastData;
    string previous="";
    bool expanded;

    [DllImport("shell32.dll")]
    static extern int SHQueryUserNotificationState(out int state);

    internal static bool AllowDesktop()
    {
        try
        {
            int state;
            if(SHQueryUserNotificationState(out state)!=0) return true;
            return state!=1 && state!=3 && state!=4 && state!=6;
        }
        catch(EntryPointNotFoundException) {return true;}
    }

    internal DeskWindow(Action showTasks, Action turnOff,Action reload=null)
    {
        refresh=reload;
        open=showTasks;
        disable=turnOff;
        AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        Text=Ui.T("MewRelay 桌面提醒","MewRelay desktop status");
        Cursor=Cursors.Hand;
        corner=new Point(Preferences.Number("DeskX",Int32.MinValue),Preferences.Number("DeskY",Int32.MinValue));
        clock.Tick+=(s,e)=>RefreshFrame(false);
    }

    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams
    {
        get {var cp=base.CreateParams;cp.ExStyle|=0x08080080;return cp;}
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x21) {m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }

    public void UpdateStatus(DeskMode next,DeskStatus value,bool useDark,bool local=false)
    {
        if(allowLocal!=local) CloseReader();
        allowLocal=local;
        if(value==null || next==DeskMode.Off) {Dismiss();return;}
        if(data==null || data.Phase!=value.Phase) announceUntil=0;
        if(value.Announce) announceUntil=elapsed.ElapsedMilliseconds+6000;
        data=value;
        mode=next;
        dark=useDark;
        lastData=elapsed.ElapsedMilliseconds;
        RefreshFrame(true);
        if(Visible) clock.Start();
    }

    internal void ClearIdentity()
    {
        if(reader!=null || board.Loading) CloseReader();
        board.Clear();
        pressedKey="";
        announceUntil=0;
    }
    public void Dismiss()
    {
        clock.Stop();
        CloseReader();
        pressed=moved=expanded=false;
        if(Capture) Capture=false;
        data=null;
        previous=pressedKey="";
        board.Clear();
        hoverAt=announceUntil=leaveAt=0;
        if(Visible) Hide();
    }

    public void ResetPosition()
    {
        corner=new Point(Int32.MinValue,Int32.MinValue);
        Remember();
        RefreshFrame(true);
    }

    void Remember()
    {
        Preferences.SetNumber("DeskX",corner.X);
        Preferences.SetNumber("DeskY",corner.Y);
    }

    void RefreshFrame(bool force)
    {
        if(data==null || IsDisposed) return;
        long now=elapsed.ElapsedMilliseconds;
        if(Preferences.Privacy || now-lastData>9000) {Dismiss();return;}
        try
        {
            RefreshReader();
            Point pointer=Cursor.Position;
            bool inside=Visible && (layout.Icon.Contains(pointer) || layout.Panel.Contains(pointer));
            if(inside && !pressed)
            {
                if(hoverAt==0) hoverAt=now+225;
                leaveAt=now+360;
            }
            if(!inside) hoverAt=0;
            bool hover=inside && now>=hoverAt && hoverAt>0;
            bool show=reader==null && (pressed?expanded && !moved:(now<announceUntil || hover || expanded && now<leaveAt));
            bool motion=SystemInformation.IsMenuAnimationEnabled;
            string pose=mode==DeskMode.Strip?"":data.Pose(now,hover,motion);
            string hot=show && data.Jobs.Count>0?board.At(layout,pointer,data.Jobs):"";
            if(!force && previous==pose && show==expanded && hot==board.Hot) return;
            if(!show) board.Clear();
            board.Hot=hot;
            var screen=corner.X==Int32.MinValue?Screen.PrimaryScreen:Screen.FromPoint(corner);
            if(screen==null) {Dismiss();return;}
            var work=screen.WorkingArea;
            float scale=Math.Max(1,Native.GetDpiForWindow(Handle)/96f);
            var next=DeskLayout.Place(mode,scale,corner,work,show,data.Title!="" || data.Detail!="",data.Jobs.Count);
            if(next.Slots>0) board.Bind(data.Jobs,next.Slots);
            else board.Clear();
            // An open dialog, monitor change or drag can move the overlay.
            // Keep the compact footprint fixed when the card unfolds.
            using(var bmp=art.Draw(mode,data,next,scale,dark,pose,board))
                TipCard.PresentLayer(this,bmp,next.Window.Location,false);
            layout=next;
            previous=pose;
            expanded=show;
        }
        catch {Dismiss();}
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left || data==null) return;
        origin=PointToScreen(e.Location);
        pressedKey=board.At(layout,origin,data.Jobs);
        if(pressedKey=="") return;
        initial=layout.Icon.Location;
        pressed=true;
        moved=false;
        Capture=true;
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if(!pressed || pressedKey!=DeskBoard.Icon || (e.Button & MouseButtons.Left)==0) return;
        var p=Cursor.Position;
        if(!moved && Math.Abs(p.X-origin.X)+Math.Abs(p.Y-origin.Y)<5) return;
        moved=true;
        announceUntil=leaveAt=0;
        var location=new Point(initial.X+p.X-origin.X,initial.Y+p.Y-origin.Y);
        corner=DeskLayout.Fit(location,layout.Icon.Size,Screen.FromPoint(p).WorkingArea).Location;
        RefreshFrame(true);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if(e.Button==MouseButtons.Right) {Dismiss();disable();return;}
        if(e.Button!=MouseButtons.Left || !pressed) return;
        pressed=false;
        Capture=false;
        if(moved) {Remember();return;}
        if(data==null || Preferences.Privacy) return;
        string key=board.At(layout,PointToScreen(e.Location),data.Jobs);
        if(key==pressedKey) ActivateTarget(key);
    }
    void ActivateTarget(string key)
    {
        if(Preferences.Privacy || data==null) return;
        if(reader!=null && key==DeskBoard.Icon) {ReturnToTasks(true);return;}
        CloseReader();
        if(key==DeskBoard.Hub || key==DeskBoard.Icon && data.Jobs.Count==0) {open();return;}
        if(key==DeskBoard.Icon)
        {
            board.Clear();
            announceUntil=elapsed.ElapsedMilliseconds+7000;
            RefreshFrame(true);
            if(layout.Slots==0) open();
            return;
        }
        if(!board.Choose(key,data.Jobs,layout.Slots)) return;
        announceUntil=elapsed.ElapsedMilliseconds+8500;
        if(board.Selected!="") ReadJob(data.Jobs.Find(j=>j.Key==board.Selected));
        RefreshFrame(true);
        if(refresh!=null) refresh();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if(!Capture && pressed) pressed=false;
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing){ CloseReader();clock.Dispose();art.Dispose(); }
        base.Dispose(disposing);
    }
}
