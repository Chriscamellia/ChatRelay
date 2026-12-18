using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// A user's explicit pin lives independently of the host's foreground state.
// It stays in this process and is invalidated on scope or permission changes.
sealed class PinBoard : IDisposable
{
    readonly List<TipCard> list=new List<TipCard>();
    readonly Timer timer=new Timer { Interval=240 };
    readonly Func<string> theme;
    readonly int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
    internal int Count { get { return list.Count; } }
    readonly Func<bool> allowLocal;
    internal bool OnDesktop=Preferences.Flag("DesktopPins",true);
    bool visible=true;
    long check;
    public PinBoard(Func<string> theme,Func<bool> allow=null)
    {
        this.theme=theme;
        allowLocal=allow??(()=>true);
        timer.Tick+=Tick;
    }

    public void Add(BubbleInfo message)
    {
        if(message==null || message.History==null || message.History.Turns.Count==0 ||
            Preferences.Privacy || message.OwnerKey!=ChatData.Owner()) return;
        var old=list.FirstOrDefault(c=>c.Matches(message));
        if(old!=null) {old.Present(old.Location);return;}
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        float dpi=Math.Max(.8f,Native.GetDpiForWindow(Native.GetForegroundWindow())/96f);
        float zoom=Math.Min(dpi*.91f,Math.Min((work.Width-12)/472f,(work.Height-12)/410f));
        var copy=new BubbleInfo{Title=message.Title,State=message.State,Text=message.Text,
            Source=message.Source,OwnerKey=message.OwnerKey,ChatId=message.ChatId,
            SceneTitle=message.SceneTitle,SharedTitle=message.SharedTitle,History=message.History};
        var source=Catalog.List(allowLocal(),message.OwnerKey).SingleOrDefault(r=>r.Id==message.ChatId);
        if(source==null) return;
        var c2=new TipCard{Pinned=true,DeskTarget=source};
        c2.PinAction=ignored=>Remove(c2);
        c2.Prepare(copy,zoom,TipCard.DarkMode(theme()),work.Height-14);
        int columns=Math.Max(1,work.Width/c2.Width);
        var at=new Point(Math.Max(work.Left,work.Right-c2.Width*(1+list.Count%columns)-8),
            Math.Min(work.Bottom-c2.Height,work.Top+8+list.Count/columns*42));
        list.Add(c2);
        c2.Present(at);
        visible=true;
        timer.Start();
    }

    void Remove(TipCard c)
    {
        list.Remove(c);
        c.Dismiss();
        c.Dispose();
        if(list.Count==0) timer.Stop();
    }

    void Tick(object sender,EventArgs args)
    {
        if(Preferences.Privacy) {Clear();return;}
        try
        {
            var w=Native.GetForegroundWindow();
            bool inClient=Native.Pid(w)==pid || Native.IsChat(w);
            UpdatePins(inClient);
        }
        catch { Conceal(); }
    }

    void Conceal()
    {
        foreach(var c in list) if(c.Visible) c.Hide();
        visible=false;
    }

    void UpdatePins(bool inClient)
    {
        try
        {
            long now=DateTime.UtcNow.Ticks;
            if(!visible || now>check)
            {
                string scope=ChatData.Owner();
                foreach(var c in list.ToArray())
                    if(c.Scope!=scope || scope.Length!=64 || c.DeskTarget==null ||
                        (c.DeskTarget.Local && !allowLocal())) Remove(c);
                check=now+TimeSpan.TicksPerSecond;
            }
            if(!inClient && !OnDesktop) {if(visible) Conceal();return;}
            bool dark=TipCard.DarkMode(theme());
            foreach(var c in list.ToArray())
            {
                if(!c.Interactive) { Remove(c);continue; }
                if(!visible) c.Present(c.Location);
                c.RefreshTheme(dark);
                c.Pulse();
            }
            visible=true;
        }
        catch { Conceal(); }
    }
#if RELAY_TESTS
    internal bool SimulateForeground(bool inClient)
    {
        check=0;
        UpdatePins(inClient);
        return list.Count>0 && list.All(c=>c.Visible);
    }
#endif
    public void SetDesktop(bool enabled)
    {
        OnDesktop=enabled;
        Tick(this,EventArgs.Empty);
    }
    public void Clear()
    {
        timer.Stop();
        foreach(var card in list.ToArray()) Remove(card);
    }
    public void Dispose() { Clear(); timer.Dispose(); }
}

sealed partial class TipCard
{
    internal bool Pinned;
    internal Action<BubbleInfo> PinAction;
    internal string Scope {get{return info==null?"":info.OwnerKey;}}
    bool movingPin,resizingPin;
    Point pointerDown,startLocation;
    Size startSize;

    bool Grip(PointF point)
    {
        return Pinned && point.X>=MiniWidth-17 && point.Y>=Height/k-34-19;
    }
    bool StartPinMove(MouseEventArgs e)
    {
        if(!Pinned || e.Button!=MouseButtons.Left || ShowingScene) return false;
        var p=Logical(e.Location);
        resizingPin=Grip(p);
        movingPin=p.Y<TopBar && p.X<MiniWidth-42 && (ListAction==null || p.X>=58);
        if(!movingPin && !resizingPin) return false;
        pointerDown=Cursor.Position;
        startLocation=Location;
        startSize=Size;
        Capture=true;
        return true;
    }
    bool PinMove(MouseEventArgs e)
    {
        if(e.Button!=MouseButtons.Left || (!movingPin && !resizingPin)) return false;
        var pos=Cursor.Position;
        int dx=pos.X-pointerDown.X,dy=pos.Y-pointerDown.Y;
        var work=Screen.FromPoint(pos).WorkingArea;
        if(resizingPin)
        {
            float oldLimit=Limit;
            int w=Math.Max(330,Math.Min(Math.Min(1152,work.Right-Left),startSize.Width+dx));
            k=w/472f;
            int h=Math.Max((int)(260*k),Math.Min(work.Bottom-Top,startSize.Height+dy));
            Size=new Size(w,h);
            page=Height/k-34-TopBar-Foot;
            offset=offset>=oldLimit-2?Limit:Math.Min(offset,Limit);
            Present(Location);
        }
        else Present(new Point(Math.Max(work.Left,Math.Min(work.Right-Width,startLocation.X+dx)),
            Math.Max(work.Top,Math.Min(work.Bottom-Height,startLocation.Y+dy))));
        return true;
    }
}
