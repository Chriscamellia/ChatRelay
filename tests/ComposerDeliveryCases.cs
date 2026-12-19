using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Real editor + genuine Windows pipe. The other endpoint deliberately returns
// success without recording a user item. No desktop app or real account here.
static partial class Suite
{
    static int ReplyLab()
    {
        Exception failed=null;
        using(var host=new Form{ShowInTaskbar=false,Size=new Size(110,70)})
        {
            host.Shown+=async(s,e)=>{
                try {await TestBubbleDelivery();}
                catch(Exception ex) {failed=ex;}
                finally {host.Close();}
            };
            Application.Run(host);
        }
        if(failed!=null) throw failed;
        Console.WriteLine("PASS  "+checks+" editor and delivery checks");
        return 0;
    }

    static async Task UntilBubble(Func<bool> done,string step,int limit=5200)
    {
        var time=Stopwatch.StartNew();
        while(!done() && time.ElapsedMilliseconds<limit) await Task.Delay(24);
        Expect(done(),step);
    }

    static async Task TestBubbleDelivery()
    {
        var settings=Preferences.TestSettings;
        var oldPrivacy=Preferences.Privacy;
        Preferences.TestSettings=new Dictionary<string,object>();
        Preferences.Privacy=false;
        using(var p=new Profile())
        using(var stop=new CancellationTokenSource())
        {
            var questions=new DesktopQuestions();
            var server=new SimulatedOwner();
            var service=new DesktopDeliveryService(server.Request,questions);
            var listener=new Thread(()=>DesktopChannel.Listen(service.Accept,stop.Token)){IsBackground=true};
            listener.Start();
            try
            {
                await UntilBubble(()=>DesktopChannel.Ready,"test channel ready");
                await Relay.WithTestComposer(p,false,async(card,editor,box,button)=>{
                    var message="Keep this exact draft\nuntil history confirms it.";
                    box.Text=message;
                    string expected=box.Text;
                    button.PerformClick();
                    button.PerformClick();
                    await UntilBubble(()=>!editor.Sending && server.Mutations==1,"one request through real arrow");
                    Expect(server.Body==expected && server.Target==p.Id && server.Last=="turn/steer","same text, chat and active turn");
                    Expect(box.Text==expected && box.ReadOnly && !button.Enabled,"acknowledgement alone must not erase draft");
                    var j=DesktopChannel.Json();
                    Func<string,string> body=client=>j.Serialize(new{clientId=client,content=Wire.Input(expected)});
                    p.Item("userMessage",76,body("another-client"),p.Now);
                    await Task.Delay(1150);
                    Expect(box.Text==expected && box.ReadOnly && server.Mutations==1,"other client with same text does not clear draft");
                    p.Item("userMessage",77,body(server.Ack),p.Now);
                    await UntilBubble(()=>box.TextLength==0 && box.Enabled && !box.ReadOnly,"matching delivery clears one prompt");
                    Expect(server.Mutations==1 && card.Editing,"same bubble, no repeat");
                });
                // Hold the pending client ID through a delayed receipt and
                // make sure the interactive part of the preview stays usable.
                server.State="idle";
                p.Execute(Profile.History,"UPDATE thread_turns SET status='completed' WHERE turn_id='r11'");
                await Relay.WithTestComposer(p,true,async(card,editor,box,button)=>{
                    string body="Pinned draft with a delayed receipt";
                    box.Text=body;
                    button.PerformClick();
                    await UntilBubble(()=>!editor.Sending && server.Mutations==2,"pinned request reached owner");
                    Expect(server.Last=="turn/start" && server.Target==p.Id && box.Text==body &&
                        box.ReadOnly && !button.Enabled,"start is provisional");
                    var pending=editor.TestReceipt;
                    pending.SimulateDelay();
                    await UntilBubble(()=>!box.ReadOnly && box.Enabled,"missing receipt recovers input");
                    Expect(box.Text==body && card.Editing,"late submission preserves text and window");
                    var missing=Ui.T("还没在原聊天找到这条消息。请先刷新核对，避免重复发送。",
                        "Message not found in chat yet. Refresh to check before sending again.");
                    Expect(editor.Controls.OfType<Label>().Any(c=>c.Text==missing && c.Visible &&
                        editor.ClientRectangle.Contains(c.Bounds)),"missing receipt has visible recovery instructions");
                    button.PerformClick();
                    await Task.Delay(150);
                    Expect(server.Mutations==2 && !editor.Sending,"same unconfirmed draft never auto-retries");
                    box.Text="This newer draft must survive a late reply";
                    p.Item("userMessage",80,DesktopChannel.Json().Serialize(new{clientId=server.Ack,content=Wire.Input(body)}),p.Now);
                    p.Execute(Profile.History,"UPDATE thread_items SET turn_id='fresh' WHERE item_id='item80';"+
                        "INSERT INTO thread_turns(thread_id,turn_id,status,rollout_ordinal,started_at) VALUES('"+p.Id+"','fresh','inProgress',81,0)");
                    await UntilBubble(()=>editor.TestReceipt==null,"late matching event observed");
                    Expect(box.Text=="This newer draft must survive a late reply" && !box.ReadOnly && server.Mutations==2,
                        "late arrival cannot erase another draft");
                });
                // The message was recorded but the turn stopped or hit a limit
                // before the next poll. Keep the text and the specific reason.
                p.Execute(Profile.History,"ALTER TABLE thread_turns ADD COLUMN error_json TEXT");
                for(int i=0;i<3;i++)
                {
                    string client="stopped-"+i;
                    string status=i==0?"interrupted":"failed";
                    string error=i==1?"'{\"codexErrorInfo\":\"usageLimitExceeded\"}'":"NULL";
                    string reason=i==0?Ui.T("已送达，本轮已暂停。请先核对原聊天。","Delivered. Turn paused. Check the chat."):
                        i==1?Ui.T("已送达，当前账号额度不足。请先核对原聊天。","Delivered. Usage limit reached. Check the chat."):
                        Ui.T("已送达，本轮执行失败。请先核对原聊天。","Delivered. This turn failed. Check the chat.");
                    await Relay.WithTestComposer(p,i!=0,async(card,editor,box,button)=>{
                        var receipt=new DispatchReceipt();
                        box.Text="Keep this after a stopped turn";
                        receipt.Begin(new ChatRef{Id=p.Id,Owner=ChatData.Owner()},client,box.Text);
                        receipt.ExpectTurn("r11");
                        editor.AwaitReceipt(receipt,false);
                        p.Execute(Profile.History,"UPDATE thread_turns SET status='"+status+"',error_json="+error+" WHERE turn_id='r11'");
                        p.Item("userMessage",87+i,DesktopChannel.Json().Serialize(new{clientId=client,content=Wire.Input(box.Text)}),p.Now);
                        await UntilBubble(()=>!box.ReadOnly && box.Enabled && editor.TestReceipt==null,"terminal receipt recovers input");
                        Expect(box.Text=="Keep this after a stopped turn" && editor.Controls.OfType<Label>().Any(c=>
                            c.Text==reason && c.Visible && editor.ClientRectangle.Contains(c.Bounds)),"turn outcome is visible beside draft");
                        button.PerformClick();
                        Expect(!editor.Sending && server.Mutations==2,"review before another send");
                    });
                }
                Preferences.Set("LocalPreview",true);
                await Relay.WithTestComposer(p,true,async(card,editor,box,button)=>{
                    var confirm=editor.Controls.OfType<ComposerPill>().Single(b=>b.Name=="confirm-local");
                    box.Text="Draft on a different account";
                    button.PerformClick();
                    Expect(confirm.Visible && server.Mutations==2 && editor.ClientRectangle.Contains(confirm.Bounds),
                        "local consent is visible without a modal or write");
                    box.Text="Edited draft";
                    Expect(!confirm.Visible && server.Mutations==2,"editing invalidates consent");
                    button.PerformClick();
                    confirm.PerformClick();
                    await UntilBubble(()=>!editor.Sending && server.Mutations==3,"explicit in-card confirmation reaches send");
                    Expect(server.Body=="Edited draft" && server.Target==p.OtherId && box.Text==server.Body &&
                        !Preferences.Flag("LocalSend"),"one-off authorization stays bound to this chat and draft");
                    card.Dismiss();
                },true);
            }
            finally
            {
                stop.Cancel();
                listener.Join(2300);
                questions.Clear();
                Preferences.Privacy=oldPrivacy;
                Preferences.TestSettings=settings;
            }
        }
    }
}

