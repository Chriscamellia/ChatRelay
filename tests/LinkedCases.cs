using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

static partial class Suite
{
    // Keep the test pipe in this executable, never the installed application.
    sealed class SimulatedOwner
    {
        internal string State="active",Login="local",Expected="",Last="",Body="",Ack="",Target="";
        internal int Mutations;
        internal bool Drop,Change;
        internal Action BeforeWrite;
        internal Task<object> Request(string method,object data)
        {
            var json=DesktopChannel.Json();
            object p=json.DeserializeObject(json.Serialize(data));
            object result;
            switch(method)
            {
                case "account/read":
                    result=new{userId="user",workspaceRouting=new{chatgptAccountId=Login}};
                    break;
                case "thread/read":
                    result=new{thread=new{id=Wire.Get(p,"threadId"),status=new{type=State},canAcceptDirectInput=true}};
                    break;
                case "thread/queue/list":
                    result=new{data=new object[0]};
                    if(BeforeWrite!=null) BeforeWrite();
                    break;
                case "thread/resume":
                    result=new{thread=new{id=Wire.Get(p,"threadId"),status=new{type="idle"},canAcceptDirectInput=true}};
                    break;
                case "turn/start":
                case "turn/steer":
                case "thread/queue/add":
                    Mutations++;
                    Last=method;
                    Target=Wire.Get(p,"threadId");
                    Expected=Wire.Get(p,"expectedTurnId");
                    Body=Wire.Get(Wire.List(p,"input").Single(),"text");
                    Ack=Wire.Get(p,"clientUserMessageId");
                    if(Drop) throw new TimeoutException();
                    if(method=="turn/steer") result=new{turnId=Change?"other":Expected};
                    else if(method=="turn/start") result=new{turn=new{id="fresh"}};
                    else result=new{queuedSubmission=new{clientUserMessageId=Ack,id="q",input=Wire.List(p,"input")}};
                    break;
                default: throw new Exception("Unexpected method "+method);
            }
            return Task.FromResult(json.DeserializeObject(json.Serialize(result)));
        }
    }

