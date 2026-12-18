using System;
using System.Collections.Generic;
using System.Linq;

sealed class ShelfItem
{
    internal readonly RelayDraft Draft;
    internal readonly DateTime Expires;
    internal readonly Review Check;
    internal bool Approved=false,Pending=false;
    internal string Text {get {return Check.Safe;}}
    internal string Caption
    {
        get {return Draft.Shared!=null?Draft.Shared.Label:
            Draft.Source==null?Ui.T("片段","Snippet"):Handoff.Label(Draft.Kind);}
    }
    internal bool NeedsReview {get{return Check.Sensitive && !Approved;}}
    internal ShelfItem(RelayDraft draft,DateTime now)
    {
        Draft=draft;
        Expires=now.AddMinutes(30);
        Check=Review.Inspect(draft.Text);
        if(String.IsNullOrWhiteSpace(Check.Safe) || Check.Safe.Length>RelayDraft.Max)
            throw new InvalidOperationException(Ui.T("正文长度超限，请缩小范围","Shorten the selection"));
        draft.Text=Check.Safe;
        draft.Title=Review.Inspect(draft.Title??"").Masked;
    }
}

sealed class Shelf
{
    internal const int Capacity=40;
    readonly List<ShelfItem> items=new List<ShelfItem>();
    internal List<ShelfItem> List {get{return items.ToList();}}
    internal int Count {get{return items.Count;}}
    internal bool Has(ShelfItem item) {return item!=null && items.Contains(item);}
    internal ShelfItem Put(RelayDraft draft,DateTime now,ShelfItem replace=null)
    {
        var entry=new ShelfItem(draft,now);
        int at=items.IndexOf(replace);
        if(at<0 && items.Count>=Capacity ||
            items.Sum(a=>(long)a.Text.Length)+entry.Text.Length-(at<0?0:replace.Text.Length)>24*1024*1024)
            throw new InvalidOperationException(Ui.T("暂存架已满，请先移除部分内容","Shelf full. Remove some items first."));
        if(at<0) items.Add(entry);
        else items[at]=entry;
        return entry;
    }
    internal bool Shift(ShelfItem item,int distance)
    {
        int at=items.IndexOf(item),next=at+distance;
        if(at<0 || next<0 || next>=items.Count) return false;
        items.RemoveAt(at);
        items.Insert(next,item);
        return true;
    }
    internal void Clear() {items.Clear();}
    internal void Remove(ShelfItem item) {items.Remove(item);}
    internal bool Expire(DateTime now) {return items.RemoveAll(e=>e.Expires<=now)>0;}
    internal void Revoke() {items.RemoveAll(e=>e.Draft.Restricted);}
    internal static string Together(IList<ShelfItem> lines)
    {
        if(lines.Count==0) return "";
        if(lines.Count==1) return lines[0].Text;
        if(lines.Sum(i=>(long)i.Text.Length)>RelayDraft.Max) throw new InvalidOperationException(
            Ui.T("合并后过长，请分批拖出","Selection too long. Drag in smaller groups."));
        return String.Join("\r\n\r\n---\r\n\r\n",lines.Select((i,n)=>"## "+(n+1)+" · "+i.Draft.Title+"\r\n\r\n"+i.Text));
    }
    internal bool Confirm(IList<ShelfItem> lines)
    {
        if(lines.Count==0 || lines.Any(i=>!Has(i))) return false;
        if(!Library.Confirm(lines.Select(i=>i.Draft.Mark))) return false;
        foreach(var item in lines) Remove(item);
        return true;
    }
}
