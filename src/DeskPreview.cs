using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Only a deliberate task click loads a conversation. Use the same paged
// history, operation feed, scroll anchoring and renderer as sidebar hover.
static class DeskPreview
{
    internal static BubbleInfo Load(DeskJob job,bool allowLocal)
    {
        if(Preferences.Privacy || job==null || job.Target==null) return null;
        var row=job.Target;
        if(String.IsNullOrEmpty(row.Owner) || row.Owner.Length!=64 || String.IsNullOrEmpty(row.Id) ||
            job.Key!=row.Id+"#"+row.Turn || !Catalog.Valid(row,allowLocal)) return null;
        var info=new BubbleInfo {ChatId=row.Id,OwnerKey=row.Owner,Title=job.Title,
            State=row.Local?Ui.T("本机预览","Local preview"):Ui.T("聊天预览","Preview")};
        info.History=MiniHistory.Read(info,null,false);
        if(Preferences.Privacy || info.History==null || info.History.Turns.Count==0 ||
            !Catalog.Valid(row,allowLocal)) return null;
        // The list can change while a click is being dispatched. A new
        // turn cannot silently replace a different one under the pointer.
        if(row.Turn!="" && info.History.Turns.Last().Id!=row.Turn) return null;
        return info;
    }

    internal static Rectangle Place(Rectangle icon,Rectangle area,Size size)
    {
        int left=icon.Left+(icon.Width-size.Width)/2;
        int top=icon.Top-size.Height;
        if(top<area.Top)
        {
            top=icon.Bottom;
            if(top+size.Height>area.Bottom)
            {
                left=icon.Left-area.Left>=area.Right-icon.Right?icon.Left-size.Width:icon.Right;
                top=icon.Top+(icon.Height-size.Height)/2;
            }
        }
        return DeskLayout.Fit(new Point(left,top),size,area);
    }

    internal static float Scale(Rectangle icon,Rectangle work,float dpi)
    {
        float roomX=Math.Max(icon.Left-work.Left,work.Right-icon.Right);
        float roomY=Math.Max(icon.Top-work.Top,work.Bottom-icon.Bottom);
        float beside=Math.Min(roomX/472f,work.Height/560f);
        float above=Math.Min(work.Width/472f,roomY/560f);
        return Math.Min(dpi,Math.Max(beside,above));
    }
}

sealed partial class DeskWindow
{
    TipCard reader;
    bool allowLocal;
    int previewRevision;

    void CloseReader()
    {
        previewRevision++;
        board.Loading=false;
        if(reader==null) return;
        var old=reader;
        reader=null;
        old.Dismiss();
        old.Dispose();
    }

    void ReturnToTasks(bool show)
    {
        CloseReader();
        if(IsDisposed || !Visible || data==null || Preferences.Privacy) return;
        board.Selected=board.Hot="";
        hoverAt=leaveAt=0;
        announceUntil=show?elapsed.ElapsedMilliseconds+7000:0;
        RefreshFrame(true);
    }

    async void ReadJob(DeskJob job)
    {
        if(job==null || job.Target==null || job.Target.Local && !allowLocal) return;
        int revision=++previewRevision;
        bool permit=allowLocal;
        board.Loading=true;
        try
        {
            var message=await Task.Run(()=>DeskPreview.Load(job,permit));
            if(revision!=previewRevision || IsDisposed || !Visible || Preferences.Privacy ||
                !AllowDesktop() || AttentionBook.Muted() || permit!=allowLocal || data==null ||
                board.Selected!=job.Key || message==null) return;
            var current=data.Jobs.FirstOrDefault(x=>x.Key==job.Key);
            if(current==null || current.Target==null || current.Target.Owner!=message.OwnerKey ||
                current.Target.Workspace!=job.Target.Workspace) return;
            var screen=Screen.FromRectangle(layout.Icon);
            var work=screen.WorkingArea;
            float scale=DeskPreview.Scale(layout.Icon,work,layout.Scale);
            if(scale<.5f) return;
            reader=new TipCard{Pinned=true,DeskTarget=job.Target};
            reader.PinAction=ignored=>ReturnToTasks(false);
            reader.ListAction=()=>ReturnToTasks(true);
            reader.Prepare(message,scale,dark,work.Height);
            var box=DeskPreview.Place(layout.Icon,work,reader.Size);
            reader.Present(box.Location);
            announceUntil=hoverAt=leaveAt=0;
            board.Selected="";
        }
        catch {if(revision==previewRevision && reader!=null) CloseReader();}
        finally
        {
            if(revision==previewRevision && !IsDisposed)
            {
                board.Loading=false;
                RefreshFrame(true);
                if(refresh!=null) refresh();
            }
        }
    }

    void RefreshReader()
    {
        if(reader==null) return;
        if(reader.IsDisposed || !reader.Visible || !reader.Interactive ||
            reader.DeskTarget.Local && !allowLocal)
        {
            CloseReader();
            return;
        }
        reader.RefreshTheme(dark);
        reader.Pulse();
    }
}

sealed partial class TipCard
{
    internal Action ListAction;
    internal ChatRef DeskTarget;

    void DrawListBack(Graphics g,Color ink)
    {
        using(var fill=new SolidBrush(Color.FromArgb(21,ink))) g.FillEllipse(fill,15,15,36,36);
        using(var pen=new Pen(ink,2f))
        {
            pen.StartCap=pen.EndCap=System.Drawing.Drawing2D.LineCap.Round;
            pen.LineJoin=System.Drawing.Drawing2D.LineJoin.Round;
            g.DrawLines(pen,new[]{ new PointF(36,26),new PointF(29,33),new PointF(36,40) });
        }
    }
}
