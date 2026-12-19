using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

// The local endpoint accepts exactly one typed operation per connection.
// No general JSON-RPC, shell, path, credentials or approval API is exposed.
sealed class DesktopMessage
{
    public string Action,Chat,Owner,Scope,Turn,State,Question,Client,Text;
    public bool Local;
    public string[] Answers;

    internal static string Fingerprint(ChatQuestion q)
    {
        if(q==null) return "";
        return Library.Hash(DesktopChannel.Json().Serialize(new {
            q.Chat,q.Turn,q.Item,q.RequestId,Rows=q.Rows.Select(c=>new{c.Id,c.Title,c.Options}).ToArray()}));
    }
    internal static DesktopMessage Create(PromptTarget target,string action,string client,string text)
    {
        var row=target.Row;
        return new DesktopMessage{Action=action,Chat=row.Id,Owner=row.Owner,Scope=row.Workspace,
            Local=row.Local,Turn=row.Turn,State=row.State,Question=Fingerprint(target.Question),
            Client=client,Text=action=="answer"?"":text,
            Answers=action=="answer"?target.Question.Rows.Select(c=>c.Value).ToArray():null};
    }
    internal bool Matches(PromptTarget target)
    {
        var row=target==null?null:target.Row;
        return row!=null && row.Id==Chat && row.Owner==Owner && row.Workspace==Scope &&
            row.Local==Local && row.Turn==Turn && row.State==State && Question==Fingerprint(target.Question);
    }
    internal string Content(PromptTarget target)
    {
        if(!Matches(target)) return null;
        if(Action=="answer")
        {
            var q=target.Question;
            if(q==null || Answers==null || q.Rows.Count!=Answers.Length || !String.IsNullOrEmpty(Text)) return null;
            for(int i=0;i<Answers.Length;i++)
            {
                if(String.IsNullOrWhiteSpace(Answers[i]) || Answers[i].Length>65536 || Answers[i].IndexOf('\0')>=0) return null;
                q.Rows[i].Value=Answers[i];
            }
            var body=q.Answer();
            return body.Length<=65536?body:null;
        }
        if((Action!="send" && Action!="queue") || Answers!=null ||
            (target.Question!=null && target.Question.RequestId!=null) || String.IsNullOrWhiteSpace(Text) ||
            Text.Length>65536 || Text.IndexOf('\0')>=0 ||
            Text.TrimStart().StartsWith("<send_user_message_question_reply>",StringComparison.OrdinalIgnoreCase)) return null;
        return Text;
    }
}

sealed class DesktopReply
{
    public string Code,Token,Item,Turn;
    public string[] Titles,Ids;
    public string[][] Options;
    internal static DesktopReply Result(string code) {return new DesktopReply{Code=code};}
    internal static DesktopReply Pending(ChatQuestion q)
    {
        if(q==null) return Result("none");
        return new DesktopReply{Code="question",Token=q.RequestId as string,Item=q.Item,
            Ids=q.Rows.Select(c=>c.Id).ToArray(),Titles=q.Rows.Select(c=>c.Title).ToArray(),
            Options=q.Rows.Select(c=>c.Options.ToArray()).ToArray()};
    }
    internal ChatQuestion Read(ChatRef row)
    {
        Guid value;
        if(Code!="question" || !Guid.TryParseExact(Token,"N",out value) || String.IsNullOrEmpty(Item) ||
            Titles==null || Titles.Length==0 || Titles.Length>32 || Ids==null || Ids.Length!=Titles.Length ||
            Options==null || Options.Length!=Titles.Length) return null;
        var q=new ChatQuestion{Chat=row.Id,Turn=row.Turn,Item=Item,RequestId=Token};
        for(int i=0;i<Titles.Length;i++)
        {
            if(String.IsNullOrWhiteSpace(Titles[i]) || String.IsNullOrEmpty(Ids[i]) || Options[i]==null) return null;
            var choice=new Choice{Id=Ids[i],Title=Titles[i]};
            choice.Options.AddRange(Options[i]);
            q.Rows.Add(choice);
        }
        return q;
    }
}

