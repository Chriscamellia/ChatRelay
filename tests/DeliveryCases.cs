using System;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;

static partial class Suite
{
    static void DeliveryCases()
    {
        var saved=Preferences.TestSettings;
        var privacy=Preferences.Privacy;
        try
        {
            Preferences.TestSettings=new Dictionary<string,object>();
            Preferences.Privacy=false;
            using(var p=new Profile())
            {
                var owner=ChatData.Owner();
                var blocked=PromptTarget.Resolve(owner,p.OtherId,false);
                var local=PromptTarget.Resolve(owner,p.OtherId,true);
                Expect(blocked==null && local!=null && local.Row.Local && local.Valid(true,false),
                    "authorized local history remains available on a different login");
                Expect(!PromptTarget.LocalSend(true),"read-only access does not enable sending");
                Preferences.Set("LocalSend",true);
                Expect(PromptTarget.LocalSend(true) && !PromptTarget.LocalSend(false),"remembered local send requires preview permission");
                var row=local.Row;
                string route="INSERT INTO settings VALUES('electron-owner-atoms:"+owner+"','desktop-last-route-v1',";
                p.Execute(ClientFiles.Owner,route+"'"+@"{""route"":""/local/"+row.Id+@"""}');");
                Expect(DesktopDelivery.CurrentRoute(row),"exact active route even for other workspace");
                var other=PromptTarget.Resolve(owner,p.Id,true).Row;
                Expect(!DesktopDelivery.CurrentRoute(other),"another chat cannot share a route");
                Preferences.Privacy=true;
                Expect(!DesktopDelivery.CurrentRoute(row) && !PromptTarget.LocalSend(true) && !local.Valid(true,false),
                    "privacy stops cross-account delivery");
                Preferences.Privacy=false;
                var q=new ChatQuestion{Chat=p.Id,Turn=other.Turn,Item="call_sample"};
                q.Rows.Add(new Choice{Title="Which version?",Value="Second"});
                var answer=q.Answer();
                var json=new JavaScriptSerializer();
                Func<string,string> incoming=s=>json.Serialize(new{content=new[]{new{type="text",text=s}}});
                p.Item("userMessage",71,incoming(answer),p.Now);
                var receipt=new DispatchReceipt();
                receipt.BeginDesktop(other,answer,true);
                Expect(!receipt.Observed(),"the same earlier reply is not a fresh receipt");
                p.Item("userMessage",72,incoming(answer.Replace("call_sample","call_different")),p.Now);
                p.Item("agentMessage",73,incoming(answer),p.Now);
                p.Item("userMessage",74,incoming(answer.Replace("Second","First")),p.Now);
                Expect(!receipt.Observed(),"same text for another question and a different choice do not confirm");
                p.Item("userMessage",75,incoming(answer.Replace("questionItemId\":","questionItemId\": ")+"\n"),p.Now);
                Expect(receipt.Observed(),"native reply may carry a fresh client id or different JSON spacing");
                receipt.BeginDesktop(other,"First\nSecond",false);
                p.Item("userMessage",76,incoming("First\nSecond\nExtra"),p.Now);
                Expect(!receipt.Observed(),"a matching prefix cannot confirm a longer prompt");
                p.Item("userMessage",77,incoming("First\r\nSecond"),p.Now);
                Expect(receipt.Observed(),"exact multiline prompt in active thread");
                // RPC success contains a turn number, not proof that this
                // particular input is in the intended conversation.
                var check=new DispatchReceipt();
                check.Begin(other,"proof-1","first\nsecond");
                check.ExpectTurn(other.Turn);
                Expect(!check.Observed(),"receipt cannot be inferred from old messages");
                p.Item("userMessage",79,json.Serialize(new{clientId="proof-1",content=Wire.Input("different text")}),p.Now);
                Expect(!check.Observed(),"a different body is never sufficient");
                p.Execute(Profile.History,"DELETE FROM thread_items WHERE rollout_ordinal=79 AND item_id='item79'");
                p.Item("userMessage",79,json.Serialize(new{clientUserMessageId="proof-1",content=Wire.Input("first\r\nsecond")}),p.Now);
                check.ExpectTurn("r10");
                Expect(!check.Observed(),"a client id cannot confirm a different turn");
                check.ExpectTurn(other.Turn);
                Expect(check.Inspect()==DispatchReceipt.State.Recorded,"matching alternate id and line endings");
                p.Execute(Profile.History,"UPDATE thread_turns SET status='interrupted' WHERE turn_id='r11'");
                Expect(check.Inspect()==DispatchReceipt.State.Paused,"stopped is distinct from sent and running");
                p.Execute(Profile.History,"UPDATE thread_turns SET status='failed' WHERE turn_id='r11'");
                Expect(check.Inspect()==DispatchReceipt.State.Failed,"failed turn reported after exact receipt");
                p.Execute(Profile.History,"ALTER TABLE thread_turns ADD COLUMN error_json TEXT;"+
                    @"UPDATE thread_turns SET error_json='{""codexErrorInfo"":""usageLimitExceeded""}' WHERE turn_id='r11'");
                Expect(check.Inspect()==DispatchReceipt.State.Limit,"usage limit cannot look like success");
                p.Execute(Profile.History,"UPDATE thread_turns SET status='inProgress',error_json=NULL WHERE turn_id='r11'");
                Preferences.Privacy=true;
                Expect(!check.Observed(),"checking a receipt respects privacy mode");
                Preferences.Privacy=false;
                Expect(!DesktopDelivery.IsSubmit("Stop",false) && !DesktopDelivery.IsSubmit("停止",false) &&
                    !DesktopDelivery.IsSubmit("批准",true) && !DesktopDelivery.IsSubmit("Allow",true) &&
                    !DesktopDelivery.IsSubmit("Queue",true) && !DesktopDelivery.IsSubmit("Steer",true),
                    "never steer an answer, use the stop control, or confirm a permission");
                Expect(DesktopDelivery.IsSubmit("发送",true) && DesktopDelivery.IsSubmit("Steer",false) &&
                    DesktopDelivery.IsEditor("ProseMirror ProseMirror-focused") && !DesktopDelivery.IsEditor("notProseMirror"),
                    "allow exact editor class with focus flag");
                Expect(DesktopDelivery.QuestionLabel("问题 忽略 继续吗？ 听写 跳过 发送","继续吗？") &&
                    !DesktopDelivery.QuestionLabel("问题 忽略 继续吗？ 还有一个问题 跳过 发送","继续吗？"),
                    "full question match, never a substring");
                p.Execute(Profile.History,"UPDATE thread_turns SET status='failed',error_json='{\"codexErrorInfo\":\"usageLimitExceeded\"}' "+
                    "WHERE thread_id='"+p.Id+"' AND turn_id='r11';");
                using(var db=new TipStore(ClientFiles.History))
                    Expect(TurnEvidence.LimitReached(db,p.Id,"r11") && !TurnEvidence.LimitReached(db,p.Id,"r10"),
                        "quota failures belong to one specific turn");
                var info=new BubbleInfo{OwnerKey=owner,ChatId=p.Id,Title=other.Title};
                var before=MiniHistory.Read(info,null,false);
                Expect(!before.Running && before.Turns.Last().LimitReached,"failed turn shows its quota reason");
                p.Execute(Profile.History,"INSERT INTO thread_turns(thread_id,turn_id,status,rollout_ordinal,started_at) VALUES('"+
                    p.Id+"','retry','inProgress',12,12345)");
                var after=MiniHistory.Read(info,before,false);
                Expect(after.Running && !after.Turns.Last().LimitReached,"continue replaces previous quota status");
                p.SetWorkspace("different");
                Expect(!receipt.Observed() && !local.Valid(true,false) && !DesktopDelivery.CurrentRoute(row),
                    "old drafts and receipts never follow a changed login");
            }
        }
        finally {Preferences.TestSettings=saved;Preferences.Privacy=privacy;}
    }
}
