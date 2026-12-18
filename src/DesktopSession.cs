using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// A transparent stdio client of the installed Codex app-server. Only replies
// to our randomly namespaced request IDs are consumed. Events, including the
// new user messages, still go to the desktop through its original connection.
sealed class DesktopSession
{
    readonly string prefix="mewrelay."+Guid.NewGuid().ToString("N")+".";
    readonly ConcurrentDictionary<string,TaskCompletionSource<object>> calls=
        new ConcurrentDictionary<string,TaskCompletionSource<object>>();
    readonly object writeLock=new object();
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    readonly Action<string> write;
    readonly DesktopQuestions questions;
    readonly DesktopDeliveryService service;
    readonly Action connected;
    int sequence;
    volatile object startupId,firstRead;
    volatile bool homeConfirmed,initialized,closed;
    int opened;
    internal DesktopSession(Action<string> send,Action start=null)
    {
        write=send;
        questions=new DesktopQuestions();
        service=new DesktopDeliveryService(Call,questions);
        connected=start??(()=>Background(()=>DesktopChannel.Listen(service.Accept,lifetime.Token)));
    }
    static JavaScriptSerializer Protocol()
    {return new JavaScriptSerializer{MaxJsonLength=16*1024*1024,RecursionLimit=120};}
    static Thread Background(Action work)
    {
        var thread=new Thread(()=>{try{work();}catch{}});
        thread.IsBackground=true;
        thread.Start();
        return thread;
    }
    void Ready()
    {
        if(!homeConfirmed || !initialized || closed || Interlocked.Exchange(ref opened,1)!=0) return;
        connected();
    }
    internal async Task<object> Call(string method,object parameters)
    {
        if(closed) throw new IOException();
        string id=prefix+Interlocked.Increment(ref sequence);
        var pending=new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        if(!calls.TryAdd(id,pending)) throw new IOException();
        try
        {
            var line=Protocol().Serialize(new{id=id,method=method,@params=parameters});
            lock(writeLock)
            {
                if(closed || !initialized || !homeConfirmed) throw new IOException();
                write(line);
            }
            if(await Task.WhenAny(pending.Task,Task.Delay(4500)).ConfigureAwait(false)!=pending.Task) throw new TimeoutException();
            return await pending.Task.ConfigureAwait(false);
        }
        finally {calls.TryRemove(id,out pending);}
    }
    // Forward all original bytes of each JSON value. The only normalization
    // is the LF delimiter required by the stdio transport.
    internal void FromDesktop(string line)
    {
        bool normal=false;
        object obj=null;
        if(!initialized || !homeConfirmed || questions.Any)
        {
            try
            {
                if(line.Length<ProtocolLimit && ((!initialized || !homeConfirmed) &&
                    (Has(line,"initialize") || Has(line,"initialized") || Has(line,"account/read")) || questions.Any &&
                    (Has(line,"result") || Has(line,"error"))))
                    obj=Protocol().DeserializeObject(line);
            }
            catch {}
        }
        lock(writeLock)
        {
            if(closed) return;
            if(obj!=null)
            {
                var method=Wire.Get(obj,"method");
                if(method=="initialize") startupId=Wire.Field(obj,"id");
                if(method=="initialized") normal=true;
                // The Windows desktop may proceed straight from its initialize
                // response to account/read without an initialized notification.
                if(method=="account/read" && homeConfirmed && !initialized && firstRead==null)
                    firstRead=Wire.Field(obj,"id");
                if(method=="" && questions.Any) questions.DesktopResponded(Wire.Field(obj,"id"));
            }
            write(line);
            if(normal) initialized=true;
        }
        Ready();
    }
    const int ProtocolLimit=16*1024*1024;
    static bool Has(string line,string text) {return line.IndexOf("\""+text+"\"",StringComparison.Ordinal)>=0;}
    internal bool FromServer(string line)
    {
        bool local=line.IndexOf(prefix,StringComparison.Ordinal)>=0;
        bool hello=!homeConfirmed && startupId!=null && Has(line,"codexHome");
        bool confirming=homeConfirmed && !initialized && firstRead!=null && (Has(line,"result") || Has(line,"error"));
        try
        {
            if(!local && !hello && !confirming && !Has(line,"item/tool/requestUserInput") &&
                !(questions.Any && (Has(line,"serverRequest/resolved") || Has(line,"turn/completed") ||
                    Has(line,"turn/started") || Has(line,"account/updated") || Has(line,"thread/closed")))) return false;
            if(line.Length>ProtocolLimit) return false;
            var obj=Protocol().DeserializeObject(line);
            string method=Wire.Get(obj,"method");
            object id=Wire.Field(obj,"id");
            if(method!="")
            {
                questions.Observe(method,Wire.Field(obj,"params"),id);
                return false;
            }
            if(confirming && Object.Equals(id,firstRead))
            {
                initialized=Wire.Field(obj,"result")!=null;
                firstRead=null;
                Ready();
                return false;
            }
            if(hello && Object.Equals(id,startupId))
            {
                string home=Wire.Get(obj,"result","codexHome");
                if(home!="" && String.Equals(Path.GetFullPath(home).TrimEnd('\\'),Path.GetFullPath(ClientFiles.Home).TrimEnd('\\'),
                    StringComparison.OrdinalIgnoreCase))
                {
                    homeConfirmed=true;
                    Ready();
                }
                return false;
            }
            var key=id as string;
            if(!local || key==null || !key.StartsWith(prefix,StringComparison.Ordinal)) return false;
            TaskCompletionSource<object> pending;
            if(calls.TryRemove(key,out pending))
            {
                if(Wire.Field(obj,"error")!=null) pending.TrySetException(new CodexRejected(Wire.Get(obj,"error","message")));
                else pending.TrySetResult(Wire.Field(obj,"result"));
            }
            return true; // Including our own late acknowledgements.
        }
        catch {return false;}
    }
    internal async Task<bool> Answer(ChatQuestion question)
    {
        Task<bool> resolved;
        lock(writeLock)
        {
            if(closed || !initialized || !homeConfirmed) throw new IOException();
            object id;
            resolved=questions.Claim(question,out id);
            if(resolved==null) return false;
            write(Protocol().Serialize(new{id=id,result=question.NativeAnswer()}));
        }
        if(await Task.WhenAny(resolved,Task.Delay(5000)).ConfigureAwait(false)!=resolved || !await resolved.ConfigureAwait(false)) throw new TimeoutException();
        return true;
    }
    internal void End()
    {
        closed=true;
        lifetime.Cancel();
        foreach(var item in calls) item.Value.TrySetException(new IOException());
        questions.Clear();
    }
    // Startup configuration uses a long-lived duplex pipe. A small request
    // must be visible immediately, even if the writer never closes its end.
    internal static void CopyFlushed(Stream source,Stream destination)
    {
        var block=new byte[32768];
        int count;
        while((count=source.Read(block,0,block.Length))>0)
        {
            destination.Write(block,0,count);
            destination.Flush();
        }
    }
    internal static int Forward(Process process,bool bridge)
    {
        var input=Console.OpenStandardInput();
        var output=Console.OpenStandardOutput();
        var error=Console.OpenStandardError();
        var outgoing=process.StandardInput.BaseStream;
        var incoming=process.StandardOutput.BaseStream;
        var stderr=process.StandardError.BaseStream;
        var errors=Background(()=>CopyFlushed(stderr,error));
        var utf8=new UTF8Encoding(false);
        var session=new DesktopSession(line=>{
            byte[] data=utf8.GetBytes(line+"\n");
            outgoing.Write(data,0,data.Length);
            outgoing.Flush();
        });
        session.service.Answer=session.Answer;
        Background(()=>{
            try
            {
                if(!bridge) {CopyFlushed(input,outgoing);return;}
                using(var reader=new StreamReader(input,utf8,false,32768,true))
                    for(string line;(line=reader.ReadLine())!=null;) session.FromDesktop(line);
            }
            finally
            {
                session.End();
                lock(session.writeLock) outgoing.Close();
            }
        });
        var responses=Background(()=>{
            try
            {
                if(!bridge) CopyFlushed(incoming,output);
                else
                {
                    using(var reader=new StreamReader(incoming,utf8,false,32768,true))
                        for(string line;(line=reader.ReadLine())!=null;)
                        {
                            if(session.FromServer(line)) continue;
                            var data=utf8.GetBytes(line+"\n");
                            output.Write(data,0,data.Length);
                            output.Flush();
                        }
                }
                output.Flush();
            }
            finally
            {
                session.End();
                lock(session.writeLock) outgoing.Close();
            }
        });
        // A helper launched by Codex can inherit its stdout handle. Wait for
        // the actual server, not an EOF from an unrelated long-lived helper.
        process.WaitForExit();
        responses.Join(1300);
        errors.Join(500);
        session.End();
        return process.ExitCode;
    }
}
