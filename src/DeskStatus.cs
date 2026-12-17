using System;
using System.Collections.Generic;
using System.Linq;

// Titles in the task list, automatic details and cross-workspace alerts
// are separate opt-ins. Keys stay in memory and never go into display text.
enum DeskMode { Off, Bonnet, Pastry, Strip }
enum DeskPhase { Idle, Running, Waiting, Done, Failed }

sealed class DeskJob
{
    internal string Key="",Title="",State="",Elapsed="",Activity="",Tag="";
    internal bool Waiting,Spinner;
    internal ChatRef Target;
}

sealed class DeskStatus
{
    internal List<DeskJob> Jobs=new List<DeskJob>();
    internal bool CurrentOnly;
    public DeskPhase Phase;
    public int Running, Waiting;
    public string Title="", Detail="", Reason="", Elapsed="";
    public bool Announce;

    public string Label
    {
        get
        {
            switch(Phase)
            {
                case DeskPhase.Running: return Ui.T("进行中","Running")+"  "+Running;
                case DeskPhase.Waiting: return Ui.T("待处理","Pending")+"  "+Waiting;
                case DeskPhase.Done: return Ui.T("已完成","Done");
                case DeskPhase.Failed: return Ui.T("失败","Failed");
                default: return Ui.T("休息中","At rest");
            }
        }
    }

    public string Summary
    {
        get
        {
            if(Waiting>0 && Running>0)
                return Waiting+Ui.T(" 条待处理"," pending")+"  ·  "+Running+Ui.T(" 条进行中"," running");
            if(Phase==DeskPhase.Idle) return CurrentOnly?Ui.T("当前工作区暂无运行任务","Current workspace is idle"):
                Ui.T("暂无进行中的任务","No active tasks");
            if(Phase==DeskPhase.Waiting) return Ui.T("请在原聊天中处理","Review in the original chat");
            if(Phase==DeskPhase.Running) return Ui.T("正在处理任务","Working on a task");
            return Running>0?Running+Ui.T(" 条进行中"," running"):Ui.T("打开任务中心查看","Open Activity to review");
        }
    }

    public string Pose(long millis,bool hover,bool motion)
    {
        switch(Phase)
        {
            case DeskPhase.Waiting: return motion && (millis%4800<300 || millis%4800>=550 && millis%4800<850)?"wave":"ask";
            case DeskPhase.Done: return "done";
            case DeskPhase.Failed: return "oops";
            case DeskPhase.Running:
                if(motion && millis%5200>=5000) return "blink";
                return motion && millis%2600<1600 && (millis/320)%2==1?"tap":"work";
            default: return hover?"awake":"rest";
        }
    }
}

sealed class DeskTracker
{
    readonly HashSet<string> active=new HashSet<string>();
    readonly HashSet<string> pending=new HashSet<string>();
    string owner="";
    DeskStatus completion;
    bool cross;
    long until;

    public void Clear()
    {
        active.Clear();
        pending.Clear();
        owner="";
        completion=null;
        until=0;
    }

    static string Text(string source,int limit)
    {
        return BubbleInfo.Clean(Transcript.Redact(source??""),limit);
    }

    static string Heading(TaskEntry entry)
    {
        string prefix=entry.Row.Local?Ui.T("本机记录  ·  ","Local  ·  "):"";
        return prefix+Text(entry.Row.Title,60);
    }

    static List<DeskJob> Jobs(List<TaskEntry> running,List<TaskEntry> waiting,bool details,bool otherAlerts)
    {
        var items=running.Concat(waiting).ToList();
        var labels=items.ToLookup(e=>e.Row.Title.Trim(),StringComparer.Ordinal);
        var result=new List<DeskJob>();
        foreach(var e in items)
        {
            string tag="";
            if(labels[e.Row.Title.Trim()].Count()>1)
                tag=e.Row.Id.Substring(Math.Max(0,e.Row.Id.Length-5));
            bool question=e.Pending!=null;
            string action=question && details && (!e.Row.Local || otherAlerts)?e.Pending.Text:e.Activity;
            var target=new ChatRef{Id=e.Row.Id,Owner=e.Row.Owner,Workspace=e.Row.Workspace,Turn=e.Row.Turn,Local=e.Row.Local};
            result.Add(new DeskJob {Key=e.Key,Target=target,Title=Text(e.Row.Title,100),Elapsed=e.Elapsed,
                State=question?e.Pending.State:Ui.T("进行中","Running"),Tag=tag,Waiting=!e.Running,
                Spinner=e.Spinner==true,Activity=Text(action,110)});
        }
        return result;
    }

    public DeskStatus Read(string current,List<TaskEntry> rows,bool details,bool showEnd,long now,bool includeOther=false,
        bool list=false,bool localList=false)
    {
        if(current!=owner || cross!=includeOther) { Clear();owner=current;cross=includeOther; }
        if(String.IsNullOrEmpty(current) || rows==null) {Clear();return null;}
        bool all=list && localList;
        var visible=rows.Where(r=>r.Row.Owner==current && (includeOther || all || !r.Row.Local)).ToList();
        var scoped=visible.Where(e=>includeOther || !e.Row.Local).ToList();
        var running=visible.Where(e=>e.Running).ToList();
        var waiting=scoped.Where(e=>e.Row.State=="inProgress" && e.Pending!=null && !e.Running).ToList();
        var jobs=list?Jobs(running,waiting,details,includeOther):new List<DeskJob>();
        var ended=scoped.FirstOrDefault(e=>!e.Running && (e.Category=="failed" || e.Category=="done") && active.Contains(e.Key));
        bool fresh=waiting.Any(e=>!pending.Contains(e.Pending.Key));
        active.Clear();
        pending.Clear();
        foreach(var e in running) if(includeOther || !e.Row.Local) active.Add(e.Key);
        foreach(var e in waiting) { active.Add(e.Key);pending.Add(e.Pending.Key); }

        if(!showEnd || !details && completion!=null && completion.Title!="") completion=null;
        if(waiting.Count>0 && (!list || running.Count==0))
        {
            completion=null;
            var entry=waiting[0];
            return new DeskStatus {Phase=DeskPhase.Waiting,Running=running.Count,Waiting=waiting.Count,
                Reason=entry.Pending.State,Announce=fresh,Title=details?Heading(entry):"",Jobs=jobs,
                Detail=details?Text(entry.Pending.Text,104):""};
        }
        if(list && running.Count>0) completion=null;
        if(showEnd && ended!=null && (!list || running.Count==0))
        {
            completion=new DeskStatus {Phase=ended.Category=="failed"?DeskPhase.Failed:DeskPhase.Done,
                Title=details?Heading(ended):"",Announce=true};
            until=now+8500;
        }
        if(completion!=null && now<until)
        {
            completion.Announce=ended!=null;
            completion.Running=running.Count;
            return completion;
        }
        completion=null;
        if(running.Count==0) return new DeskStatus{CurrentOnly=!includeOther && !all};
        var top=running[0];
        return new DeskStatus {Phase=DeskPhase.Running,Running=running.Count,Waiting=waiting.Count,
            Announce=fresh,Jobs=jobs,Title=details?Heading(top):"",
            Detail=details?Text(top.Activity,88):"",Elapsed=top.Elapsed};
    }
}
