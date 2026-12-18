using System;
using System.Collections.Generic;
using System.Linq;

static partial class Suite
{
    static void DeviceCases()
    {
        using(var p=new Profile())
        {
            var receipt=new DispatchReceipt();
            var source=new ChatRef{Id=p.Id,Owner=ChatData.Owner()};
            receipt.Begin(source,"unique-client");
            p.Item("agentMessage",57,@"{""clientId"":""unique-client""}",p.Now);
            p.Item("userMessage",58,@"{""clientId"":""different-client""}",p.Now);
            Expect(!receipt.Observed(),"no false receipt from agent text or another submission");
            p.Item("userMessage",59,@"{""clientId"":""unique-client""}",p.Now);
            Expect(receipt.Observed(),"only the matching user message confirms a queued submission");
            var other=new DispatchReceipt();
            other.Begin(new ChatRef{Id=p.OtherId,Owner=source.Owner},"unique-client");
            Expect(!other.Observed(),"a different thread cannot confirm delivery");
            p.Item("userMessage",60,@"{""clientUserMessageId"":""alternate-id""}",p.Now);
            other.Begin(source,"alternate-id");
            Expect(other.Observed(),"also recognize the native clientUserMessageId");
            var device=DeviceActivity.Read();
            var snapshot=TaskIndex.Read(ChatData.Owner(),true,true);
            var tracker=new DeskTracker();
            Func<List<TaskEntry>,DeskStatus> status=rows=>DeviceActivity.Combine(
                rows==null?null:tracker.Read(ChatData.Owner(),rows,true,true,10,false,true,true),rows,device);
            Expect(device.Count==1 && status(snapshot).Running==1,"local scope does not double count");
            p.SetWorkspace("guest");
            Expect(!receipt.Observed() && !other.Observed(),"an old owner cannot confirm a new reader's receipt");
            snapshot=TaskIndex.Read(ChatData.Owner(),false,true);
            device=DeviceActivity.Read();
            var view=status(snapshot);
            Expect(device.Count==1 && view.Phase==DeskPhase.Running && view.Running==1 &&
                view.Jobs.Count==0 && view.Title=="" && view.Detail=="" && !view.Announce,"switch login keeps only anonymous activity");
            snapshot=TaskIndex.Read(ChatData.Owner(),true,true);
            view=status(snapshot);
            Expect(view.Running==1 && view.Jobs.Single().Target.Local && view.Title=="" &&
                view.Jobs[0].Target.Owner==ChatData.Owner(),"allowed task resolves against the new reader");
            var clickable=status(DeviceActivity.ReadForDesktop(ChatData.Owner(),true,false,"",device));
            var chat=clickable.Jobs.Single();
            var preview=DeskPreview.Load(chat,true);
            Expect(preview!=null && preview.ChatId==p.Id && preview.History.Running &&
                preview.History.Turns.Last().Id==chat.Target.Turn && chat.Title==Profile.Example,
                "the same readable task and live turn open after a workspace switch");
            Expect(DeskPreview.Load(chat,false)==null && device.Accessible(ChatData.Owner(),false).Count==0,
                "revoking local reading takes effect immediately");
            Expect(device.Accessible(ChatData.Owner(),true).Single().Row.Id==p.Id,"activity-only fallback retains authorized exact job");
            p.Execute(ClientFiles.Owner,"DELETE FROM settings");
            view=status(null);
            Expect(view.Phase==DeskPhase.Running && view.Jobs.Count==0 && !view.Announce,"keep count during login transition");
            p.Item("agentMessage",61,@"{""questions"":[{""title"":""Which one?""}]}",p.Now);
            device=DeviceActivity.Read();
            view=status(null);
            Expect(view.Waiting==1 && view.Running==0 && view.Jobs.Count==0 && view.Detail=="","do not show a question across sign-in");
            p.Execute(Profile.History,"UPDATE thread_turns SET status='interrupted' WHERE status='inProgress'");
            device=DeviceActivity.Read();
            Expect(device.Count==0 && status(null).Phase==DeskPhase.Checking,"unknown is not idle between accounts");
            Expect(DeviceActivity.Combine(new DeskStatus(),null,null).Phase==DeskPhase.Checking,"failed read is not idle");
            p.SetWorkspace("local");
            p.Execute(Profile.History,"UPDATE thread_turns SET status='inProgress',started_at=1 WHERE thread_id='old';"+
                "UPDATE thread_items SET created_at_ms=1,started_at_ms=1,completed_at_ms=1 WHERE thread_id='old'");
            device=DeviceActivity.Read();
            Expect(device.Count==0 && status(TaskIndex.Read(ChatData.Owner(),true,true)).Phase==DeskPhase.Idle,
                "stale turn never revives from a sign-in");
            p.Execute(Profile.History,"UPDATE thread_turns SET status='inProgress' WHERE turn_id='r10'");
            Expect(DeviceActivity.Read().Count==0,"a superseded turn stays inactive");
            Preferences.Privacy=true;
            try {Expect(DeviceActivity.TryRead()==null,"privacy mode stops device counting");}
            finally {Preferences.Privacy=false;}
        }
    }
}
