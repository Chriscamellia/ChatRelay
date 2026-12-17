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
    public string Category
    {
        get
        {
            if(Pending!=null) return "waiting";
            if(Row.State=="inProgress") return "running";
            if(Row.State=="failed" || Row.State=="error") return "failed";
            if(Row.State=="completed") return "done";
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

static class TaskIndex
{
    // Use one scoped snapshot for the tray, waiting list, and notification state.
    internal static List<TaskEntry> Read(string owner,bool includeOther,bool currentOnly)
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
                if(row.State=="inProgress" && (!row.Local || includeOther))
                {
                    entry.Pending=ChatData.Pending(db,new[]{row.Id,row.Title},row.Turn);
                    if(entry.Pending!=null)
                    {
                        entry.Pending.OwnerKey=owner;
                        if(row.Local) entry.Pending.Title=Ui.T("本机记录  ·  ","Local  ·  ")+entry.Pending.Title;
                    }
                    var remote=ServerPulse.Peek(row.Id);
                    if(remote!=null && remote.Waiting!="" && entry.Pending==null)
                        entry.Pending=new BubbleInfo { ChatId=row.Id,OwnerKey=owner,State=remote.Waiting,
                            Title=BubbleInfo.Clean(row.Title,80),Text=Ui.T("请到原聊天核对请求","Review the request in the chat"),
                            Key=row.Id+"#server-"+row.Turn+"-"+remote.Waiting,Source="App Server",Alert=true };
                    if(!currentOnly)
                    {
                        var feed=ActivityFeed.Read(db,row.Id,row.Turn,row.Started,null,true);
                        entry.Activity=feed.Summary;
                    }
                }
                result.Add(entry);
                rows.Remove(row.Id);
            }
        }
        if(!currentOnly) result.AddRange(rows.Values.Select(r=>new TaskEntry{Row=r}));
        if(ChatData.Owner()!=owner) result.Clear();
        return result.OrderBy(t=>t.Rank).ThenByDescending(t=>t.Row.Updated).ToList();
    }

    internal static bool OpenClientExists()
    {
        foreach(var app in new[]{"Codex","ChatGPT"})
        {
            bool found=false;
            foreach(var p in Process.GetProcessesByName(app))
                using(p)
                    try
                    {
                        if(!found && p.MainWindowHandle!=IntPtr.Zero && ClientFiles.IsDesktopClient(p.ProcessName,p.MainModule.FileName))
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
            if(row.State=="inProgress")
            {
                active[row.Id]=row.Turn;
                if(e.Pending!=null)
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
                n.Source=="end" && (DateTime.UtcNow-n.At).TotalHours>12 ||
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
