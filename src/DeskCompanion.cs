using System;
using System.Collections.Generic;
using System.Windows.Forms;

// Owns a single no-activate window. Off means there is no companion window,
// animation timer, extra history scan or asset cache.
sealed partial class DeskCompanion : IDisposable
{
    readonly DeskTracker tracker=new DeskTracker();
    readonly ToolStripMenuItem[] modes=new ToolStripMenuItem[4];
    readonly ToolStripMenuItem detail,taskList;
    readonly Action open;
    readonly Action refresh;
    DeskMode mode;
    DeskWindow window;
    bool disposed;

    public bool Enabled { get { return !disposed && mode!=DeskMode.Off && !Preferences.Privacy; } }
    public bool Details { get {return Enabled && detail.Checked;} }
    public bool ListTasks { get {return Enabled && taskList.Checked;} }
    public string Selected { get {return ListTasks && window!=null?window.Selected:"";} }

    internal DeskCompanion(ContextMenuStrip tray,Action showTasks,Action reload)
    {
        open=showTasks;
        refresh=reload;
        mode=ReadMode(Preferences.Number("DeskMode",0));
        var group=new ToolStripMenuItem(Ui.T("桌面提醒（后台）","Desktop status (background)"));
        string[] names={Ui.T("关闭","Off"),Ui.T("杏桃绒帽","Apricot bonnet"),
            Ui.T("奶油花猫","Cream kitten"),Ui.T("极简状态条","Compact strip")};
        for(int i=0;i<names.Length;i++)
        {
            DeskMode value=(DeskMode)i;
            var item=new ToolStripMenuItem(names[i]){Checked=mode==value};
            item.Click+=(s,e)=>Select(value);
            modes[i]=item;
            group.DropDownItems.Add(item);
        }
        group.DropDownItems.Add(new ToolStripSeparator());
        detail=new ToolStripMenuItem(Ui.T("显示标题、操作和问题摘要","Show titles, activity and questions"))
            {CheckOnClick=true,Checked=Preferences.Flag("DeskDetails")};
        detail.Click+=(s,e)=>
        {
            Preferences.Set("DeskDetails",detail.Checked);
            Reset();
            refresh();
        };
        taskList=new ToolStripMenuItem(Ui.T("列出运行任务（含已允许的本机预览）","List running tasks from allowed previews"))
            {CheckOnClick=true,Checked=Preferences.Flag("DeskTasks")};
        taskList.Click+=(s,e)=>
        {
            Preferences.Set("DeskTasks",taskList.Checked);
            Reset();
            refresh();
        };
        group.DropDownItems.Add(detail);
        group.DropDownItems.Add(taskList);
        group.DropDownItems.Add(Ui.T("重置桌面位置","Reset desktop position"),null,(s,e)=>
        {
            if(window!=null) window.ResetPosition();
            else
            {
                Preferences.SetNumber("DeskX",Int32.MinValue);
                Preferences.SetNumber("DeskY",Int32.MinValue);
            }
        });
        tray.Items.Add(group);
    }

    internal static DeskMode ReadMode(int n) { return n>=1 && n<=3?(DeskMode)n:DeskMode.Off; }

    void Select(DeskMode value)
    {
        if(disposed) return;
        mode=value;
        Preferences.SetNumber("DeskMode",(int)value);
        for(int i=0;i<modes.Length;i++) modes[i].Checked=(int)mode==i;
        Reset();
        if(window!=null) {window.Dispose();window=null;}
        refresh();
    }

    public void Hide() { if(window!=null) window.Dismiss(); }
    public void Reset() { Hide();tracker.Clear(); }

    public void Publish(string owner,List<TaskEntry> snapshot,bool background,long now,string theme,bool includeOther,bool localList)
    {
        if(!Enabled || String.IsNullOrEmpty(owner)) {Reset();return;}
        var data=tracker.Read(owner,snapshot,Details,Preferences.Flag("CompletionAlerts",true),now,includeOther,ListTasks,localList);
        if(!background || data==null || AttentionBook.Muted() || !DeskWindow.AllowDesktop())
        {
            Hide();
            return;
        }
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
