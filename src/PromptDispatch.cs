using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// This is separate from the passive observer. No connection is made by
// hovering or selecting an option. An editor can check for a pending
// local question. Only Submit sends a message.
static partial class PromptDispatch
{
    internal enum Result { Started,Steered,Queued,Replied,Desktop,Unknown }
    sealed class Session
    {
        internal string Chat,Owner,Turn="";
        internal CodexPipe Pipe;
        internal ChatQuestion Request;
        internal string Status="";
        internal bool Ended;
        object replyingTo;
        TaskCompletionSource<bool> resolution;
        internal Task<bool> BeginReply(ChatQuestion q)
        {
            lock(this)
            {
                if(Ended || resolution!=null || !q.Same(Request)) throw Changed();
                replyingTo=q.RequestId;
                resolution=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                Request=null;
                return resolution.Task;
            }
        }
        void FinishReply(bool value)
        {
            if(resolution!=null) resolution.TrySetResult(value);
            replyingTo=null;
            resolution=null;
        }
        internal void Handle(string method,object p,object id)
        {
            if(Wire.Get(p,"threadId")!=Chat) return;
            lock(this)
            {
                if(method=="turn/started")
                {
                    FinishReply(false);
                    Turn=Wire.Get(p,"turn","id");
                    Request=null;
                    Ended=false;
                    Status="running";
                }
                if(method=="item/tool/requestUserInput")
                {
                    var ask=ChatQuestion.FromRequest(p,id);
                    if(ask!=null && ask.Turn==Turn) {Request=ask;Status="waiting";}
                }
                else if(method=="serverRequest/resolved")
                {
                    var resolved=Wire.Field(p,"requestId");
                    if(resolution!=null && Object.Equals(replyingTo,resolved))
                    {
                        FinishReply(true);
                        if(Request==null) Status="running";
                    }
                    if(Request!=null && Object.Equals(Request.RequestId,resolved)) {Request=null;Status="running";}
                }
                else if(method=="turn/completed" && Wire.Get(p,"turn","id")==Turn)
                {
                    Status=Wire.Get(p,"turn","status");
                    FinishReply(false);
                    Request=null;
                    Ended=true;
                    string finished=Turn;
                    Task.Run(async()=>{
                        await Task.Delay(1800);
                        lock(this)
                        {
                            // A queued follow-up may already be running on this pipe.
                            if(!Ended || Turn!=finished) return;
                            Stop();
                        }
                    });
                }
                else if(id!=null)
                {
                    // A separate server cannot transfer a privileged approval
                    // to the desktop. Deny unsupported privileged requests.
                    object decision=null;
                    if(method=="item/commandExecution/requestApproval" || method=="item/fileChange/requestApproval")
                        decision=new {decision="decline"};
                    else if(method=="item/permissions/requestApproval")
                        decision=new {permissions=new {},scope="turn"};
                    else if(method=="mcpServer/elicitation/request")
                        decision=new {action="decline",content=(object)null,_meta=(object)null};
                    if(decision!=null) {Status="restricted";Decline(id,decision);}
                }
            }
        }
        async void Decline(object id,object response) {try {await Pipe.Reply(id,response);}catch{}}
        internal void Stop()
        {
            lock(this) {Ended=true;Request=null;FinishReply(false);}
            ((ICollection<KeyValuePair<string,Session>>)sessions).Remove(new KeyValuePair<string,Session>(Chat,this));
            Pipe.Dispose();
        }
    }

    static readonly ConcurrentDictionary<string,Session> sessions=new ConcurrentDictionary<string,Session>();
    static readonly ConcurrentDictionary<string,byte> sending=new ConcurrentDictionary<string,byte>();
    internal static bool Busy {get{return !sessions.IsEmpty || !sending.IsEmpty;}}
    internal static void StopAll() {foreach(var s in sessions.Values.ToArray()) s.Stop();}
    static Session Active(ChatRef row)
    {
        Session value;
        if(!sessions.TryGetValue(row.Id,out value)) return null;
        lock(value) return !value.Ended && value.Owner==row.Owner && value.Turn==row.Turn?value:null;
    }
    internal static ChatQuestion Pending(ChatRef row)
    {
        var existing=Active(row);
        if(existing==null) return DesktopChannel.Pending(row);
        lock(existing) return existing.Request;
    }

