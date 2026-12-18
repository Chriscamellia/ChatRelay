using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

sealed class TaskEntry
{
    public ChatRef Row;
    public BubbleInfo Pending;
    public string Activity="";
    internal List<Change> Changes=new List<Change>();
    internal readonly List<string> Overlap=new List<string>();
    internal bool Repeating;
    internal string Warning
    {
        get
        {
            if(!Running) return "";
            if(Overlap.Count>0) return Ui.T("同文件操作","Shared file");
            if(Repeating) return Ui.T("连续 3 次报错","3 failed attempts");
            if(SecondsQuiet>=300 && !ServerActive) return Ui.T("暂无新操作","No recent activity");
            return "";
        }
    }
    // null means that this exact row was not exposed by the sidebar.
    internal bool? Spinner;
    internal bool Stale,ServerActive;
    internal bool FinalReply {get;set;}
    internal bool Paused {get {return TurnEvidence.Paused(Row.State);}}
    internal bool Waiting {get {return !Paused && Pending!=null && (Row.State=="inProgress" || Row.State=="completed");}}
    // A sidebar row is sometimes exposed before its status child, or
    // without that child while a selected chat is being re-rendered.
    // A missing glyph cannot invalidate recent work on this exact turn.
    internal long SecondsQuiet=-1;
    internal string Key {get {return Row.Id+"#"+Row.Turn;}}
    internal bool Running
    {
        get
        {
            if(Paused || Waiting || Row.State=="failed" || Row.State=="error") return false;
            if(Spinner==true) return true;
            if(Row.State!="inProgress") return false;
            return ServerActive || !Stale && (Spinner!=false || SecondsQuiet>=0 && SecondsQuiet<=TaskIndex.IdleLimit);
        }
    }
    public string Category
    {
        get
        {
            if(Running) return "running";
            if(Waiting) return "waiting";
            if(Row.State=="failed" || Row.State=="error") return "failed";
            if(Row.State=="completed" && FinalReply) return "done";
            return "paused";
        }
    }
    public string Badge
    {
        get
        {
            switch(Category)
            {
                case "waiting": return Pending.State;
                case "running": return Ui.T("进行中","Running");
                case "failed": return Ui.T("失败","Failed");
                case "done": return Ui.T("已完成","Done");
                default: return Ui.T("已暂停","Paused");
            }
        }
    }
    public int Rank
    {
        get { return Array.IndexOf(new[]{"waiting","running","failed","done","paused"},Category); }
    }
    public string Elapsed
    {
        get
        {
            long start;
            if(Row.State!="inProgress" || !long.TryParse(Row.Started,out start) || start<=0) return "";
            long sec=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-start;
            if(sec<0 || sec>86400*365) return "";
            return String.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}:{2:00}",sec/3600,sec/60%60,sec%60);
        }
    }
}

static class WatchFilter
{
    internal static void Apply(List<TaskEntry> tasks,HashSet<string> follows)
    {
        tasks.RemoveAll(t=>!follows.Contains(Library.Source(t.Row)));
        foreach(var item in tasks) item.Overlap.Clear();
        WorkSignals.Overlap(tasks);
    }
}

