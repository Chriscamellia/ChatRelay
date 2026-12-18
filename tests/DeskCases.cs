using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

static partial class Suite
{
    static void DeskChecks()
    {
        FindChecks();
        TurnChecks();
        DeskListChecks();
        DeskPreviewChecks();
        Expect(DeskCompanion.ReadMode(-1)==DeskMode.Off && DeskCompanion.ReadMode(4)==DeskMode.Off,"invalid preference off");
        var previousSettings=Preferences.TestSettings;
        Preferences.TestSettings=new Dictionary<string,object>();
        using(var desk=new DeskCompanion(()=>{},()=>{}))
        {
            Expect(!desk.Enabled && !desk.Details,"new desktop status off");
            desk.Select(DeskMode.Bonnet);
            Expect(desk.Enabled && !desk.Details,"titles hidden at opt in");
            desk.SetDetails(true);
            Expect(desk.Details && !desk.ListTasks,"manual detail toggle");
            desk.SetList(true);
            Expect(desk.ListTasks,"independent task list opt-in");
            var view=new DeskStatus();
            view.Jobs.Add(new DeskJob{Phase=DeskPhase.Running,Key="r1"});
            Expect(!desk.RevealOnce("a",view),"no automatic task list by default");
            desk.SetAutoList(true);
            Expect(desk.RevealOnce("a",view) && !desk.RevealOnce("a",view),"first background view announces once");
            Expect(desk.RevealOnce("b",view) && !desk.RevealOnce("b",view),"switching account announces the permitted list once");
            view.Jobs.Add(new DeskJob{Phase=DeskPhase.Done,Key="old"});
            Expect(!desk.RevealOnce("b",view),"old completion does not trigger the task list");
            view.Jobs.Add(new DeskJob{Phase=DeskPhase.Waiting,Key="r2"});
            Expect(desk.RevealOnce("b",view) && !desk.RevealOnce("",view),"new task prompts only for a known reader");
            desk.SetAutoList(false);
            Expect(!desk.RevealOnce("b",view),"turning off the option takes effect immediately");
            Preferences.Privacy=true;
            Expect(!desk.Enabled && !desk.Details && !desk.ListTasks,"privacy overrides desktop mode");
            Preferences.Privacy=false;
            desk.Select(DeskMode.Off);
            Expect(!desk.Enabled,"turn off again");
        }
        Preferences.TestSettings=previousSettings;
        string owner="test-owner";
        var tracker=new DeskTracker();
        var task=new TaskEntry{Row=new ChatRef{Id="task",Owner=owner,Title="Draft",Turn="one",State="inProgress"},
            Activity="Editing Demo.cs"};
        var other=new TaskEntry{Row=new ChatRef{Local=true,Id="secret",Owner=owner,Title="Other",Turn="two",State="inProgress"}};
        var earlier=new TaskEntry{Row=new ChatRef{Id="old",Owner=owner,State="completed",Turn="old"}};
        var waiting=new TaskEntry{Row=new ChatRef{Id="question",Owner=owner,Title="Approve",Turn="q1",State="inProgress"},
            Pending=new BubbleInfo{Key="submission",State="Permission",Text="Allow me to edit this?"}};
        var all=new List<TaskEntry>{other,earlier};
        var value=tracker.Read(owner,all,false,true,0);
        Expect(value.Phase==DeskPhase.Idle && !value.Announce,"ignore other owners and historical completions");
        Expect(value.Pose(0,false,true)=="rest" && value.Pose(0,true,true)=="awake","wake on hover");
        value=tracker.Read(owner,all,true,true,40,true);
        Expect(value.Running==1 && value.Title.Contains("Local") && value.Title.Contains("Other"),"explicit cross-workspace opt-in");
        value=tracker.Read(owner,all,true,true,60);
        Expect(value.Phase==DeskPhase.Idle && value.Title=="","limit restored on opt-out");
        tracker.Read(owner,all,true,true,100,true);
        other.Row.State="completed";other.FinalReply=true;
        value=tracker.Read(owner,all,true,true,104,true);
        Expect(value.Phase==DeskPhase.Done && value.Title.Contains("Other"),"cross-workspace completion");
        value=tracker.Read(owner,all,true,true,106,false);
        Expect(value.Phase==DeskPhase.Idle && value.Title=="","drop retained completion when access changes");
        all.Add(task);
        value=tracker.Read(owner,all,false,true,110);
        Expect(value.Running==1 && value.Waiting==0 && value.Title=="" && value.Detail=="","no task data by default");
        Expect(value.Pose(520,false,true)=="tap" && value.Pose(5060,false,true)=="blink" &&
            value.Pose(5060,false,false)=="work","typing and reduced motion");
        value=tracker.Read(owner,all,true,true,140);
        Expect(value.Title=="Draft" && value.Detail=="Editing Demo.cs","opt-in operation");
        all.Add(waiting);
        value=tracker.Read(owner,all,false,true,300);
        Expect(value.Phase==DeskPhase.Waiting && value.Waiting==1 && value.Running==1 && value.Announce &&
            value.Pose(20,false,true)=="wave" && value.Reason=="Permission","question wins over active task");
        Expect(value.Title=="" && value.Detail=="" && !value.Summary.Contains("Approve"),"private question");
        value=tracker.Read(owner,all,true,true,500);
        Expect(value.Detail==waiting.Pending.Text && value.Title=="Approve" && !value.Announce,"same question shown once");
        waiting.Pending.Key="other question";
        Expect(tracker.Read(owner,all,true,true,720).Announce,"subsequent request");
        waiting.Pending=null;
        waiting.Row.State="completed";waiting.FinalReply=true;
        value=tracker.Read(owner,all,true,true,1300);
        Expect(value.Phase==DeskPhase.Done && value.Running==1 && value.Announce,"finish a tracked turn only");
        Expect(!tracker.Read(owner,all,true,true,3300).Announce,"no repeated completion");
        Expect(tracker.Read(owner,all,true,true,9900).Phase==DeskPhase.Running,"resume remaining tasks");
        task.Row.State="failed";
        value=tracker.Read(owner,all,true,true,10800);
        Expect(value.Phase==DeskPhase.Failed && value.Pose(1200,false,true)=="oops","failed turn");
        Expect(tracker.Read(owner,all,false,false,10900).Phase==DeskPhase.Idle,"disable completion notices");
        task.Row.State="inProgress";
        tracker.Read(owner,all,true,true,11600);
        task.Row.Turn="different";
        task.Row.State="completed";
        Expect(tracker.Read(owner,all,true,true,12100).Phase==DeskPhase.Idle,"different turn never matched");
        task.Row.State="inProgress";
        tracker.Read(owner,all,true,true,13100);
        Expect(tracker.Read("next",all,true,true,14500).Phase==DeskPhase.Idle,"account boundary");
        Expect(tracker.Read("",all,true,true,15000)==null,"hide without owner");
        using(var p=new Profile())
        {
            var current=ChatData.Owner();
            var rows=TaskIndex.Read(current,false,true,true);
            Expect(rows.All(e=>!e.Row.Local || e.Activity==""),"other-account file names not retrieved");
            Expect(rows.Count(e=>e.Activity!="")<=1,"activity limited to one task");
        }
        using(var art=new DeskArt())
        {
            foreach(var mode in new[]{DeskMode.Bonnet,DeskMode.Pastry})
            foreach(var pose in new[]{"awake","rest","work","tap","blink","ask","wave","done","oops","read","think","stretch","sign","cheer"})
            {
                var sprite=art.Sprite(mode,pose);
                Expect(sprite.Size==new Size(256,256) && sprite.GetPixel(0,0).A==0,"transparent sprite");
                Expect(sprite.GetPixel(133,93).A==255 && sprite.GetPixel(108,198).A>220 &&
                    sprite.GetPixel(245,159).A==0 && sprite.GetPixel(232,249).A==0,"uncropped kitten "+pose);
            }
            var area=new Rectangle(-1920,-74,1920,1140);
            foreach(var mode in new[]{DeskMode.Bonnet,DeskMode.Pastry,DeskMode.Strip})
            foreach(float scale in new[]{1f,1.25f,1.5f,2f})
            foreach(var edge in new[]{area.Location,new Point(area.Right,area.Bottom)})
            {
                var state=DeskExamples.Task(edge==area.Location);
                var small=DeskLayout.Place(mode,scale,edge,area,false,true);
                var big=DeskLayout.Place(mode,scale,edge,area,true,true);
                Expect(small.Icon==big.Icon && area.Contains(big.Window) && !big.Panel.IsEmpty &&
                    !big.Icon.IntersectsWith(big.Panel),"no jump or clipping at display edges");
                using(var surface=art.Draw(mode,state,big,scale,true,"wave"))
                    Expect(surface.Size==big.Window.Size && surface.GetPixel(0,0).A==0,"render at "+scale);
            }
        }
    }
}