partial class Relay
{
    internal static async Task WithTestComposer(Profile p,bool pinned,Func<TipCard,InlineComposer,HintBox,ComposerPill,Task> test,bool local=false)
    {
        var saved=Current;
        using(var panel=new Relay(true))
        using(var card=new TipCard{Pinned=pinned})
        try
        {
            Current=panel;
            panel.picking=panel.dragTarget=false;
            if(local) panel.tips=new TipService(()=>true,()=>{});
            var info=new BubbleInfo{ChatId=local?p.OtherId:p.Id,OwnerKey=ChatData.Owner(),Title="Synthetic conversation",Source="demo"};
            info.History=MiniHistory.Read(info,null,false);
            card.Prepare(info,pinned?1.25f:1f,pinned,740);
            card.Present(new Point(55,31));
            card.OpenInputByButton();
            var editor=card.Controls.OfType<InlineComposer>().Single();
            var box=editor.Controls.OfType<HintBox>().Single();
            var button=editor.Controls.OfType<ComposerPill>().Single(b=>b.Send);
            for(int i=0;!box.Enabled && i<100;i++) await Task.Delay(25);
            Require(box.Enabled && button.Visible && editor.Visible,"real composer ready");
            await test(card,editor,box,button);
        }
        finally
        {
            card.Dismiss();
            Current=saved;
            if(panel.tips!=null) panel.tips.Dispose();
            panel.fonts.Dispose();
            panel.heartbeat.Dispose();
            panel.tray.Dispose();
        }
    }
}
