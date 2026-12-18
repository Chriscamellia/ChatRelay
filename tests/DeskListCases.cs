using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

static partial class Suite
{
    static void DeskListChecks()
    {
        Expect(SidebarActivity.IsBusy("处理中") && SidebarActivity.IsBusy("Working…") &&
            SidebarActivity.IsBusy("Processing...") && !SidebarActivity.IsBusy("Finished") &&
            !SidebarActivity.IsBusy("Working on the document"),"only the native row status counts");
        var captions=new[]{"Design study","Design study section","前台拖动测试"};
        Equal(SidebarActivity.Caption("Design studyDesign st…",captions),"Design study");
        Equal(SidebarActivity.Caption("前台拖动测试前台拖…",captions),"前台拖动测试");
        Equal(SidebarActivity.Caption("Design studyDesign st…",captions.Concat(new[]{"Design studyDesign st…"})),"Design studyDesign st…");
        Equal(SidebarActivity.Caption("Design studyAnother…",captions),"Design studyAnother…");
        Equal(SidebarActivity.Caption("Design studyDesign study",captions),"Design study");
        var first=new TaskEntry{Row=new ChatRef{Owner="A",Title="Demo",Id="local01",Turn="q",State="inProgress"}};
        var second=new TaskEntry{Row=new ChatRef{Owner="A",Local=true,Title="Demo",Id="local02",Turn="r",State="completed"}};
        var old=new TaskEntry{Row=new ChatRef{Owner="A",Local=true,Title="Old",Id="old",Turn="s",State="inProgress"},Stale=true};
        var other=new TaskEntry{Row=new ChatRef{Owner="B",Title="Secret",Id="other",Turn="n",State="inProgress"}};
        var entries=new List<TaskEntry>{old,second,first,other};
        SidebarActivity.Match(entries,new List<SidebarActivity.Mark>{
            new SidebarActivity.Mark{Title="Recent",Busy=true},
            new SidebarActivity.Mark{Title="Demo",Busy=true},
            new SidebarActivity.Mark{Title="Demo",Busy=true}});
        Expect(first.Spinner==true && !second.Running && !old.Running,"one spinner for a reused name and group header");
        first.Spinner=null;
        second.Row.State="inProgress";
        SidebarActivity.Match(entries,new List<SidebarActivity.Mark>{new SidebarActivity.Mark{Title="Demo",Busy=true}});
        Expect(first.Spinner==null && second.Spinner==null,"do not guess between two active rows with the same name");
        SidebarActivity.Match(entries,new List<SidebarActivity.Mark>{
            new SidebarActivity.Mark{Title="Demo",Id=first.Row.Id,Busy=false},
            new SidebarActivity.Mark{Title="Demo",Id=second.Row.Id,Busy=true}});
        Expect(!first.Running && second.Running,"specific spinner wins over stale history");
        var tracker=new DeskTracker();
        var snapshot=tracker.Read("A",entries,false,true,0,false,true,false);
        Expect(snapshot.Running==0 && snapshot.CurrentOnly && snapshot.Summary.Contains("workspace"),
            "local previews off restrict the running list");
        snapshot=tracker.Read("A",entries,false,true,1,false,false,true);
        Expect(snapshot.Running==1 && !snapshot.Jobs.Any(),"task count does not depend on the list switch");
        snapshot=tracker.Read("A",entries,false,true,2,false,true,true);
        Expect(snapshot.Running==1 && snapshot.Jobs.Single().Title=="Demo" && snapshot.Jobs[0].Spinner &&
            snapshot.Title=="" && snapshot.Detail=="" && !snapshot.Announce,"manual list stays separate from automatic alerts");
        first.Spinner=true;
        second.Pending=new BubbleInfo{Text="Private question",Key="sensitive",State="Your turn"};
        snapshot=tracker.Read("A",entries,true,true,3,false,true,true);
        Expect(snapshot.Running==1 && snapshot.Waiting==1 && !snapshot.Announce && snapshot.Jobs.Count==2 && snapshot.Jobs.All(j=>j.Activity=="") &&
            snapshot.Jobs.Select(j=>j.Tag).Distinct().Count()==2,"duplicates have unique tags and other questions remain private");
        var book=new AttentionBook();
        book.Reconcile("A",entries,true,false);
        Expect(book.Count==0,"listing other tasks never opts in to inbox alerts");
        second.Spinner=false;
        snapshot=tracker.Read("A",entries,false,true,4,false,true,true);
        Expect(snapshot.Running==1 && snapshot.Waiting==1 && snapshot.Jobs.First().Key==second.Key && !snapshot.Announce,
            "stopped spinner keeps an allowed pending task without an automatic notification");
        second.Pending=null;
        second.Row.State="completed";
        first.Spinner=null;
        snapshot=tracker.Read("A",entries,false,true,5,false,true,true);
        Expect(snapshot.Phase==DeskPhase.Running && snapshot.Running==1 && !snapshot.Announce,
            "no cross-workspace completion and no false idle on hidden sidebars");
        old.Spinner=true;
        Expect(old.Running,"a native spinner outlives the quiet threshold");
        old.Spinner=null;
        old.ServerActive=true;
        Expect(old.Running,"fresh live signal outlives quiet threshold");

        using(var p=new Profile())
        {
            string owner=ChatData.Owner();
            p.Execute(Profile.History,"UPDATE thread_turns SET status='inProgress',started_at=1 WHERE thread_id='old';"+
                "UPDATE thread_items SET started_at_ms=1000,created_at_ms=1000,completed_at_ms=1000 WHERE thread_id='old'");
            p.Execute(Profile.Index,"UPDATE threads SET updated_at="+(p.Now/1000)+" WHERE id='old'");
            var all=TaskIndex.Read(owner,false,true);
            Expect(all.Single(t=>t.Row.Id=="old").Category=="paused","reopening an abandoned turn cannot make it run");
            p.Execute(Profile.History,"UPDATE thread_items SET completed_at_ms="+p.Now+" WHERE thread_id='old'");
            all=TaskIndex.Read(owner,false,true);
            Expect(all.Single(t=>t.Row.Id=="old").Running,"last item, not total duration, keeps a long job live");
            var example=all.Single(t=>t.Row.Id==p.Id);
            string composite=Profile.Example+"Review dash…";
            Equal(ChatData.Hover(composite,false,false,true).ChatId,p.Id);
            SidebarActivity.Match(all,new List<SidebarActivity.Mark>{new SidebarActivity.Mark{Title=composite,Busy=true}});
            Expect(example.Spinner==true,"full and shortened accessible titles combined");
            example.Spinner=null;
            SidebarActivity.Match(all,new List<SidebarActivity.Mark>{
                new SidebarActivity.Mark{Title=Profile.Example,Id=p.Id,Busy=false}});
            Expect(example.Spinner==false && example.Running && example.SecondsQuiet>=0,
                "a virtualized status control cannot hide an active local turn");
            example.SecondsQuiet=TaskIndex.IdleLimit+1;
            example.Stale=true;
            Expect(!example.Running,"stale history still expires without a spinner");
            example.ServerActive=true;
            Expect(example.Running,"a live server beats a missing status control");
            example.ServerActive=false;
            example.Stale=false;
            example.SecondsQuiet=1;
            example.Pending=new BubbleInfo{State="Approval"};
            Expect(!example.Running && example.Category=="waiting","questions remain distinct without a spinner");
            example.Pending=null;
            example.Row.State="completed";
            Expect(!example.Running,"completed turn wins immediately when the spinner vanishes");
            var key=example.Key;
            all=TaskIndex.Read(owner,false,true,false,false,key);
            Expect(all.Single(t=>t.Activity!="").Key==key,"read only the selected turn");
            all=TaskIndex.Read(owner,false,true,true,false,key+"missing");
            Expect(all.All(t=>t.Activity==""),"no fallback to another chat after a turn ends");
        }
        using(var art=new DeskArt())
        foreach(float scale in new[]{1f,1.25f,1.5f,2f})
        foreach(int count in new[]{1,2,5,11})
        {
            var area=new Rectangle(-1920,-120,1920,1080);
            var state=DeskExamples.Running();
            state.Jobs=Enumerable.Range(0,count).Select(i=>new DeskJob{Key="k"+i,Title="Job "+i,Spinner=true,
                State="Running",Activity="Run tests",Elapsed="00:03:00"}).ToList();
            var b=new DeskBoard();
            var view=DeskLayout.Place(DeskMode.Pastry,scale,new Point(-500,-108),area,true,false,count);
            int slots=view.Slots;
            Expect(slots>0 && area.Contains(view.Window),"board visible at negative screen coordinates");
            b.Bind(state.Jobs,slots);
            Func<int,int,Point> pt=(x,y)=>new Point(view.Panel.Left+(int)(x*scale),view.Panel.Top+(int)(y*scale));
            string target=b.At(view,pt(55,65),state.Jobs);
            Expect(target=="k0" && b.Choose(target,state.Jobs,slots) && b.Selected=="k0","click exact task");
            state.Jobs.Reverse();
            b.Bind(state.Jobs,slots);
            Expect(b.Selected=="k0" && b.Row(state.Jobs,slots,0).Key=="k0","no jump when recency order changes");
            using(var image=art.Draw(DeskMode.Pastry,state,view,scale,false,"work",b))
                Expect(image.Size==view.Window.Size,"selected task card fits");
            Expect(b.At(view,pt(225,24),state.Jobs)==DeskBoard.Hub && b.Choose(b.At(view,pt(60,28),state.Jobs),state.Jobs,slots)
                && b.Selected=="","separate back & activity targets");
            if(count>slots)
            {
                Expect(b.Choose(b.At(view,pt(267,view.BoardHeight-30),state.Jobs),state.Jobs,slots) &&
                    b.At(view,pt(60,60),state.Jobs)=="k"+slots,"next page");
                Expect(b.Choose(b.At(view,pt(55,view.BoardHeight-30),state.Jobs),state.Jobs,slots) && b.Page==0,"previous page");
            }
            b.Choose("k0",state.Jobs,slots);
            state.Jobs.RemoveAll(j=>j.Key=="k0");
            b.Bind(state.Jobs,slots);
            Expect(b.Selected=="" && !b.Choose("k0",state.Jobs,slots),"never retarget a click after removal");
            b.Clear();
            Expect(b.Selected=="" && b.Page==0 && b.Hot=="","clear navigation");
        }
    }
}
