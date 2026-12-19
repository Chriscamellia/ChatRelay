using System;
using System.Collections.Concurrent;
using System.Threading.Tasks;

// Runs beside the same app-server the desktop already initialized. A separate
// app-server may read this chat but cannot steer its desktop-owned turn.
sealed class DesktopDeliveryService
{
    readonly Func<string,object,Task<object>> call;
    readonly DesktopQuestions questions;
    readonly ConcurrentDictionary<string,byte> sending=new ConcurrentDictionary<string,byte>();
    internal Func<ChatQuestion,Task<bool>> Answer;
    internal DesktopDeliveryService(Func<string,object,Task<object>> rpc,DesktopQuestions pending)
    {call=rpc;questions=pending;}

    static DesktopReply Result(string code) {return DesktopReply.Result(code);}
    static bool ValidId(string s)
    {
        Guid id;
        return Guid.TryParseExact(s,"D",out id) && id!=Guid.Empty;
    }
    PromptTarget Resolve(DesktopMessage request)
    {
        if(Preferences.Flag("Privacy") || (request.Local && !Preferences.Flag("LocalPreview"))) return null;
        var target=PromptTarget.Resolve(request.Owner,request.Chat,request.Local,false);
        if(target!=null && target.Running)
            target.Question=questions.Current(request.Chat,target.Row.Turn)??target.Question;
        return target;
    }
    async Task<bool> Verify(string owner)
    {
        var account=await call("account/read",new{refreshToken=false});
        return Wire.AccountScope(account)==owner && ChatData.Owner()==owner && !Preferences.Flag("Privacy");
    }
    internal async Task<DesktopReply> Accept(DesktopMessage request)
    {
        if(request==null || request.Owner==null || request.Owner.Length!=64 ||
            !ValidId(request.Chat) || String.IsNullOrEmpty(request.Turn) || request.Turn.Length>160)
            return Result("changed");
        if(request.Action=="pending")
        {
            var q=questions.Current(request.Chat,request.Turn);
            if(q==null) return Result("none");
            var target=Resolve(request);
            return target!=null && target.Running && request.Scope==target.Row.Workspace && request.Local==target.Row.Local &&
                q.Same(target.Question)?DesktopReply.Pending(q):Result("none");
        }
        if(!ValidId(request.Client)) return Result("changed");
        if(!sending.TryAdd(request.Chat,1)) return Result("busy");
        bool submitted=false;
        try
        {
            var target=Resolve(request);
            var text=request.Content(target);
            if(text==null || !await Verify(request.Owner)) return Result("changed");
            var read=await call("thread/read",new{threadId=request.Chat,includeTurns=false});
            if(Wire.Get(read,"thread","id")!=request.Chat) return Result("changed");
            var state=Wire.Get(read,"thread","status","type");
            bool queue=request.Action=="queue";
            bool native=request.Action=="answer" && target.Question.RequestId!=null;
            if(!queue && target.Running && state!="active") return Result("busy");
            if(!queue && !target.Running && state!="idle" && state!="notLoaded") return Result("changed");
            if(!native)
            {
                var list=await call("thread/queue/list",new{threadId=request.Chat,limit=60});
                if(Wire.Duplicate(list,text)) return Result("duplicate");
                if(!queue && !target.Running && Wire.List(list,"data").Length!=0) return Result("queue");
            }
            if(!queue && state=="notLoaded")
            {
                // Never resume an active writer or interrupt the original turn.
                if(!request.Matches(Resolve(request))) return Result("changed");
                read=await call("thread/resume",new{threadId=request.Chat,excludeTurns=true});
                if(Wire.Get(read,"thread","id")!=request.Chat || Wire.Get(read,"thread","status","type")!="idle")
                    return Result("changed");
            }
            if(!queue && !native && Object.Equals(Wire.Field(read,"thread","canAcceptDirectInput"),false)) return Result("busy");
            if(!await Verify(request.Owner) || !request.Matches(Resolve(request))) return Result("changed");
            submitted=true;
            if(native)
                return Result(await Answer(target.Question)?"replied":"changed");
            var input=Wire.Input(text);
            if(queue)
            {
                var response=await call("thread/queue/add",new{threadId=request.Chat,input=input,clientUserMessageId=request.Client});
                return Result(Wire.QueueReceipt(response,request.Client,text)?"queued":"unknown");
            }
            if(target.Running)
            {
                var response=await call("turn/steer",new{threadId=request.Chat,expectedTurnId=request.Turn,
                    input=input,clientUserMessageId=request.Client});
                return Result(Wire.Get(response,"turnId")==request.Turn?"steered":"unknown");
            }
            var start=await call("turn/start",new{threadId=request.Chat,input=input,clientUserMessageId=request.Client});
            var id=Wire.Get(start,"turn","id");
            if(id=="" || id==request.Turn) return Result("unknown");
            return new DesktopReply{Code="started",Turn=id};
        }
        catch(CodexRejected e) {return Result(e.Occupied?"busy":"rejected");}
        catch {return Result(submitted?"unknown":"lost");}
        finally {byte ignored;sending.TryRemove(request.Chat,out ignored);}
    }
}