static class TaskIndex
{
    internal const long IdleLimit=15*60;
    // Use one scoped snapshot for the tray, waiting list, and notification state.
    internal static List<TaskEntry> Read(string owner,bool includeOther,bool currentOnly,bool desktopActivity=false,
        bool sidebar=false,string selected="")
    {
        var result=new List<TaskEntry>();
        var rows=Catalog.List(includeOther,owner).ToDictionary(r=>r.Id);
        if(rows.Count==0) return result;
        using(var db=new TipStore(ClientFiles.History))
        {
            var turns=db.Query(@"SELECT t.thread_id,t.turn_id,t.status,t.started_at
                FROM thread_turns t WHERE NOT EXISTS
                (SELECT 1 FROM thread_turns n WHERE t.thread_id=n.thread_id AND n.rollout_ordinal>t.rollout_ordinal)
                ORDER BY t.started_at DESC");
            foreach(string[] turn in turns)
            {
                ChatRef row;
                if(!rows.TryGetValue(turn[0],out row)) continue;
                row.State=turn[2];
                row.Turn=turn[1];
                row.Started=turn[3];
                var entry=new TaskEntry {Row=row};
                if(row.State=="completed" && (!row.Local || includeOther)) TurnEvidence.Finish(db,entry);
                if(row.State=="inProgress" && (!row.Local || includeOther))
                {
                    // Opening an old chat updates threads.updated_at and may touch
                    // the rollout file. Neither is evidence of work on a turn.
                    entry.SecondsQuiet=Age(db,row,DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                    entry.Stale=entry.SecondsQuiet<0 || entry.SecondsQuiet>IdleLimit;
                    entry.Pending=ChatData.Pending(db,new[]{row.Id,row.Title},row.Turn);
                    if(entry.Pending!=null)
                    {
                        entry.Pending.OwnerKey=owner;
                        if(row.Local) entry.Pending.Title=Ui.T("本机记录  ·  ","Local  ·  ")+entry.Pending.Title;
                    }
                    var prompt=PromptDispatch.Pending(row);
                    if(prompt!=null && entry.Pending==null)
                        entry.Pending=new BubbleInfo{OwnerKey=owner,ChatId=row.Id,Title=BubbleInfo.Clean(row.Title,80),
                            Key=row.Id+"#"+prompt.Item,State=Ui.T("等你回复","Your turn"),
                            Text=BubbleInfo.Clean(prompt.Rows[0].Title,700),Alert=true};
                    var remote=ServerPulse.Peek(row.Id);
                    entry.ServerActive=remote!=null && remote.State=="active" && remote.Waiting=="";
                    if(remote!=null && remote.State!="" && remote.State!="active") entry.Stale=true;
                    if(remote!=null && remote.Waiting!="" && entry.Pending==null)
                        entry.Pending=new BubbleInfo { ChatId=row.Id,OwnerKey=owner,State=remote.Waiting,
                            Title=BubbleInfo.Clean(row.Title,80),Text=Ui.T("请到原聊天核对请求","Review the request in the chat"),
                            Key=row.Id+"#server-"+row.Turn+"-"+remote.Waiting,Source="App Server",Alert=true };

                }
                result.Add(entry);
                rows.Remove(row.Id);
            }
        }
        if(!currentOnly || sidebar) result.AddRange(rows.Values.Select(r=>new TaskEntry{Row=r}));
        if(sidebar) SidebarActivity.Match(result,SidebarActivity.Sample());
        if(currentOnly && sidebar) result.RemoveAll(e=>e.Row.Turn=="" && !e.Running);
        foreach(var entry in result)
            if(entry.Stale && !entry.ServerActive && entry.Spinner!=true && entry.Pending==null)
                entry.Row.State="paused";
        if(!currentOnly || desktopActivity || selected!="")
        {
            var candidates=result.Where(e=>e.Row.State=="inProgress" && (includeOther || !e.Row.Local))
                .OrderByDescending(e=>e.Row.Updated);
            // A selection is a thread/turn pair. Never substitute the top
            // task when the user was inspecting a different one.
            var want=currentOnly?(selected!=""?candidates.Where(e=>e.Key==selected && e.Running):
                candidates.Where(e=>e.Running).Take(1)):candidates;
            using(var db=new TipStore(ClientFiles.History))
                foreach(var e in want)
                    e.Activity=ActivityFeed.Read(db,e.Row.Id,e.Row.Turn,e.Row.Started,null,true).Summary;
        }
        if(sidebar || !currentOnly)
        {
            try {WorkSignals.Inspect(result);}
            catch(System.IO.IOException) { /* Optional file data must never hide the task. */ }
        }
        if(ChatData.Owner()!=owner) result.Clear();
        return result.OrderBy(t=>t.Rank).ThenByDescending(t=>t.Row.Updated).ToList();
    }

    internal static bool IsStale(TipStore db,ChatRef row,long now)
    {
        long age=Age(db,row,now);
        return age<0 || age>IdleLimit;
    }

    internal static long Age(TipStore db,ChatRef row,long now)
    {
        long started;
        if(!long.TryParse(row.Started,out started) || started>now+60 || started<0) started=0;
        var last=db.Query(@"SELECT max(t) FROM (
            SELECT max(coalesce(created_at_ms,0),coalesce(started_at_ms,0),coalesce(completed_at_ms,0)) AS t
            FROM thread_items WHERE thread_id=? AND turn_id=? ORDER BY rollout_ordinal DESC LIMIT 12)",row.Id,row.Turn);
        long ms;
        if(last.Count!=0 && long.TryParse(last[0][0],out ms) && ms/1000<=now+60)
            started=Math.Max(started,ms/1000);
        return started==0?-1:Math.Max(0,now-started);
    }

    internal static bool OpenClientExists(bool includeHidden=false)
    {
        int session;
        using(var self=Process.GetCurrentProcess()) session=self.SessionId;
        foreach(var app in new[]{"Codex","ChatGPT"})
        {
            bool found=false;
            foreach(var p in Process.GetProcessesByName(app))
                using(p)
                    try
                    {
                        if(!found && p.SessionId==session && (includeHidden || p.MainWindowHandle!=IntPtr.Zero) && ClientFiles.IsDesktopClient(p.ProcessName,p.MainModule.FileName))
                            found=true;
                    }
                    catch {}
            if(found) return true;
        }
        return false;
    }
}

// One entry per unresolved question. Queueing a notification does not mean
// it has been shown. The tray history and the presentation queue are separate.
sealed class AttentionBook
{
    sealed class Note
    {
        public BubbleInfo Data;
        public bool Shown;
        public string Source;
        public DateTime At;
    }
    readonly Dictionary<string,Note> items=new Dictionary<string,Note>();
    readonly Dictionary<string,string> running=new Dictionary<string,string>();
    public string Owner {get;private set;}
    public int Waiting {get{return items.Values.Count(n=>!n.Shown);}}
    public int Count {get{return items.Count;}}
    public List<BubbleInfo> History
    {
        get{return items.Values.OrderByDescending(n=>n.At).Select(n=>n.Data).ToList();}
    }

    public void Clear()
    {
        items.Clear();
        running.Clear();
        Owner="";
    }

    public static bool Quiet(int hour,int start,int end)
    {
        return start>=0 && end>=0 && start<24 && end<24 && start!=end &&
            (start<end?hour>=start && hour<end:hour>=start || hour<end);
    }
    public static bool Muted()
    {
        return Quiet(DateTime.Now.Hour,Preferences.Number("QuietStart",-1),Preferences.Number("QuietEnd",-1));
    }

    void Add(BubbleInfo info,string source)
    {
        if(info==null || String.IsNullOrWhiteSpace(info.Key)) return;
        Note n;
        if(items.TryGetValue(info.Key,out n))
        {
            n.Data=info;
            if(source=="screen") n.At=DateTime.UtcNow;
            return;
        }
        items.Add(info.Key,new Note{Data=info,At=DateTime.UtcNow,Source=source});
    }

    public void SeenOnScreen(BubbleInfo info)
    {
        if(String.IsNullOrEmpty(Owner) || info==null || (info.OwnerKey!="" && info.OwnerKey!=Owner)) return;
        if(items.Values.Any(n=>n.Source=="question" && (n.Data.ChatId==info.ChatId ||
            (n.Data.Title==info.Title && !String.IsNullOrEmpty(info.Title))))) return;
        info.OwnerKey=Owner;
        Add(info,"screen");
    }

    public void Reconcile(string owner,List<TaskEntry> entries,bool finished,bool includeOther=false)
    {
        if(Owner!=owner) { Clear(); Owner=owner; }
        if(String.IsNullOrEmpty(owner)) return;
        var keys=new HashSet<string>();
        var active=new Dictionary<string,string>();
        foreach(var e in entries)
        {
            var row=e.Row;
            if((row.Local && !includeOther) || row.Owner!=Owner) continue;
            if(row.State=="inProgress" || e.Waiting)
            {
                active[row.Id]=row.Turn;
                if(e.Waiting)
                {
                    keys.Add(e.Pending.Key);
                    Add(e.Pending,"question");
                }
            }
            else if(finished && running.ContainsKey(row.Id) && running[row.Id]==row.Turn &&
                (e.Category=="done" || e.Category=="failed"))
            {
                Add(new BubbleInfo {Title=BubbleInfo.Clean(row.Title,64),ChatId=row.Id,OwnerKey=owner,Alert=true,
                    State=e.Badge,Key=row.Id+"#end-"+row.Turn,Source=Ui.T("任务状态","Task status"),
                    Text=e.Category=="done"?Ui.T("这轮任务已完成，点开查看结果。","Turn complete. Open the chat to review."):
                    Ui.T("这轮任务失败，请查看原聊天。","Task failed. Review the original chat.")},"end");
            }
        }
        running.Clear();
        foreach(var p in active) running.Add(p.Key,p.Value);
        foreach(var p in items.ToArray())
        {
            var n=p.Value;
            if(n.Source=="question" && !keys.Contains(p.Key) ||
                n.Source=="end" && (!finished || (DateTime.UtcNow-n.At).TotalHours>12 ||
                    !entries.Any(e=>e.Row.Owner==owner && (!e.Row.Local || includeOther) && e.Row.Id==n.Data.ChatId &&
                        e.Row.Id+"#end-"+e.Row.Turn==p.Key && (e.Category=="done" || e.Category=="failed"))) ||
                n.Source=="screen" && ((DateTime.UtcNow-n.At).TotalSeconds>22 ||
                    entries.Any(e=>e.Pending!=null && e.Pending.Title==n.Data.Title) ||
                    n.Data.ChatId!="" && !active.ContainsKey(n.Data.ChatId)))
                items.Remove(p.Key);
        }
    }

    public BubbleInfo Next()
    {
        var item=items.Values.Where(n=>!n.Shown).OrderBy(n=>n.Source=="end"?1:0).ThenBy(n=>n.At).FirstOrDefault();
        return item==null?null:item.Data;
    }
    public void MarkShown(string key)
    {
        Note note;
        if(items.TryGetValue(key,out note)) note.Shown=true;
    }
    public void ClearFinished()
    {
        foreach(var p in items.Where(x=>x.Value.Source=="end").ToList()) items.Remove(p.Key);
    }
}
