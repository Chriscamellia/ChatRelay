using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

// A row is addressed by thread and turn, never by its position or title.
// Nothing in this view opens the original chat or sends a reply.
sealed class DeskBoard
{
    internal const int RowTop=44,RowHeight=46;
    internal const string More=":next",Less=":previous",Back=":back",Hub=":activity",Icon=":icon";
    internal int Page;
    internal bool Loading;
    internal string Selected="",Hot="";
    readonly List<string> order=new List<string>();

    internal void Clear()
    {
        Loading=false;
        Page=0;
        Selected=Hot="";
        order.Clear();
    }

    internal void Bind(List<DeskJob> jobs,int capacity)
    {
        var keys=new HashSet<string>(jobs.Select(j=>j.Key));
        if(!keys.Contains(Selected)) Selected="";
        order.RemoveAll(k=>!keys.Contains(k));
        var added=new HashSet<string>(order);
        foreach(var j in jobs) if(added.Add(j.Key)) order.Add(j.Key);
        if(Selected!="") Page=order.IndexOf(Selected)/Math.Max(1,capacity);
        Page=Math.Max(0,Math.Min(Page,Pages(capacity)-1));
    }

    internal int Pages(int capacity) {return (order.Count+capacity-1)/Math.Max(1,capacity);}
    internal DeskJob Row(List<DeskJob> jobs,int capacity,int index)
    {
        int at=Page*capacity+index;
        if(at<0 || at>=order.Count) return null;
        return jobs.FirstOrDefault(j=>j.Key==order[at]);
    }

    internal string At(DeskLayout layout,Point point,List<DeskJob> jobs)
    {
        if(layout.Icon.Contains(point)) return Icon;
        if(!layout.Panel.Contains(point)) return "";
        if(layout.Slots==0 || jobs.Count==0) return Hub;
        float x=(point.X-layout.Panel.X)/layout.Scale;
        float y=(point.Y-layout.Panel.Y)/layout.Scale;
        if(x<13 || x>303 || y<8 || y>layout.BoardHeight-13) return "";
        if(y<RowTop)
        {
            if(x>=192) return Hub;
            return Selected!="" && x<=160?Back:"";
        }
        if(Selected!="") return "";
        if(layout.Slots==1 && y<layout.BoardHeight-50)
        {
            var only=Row(jobs,1,0);
            return only==null?"":only.Key;
        }
        int row=(int)((y-RowTop)/RowHeight);
        if(row<layout.Slots)
        {
            var job=Row(jobs,layout.Slots,row);
            return job==null?"":job.Key;
        }
        if(Pages(layout.Slots)>1)
        {
            if(x<115 && Page>0) return Less;
            if(x>201 && Page+1<Pages(layout.Slots)) return More;
        }
        return "";
    }

    internal bool Choose(string key,List<DeskJob> jobs,int capacity)
    {
        if(key==Back) Selected="";
        else if(key==More && Page+1<Pages(capacity)) Page++;
        else if(key==Less && Page>0) Page--;
        else if(jobs.Any(j=>j.Key==key)) Selected=key;
        else return false;
        Hot="";
        return true;
    }
}