static class DesktopChannel
{
    const int Limit=1024*1024;
    static readonly Encoding Utf8=new UTF8Encoding(false,true);
    static readonly string Name=ChannelName();
    static readonly string Signal=@"Local\"+Name+".Ready";
    static readonly string Waiting=@"Local\"+Name+".Question";
    static string ChannelName()
    {
        using(var user=WindowsIdentity.GetCurrent())
        using(var process=Process.GetCurrentProcess())
            return "MewRelay.Local.1."+process.SessionId+"."+Library.Hash(user.User.Value+"\n"+
                LinkedCodex.Image.ToUpperInvariant()).Replace('/','_').Replace('+','-').TrimEnd('=');
    }
    internal static JavaScriptSerializer Json() {return new JavaScriptSerializer{MaxJsonLength=Limit,RecursionLimit=24};}
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out uint pid);
    [DllImport("kernel32.dll")] static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out uint pid);
    static bool Peer(PipeStream stream,bool server)
    {
        uint pid;
        if(!(server?GetNamedPipeClientProcessId(stream.SafePipeHandle,out pid):GetNamedPipeServerProcessId(stream.SafePipeHandle,out pid))) return false;
        using(var remote=Process.GetProcessById(checked((int)pid)))
        using(var current=Process.GetCurrentProcess())
            return remote.SessionId==current.SessionId &&
                String.Equals(remote.MainModule.FileName,LinkedCodex.Image,StringComparison.OrdinalIgnoreCase);
    }

    static PipeSecurity Access()
    {
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),
            PipeAccessRights.FullControl,AccessControlType.Deny));
        using(var id=WindowsIdentity.GetCurrent())
            acl.AddAccessRule(new PipeAccessRule(id.User,PipeAccessRights.FullControl,AccessControlType.Allow));
        return acl;
    }
    static bool Signalled(string key)
    {
        try
        {
            EventWaitHandle e;
            if(!EventWaitHandle.TryOpenExisting(key,out e)) return false;
            using(e) return e.WaitOne(0);
        }
        catch {return false;}
    }
    internal static bool Ready {get{return Signalled(Signal);}}
    internal static EventWaitHandle QuestionSignal()
    {return new EventWaitHandle(false,EventResetMode.ManualReset,Waiting);}

    static async Task ReadExact(Stream s,byte[] bytes)
    {
        int at=0;
        while(at<bytes.Length)
        {
            int size=await s.ReadAsync(bytes,at,bytes.Length-at).ConfigureAwait(false);
            if(size<=0) throw new EndOfStreamException();
            at+=size;
        }
    }
    internal static async Task<T> Read<T>(Stream s)
    {
        var head=new byte[4];
        await ReadExact(s,head).ConfigureAwait(false);
        int size=BitConverter.ToInt32(head,0);
        if(size<2 || size>Limit) throw new InvalidDataException();
        var data=new byte[size];
        await ReadExact(s,data).ConfigureAwait(false);
        return Json().Deserialize<T>(Utf8.GetString(data));
    }
    internal static async Task Write(Stream s,object value)
    {
        var data=Utf8.GetBytes(Json().Serialize(value));
        if(data.Length>Limit) throw new InvalidDataException();
        await s.WriteAsync(BitConverter.GetBytes(data.Length),0,4).ConfigureAwait(false);
        await s.WriteAsync(data,0,data.Length).ConfigureAwait(false);
        await s.FlushAsync().ConfigureAwait(false);
    }
    static async Task Handle(NamedPipeServerStream stream,Func<DesktopMessage,Task<DesktopReply>> accept)
    {
        using(stream)
        try
        {
            if(!Peer(stream,true)) return;
            var input=Read<DesktopMessage>(stream);
            if(await Task.WhenAny(input,Task.Delay(3000))!=input) return;
            var message=await input;
            if(message==null || !stream.IsConnected) return;
            var reply=await accept(message);
            var output=Write(stream,reply);
            if(await Task.WhenAny(output,Task.Delay(3000))==output) await output;
        }
        catch { /* A lost response is never retried. */ }
    }
    internal static void Listen(Func<DesktopMessage,Task<DesktopReply>> accept,CancellationToken stop)
    {
        // The background listener lives for exactly the desktop stdio session.
        // Keep the native desktop running even if the optional endpoint fails.
        using(var gate=new Mutex(false,Signal+".Owner"))
        {
            // A fresh desktop service can start while the old one drains.
            // Wait for ownership instead of missing the whole next login.
            try {if(WaitHandle.WaitAny(new WaitHandle[]{stop.WaitHandle,gate})!=1) return;}
            catch(AbandonedMutexException) {}
            try
            {
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Signal))
                try
                {
                    var acl=Access();
                    while(!stop.IsCancellationRequested)
                    {
                        NamedPipeServerStream stream;
                        try {stream=new NamedPipeServerStream(Name,PipeDirection.InOut,8,PipeTransmissionMode.Byte,
                            PipeOptions.Asynchronous,8192,8192,acl);}
                        catch(IOException) {stop.WaitHandle.WaitOne(150);continue;}
                        try
                        {
                            ready.Set();
                            stream.WaitForConnectionAsync(stop).GetAwaiter().GetResult();
                            Task.Run(()=>Handle(stream,accept));
                        }
                        catch(OperationCanceledException) {stream.Dispose();return;}
                        catch {stream.Dispose();throw;}
                    }
                }
                finally {ready.Reset();}
            }
            finally {gate.ReleaseMutex();}
        }
    }
    static DesktopReply Exchange(DesktopMessage message)
    {
        bool submitted=false;
        try
        {
            using(var stream=new NamedPipeClientStream(".",Name,PipeDirection.InOut,PipeOptions.Asynchronous,
                TokenImpersonationLevel.Identification))
            {
                stream.Connect(800);
                if(!Peer(stream,false)) return DesktopReply.Result("lost");
                submitted=true;
                if(!Write(stream,message).Wait(3000)) return DesktopReply.Result("unknown");
                var reply=Read<DesktopReply>(stream);
                if(reply.Wait(message.Action=="pending"?1800:26000) && reply.Result!=null) return reply.Result;
            }
        }
        catch {}
        return DesktopReply.Result(submitted?"unknown":"lost");
    }
    internal static ChatQuestion Pending(ChatRef row)
    {
        if(row.State!="inProgress" || !Signalled(Waiting) || !Ready) return null;
        var request=DesktopMessage.Create(new PromptTarget{Row=row},"pending","","");
        return Exchange(request).Read(row);
    }
    internal static PromptDispatch.Result Submit(PromptTarget target,string text,string client,bool answer,bool queue,
        DispatchReceipt receipt=null)
    {
        var request=DesktopMessage.Create(target,answer?"answer":queue?"queue":"send",client,text);
        var reply=Exchange(request);
        if(receipt!=null && reply.Code=="started" && !String.IsNullOrEmpty(reply.Turn))
            receipt.ExpectTurn(reply.Turn);
        return Interpret(reply.Code);
    }
    internal static PromptDispatch.Result Interpret(string code)
    {
        switch(code)
        {
            case "started":return PromptDispatch.Result.Started;
            case "steered":return PromptDispatch.Result.Steered;
            case "replied":return PromptDispatch.Result.Replied;
            case "queued":return PromptDispatch.Result.Queued;
            case "unknown":return PromptDispatch.Result.Unknown;
            case "duplicate":throw new InvalidOperationException(Ui.T("相同消息已在队列里","This message is already queued"));
            case "changed":throw new InvalidOperationException(Ui.T("登录、轮次或问题有变化，请刷新","Account, turn or question changed. Refresh."));
            case "busy":throw new InvalidOperationException(Ui.T("另一端正在处理，请核对后刷新","Another session is active. Check and refresh."));
            case "queue":throw new InvalidOperationException(Ui.T("本聊天已有排队消息，请先核对","Check the queued messages first."));
            case "lost":throw new InvalidOperationException(Ui.T("后台连接已断开，草稿已保留","Background disconnected. Draft kept."));
            default:throw new InvalidOperationException(Ui.T("Codex 未接受，已保留草稿","Codex declined. Draft kept."));
        }
    }
}
