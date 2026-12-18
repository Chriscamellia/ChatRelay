using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class Change
{
    internal string Name="",Kind="",FileKey="",ToKey="",Destination="",State="";
    internal string Label
    {
        get
        {
            switch(Kind)
            {
                case "add":case "create": return Ui.T("新增","Added");
                case "delete":case "remove":return Ui.T("删除","Deleted");
                case "rename":return Ui.T("移动","Moved");
                case "update":case "modify":return Ui.T("修改","Modified");
                default:return Ui.T("更改","Changed");
            }
        }
    }
    internal static string Identity(string cwd,string file)
    {
        if(String.IsNullOrEmpty(file) || file.IndexOf('\0')>=0 || file.Contains("://")) return "";
        try
        {
            var path=file.Replace('/','\\');
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal)) path=path.Substring(4);
            string root=(cwd??"").Replace('/','\\');
            if(root.StartsWith(@"\\?\",StringComparison.Ordinal)) root=root.Substring(4);
            if(!Regex.IsMatch(path,@"^[A-Za-z]:\\"))
            {
                if(Path.IsPathRooted(path) || !Regex.IsMatch(root,@"^[A-Za-z]:\\")) return "";
                path=Path.Combine(root,path);
            }
            if(path.Substring(2).Contains(":")) return "";
            // Lexical Windows paths only. Do not probe the target, follow a
            // junction, read file bodies or expose the full path to a toast.
            return Library.Hash(Path.GetFullPath(path).TrimEnd('\\').ToUpperInvariant());
        }
        catch {return "";}
    }

    internal static List<Change> Read(TipStore db,ChatRef row,string turn)
    {
        var seen=new HashSet<string>();
        var result=new List<Change>();
        var entries=db.Query(@"SELECT json_extract(c.value,'$.path'),coalesce(json_extract(c.value,'$.kind.type'),
            json_extract(c.value,'$.kind')),coalesce(json_extract(c.value,'$.kind.move_path'),
            json_extract(c.value,'$.kind.movePath')),json_extract(i.item_json,'$.status')
            FROM thread_items i, json_each(i.item_json,'$.changes') c WHERE i.thread_id=? AND i.turn_id=?
            AND i.item_type='fileChange' AND json_valid(i.item_json) AND c.type='object'
            AND json_extract(i.item_json,'$.status') IN ('completed','inProgress')
            ORDER BY i.rollout_ordinal DESC,c.key",row.Id,turn);
        foreach(var r in entries)
        {
            string name=ActivityFeed.Leaf(r[0]);
            string target=ActivityFeed.Leaf(r[2]);
            if(name=="" || r[2]!="" && target=="") continue;
            string kind=target!=""?"rename":r[1];
            if(!seen.Add(r[0]+"\n"+kind+"\n"+r[2])) continue;
            result.Add(new Change {Name=name,Kind=kind,Destination=target,State=r[3],
                FileKey=Identity(row.Folder,r[0]),ToKey=Identity(row.Folder,r[2])});
        }
        return result;
    }
}

