using System;
using System.Collections.Generic;
using System.Linq;

// The counter belongs to the local Windows profile. No login, title, path,
// message text, question, or creator identity is needed to build it. Only
// authorized TaskEntry objects may supply a clickable job or notification.
sealed class DeviceActivity
{
    readonly Dictionary<string,bool> active=new Dictionary<string,bool>();
    readonly Dictionary<string,string[]> records=new Dictionary<string,string[]>();
    internal int Count {get{return active.Count;}}
    internal static DeviceActivity Read()
    {
        var result=new DeviceActivity();
        HashSet<string> ids;
        using(var index=new TipStore(ClientFiles.State))
            ids=new HashSet<string>(index.Query("SELECT id FROM threads WHERE "+ChatData.VisibleChats).Select(r=>r[0]));
        long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        using(var db=new TipStore(ClientFiles.History))
        {
            db.Query("BEGIN");
            var turns=db.Query(@"SELECT t.thread_id,t.turn_id,t.started_at FROM thread_turns t
                WHERE t.status='inProgress' AND NOT EXISTS
                (SELECT 1 FROM thread_turns n WHERE n.thread_id=t.thread_id AND n.rollout_ordinal>t.rollout_ordinal)");
            foreach(var turn in turns)
            {
                if(!ids.Contains(turn[0]) || turn[1]=="") continue;
                var r=new ChatRef{Id=turn[0],Turn=turn[1],Started=turn[2]};
                var live=ServerPulse.Peek(r.Id);
                if((live==null || live.State!="active") && TaskIndex.IsStale(db,r,now)) continue;
                // A question remains pending until the next user message,
                // including when the agent continues sending progress notes.
                bool waiting=live!=null && live.Waiting!="" || db.Query(@"SELECT 1 FROM thread_items i
                    WHERE i.thread_id=? AND i.turn_id=? AND i.item_type='agentMessage'
                    AND json_valid(i.item_json) AND json_array_length(i.item_json,'$.questions')>0
                    AND NOT EXISTS(SELECT 1 FROM thread_items u WHERE u.thread_id=i.thread_id
                        AND u.item_type='userMessage' AND u.rollout_ordinal>i.rollout_ordinal) LIMIT 1",r.Id,r.Turn).Count>0;
                result.active[r.Id]=waiting;
                result.records[r.Id]=turn;
            }
            db.Query("COMMIT");
        }
        return result;
    }
    internal static DeviceActivity TryRead()
    {
        if(Preferences.Privacy || Preferences.Flag("FollowOnly")) return null;
        try {return Read();} catch {return null;}
    }

    // Use the very same catalog permission as the full task center. A
    // missing sidebar or an optional file/operation read must not remove
    // an otherwise readable, active chat after a workspace switch.
    internal List<TaskEntry> Accessible(string owner,bool permit)
    {
        if(Preferences.Privacy || String.IsNullOrEmpty(owner)) return null;
        var result=new List<TaskEntry>();
        foreach(var row in Catalog.List(permit,owner))
        {
            string[] turn;
            if(!records.TryGetValue(row.Id,out turn)) continue;
            row.Turn=turn[1];row.State="inProgress";row.Started=turn[2];
            var item=new TaskEntry{Row=row};
            if(active[row.Id]) item.Pending=new BubbleInfo{ChatId=row.Id,OwnerKey=owner,Title=row.Title,
                Key=item.Key+"#waiting",State=Ui.T("等你回复","Your turn"),Text=Ui.T("查看问题","View question")};
            result.Add(item);
        }
        return ChatData.Owner()==owner?result:null;
    }
    internal static List<TaskEntry> ReadForDesktop(string owner,bool local,bool activity,string selected,DeviceActivity device)
    {
        List<TaskEntry> rows;
        try {rows=TaskIndex.Read(owner,local,true,activity,true,selected);}
        catch
        {
            if(device==null) throw;
            return device.Accessible(owner,local);
        }
        if(device==null || !local || Preferences.Privacy || rows==null || device.Count==0) return rows;
        var known=new HashSet<string>(rows.Select(e=>e.Row.Id));
        if(device.active.Keys.Any(id=>!known.Contains(id)))
        {
            var extra=device.Accessible(owner,local);
            if(extra!=null) rows.AddRange(extra.Where(e=>!known.Contains(e.Row.Id)));
        }
        return rows;
    }

    internal static DeskStatus Combine(DeskStatus view,List<TaskEntry> scoped,DeviceActivity device)
    {
        var status=view??new DeskStatus{Phase=DeskPhase.Checking};
        if(device==null)
        {
            if(status.Phase==DeskPhase.Idle && !Preferences.Flag("FollowOnly")) status.Phase=DeskPhase.Checking;
            return status;
        }
        status.CurrentOnly=false;
        var known=new HashSet<string>(scoped==null?Enumerable.Empty<string>():scoped.Select(x=>x.Row.Id));
        foreach(var pair in device.active)
        {
            if(known.Contains(pair.Key)) continue;
            if(pair.Value) status.Waiting++; else status.Running++;
        }
        if(status.Phase==DeskPhase.Checking || status.Phase==DeskPhase.Idle ||
            (status.Phase!=DeskPhase.Waiting && status.Phase!=DeskPhase.Running && status.Running+status.Waiting>0))
        {
            if(status.Waiting+status.Running>0)
            {
                status.Phase=status.Running>0?DeskPhase.Running:DeskPhase.Waiting;
                status.Reason=status.Title=status.Detail=status.Elapsed="";
                status.Announce=false;
            }
        }
        return status;
    }
}
