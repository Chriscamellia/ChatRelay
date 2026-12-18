using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

// Only the package registered by Windows for the Codex desktop publisher.
// Never resolve "codex" via PATH, a project folder, or a dropped file.
static class DesktopBridge
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint length,IntPtr buffer);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string name,ref uint length,StringBuilder path);

    internal static string Executable()
    {
#if RELAY_TESTS
        throw new InvalidOperationException("No external app in fixture tests");
#else
        const string family="OpenAI.Codex_2p2nqsd0c76g0";
        uint count=0,size=0;
        GetPackagesByPackageFamily(family,ref count,IntPtr.Zero,ref size,IntPtr.Zero);
        if(count>0 && count<100 && size>0 && size<65536)
        {
            IntPtr names=Marshal.AllocHGlobal((int)count*IntPtr.Size);
            IntPtr data=Marshal.AllocHGlobal((int)size*2);
            try
            {
                if(GetPackagesByPackageFamily(family,ref count,names,ref size,data)==0)
                {
                    var paths=new SortedDictionary<Version,string>();
                    for(int i=0;i<count;i++)
                    {
                        var item=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));
                        var match=Regex.Match(item,@"^OpenAI\.Codex_(\d+\.\d+\.\d+\.\d+)_(?:x64|arm64)__2p2nqsd0c76g0$");
                        if(!match.Success) continue;
                        var path=new StringBuilder(8192);
                        uint length=(uint)path.Capacity;
                        if(GetPackagePathByFullName(item,ref length,path)!=0) continue;
                        var folder=path.ToString().TrimEnd('\\');
                        if(!folder.EndsWith(@"\WindowsApps\"+item,StringComparison.OrdinalIgnoreCase)) continue;
                        var bin=Path.Combine(folder,"app","resources","codex.exe");
                        if(File.Exists(bin)) paths[new Version(match.Groups[1].Value)]=bin;
                    }
                    if(paths.Count>0) return paths.Last().Value;
                }
            }
            finally {Marshal.FreeHGlobal(data);Marshal.FreeHGlobal(names);}
        }
        throw new InvalidOperationException(Ui.T("找不到受支持的 Codex 桌面版","Supported Codex desktop package not found"));
#endif
    }
}

static class Wire
{
    internal static object Field(object obj,params string[] path)
    {
        foreach(string k in path)
        {
            var map=obj as IDictionary<string,object>;
            if(map==null || !map.TryGetValue(k,out obj)) return null;
        }
        return obj;
    }
    internal static string Get(object obj,params string[] path) {return Field(obj,path) as string??"";}
    internal static object[] List(object obj,params string[] path) {return Field(obj,path) as object[]??new object[0];}
    internal static string AccountScope(object account)
    {
        string user=Get(account,"userId"),workspace=Get(account,"workspaceRouting","chatgptAccountId");
        return ChatData.Scope(new[]{"","",user,workspace});
    }
    internal static bool QueueReceipt(object result,string clientId,string text)
    {
        object q=Field(result,"queuedSubmission");
        var parts=List(q,"input");
        return Get(q,"clientUserMessageId")==clientId && Get(q,"id")!="" && parts.Length==1 &&
            Get(parts[0],"type")=="text" && Get(parts[0],"text")==text;
    }
    internal static bool Duplicate(object list,string text)
    {
        foreach(var q in List(list,"data"))
        {
            var parts=List(q,"input");
            if(parts.Length==1 && Get(parts[0],"type")=="text" && Get(parts[0],"text")==text) return true;
        }
        return false;
    }
    internal static object Input(string text) {return new[]{new{type="text",text=text,text_elements=new object[0]}};}
}

sealed class CodexRejected : InvalidOperationException
{
    internal readonly bool Occupied;
    internal CodexRejected(string detail):base(Ui.T("Codex 拒绝了请求，请到原聊天核对","Codex rejected the request. Check the chat."))
    {
        string message=(detail??"").ToLowerInvariant();
        Occupied=message.Contains("already has an active writer") || message.Contains("another active writer") ||
            message.Contains("thread") && (message.Contains("already running") || message.Contains("already in use"));
    }
}