static class WorkSignals
{
    internal static bool Repeating(TipStore db,ChatRef row)
    {
        var jobs=db.Query(@"SELECT json_extract(item_json,'$.status'),json_extract(item_json,'$.exitCode'),
            json_extract(item_json,'$.command') FROM thread_items WHERE thread_id=? AND turn_id=?
            AND item_type='commandExecution' AND json_valid(item_json) AND json_extract(item_json,'$.status')
            IN ('failed','completed') ORDER BY rollout_ordinal DESC LIMIT 3",row.Id,row.Turn);
        return jobs.Count==3 && jobs[0][2]!="" && jobs.All(c=>c[2]==jobs[0][2] &&
            (c[0]=="failed" || c[1]!="" && c[1]!="0"));
    }
    internal static void Inspect(List<TaskEntry> entries)
    {
        var active=entries.Where(e=>e.Running && e.Row.State=="inProgress" && e.Row.Turn!="").ToList();
        if(active.Count==0) return;
        using(var db=new TipStore(ClientFiles.History))
        {
            foreach(var entry in active)
            {
                entry.Repeating=Repeating(db,entry.Row);
                if(active.Count>1) entry.Changes=Change.Read(db,entry.Row,entry.Row.Turn);
            }
        }
        Overlap(active);
    }

    internal static void Overlap(IEnumerable<TaskEntry> active)
    {
        var hits=new Dictionary<string,List<TaskEntry>>();
        foreach(var task in active.Where(t=>t.Running))
        {
            foreach(var change in task.Changes)
                foreach(var key in new[]{change.FileKey,change.ToKey}.Where(k=>k!=""))
                {
                    List<TaskEntry> records;
                    if(!hits.TryGetValue(key,out records)) hits[key]=records=new List<TaskEntry>();
                    if(records.Any(r=>r.Row.Id==task.Row.Id)) continue;
                    records.Add(task);
                }
        }
        foreach(var pair in hits.Where(p=>p.Value.Count>1))
            foreach(var e in pair.Value)
            {
                var same=e.Changes.First(c=>c.FileKey==pair.Key || c.ToKey==pair.Key);
                string file=same.FileKey==pair.Key?same.Name:same.Destination;
                if(!e.Overlap.Contains(file)) e.Overlap.Add(file);
            }
    }

    internal static string Summary(IEnumerable<TaskEntry> source)
    {
        var rows=source.ToList();
        return Ui.T("运行 ","Running ")+rows.Count(x=>x.Running)+"   "+
            Ui.T("待答 ","Waiting ")+rows.Count(x=>!x.Running && x.Pending!=null)+"   "+
            Ui.T("完成 ","Done ")+rows.Count(x=>x.Category=="done")+"   "+
            Ui.T("异常 ","Issues ")+rows.Count(x=>x.Category=="failed" || x.Warning!="")+"   "+
            Ui.T("暂停 ","Paused ")+rows.Count(x=>x.Paused);
    }
}

sealed class TraceWindow : Surface
{
    readonly ChatRef target;
    readonly string turn;
    readonly Relay relay;
    readonly Label title,subtitle;
    readonly ListBox rows;
    readonly Timer clock=new Timer{Interval=1800};
    bool refreshing;
    internal TraceWindow(Relay app,ChatRef row,string turnId,Rectangle anchor)
        :base(app.Dark,Ui.T("文件记录","File activity"),442,420,350,260)
    {
        target=row;turn=turnId;relay=app;
        title=LabelFor(BubbleInfo.Clean(row.Title,70));title.Font=heading;title.BackColor=BackColor;
        subtitle=LabelFor("");subtitle.BackColor=BackColor;subtitle.ForeColor=muted;
        rows=Attach(new ListBox{BorderStyle=BorderStyle.None,IntegralHeight=false,DrawMode=DrawMode.OwnerDrawFixed,
            ItemHeight=D(42),AccessibleName=T("本轮修改记录","File changes this turn")});
        rows.DrawItem+=(s,e)=>
        {
            if(e.Index<0 || e.Index>=rows.Items.Count) return;
            var change=(Change)rows.Items[e.Index];
            bool active=change.State=="inProgress";
            var rect=e.Bounds;
            using(var fill=new SolidBrush(e.Index%2==0?card:BackColor)) e.Graphics.FillRectangle(fill,rect);
            Line(e.Graphics,change.Label,strong,change.Kind=="delete"?warning:accent,D(13),rect.Y,D(72),rect.Height);
            Line(e.Graphics,change.Name+(change.Destination==""?"":" → "+change.Destination),normal,ink,D(93),rect.Y,rect.Width-D(124),rect.Height);
            if(active) Line(e.Graphics,"…",strong,accent,rect.Width-D(27),rect.Y,D(25),rect.Height);
        };
        Resize+=(s,e)=>Arrange();Arrange();
        StartPosition=FormStartPosition.Manual;
        Location=DeskLayout.Fit(anchor.Location,Size,Screen.FromRectangle(anchor).WorkingArea).Location;
        clock.Tick+=(s,e)=>ReadChanges();
        Shown+=(s,e)=>{ReadChanges();clock.Start();};
        FormClosed+=(s,e)=>clock.Dispose();
    }
    void Arrange()
    {
        Place(title,16,10,W-32,34);Place(subtitle,16,42,W-32,35);
        Place(rows,16,79,W-32,H-94);
    }
    async void ReadChanges()
    {
        if(refreshing) return;
        refreshing=true;
        try
        {
            bool permit=relay.MayReadLocal;
            var data=await Task.Run(()=>
            {
                if(!Catalog.Valid(target,permit)) return null;
                using(var db=new TipStore(ClientFiles.History)) return Change.Read(db,target,turn);
            });
            if(IsDisposed) return;
            if(data==null || !Catalog.Valid(target,relay.MayReadLocal) || Preferences.Privacy) {Close();return;}
            int index=rows.TopIndex;
            rows.BeginUpdate();
            try
            {
                rows.Items.Clear();rows.Items.AddRange(data.Cast<object>().ToArray());
                if(index>=0 && index<rows.Items.Count) rows.TopIndex=index;
            }
            finally {rows.EndUpdate();}
            subtitle.Text=data.Count==0?T("本轮还没有可显示的文件记录","No visible file changes for this turn"):
                data.Count+T(" 条变更 · 本轮 · 仅文件名"," changes · This turn · Names only");
        }
        catch {if(!IsDisposed) Close();}
        finally {refreshing=false;}
    }
}

partial class Relay
{
    TraceWindow trace;
    internal void ShowTrace(ChatRef row,string turn,Rectangle anchor)
    {
        CloseTrace();
        trace=new TraceWindow(this,row,turn,anchor);
        ShowRequestedTool(trace);
    }
    void CloseTrace(){if(trace!=null && !trace.IsDisposed) trace.Close();}
}
