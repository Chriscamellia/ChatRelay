using System;
using System.Collections.Generic;
using System.Linq;

// Titles in the task list, automatic details and cross-workspace alerts
// are separate opt-ins. Keys stay in memory and never go into display text.
enum DeskMode { Off, Bonnet, Pastry, Strip }
enum DeskPhase { Idle, Running, Waiting, Done, Failed, Paused, Checking }

sealed class DeskJob
{
    internal string Key="",Title="",State="",Elapsed="",Activity="",Tag="";
    internal bool Waiting,Spinner;
    internal DeskPhase Phase=DeskPhase.Running;
    internal string Warning="";
    internal ChatRef Target;
}

sealed class DeskStatus
{
    internal List<DeskJob> Jobs=new List<DeskJob>();
    internal bool CurrentOnly;
    public DeskPhase Phase;
    public int Running, Waiting, Done, Issues;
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
                case DeskPhase.Checking: return Ui.T("同步中","Syncing");
                case DeskPhase.Paused: return Ui.T("已暂停","Paused");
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
            if(Phase==DeskPhase.Paused) return Ui.T("本轮暂停，可点开查看","Turn paused. Click to review");
            if(Phase==DeskPhase.Checking) return Ui.T("正在核对本机 Codex 任务","Checking local Codex tasks");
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
            case DeskPhase.Waiting:
                if(!motion || millis%6400>=1650) return "sign";
                return millis%6400<300 || millis%6400>=550 && millis%6400<850?"wave":"ask";
            case DeskPhase.Checking:
            case DeskPhase.Paused: return "think";
            case DeskPhase.Done: return motion && millis%2400<1400?"cheer":"done";
            case DeskPhase.Failed: return "oops";
            case DeskPhase.Running:
                if(Reason!="") return "think";
                if(motion && millis%16000>=10400 && millis%16000<13400) return "read";
                if(motion && millis%16000>=13400) return "think";
                if(motion && millis%5200>=5000) return "blink";
                return motion && millis%2600<1600 && (millis/320)%2==1?"tap":"work";
            default: return hover?"awake":motion && millis%27000>=24900?"stretch":"rest";
        }
    }
}

sealed class DeskTracker
{
    readonly HashSet<string> active=new HashSet<string>();
    readonly HashSet<string> pending=new HashSet<string>();
    string owner="";
    bool cross;
    long until;