sealed class CodexPipe : IDisposable
{
    readonly Process process;
    readonly object writer=new object();
    readonly ConcurrentDictionary<int,TaskCompletionSource<object>> pending=new ConcurrentDictionary<int,TaskCompletionSource<object>>();
    int sequence,closed;
    internal Action<string,object,object> Event;
    internal Action End;
    static JavaScriptSerializer Json() {return new JavaScriptSerializer {MaxJsonLength=12*1024*1024,RecursionLimit=100};}

    internal CodexPipe()
    {
        var exe=DesktopBridge.Executable();
        var start=new ProcessStartInfo(exe,"app-server --stdio"){
            WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            RedirectStandardError=true,RedirectStandardOutput=true,RedirectStandardInput=true,
            StandardOutputEncoding=new UTF8Encoding(false),StandardErrorEncoding=new UTF8Encoding(false),
            CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,UseShellExecute=false};
        start.EnvironmentVariables["CODEX_HOME"]=ClientFiles.Home;
        process=Process.Start(start);
        process.ErrorDataReceived+=(s,e)=>{};
        process.BeginErrorReadLine();
        Task.Factory.StartNew(Read,CancellationToken.None,TaskCreationOptions.LongRunning,TaskScheduler.Default);
    }

    internal async Task Connect(string owner)
    {
        var hello=await Call("initialize",new {clientInfo=new{name="mewrelay",title="MewRelay",version="1.1.1"},
            capabilities=new{experimentalApi=true}});
        if(!String.Equals(Path.GetFullPath(Wire.Get(hello,"codexHome")).TrimEnd('\\'),
            Path.GetFullPath(ClientFiles.Home).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(Ui.T("本机目录不一致","Codex home mismatch"));
        Send(new{method="initialized"});
        await Verify(owner);
    }
    internal async Task Verify(string owner)
    {
        var logged=await Call("account/read",new {refreshToken=false});
        if(owner==null || owner.Length!=64 || Wire.AccountScope(logged)!=owner || ChatData.Owner()!=owner)
            throw new InvalidOperationException(Ui.T("当前登录与 Codex 不一致，已停止","Account mismatch. Nothing submitted."));
    }
    void Read()
    {
        try
        {
            var json=Json();
            while(true)
            {
                var line=process.StandardOutput.ReadLine();
                if(line==null) break;
                if(line.Length==0 || line.Length>json.MaxJsonLength) continue;
                var obj=json.DeserializeObject(line);
                object id=Wire.Field(obj,"id");
                string method=Wire.Get(obj,"method");
                if(method!="")
                {
                    var handle=Event;
                    if(handle!=null) handle(method,Wire.Field(obj,"params"),id);
                    continue;
                }
                TaskCompletionSource<object> task;
                if(!(id is int) || !pending.TryRemove((int)id,out task)) continue;
                if(Wire.Field(obj,"error")!=null) task.TrySetException(new CodexRejected(Wire.Get(obj,"error","message")));
                else task.TrySetResult(Wire.Field(obj,"result"));
            }
        }
        catch {}
        finally
        {
            foreach(var p in pending) p.Value.TrySetException(new IOException());
            var end=End;
            if(end!=null) end();
        }
    }
    void Send(object value)
    {
        // Prompt text never appears in command line arguments or a shell.
        var bytes=Encoding.UTF8.GetBytes(Json().Serialize(value)+"\n");
        lock(writer)
        {
            if(closed!=0) throw new IOException();
            var stream=process.StandardInput.BaseStream;
            stream.Write(bytes,0,bytes.Length);
            stream.Flush();
        }
    }
    internal Task Reply(object id,object result)
    {
        return Task.Run(()=>Send(new{id=id,result=result}));
    }
    internal async Task<object> Call(string method,object args)
    {
        var id=Interlocked.Increment(ref sequence);
        var waiter=new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending[id]=waiter;
        try
        {
            Send(new {id=id,method=method,@params=args});
            if(await Task.WhenAny(waiter.Task,Task.Delay(18000))!=waiter.Task) throw new TimeoutException();
            return await waiter.Task;
        }
        finally {pending.TryRemove(id,out waiter);}
    }
    public void Dispose()
    {
        if(Interlocked.Exchange(ref closed,1)!=0) return;
        try{lock(writer) process.StandardInput.Close();}catch{}
        Task.Run(()=>
        {
            try{if(!process.WaitForExit(9000) && !process.HasExited) process.Kill();}catch{}
            finally{process.Dispose();}
        });
    }
}