    internal static string Status(string chat)
    {
        Session s;
        if(!sessions.TryGetValue(chat,out s)) return "";
        lock(s) return s.Status;
    }

    static InvalidOperationException Changed()
    {
        return new InvalidOperationException(Ui.T("登录、轮次或问题已改变，请刷新","Account, turn or question changed. Refresh."));
    }

    static void Validate(PromptTarget target,bool local,bool answer)
    {
        if(target==null || target.Row==null || !target.Valid(local,answer)) throw Changed();
    }
    static object[] TextParts(string message) {return (object[])Wire.Input(message);}
    internal static Task<Result> Submit(PromptTarget target,string text,bool answer,bool localAllowed,bool queueOnly=false,DispatchReceipt receipt=null)
    {
        if(String.IsNullOrWhiteSpace(text) || text.Length>65536 || text.IndexOf('\0')>=0)
            throw new InvalidOperationException(Ui.T("内容为空或超过 65,536 个字符","Empty message or over 65,536 characters"));
        if(!answer && text.TrimStart().StartsWith("<send_user_message_question_reply>",StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Ui.T("请用问题旁的回答按钮","Use the Answer button"));
        if(queueOnly && answer) throw new InvalidOperationException(Ui.T("回答不能排队，请发送到当前问题","Answers cannot be queued"));
        if(answer && (target==null || target.Question==null || text!=target.Question.Answer())) throw Changed();
        return Task.Run(()=>Send(target,text,answer,localAllowed,queueOnly,receipt));
    }

    static async Task<Result> Send(PromptTarget target,string text,bool answer,bool permit,bool queueOnly,DispatchReceipt receipt)
    {
        Validate(target,permit,answer);
        var row=target.Row;
        if(!sending.TryAdd(row.Id,1)) throw new InvalidOperationException(Ui.T("正在发送，请勿重复提交","Already submitting"));
        CodexPipe pipe=null;
        Session owned=null;
        bool crossed=false,keep=false;
        string clientId=Guid.NewGuid().ToString("D");
        if(receipt!=null)
        {
            receipt.Begin(row,clientId,text,answer);
            if(target.Running && !queueOnly) receipt.ExpectTurn(row.Turn);
        }
        try
        {
            var existing=Active(row);
            if(existing!=null && !queueOnly)
            {
                await existing.Pipe.Verify(row.Owner);
                if(answer && target.Question.Answer()!=text) throw Changed();
                Validate(target,permit,answer);
                if(answer && target.Question.RequestId!=null)
                {
                    var resolved=existing.BeginReply(target.Question);
                    crossed=true;
                    await existing.Pipe.Reply(target.Question.RequestId,target.Question.NativeAnswer());
                    return await Task.WhenAny(resolved,Task.Delay(5000))==resolved && await resolved?
                        Result.Replied:Result.Unknown;
                }
                crossed=true;
                var result=await existing.Pipe.Call("turn/steer",new{threadId=row.Id,expectedTurnId=row.Turn,
                    input=TextParts(text),clientUserMessageId=clientId});
                return Wire.Get(result,"turnId")==row.Turn?Result.Steered:Result.Unknown;
            }
            // Keep the desktop's single writer and the current turn, regardless
            // of which chat the user is viewing. Never fall back on ambiguity.
            if(existing==null && DesktopChannel.Ready)
            {
                Validate(target,permit,answer);
                if(answer && target.Question.Answer()!=text) throw Changed();
                return DesktopChannel.Submit(target,text,clientId,answer,queueOnly,receipt);
            }
            if(answer && target.Question.RequestId!=null) throw Changed();
            if(queueOnly && target.Question!=null && target.Question.RequestId!=null) throw Changed();
            pipe=new CodexPipe();
            await pipe.Connect(row.Owner);
            var read=await pipe.Call("thread/read",new {threadId=row.Id,includeTurns=false});
            if(Wire.Get(read,"thread","id")!=row.Id) throw Changed();
            // Queueing does not steer another app-server's active turn. A
            // question waiting for the user must never be deferred behind it.
            if(target.Running || queueOnly)
            {
                var incoming=await pipe.Call("thread/queue/list",new{threadId=row.Id,limit=60});
                if(Wire.Duplicate(incoming,text))
                    throw new InvalidOperationException(Ui.T("相同消息已在队列里，请在原聊天核对","Already queued. Check the original chat."));
                await pipe.Verify(row.Owner);
                Validate(target,permit,answer);
                if(!queueOnly)
                {
                    DesktopDelivery.Submit(target,text,answer,permit,receipt??new DispatchReceipt());
                    return Result.Desktop;
                }
                crossed=true;
                var answerReceipt=await (existing!=null?existing.Pipe:pipe).Call("thread/queue/add",new{threadId=row.Id,
                    clientUserMessageId=clientId,input=TextParts(text)});
                return Wire.QueueReceipt(answerReceipt,clientId,text)?Result.Queued:Result.Unknown;
            }
            if(Wire.Get(read,"thread","status","type")=="active" ||
                Object.Equals(Wire.Field(read,"thread","canAcceptDirectInput"),false)) throw Changed();
            var queued=await pipe.Call("thread/queue/list",new{threadId=row.Id,limit=1});
            if(Wire.List(queued,"data").Length!=0)
                throw new InvalidOperationException(Ui.T("已有排队消息，请在原聊天查看","Existing queued messages. Check the original chat."));
            Validate(target,permit,answer);
            owned=new Session{Chat=row.Id,Owner=row.Owner,Pipe=pipe};
            if(!sessions.TryAdd(row.Id,owned)) throw Changed();
            pipe.Event=owned.Handle;
            pipe.End=owned.Stop;
            object joined;
            bool desktop=false;
            try {joined=await pipe.Call("thread/resume",new{threadId=row.Id,excludeTurns=true});}
            catch(CodexRejected ex)
            {
                if(!ex.Occupied) throw;
                desktop=true;
                joined=null;
            }
            if(desktop)
            {
                await pipe.Verify(row.Owner);
                Validate(target,permit,answer);
                DesktopDelivery.Submit(target,text,answer,permit,receipt??new DispatchReceipt());
                return Result.Desktop;
            }
            if(Wire.Get(joined,"thread","id")!=row.Id || Wire.Get(joined,"thread","status","type")!="idle" ||
                Object.Equals(Wire.Field(joined,"thread","canAcceptDirectInput"),false)) throw Changed();
            await pipe.Verify(row.Owner);
            Validate(target,permit,answer);
            crossed=true;
            var ack=await pipe.Call("turn/start",new{threadId=row.Id,clientUserMessageId=clientId,input=TextParts(text)});
            lock(owned)
            {
                var started=Wire.Get(ack,"turn","id");
                if(started=="" || (owned.Turn!="" && started!=owned.Turn)) return Result.Unknown;
                owned.Turn=started;
                if(receipt!=null) receipt.ExpectTurn(started);
                keep=true;
            }
            return Result.Started;
        }
        catch(CodexRejected) {throw;}
        catch
        {
            if(crossed) return Result.Unknown;
            throw;
        }
        finally
        {
            if(!keep && owned!=null) owned.Stop();
            else if(!keep && pipe!=null) pipe.Dispose();
            byte ignored;
            sending.TryRemove(row.Id,out ignored);
        }
    }
}