    public void Clear()
    {
        active.Clear();
        pending.Clear();
        owner="";
        recent.Clear();
        issues.Clear();
        bannerKey="";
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

    static DeskPhase Phase(TaskEntry e)
    {
        switch(e.Category)
        {
            case "running": return DeskPhase.Running;
            case "waiting": return DeskPhase.Waiting;
            case "failed": return DeskPhase.Failed;
            case "done": return DeskPhase.Done;
            default: return DeskPhase.Paused;
        }
    }

    static List<DeskJob> Jobs(List<TaskEntry> items,bool details,bool otherAlerts)
    {
        var labels=items.ToLookup(e=>e.Row.Title.Trim(),StringComparer.Ordinal);
        var result=new List<DeskJob>();
        foreach(var e in items)
        {
            string tag="";
            if(labels[e.Row.Title.Trim()].Count()>1)
                tag=e.Row.Id.Substring(Math.Max(0,e.Row.Id.Length-5));
            bool reveal=details && (!e.Row.Local || otherAlerts);
            string action=!reveal?"":e.Waiting?e.Pending.Text:e.Activity;
            if(e.Warning!="") action=e.Warning+(action==""?"":"  ·  "+action);
            var target=new ChatRef{Id=e.Row.Id,Owner=e.Row.Owner,Workspace=e.Row.Workspace,Turn=e.Row.Turn,
                Local=e.Row.Local,Title=e.Row.Title,Folder=e.Row.Folder,State=e.Row.State};
            result.Add(new DeskJob {Key=e.Key,Target=target,Title=Text(e.Row.Title,100),Elapsed=e.Elapsed,
                State=e.Badge,Phase=Phase(e),Tag=tag,Waiting=e.Waiting,Warning=e.Warning,
                Spinner=e.Running && e.Spinner==true,Activity=Text(action,110)});
        }
        return result;
    }

    internal const int KeepMilliseconds=10*60*1000;
    readonly Dictionary<string,long> recent=new Dictionary<string,long>();
    readonly HashSet<string> issues=new HashSet<string>();
    string bannerKey="";
    bool withLocal,withList;

    public DeskStatus Read(string current,List<TaskEntry> rows,bool details,bool showEnd,long now,bool includeOther=false,
        bool list=false,bool localList=false)
    {
        bool all=localList;
        if(current!=owner || cross!=includeOther || withLocal!=all || withList!=list)
        {
            Clear();owner=current;cross=includeOther;withLocal=all;withList=list;
        }
        if(String.IsNullOrEmpty(current) || rows==null) {Clear();return null;}
        var visible=rows.Where(r=>r.Row.Owner==current && (includeOther || all || !r.Row.Local)).ToList();
        Func<TaskEntry,bool> notify=e=>includeOther || !e.Row.Local;
        var running=visible.Where(e=>e.Running).OrderByDescending(e=>e.Warning!="").ToList();
        var waiting=visible.Where(e=>e.Waiting).OrderByDescending(notify).ToList();
        var ends=visible.Where(e=>!e.Running && !e.Waiting && (e.Paused || e.Category=="failed" || e.Category=="done")).ToList();
        // Keep the exact observed turn. Never infer success from a disappearing
        // spinner, a previous turn's final reply, a missing row or a quiet log.
        var freshEnds=ends.Where(e=>active.Contains(e.Key)).ToList();
        var freshEnd=freshEnds.FirstOrDefault(e=>notify(e) && (showEnd || e.Paused));
        if(list)
        {
            foreach(var item in freshEnds)
                if(showEnd || item.Paused) recent[item.Key]=now;
        }
        foreach(var key in recent.Keys.ToList())
            if(!list || now<recent[key] || now-recent[key]>=KeepMilliseconds ||
                !ends.Any(e=>e.Key==key && (showEnd || e.Paused))) recent.Remove(key);
        var saved=ends.Where(e=>recent.ContainsKey(e.Key)).OrderByDescending(e=>recent[e.Key]).ToList();

        bool fresh=waiting.Any(e=>notify(e) && !pending.Contains(e.Pending.Key));
        bool warning=running.Any(e=>notify(e) && e.Warning!="" && !issues.Contains(e.Key+"#"+e.Warning));
        active.Clear();
        pending.Clear();
        issues.Clear();
        foreach(var e in running.Concat(waiting))
            if(e.Row.State=="inProgress" && e.Row.Turn!="") active.Add(e.Key);
        foreach(var e in waiting) pending.Add(e.Pending.Key);
        foreach(var e in running) if(e.Warning!="") issues.Add(e.Key+"#"+e.Warning);
        var status=new DeskStatus{CurrentOnly=!includeOther && !all,Running=running.Count,Waiting=waiting.Count,
            Announce=fresh || warning,Done=saved.Count(e=>e.Category=="done"),
            Issues=running.Count(e=>e.Warning!="")+saved.Count(e=>e.Category=="failed")};
        if(list) status.Jobs=Jobs(waiting.Concat(running).Concat(saved).ToList(),details,includeOther);

        if(waiting.Count>0 || list && running.Count>0 || warning || !ends.Any(e=>e.Key==bannerKey))
            bannerKey="";
        if(waiting.Count>0 && (!list || running.Count==0 || fresh))
        {
            var e=waiting[0];
            status.Phase=DeskPhase.Waiting;
            status.Reason=notify(e)?e.Pending.State:Ui.T("等你回复","Your turn");
            if(details && notify(e)) {status.Title=Heading(e);status.Detail=Text(e.Pending.Text,104);}
            return status;
        }
        if(freshEnd!=null && waiting.Count==0 && (!list || running.Count==0))
        {
            bannerKey=freshEnd.Key;
            until=now+8500;
            status.Announce=showEnd && !freshEnd.Paused;
        }
        var banner=ends.FirstOrDefault(e=>e.Key==bannerKey && now<until && (showEnd || e.Paused));
        if(banner!=null)
        {
            status.Phase=Phase(banner);
            if(details) status.Title=Heading(banner);
            return status;
        }
        bannerKey="";
        if(running.Count==0)
        {
            if(saved.Count>0 && saved[0].Paused) status.Phase=DeskPhase.Paused;
            return status;
        }
        var top=running[0];
        status.Phase=DeskPhase.Running;
        status.Elapsed=top.Elapsed;
        status.Reason=top.Warning;
        status.Detail=top.Warning;
        if(details && notify(top))
        {
            status.Title=Heading(top);
            if(top.Warning=="") status.Detail=Text(top.Activity,88);
            else if(top.Overlap.Count>0) status.Detail+="  ·  "+Text(top.Overlap[0],48);
        }
        return status;
    }
}