sealed partial class DeskWindow
{
    // Only the hidden-desktop run creates the top-level overlay.
    internal static void CheckOnTestDesktop(bool dark)
    {
        bool hidden=false,activated=false;
        using(var window=new DeskWindow(()=>{},()=>hidden=true))
        {
            window.Activated+=(s,e)=>activated=true;
            var task=DeskExamples.Task(true);
            task.Announce=true;
            window.UpdateStatus(dark?DeskMode.Bonnet:DeskMode.Pastry,task,dark);
            var actual=window.layout;
            if(!window.Visible || !window.expanded || activated || actual.Panel.IsEmpty)
                throw new Exception("No-activate companion did not display");
            window.Dismiss();
            if(window.Visible || window.clock.Enabled || window.data!=null)
                throw new Exception("Companion did not clear");
            var demo=DeskExamples.Running();
            window.UpdateStatus(DeskMode.Bonnet,demo,dark);
            window.ActivateTarget(DeskBoard.Icon);
            var listView=window.layout;
            if(!window.expanded || !window.Visible || activated || listView.Slots!=2)
                throw new Exception("Task list did not open without activation");
            var rect=listView.Panel;
            var p=new Point(rect.X+(int)(72*listView.Scale),rect.Y+(int)(110*listView.Scale));
            var client=window.PointToClient(p);
            var click=new MouseEventArgs(MouseButtons.Left,1,client.X,client.Y,0);
            window.OnMouseDown(click);
            window.OnMouseUp(click);
            if(window.Selected!="checkout#2" || activated) throw new Exception("Wrong job opened");
            demo.Jobs.Reverse();
            window.UpdateStatus(DeskMode.Bonnet,demo,dark);
            if(window.Selected!="checkout#2" || activated) throw new Exception("Wrong task after refresh");
            window.ActivateTarget(DeskBoard.Back);
            if(window.Selected!="" || activated) throw new Exception("Back failed");
            window.Dismiss();
            window.UpdateStatus(DeskMode.Strip,DeskExamples.Task(false),dark);
            if(!window.Visible || activated) throw new Exception("Strip was hidden or activated");
            window.OnMouseUp(new MouseEventArgs(MouseButtons.Right,1,8,11,0));
            if(!hidden || window.Visible) throw new Exception("Right-click dismissal failed");
            Preferences.Privacy=true;
            try
            {
                window.UpdateStatus(DeskMode.Bonnet,task,dark);
                if(window.Visible || window.data!=null) throw new Exception("Privacy override failed");
            }
            finally {Preferences.Privacy=false;}
        }
    }
}
