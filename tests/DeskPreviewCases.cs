using System;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

static partial class Suite
{
    static void DeskPreviewChecks()
    {
        using(var p=new Profile())
        {
            string owner=ChatData.Owner();
            var source=TaskIndex.Read(owner,true,true);
            var running=source.Single(t=>t.Row.Id==p.Id);
            var alt=source.Single(t=>t.Row.Id==p.OtherId);
            var first=source.Single(t=>t.Row.Id=="old");
            var second=source.Single(t=>t.Row.Id=="fresh");
            alt.Spinner=first.Spinner=second.Spinner=true;
            var model=new DeskTracker().Read(owner,source,false,true,1,false,true,true);
            var one=model.Jobs.Single(t=>t.Target.Id==first.Row.Id);
            var two=model.Jobs.Single(t=>t.Target.Id==second.Row.Id);
            var cross=model.Jobs.Single(t=>t.Target.Id==p.OtherId);
            var chosen=model.Jobs.Single(t=>t.Target.Id==p.Id);
            Expect(one.Title==two.Title && DeskPreview.Load(one,false).ChatId=="old" &&
                DeskPreview.Load(two,false).ChatId=="fresh","preview uses the exact ID for same-name chats");
            Expect(DeskPreview.Load(cross,false)==null && DeskPreview.Load(cross,true).ChatId==p.OtherId,
                "preview permission rechecked on click");
            var result=DeskPreview.Load(chosen,false);
            var hover=ChatData.Hover(running.Row.Title,false,false,true,running.Row.Id);
            Expect(hover.History.Turns.Select(t=>t.Id).SequenceEqual(result.History.Turns.Select(t=>t.Id)) &&
                result.History.Feed.Summary==hover.History.Feed.Summary,"same rounds and operations as hover");
            Expect(result.History.Turns.Last().Items.Any(m=>m.Type=="user") &&
                result.History.Turns.Last().Items.Any(m=>m.Text=="Background update"),"user and visible assistant messages");
            Expect(MiniHistory.Read(result,result.History,true).Turns.Count==11,"reader can load earlier turns");
            Preferences.Privacy=true;
            try {Expect(DeskPreview.Load(chosen,true)==null,"privacy suppresses even a permitted direct click");}
            finally {Preferences.Privacy=false;}
            var original=chosen.Key;
            chosen.Key="wrong";
            Expect(DeskPreview.Load(chosen,false)==null,"mismatched task never opens");
            chosen.Key=original;
            p.Execute(Profile.History,"INSERT INTO thread_turns VALUES('"+p.Id+"','new','inProgress',12,1)");
            Expect(DeskPreview.Load(chosen,false)==null,"do not substitute a new turn during click");
            p.SetWorkspace("different");
            Expect(DeskPreview.Load(cross,true)==null,"sign-in change invalidates old selection");
        }
        foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
        foreach(var area in new[]{new Rectangle(-1920,-250,1920,1050),new Rectangle(0,0,1366,720),new Rectangle(0,0,860,660)})
        foreach(var corner in new[]{area.Location,new Point(area.Right,area.Bottom),new Point(area.Left+area.Width/2,area.Top+area.Height/2)})
        {
            var icon=DeskLayout.Place(DeskMode.Bonnet,dpi,corner,area,false,false).Icon;
            float scale=DeskPreview.Scale(icon,area,dpi);
            var pos=DeskPreview.Place(icon,area,new Size((int)(scale*472),(int)(scale*560)));
            Expect(area.Contains(pos) && !pos.IntersectsWith(icon),"preview anchored by the kitten");
        }
    }
}

sealed partial class TipCard
{
    internal void VerifyLocalWheel()
    {
        float latest=offset;
        var wheel=Message.Create(Handle,0x20a,new IntPtr(120<<16),IntPtr.Zero);
        WndProc(ref wheel);
        if(offset>=latest || wheel.Result!=IntPtr.Zero) throw new Exception("Local wheel failed");
        float before=offset;
        var updated=MiniHistory.Read(info,info.History,false);
        ReplaceHistory(updated,false);
        if(!info.History.Turns.Last().Items.Any(i=>i.Text=="New progress from the task"))
            throw new Exception("New progress not loaded");
        if(Math.Abs(before-offset)>1) throw new Exception("Lost reading position");
        Navigate(3);
        if(Math.Abs(offset-Limit)>1) throw new Exception("Latest failed");
        Navigate(1);
        if(offset>=Limit) throw new Exception("Previous round failed");
        Navigate(2);
        if(Current()!=jumps.Count-1) throw new Exception("Next round failed");
        Navigate(3);
    }
    internal void PressReaderButton(bool back)
    {
        var hit=new Point((int)((back?49:429)*k),(int)(46*k));
        var click=new MouseEventArgs(MouseButtons.Left,1,hit.X,hit.Y,0);
        OnMouseDown(click);
        OnMouseUp(click);
        OnMouseClick(click);
    }
}

sealed partial class DeskWindow
{
    internal static async Task VerifyReader(Profile p,bool dark)
    {
        var owner=ChatData.Owner();
        var snapshot=TaskIndex.Read(owner,false,true);
        var status=new DeskTracker().Read(owner,snapshot,false,true,1,false,true,false);
        var job=status.Jobs.Single(j=>j.Target.Id==p.Id);
        status.Jobs.Clear();
        status.Jobs.Add(job);
        var before=Form.ActiveForm;
        using(var window=new DeskWindow(()=>{},()=>{}))
        {
            window.UpdateStatus(DeskMode.Pastry,status,dark);
            for(int attempt=0;attempt<2;attempt++)
            {
                window.ActivateTarget(DeskBoard.Icon);
                var view=window.layout;
                var pt=window.PointToClient(new Point(view.Panel.X+(int)(80*view.Scale),view.Panel.Y+(int)(68*view.Scale)));
                var click=new MouseEventArgs(MouseButtons.Left,1,pt.X,pt.Y,0);
                window.OnMouseDown(click);
                window.OnMouseUp(click);
                for(int n=0;n<80 && window.reader==null && window.board.Loading;n++) await Task.Delay(25);
                var reader=window.reader;
                if(reader==null || !reader.Interactive || !reader.Visible || reader.DeskTarget.Id!=p.Id ||
                    window.expanded || Form.ActiveForm!=before) throw new Exception("Non-activating exact chat preview failed");
                if(attempt==0)
                {
                    p.Item("agentMessage",82,@"{""phase"":""commentary"",""text"":""New progress from the task""}",p.Now+1);
                    reader.VerifyLocalWheel();
                }
                reader.PressReaderButton(attempt==0);
                if(window.reader!=null || !reader.IsDisposed || (attempt==0 && !window.expanded))
                    throw new Exception("Back or dismissal failed");
            }
            window.ActivateTarget(DeskBoard.Icon);
            window.ActivateTarget(job.Key);
            window.Dismiss();
            await Task.Delay(100);
            if(window.reader!=null || window.Visible) throw new Exception("Late preview reopened a dismissed task");
        }
    }
}
