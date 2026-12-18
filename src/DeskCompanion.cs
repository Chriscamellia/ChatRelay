using System;
using System.Collections.Generic;

// Owns a single no-activate window. Off means there is no companion window,
// animation timer, extra history scan or asset cache.
sealed partial class DeskCompanion : IDisposable
{
    readonly DeskTracker tracker=new DeskTracker();
    bool detail=Preferences.Flag("DeskDetails"),taskList=Preferences.Flag("DeskTasks",Preferences.Flag("LocalPreview"));
    readonly HashSet<string> shown=new HashSet<string>();
    string forOwner="";
    DeskMode resume;
    readonly Action open;
    readonly Action refresh;
    DeskMode mode;
    DeskWindow window;
    bool disposed;

    public bool Enabled { get { return !disposed && mode!=DeskMode.Off && !Preferences.Privacy; } }
    public bool Details { get {return Enabled && detail;} }
    public bool ListTasks { get {return Enabled && taskList;} }
    public string Selected { get {return ListTasks && window!=null?window.Selected:"";} }

    internal DeskMode Mode {get{return mode;}}
    internal DeskMode Style {get{return mode==DeskMode.Off?resume:mode;}}
    internal bool ShowDetails {get{return detail;}}
    internal bool ShowTasks {get{return taskList;}}

    internal DeskCompanion(Action showTasks,Action reload)
    {
        open=showTasks;
        refresh=reload;
        mode=ReadMode(Preferences.Number("DeskMode",0));
        resume=mode==DeskMode.Off?ReadMode(Preferences.Number("LastDeskMode",2)):mode;
        if(resume==DeskMode.Off) resume=DeskMode.Pastry;
    }
    internal void SetDetails(bool value)
    {
        Preferences.Set("DeskDetails",detail=value);
        Reset();
        refresh();
    }
    internal void SetList(bool value)
    {
        Preferences.Set("DeskTasks",taskList=value);
        Reset();
        refresh();
    }
    internal void SetAutoList(bool value)
    {
        Preferences.Set("DeskAutoList",value);
        shown.Clear();
        refresh();
    }
    // New tasks and logins can open the list, but not the message body.
    // Don't announce the same turn again on every background poll.
    internal bool RevealOnce(string owner,DeskStatus data)
    {
        if(forOwner!=owner) {shown.Clear();forOwner=owner;}
        if(String.IsNullOrEmpty(owner) || !ListTasks || !Preferences.Flag("DeskAutoList") || data==null)
        {
            shown.Clear();
            return false;
        }
        bool reveal=false;
        var current=new HashSet<string>();
        foreach(var job in data.Jobs)
            if(job.Phase==DeskPhase.Running || job.Phase==DeskPhase.Waiting)
            {
                current.Add(job.Key);
                if(shown.Add(job.Key)) reveal=true;
            }
        shown.IntersectWith(current);
        return reveal;
    }
    internal void ResetPosition()
    {
        if(window!=null) window.ResetPosition();
        else
        {
            Preferences.SetNumber("DeskX",Int32.MinValue);
            Preferences.SetNumber("DeskY",Int32.MinValue);
        }
    }

    internal static DeskMode ReadMode(int n) { return n>=1 && n<=3?(DeskMode)n:DeskMode.Off; }

    internal void Select(DeskMode value)
    {
        if(disposed) return;
        if(value!=DeskMode.Off) resume=value;
        Preferences.SetNumber("LastDeskMode",(int)resume);
        mode=value;
        Preferences.SetNumber("DeskMode",(int)value);
        Reset();
        if(window!=null) {window.Dispose();window=null;}
        refresh();
    }

    public void Hide() { if(window!=null) window.Dismiss(); }
    public void Reset() { Hide();tracker.Clear();shown.Clear();forOwner=""; }

    public void Publish(string owner,List<TaskEntry> snapshot,bool background,long now,string theme,bool includeOther,bool localList,DeviceActivity device=null)
    {
        if(!Enabled) {Reset();return;}
        bool authorized=!String.IsNullOrEmpty(owner) && snapshot!=null;
        if(!authorized) {tracker.Clear();snapshot=null;localList=false;if(window!=null) window.ClearIdentity();}
        var view=authorized?tracker.Read(owner,snapshot,Details,Preferences.Flag("CompletionAlerts",true),now,includeOther,
            ListTasks,localList):null;
        var data=DeviceActivity.Combine(view,snapshot,device);
        if(!background || data==null || AttentionBook.Muted() || !DeskWindow.AllowDesktop())
        {
            Hide();
            return;
        }
        if(RevealOnce(authorized?owner:"",data)) data.Announce=true;
        if(window==null) window=new DeskWindow(open,()=>Select(DeskMode.Off),refresh);
        window.UpdateStatus(mode,data,TipCard.DarkMode(theme),localList);
    }

    public void Dispose()
    {
        disposed=true;
        tracker.Clear();
        if(window!=null) {window.Dispose();window=null;}
    }
}