    static void LinkedCases()
    {
        PromptDispatch.NativeResolutionChecks(Expect);
        Expect(LinkedCodex.StandardServer(new[]{"-c","features.code_mode_host=true","app-server","--analytics-default-enabled","-c","x=y"}),
            "desktop stdio invocation");
        foreach(var s in new[]{"--startup-oauth","--listen=ws://127.0.0.1:0","--print-startup-config","proxy","daemon","--help"})
            Expect(!LinkedCodex.StandardServer(new[]{"app-server",s}),"non-chat command is transparent "+s);
        Equal(LinkedCodex.Quote(""),"\"\"");
        Equal(LinkedCodex.Quote(@"C:\two words\"),"\"C:\\two words\\\\\"");
        Equal(LinkedCodex.Quote("a\"b"),"\"a\\\"b\"");
        var saved=Preferences.TestSettings;
        bool privacy=Preferences.Privacy;
        Preferences.TestSettings=new Dictionary<string,object>();
        Preferences.Privacy=false;
        try
        {
            using(var profile=new Profile())
            {
                var j=DesktopChannel.Json();
                string owner=ChatData.Owner();
                var output=new List<string>();
                int opened=0;
                var session=new DesktopSession(output.Add,()=>opened++);
                session.FromDesktop(@"{""id"":7,""method"":""initialize""}");
                Expect(!session.FromServer(j.Serialize(new{id=7,result=new{codexHome=profile.Root}})) && opened==0,"verified home alone does not open a channel");
                session.FromDesktop(@"{""id"":8,""method"":""account/read""}");
                Expect(!session.FromServer(@"{""id"":9,""result"":{}}") && opened==0,"other acknowledgement ignored");
                Expect(!session.FromServer(@"{""id"":8,""result"":{}}") && opened==1,"desktop with no initialized notification");
                session.FromDesktop(@"{""method"":""initialized""}");
                Expect(opened==1 && output.Count==3,"late initialized opens no second session");
                var call=session.Call("thread/read",new{threadId=profile.Id});
                var key=Wire.Get(j.DeserializeObject(output.Last()),"id");
                Expect(!session.FromServer(j.Serialize(new{id=10,result=new{echo=key}})) && !call.IsCompleted,"ordinary desktop replies are not intercepted");
                Expect(!session.FromServer(j.Serialize(new{method="item/started",@params=new{id=key}})),"events remain on the original stream");
                Expect(session.FromServer(j.Serialize(new{id=key,result=new{ok="yes"}})) &&
                    Wire.Get(call.GetAwaiter().GetResult(),"ok")=="yes","correlation id isolates local acknowledgements");
                session.End();
                var wrongHome=new DesktopSession(output.Add,()=>opened++);
                wrongHome.FromDesktop(@"{""id"":1,""method"":""initialize""}");
                wrongHome.FromServer(j.Serialize(new{id=1,result=new{codexHome=profile.Root+"-different"}}));
                wrongHome.FromDesktop(@"{""method"":""initialized""}");
                Expect(opened==1,"profile mismatch does not attach");
                wrongHome.End();

                var user=new SimulatedOwner();
                var questions=new DesktopQuestions();
                var service=new DesktopDeliveryService(user.Request,questions);
                service.Answer=q=>{
                    object id;
                    var done=questions.Claim(q,out id);
                    if(done==null) return Task.FromResult(false);
                    questions.Observe("serverRequest/resolved",j.DeserializeObject(j.Serialize(new{threadId=profile.Id,requestId=id})),null);
                    return done;
                };
                var live=PromptTarget.Resolve(owner,profile.Id,false);
                var msg=DesktopMessage.Create(live,"send",Guid.NewGuid().ToString("D"),"not sent");
                msg.Action="item/commandExecution/requestApproval";
                Expect(service.Accept(msg).Result.Code=="changed" && user.Mutations==0,"unrecognized actions do not reach the server");
                msg.Action="send";
                msg.Turn="r10";
                Expect(service.Accept(msg).Result.Code=="changed" && user.Mutations==0,"stale target refused");
                msg.Turn="r11";
                user.Login="changed";
                Expect(service.Accept(msg).Result.Code=="changed" && user.Mutations==0,"login rechecked over native channel");
                user.Login="local";
                user.BeforeWrite=()=>user.Login="changed";
                Expect(service.Accept(msg).Result.Code=="changed" && user.Mutations==0,"switch during preflight blocks submission");
                user.BeforeWrite=null;
                user.Login="local";
                user.State="notLoaded";
                Expect(service.Accept(msg).Result.Code=="busy" && user.Mutations==0,"never take over an active writer");
                user.State="active";
                Preferences.Set("Privacy",true);
                Expect(service.Accept(msg).Result.Code=="changed" && user.Mutations==0,"privacy applies to existing editors");
                Preferences.Set("Privacy",false);
                user.Drop=true;
                Expect(service.Accept(msg).Result.Code=="unknown" && user.Mutations==1,"ambiguous delivery never retries");
                user.Drop=false;
                user.Change=true;
                Expect(service.Accept(msg).Result.Code=="unknown" && user.Mutations==2,"acknowledgement for another turn fails");
                user.Change=false;

                var lifetime=new CancellationTokenSource();
                var listen=new Thread(()=>DesktopChannel.Listen(service.Accept,lifetime.Token)){IsBackground=true};
                listen.Start();
                Expect(SpinWait.SpinUntil(()=>DesktopChannel.Ready,2100),"local owner listening");
                string sample="中英 ✓\r\n"+new string('界',12000);
                var submit=PromptDispatch.Submit(live,sample,false,false).GetAwaiter().GetResult();
                Expect(submit==PromptDispatch.Result.Steered && user.Last=="turn/steer" && user.Expected=="r11" &&
                    user.Body==sample && user.Target==profile.Id,"real named pipe with multiline prompt and no open chat");
                var client=user.Ack;
                Expect(PromptDispatch.Submit(live,"later",false,false,true).GetAwaiter().GetResult()==PromptDispatch.Result.Queued &&
                    user.Last=="thread/queue/add" && user.Body=="later" && user.Ack!=client,"only explicit queue queues");

                var other=PromptTarget.Resolve(owner,profile.OtherId,true);
                var draft=DesktopMessage.Create(other,"send",Guid.NewGuid().ToString("D"),"across");
                Expect(service.Accept(draft).Result.Code=="changed","cross-workspace visibility is checked twice");
                Preferences.Set("LocalPreview",true);
                user.State="idle";
                Expect(PromptDispatch.Submit(other,"across",false,true).GetAwaiter().GetResult()==PromptDispatch.Result.Started &&
                    user.Last=="turn/start" && user.Target==profile.OtherId,"authorized foreign workspace uses current account");
                user.State="notLoaded";
                Expect(PromptDispatch.Submit(other,"resume",false,true).GetAwaiter().GetResult()==PromptDispatch.Result.Started &&
                    user.Body=="resume","idle unloaded chat resumed through the desktop");
                user.State="active";
                profile.Item("agentMessage",75,@"{""questions"":[{""title"":""Pick"",""options"":[""mint"",""tea""]},{""title"":""Free""}]}",profile.Now);
                profile.Execute(Profile.History,"UPDATE thread_items SET item_id='call_linked' WHERE rollout_ordinal=75;");
                var now=PromptTarget.Resolve(owner,profile.Id,false);
                Expect(now.Question!=null && now.Question.Rows.Count==2,"asynchronous prompt visible");
                now.Question.Rows[0].Value="mint";
                now.Question.Rows[1].Value="river";
                Expect(PromptDispatch.Submit(now,now.Question.Answer(),true,false).GetAwaiter().GetResult()==PromptDispatch.Result.Steered &&
                    user.Last=="turn/steer" && user.Body==now.Question.Answer(),"choice and typed answer enter same active turn");
                var previous=DesktopMessage.Create(now,"answer",Guid.NewGuid().ToString("D"),"");
                profile.Item("userMessage",76,"{}",profile.Now);
                int count=user.Mutations;
                Expect(service.Accept(previous).Result.Code=="changed" && user.Mutations==count,"already answered question is stale");

                Func<bool,object> input=secret=>j.DeserializeObject(j.Serialize(new{threadId=profile.Id,turnId="r11",itemId="native",
                    questions=new[]{new{id="q",question="Pick one",isSecret=secret,options=new[]{new{label="mint"}}}}}));
                questions.Observe("item/tool/requestUserInput",input(true),15);
                questions.Observe("item/fileChange/requestApproval",input(false),10);
                Expect(!questions.Any,"no secret or permission dialog can become an answer");
                questions.Observe("item/tool/requestUserInput",input(false),15);
                var pending=PromptTarget.Resolve(owner,profile.Id,false);
                Expect(pending.Question!=null && pending.Question.RequestId is string && pending.Question.Rows[0].Options.Single()=="mint",
                    "native pending prompt arrives through local IPC");
                pending.Question.Rows[0].Value="mint";
                Expect(PromptDispatch.Submit(pending,pending.Question.Answer(),true,false).GetAwaiter().GetResult()==PromptDispatch.Result.Replied &&
                    !questions.Any && user.Mutations==count,"one-use native answer resolves without start, steer or queue");
                questions.Observe("item/tool/requestUserInput",input(false),15);
                Expect(!pending.Valid(false,true),"a reused server request ID cannot revive an old answer");
                questions.DesktopResponded(15);
                Expect(!questions.Any,"native client answered first");
                var replacement=new CancellationTokenSource();
                var second=new Thread(()=>DesktopChannel.Listen(service.Accept,replacement.Token)){IsBackground=true};
                second.Start();
                lifetime.Cancel();
                Expect(listen.Join(1800) && SpinWait.SpinUntil(()=>DesktopChannel.Ready,1800),"a restarted native service takes over after the old one");
                replacement.Cancel();
                Expect(second.Join(1800) && !DesktopChannel.Ready,"connection light clears after desktop exit");
                lifetime.Dispose();
                replacement.Dispose();
            }
        }
        finally {Preferences.TestSettings=saved;Preferences.Privacy=privacy;}
    }
}

static partial class PromptDispatch
{
    internal static void NativeResolutionChecks(Action<bool,string> check)
    {
        var q=new ChatQuestion{Chat="target",Turn="run",Item="pending",RequestId=25};
        q.Rows.Add(new Choice{Id="q",Title="Choose",Value="one"});
        var s=new Session{Chat=q.Chat,Turn=q.Turn,Request=q};
        var waiting=s.BeginReply(q);
        var json=DesktopChannel.Json();
        Action<string,int> receive=(chat,id)=>s.Handle("serverRequest/resolved",
            json.DeserializeObject(json.Serialize(new{threadId=chat,requestId=id})),null);
        receive("wrong",25);
        receive(q.Chat,24);
        check(!waiting.IsCompleted,"other chat or request does not acknowledge a native answer");
        receive(q.Chat,25);
        check(waiting.IsCompleted && waiting.Result,"native answer confirmed by exact request");
        s.Request=q;
        var next=s.BeginReply(q);
        s.Handle("turn/started",json.DeserializeObject(json.Serialize(new{threadId=q.Chat,turn=new{id="next"}})),null);
        check(next.IsCompleted && !next.Result,"a different turn is not a native acknowledgement");
    }
}
