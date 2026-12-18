using System;
using System.Threading.Tasks;
using System.Windows.Forms;

// Drives the same receipt and completion handlers as the live panel. Mouse
// messages are confined to a test form, without input injection or clipboard.
partial class Relay
{
    static void Require(bool result,string step)
    {
        if(!result) throw new Exception("Transfer: "+step);
    }

    async Task AwaitIdle()
    {
        for(int i=0;busy && i<300;i++) await Task.Delay(10);
        Require(!busy && !loading,"timeout");
    }

    internal static async Task CheckTransfers(Profile p)
    {
        using(var panel=new Relay(true))
        using(panel.useLink=new ToolStripMenuItem())
        using(panel.useMd=new ToolStripMenuItem())
        {
            panel.picking=panel.dragTarget=false;
            string first=ChatData.Owner();
            var a=new DragSource{Owner=first,Title=Profile.Example,Reliable=true,ExactId=p.Id};
            string aLink="codex://threads/"+p.Id;
            string bLink="codex://threads/"+p.OtherId;
            try
            {
                CheckSharedWindow(panel,Ui.English);
                await panel.CheckAuto(p);
                panel.EmptyShelf();
                Require(panel.StageText("Temporary snippet A") && panel.StageText("Temporary snippet B"),"private selected text");
                Require(panel.shelf.Count==2 && panel.payload=="Temporary snippet B","latest selection wins");
                panel.EmptyShelf();
                var read=new TaskCompletionSource<DragSource>();
                panel.SidebarDrop(read.Task,ShareKind.Link,null);
                for(int i=0;i<300;i++)
                    panel.OnMouseMove(new MouseEventArgs(MouseButtons.None,0,i*4,-i,0));
                Require(panel.busy && panel.payload=="","pointer movement interrupted receipt");
                read.SetResult(a);
                await panel.AwaitIdle();
                Require(panel.payload==aLink,"first link");
                panel.CompleteDrop(DragDropEffects.None,false);
                Require(panel.payload==aLink,"rejected drop discarded the item");
                panel.CompleteDrop(DragDropEffects.Move,true);
                Require(panel.payload==aLink,"unsupported drop effect consumed the item");
                panel.SelectMode(false);
                await panel.AwaitIdle();
                string text=panel.payload;
                Require(text.Contains("Example question 11") && !text.Contains("NO_DISPLAY"),"switch to Markdown");
                p.SetWorkspace("guest");
                Require(first!=ChatData.Owner() && text==panel.payload,"staged text lost on account change");
                panel.SelectMode(true);
                await panel.AwaitIdle();
                Require(panel.payload==text && !panel.link && panel.loaded.Id==p.Id,"failed conversion destroyed staged text");
                var b=new DragSource{Owner=ChatData.Owner(),Title="Other workspace",Reliable=true,ExactId=p.OtherId};
                panel.SidebarDrop(Task.FromResult(b),ShareKind.Link,null);
                await panel.AwaitIdle();
                Require(panel.payload==bLink && panel.body=="" && panel.loaded.Id==p.OtherId,"A in B");
                Require(panel.shelf.Count==2 && panel.shelf.List[0].Text==text && panel.shelf.List[1].Text==bLink,
                    "separate A and B after changing login");
                panel.CompleteDrop(DragDropEffects.Copy,false);
                Require(panel.payload==bLink,"reported copy without draft text");
                panel.CompleteDrop(DragDropEffects.Copy,true);
                Require(panel.payload=="" && panel.loaded==null && panel.shelf.Count==1,"acknowledged drop not cleared");
                panel.SidebarDrop(Task.FromResult(a),ShareKind.Link,null);
                await panel.AwaitIdle();
                Require(panel.payload=="" && panel.choices==null,"stale identity accepted");
                p.SetWorkspace("local");
                var tied=new DragSource{Owner=first,Title="Equal names",Reliable=true};
                panel.SidebarDrop(Task.FromResult(tied),ShareKind.Markdown,null);
                await panel.AwaitIdle();
                Require(panel.payload=="" && panel.choices!=null && panel.choices.Count==2,"ambiguous source");
                var stale=new TaskCompletionSource<DragSource>();
                panel.SidebarDrop(stale.Task,ShareKind.Markdown,null);
                panel.Reset();
                Require(!panel.busy,"cancel did not release busy state");
                p.SetWorkspace("guest");
                panel.SidebarDrop(Task.FromResult(b),ShareKind.Link,null);
                await panel.AwaitIdle();
                stale.SetResult(a);
                await Task.Delay(110);
                Require(panel.payload==bLink && panel.choices==null && !panel.busy,"late result overwrote B");
            }
            finally
            {
                p.SetWorkspace("local");
                panel.fonts.Dispose();
                panel.heartbeat.Dispose();
                panel.tray.Dispose();
            }
        }
    }
}
