using System;
using System.Linq;
using System.Collections.Generic;

static partial class Suite
{
    static void TurnChecks()
    {
        var desk=new DeskTracker();
        var book=new AttentionBook();
        using(var p=new Profile())
        {
            var owner=ChatData.Owner();
            Func<TaskEntry> sample=()=>TaskIndex.Read(owner,false,true).Single(e=>e.Row.Id==p.Id);
            Func<TaskEntry,long,DeskStatus> push=(e,t)=>{
                var inputs=new List<TaskEntry>{e};
                book.Reconcile(owner,inputs,true);
                return desk.Read(owner,inputs,true,true,t,false,true,false);
            };
            Action<string> status=s=>p.Execute(Profile.History,"UPDATE thread_turns SET status='"+s+"' WHERE thread_id='"+p.Id+"' AND turn_id='r11'");
            var live=sample();
            Expect(push(live,0).Running==1,"start an observed turn");
            p.Item("agentMessage",27,@"{""phase"":""final_answer"",""delivery"":""async"",""questions"":[{""title"":""Which color?"",""options"":[""Blue"",""Green""]},{""title"":""Any notes?""}]}",p.Now);
            p.Execute(Profile.History,"UPDATE thread_items SET item_id='call_fixture' WHERE item_id='item27'");
            var question=sample();
            question.Spinner=true;
            var waiting=push(question,1000);
            Expect(waiting.Phase==DeskPhase.Waiting && waiting.Running==0 && waiting.Waiting==1 &&
                waiting.Jobs.Single().Waiting && !waiting.Jobs[0].Spinner,"question outranks an old spinner");
            status("completed");
            waiting=push(sample(),2000);
            Expect(waiting.Phase==DeskPhase.Waiting && book.Count==1 && !book.History.Single().Key.Contains("#end-"),
                "an async question marked final is not completion");
            using(var db=new TipStore(ClientFiles.History))
            {
                var q=ChatQuestion.Current(db,p.Id,"r11");
                Expect(q.Rows.Count==2 && q.Rows[0].Options[1]=="Green" && q.Rows[1].Options.Count==0,"mixed option and free input");
                q.Rows[0].Value="Green";
                bool reject=false;
                try {q.Answer();} catch(InvalidOperationException){reject=true;}
                Expect(reject,"no partial reply");
                q.Rows[1].Value="noted";
                var reply=q.Answer();
                Expect(reply.Contains("request_user_input_async") && reply.Contains("call_fixture") &&
                    reply.Contains("Green") && reply.Contains("noted") && !reply.Contains("approval"),"exact answer envelope");
            }
            status("inProgress");
            push(sample(),2100);
            status("interrupted");
            var halted=sample();
            halted.Spinner=true;
            var stop=push(halted,2400);
            Expect(stop.Phase==DeskPhase.Paused && !stop.Announce && stop.Jobs.Single().Phase==DeskPhase.Paused &&
                book.Count==0 && !halted.Running,"interrupt wins over old question and spinner");
            p.Item("userMessage",28,@"{""content"":[{""type"":""text"",""text"":""Green""}]}",p.Now);
            status("inProgress");
            Expect(push(sample(),3000).Phase==DeskPhase.Running,"resume does not keep stale pause");
            p.Item("agentMessage",29,@"{""phase"":""final_answer"",""text"":""Which way would you prefer?""}",p.Now);
            status("completed");
            Expect(push(sample(),4000).Waiting==1,"explicit input request in a terminal reply");
            status("inProgress");
            push(sample(),4500);
            p.Item("agentMessage",30,@"{""phase"":""final_answer"",""text"":""All tests passed.""}",p.Now);
            status("completed");
            var done=push(sample(),5000);
            Expect(done.Phase==DeskPhase.Done && done.Announce && done.Done==1 && done.Jobs.Single().Phase==DeskPhase.Done,
                "only verified final answer becomes a recent result");
            Expect(push(sample(),5400).Announce==false,"no duplicate alert");
            status("interrupted");
            Expect(push(sample(),5500).Phase!=DeskPhase.Done && book.Count==0,"correct a stale terminal badge and queued notification");
            status("inProgress");
            push(sample(),6000);
            status("completed");
            push(sample(),7000);
            Expect(push(sample(),26000).Jobs.Single().Phase==DeskPhase.Done,"keep exact result after short banner");
            Expect(push(sample(),7000+DeskTracker.KeepMilliseconds).Jobs.Count==0,"retention expires");
            desk.Clear();
            var past=sample();
            past.Spinner=true;
            push(past,700000);
            Expect(push(sample(),701000).Phase!=DeskPhase.Done,"spinner on previous completed turn cannot complete it again");
            status("inProgress");
            push(sample(),702000);
            p.Item("userMessage",31,@"{""content"":[{""type"":""text"",""text"":""Wait""}]}",p.Now);
            status("completed");
            Expect(push(sample(),703000).Phase!=DeskPhase.Done,"empty or incomplete turn is not a success");
        }
    }
}
