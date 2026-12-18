using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Relay
{
    internal static Relay Current;
    internal readonly Shelf shelf=new Shelf();
    internal ShelfItem staged;
    internal bool Ready {get{return !busy && !picking && !previewing && !IsDisposed && !Preferences.Privacy;}}
    internal bool MayReadLocal {get{return PermitLocal;}}
    internal bool Dark {get{return tips!=null && TipCard.DarkMode(tips.Theme);}}
    ShelfWindow desk;
    long sweep;

    internal void ShowShelf(ShelfItem select=null,bool favorites=false)
    {
        if(!Ready) return;
        if(desk==null || desk.IsDisposed) desk=new ShelfWindow(this,Dark);
        desk.Reload(select,favorites);
        if(!desk.Visible) desk.Show();
        if(desk.WindowState==FormWindowState.Minimized) desk.WindowState=FormWindowState.Normal;
        desk.Activate();
    }

    void ShelfChanged(ShelfItem select=null)
    {
        if(desk!=null && !desk.IsDisposed) desk.Reload(select,false);
        Invalidate();
    }

    internal void Discard(ShelfItem item)
    {
        if(item==null) return;
        shelf.Remove(item);
        if(staged==item) ClearItem();
    }

    internal void EmptyShelf()
    {
        shelf.Clear();
        Reset();
        ShelfChanged();
    }

    void SweepShelf()
    {
        if(session.ElapsedMilliseconds<sweep || busy || previewing) return;
        sweep=session.ElapsedMilliseconds+2000;
        if(shelf.Expire(DateTime.UtcNow))
        {
            if(staged!=null && !shelf.Has(staged)) Reset();
            ShelfChanged();
        }
    }

    internal ShelfItem StageDraft(RelayDraft draft,ShelfItem replace)
    {
        if(Preferences.Privacy)
            throw new InvalidOperationException(Ui.T("请先关闭隐私模式","Disable privacy mode first"));
        var item=shelf.Put(draft,DateTime.UtcNow,replace);
        FocusItem(item);
        Diagnostics.Accepted();
        ShelfChanged(item);
        return item;
    }

    internal void FocusItem(ShelfItem item)
    {
        if(!shelf.Has(item) || Preferences.Privacy) return;
        StopWaiting();
        var draft=item.Draft;
        staged=item;
        shared=draft.Shared;
        loaded=draft.Source;
        choices=null;
        kind=draft.Kind;
        rowHash="";
        rowTitle=Transcript.Abbreviate(draft.Title,72);
        url=draft.IsLink?item.Text:"";
        body=draft.IsLink?"":item.Text;
        if(loaded!=null) SetMode(draft.IsLink);
        else
        {
            payload=item.Text;
            link=draft.IsLink;
            useLink.Checked=link;
            useMd.Checked=!link;
        }
        Hint(item.NeedsReview?Ui.T("拖出前请检查  ·  ","Review first  ·  ")+item.Check.Warning:
            draft.Shared!=null?rowTitle:item.Caption+"  ·  "+rowTitle);
        Reveal();
    }

    void ShelfMenu()
    {
        var show=new ToolStripMenuItem(Ui.T("暂存架 · 合并拖出","Shelf · Combine & drag"),null,(s,e)=>ShowShelf());
        var saved=new ToolStripMenuItem(Ui.T("收藏夹","Favorites"),null,(s,e)=>ShowShelf(null,true));
        var text=new ToolStripMenuItem(Ui.T("接收选中的正文","Receive selected text"),null,(s,e)=>
        {
            if(!Ready) return;
            showSelection=session.ElapsedMilliseconds+30000;
            if(Native.IsChat(Native.GetForegroundWindow()) && active) ShowSelectionPad(host);
        });
        menu.Items.Insert(0,new ToolStripSeparator());
        menu.Items.Insert(0,text);
        menu.Items.Insert(0,saved);
        menu.Items.Insert(0,show);
        menu.Opened+=(s,e)=>
        {
            show.Text=Ui.T("暂存架 · 合并拖出","Shelf · Combine & drag")+"  ("+shelf.Count+")";
            text.Enabled=show.Enabled=saved.Enabled=Ready;
        };
    }

    // All direct drags go through the same review, drop and receipt logic.
    // Non-ChatGPT applications get plain Unicode only. Their content is
    // never read back. Confirmation for those apps stays in the user's hands.
    internal async Task<bool> Export(Control origin,IList<ShelfItem> entries,string value,bool complete,bool reviewedMask=false)
    {
        if(!Ready || entries.Count==0 || String.IsNullOrWhiteSpace(value) ||
            entries.Any(i=>!shelf.Has(i) || i.Expires<=DateTime.UtcNow)) return false;
        var question=entries.FirstOrDefault(i=>i.NeedsReview);
        var check=Review.Inspect(value);
        if(question!=null && (!reviewedMask || complete || check.Safe!=value || check.Masked!=value))
        {ShowShelf(question);return false;}
        if(check.Safe!=value)
        {
            StageDraft(RelayDraft.Snippet(Ui.T("检查后的节选","Reviewed excerpt"),check.Safe),null);
            ShowShelf(staged);
            return false;
        }
        if(complete && value!=Shelf.Together(entries)) complete=false;
        busy=true;
        try
        {
            var obj=new DataObject();
            obj.SetText(value,TextDataFormat.UnicodeText);
            var effect=origin.DoDragDrop(obj,DragDropEffects.Copy);
            if(IsDisposed || Preferences.Privacy) return false;
            bool accepted=(effect&DragDropEffects.Copy)!=0;
            if(!accepted)
            {
                Diagnostics.Retry();
                Hint(Ui.T("未接收 · 已保留在暂存架","No drop · Saved on shelf"));
                return false;
            }
            if(!complete) return true;
            var point=Cursor.Position;
            var target=Native.GetForegroundWindow();
            bool delivered=await DropVisible(target,point,value,false);
            if(IsDisposed || Preferences.Privacy) return false;
            if(!delivered || !Delivered(entries))
            {
                foreach(var i in entries) if(shelf.Has(i)) i.Pending=true;
                Hint(Ui.T("核对后在暂存架点「已送达」","Review, then confirm on shelf"));
                if(desk!=null && !desk.IsDisposed) desk.PendingChanged();
            }
            return true;
        }
        finally
        {
            busy=false;
            if(!IsDisposed) {pressed=Native.Down(1);Invalidate();}
        }
    }

    internal bool Delivered(IList<ShelfItem> entries)
    {
        if(!shelf.Confirm(entries)) return false;
        if(entries.Contains(staged)) {ClearItem();Hide();}
        ShelfChanged();
        return true;
    }

    internal async Task<bool> Direct(Control origin,RelayDraft draft,bool drag)
    {
        if(!Ready || draft==null || draft.Restricted && !PermitLocal) return false;
        ClearItem();
        var entry=StageDraft(draft,null);
        if(!drag || entry.NeedsReview || !Native.Down(1))
        {
            ShowShelf(entry);
            return false;
        }
        return await Export(origin,new[]{entry},entry.Text,true);
    }

    internal void StageRow(ChatRef row,ShareKind format)
    {
        if(Ready) LoadTransfer(null,row,format);
    }

    void RevokeLocal()
    {
        shelf.Revoke();
        if(staged!=null && !shelf.Has(staged)) Reset();
        ShelfChanged();
    }

    void CloseWorkspaces()
    {
        if(desk!=null && !desk.IsDisposed) desk.Close();
        foreach(var w in editors.Values.ToList()) w.Close();
        if(finder!=null && !finder.IsDisposed) finder.Close();
        CloseTrace();
    }
}
