using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

// Optional local observer. No port scanning, auto-launching servers, auth files,
// resume/start calls, turns or approval responses. Only echo IDs supplied by
// this server. The UI joins them to conversations already allowed locally.
static class ServerPulse
{
    internal sealed class Snapshot
    {
        public string Waiting="";
        public string[] Operations=new string[0];
        public string State="";
    }
    sealed class Runtime
    {
        public string State="",Waiting="";
        public readonly Dictionary<string,string> Ops=new Dictionary<string,string>();
        public DateTime At;
    }
    static readonly object gate=new object();
    static readonly Dictionary<string,Runtime> states=new Dictionary<string,Runtime>(StringComparer.OrdinalIgnoreCase);
    static CancellationTokenSource stop;
    public static volatile int Port;
    public static volatile bool Online;

    public static Snapshot Peek(string id)
    {
        lock(gate)
        {
            Runtime state;
            if(String.IsNullOrEmpty(id) || !states.TryGetValue(id,out state) ||
              (DateTime.UtcNow-state.At).TotalSeconds>12) return null;
            return new Snapshot{ Waiting=state.Waiting, State=state.State, Operations=state.Ops.Values.ToArray() };
        }
    }

    internal static void Reset()
    {
        lock(gate) states.Clear();
    }

    internal static string[] Apply(string json)
    {
        // Extract only status fields, never deserialize arbitrary CLR types.
        using(var db=new TipStore(ClientFiles.History))
        {
            var fields=db.Query(@"SELECT json_extract(?1,'$.method'),json_extract(?1,'$.id'),
                coalesce(json_extract(?1,'$.params.threadId'),json_extract(?1,'$.result.thread.id')),
                coalesce(json_extract(?1,'$.params.status.type'),json_extract(?1,'$.result.thread.status.type')),
                coalesce(json_extract(?1,'$.params.status.activeFlags'),json_extract(?1,'$.result.thread.status.activeFlags')),
                json_extract(?1,'$.params.item.id'),json_extract(?1,'$.params.item.type'),
                substr(json_extract(?1,'$.params.item.command'),1,1024),substr(json_extract(?1,'$.params.item.changes[0].path'),1,512)
                WHERE json_valid(?1)",json);
            if(fields.Count==0) return new string[0];
            string[] f=fields[0];
            if(f[0]=="" && f[1]=="2")
                return db.Query("SELECT value FROM json_each(?1,'$.result.data') WHERE type='text' LIMIT 128",json)
                    .Select(x=>x[0]).Where(IsId).Distinct().ToArray();
            if(!IsId(f[2])) return new string[0];
            lock(gate)
            {
                if(f[0]=="thread/closed" || f[0]=="turn/completed" || f[3]=="notLoaded")
                {
                    states.Remove(f[2]); return new string[0];
                }
                if(f[0]!="thread/status/changed" && f[0]!="item/started" && f[0]!="item/completed" &&
                    f[0]!="turn/started" && !(f[0]=="" && f[3]!="")) return new string[0];
                Runtime state;
                if(!states.TryGetValue(f[2],out state))
                {
                    if(states.Count>=512) states.Clear();
                    states[f[2]]=state=new Runtime();
                }
                state.At=DateTime.UtcNow;
                if(f[3]!="")
                {
                    state.State=f[3];
                    state.Waiting=f[4].Contains("waitingOnApproval")?Ui.T("权限确认","Permission"):
                        f[4].Contains("waitingOnUserInput")?Ui.T("等你回复","Your turn"):"";
                    if(f[3]!="active") state.Ops.Clear();
                }
                if(f[0]=="turn/started") { state.State="active";state.Ops.Clear();state.Waiting=""; }
                if(f[0]=="item/completed") state.Ops.Remove(f[5]);
                if(f[0]=="item/started" && f[5]!="" && state.Ops.Count<48)
                {
                    state.State="active";
                    var leaf=ActivityFeed.Leaf(f[8]);
                    switch(f[6])
                    {
                        case "commandExecution":state.Ops[f[5]]=ActivityFeed.Command(f[7]);break;
                        case "fileChange":state.Ops[f[5]]=Ui.T("编辑 ","Edit ")+leaf;break;
                        case "webSearch":state.Ops[f[5]]=Ui.T("搜索网页","Search the web");break;
                        case "mcpToolCall":state.Ops[f[5]]=Ui.T("调用工具","Use tool");break;
                    }
                }
            }
        }
        return new string[0];
    }
    static bool IsId(string s)
    {
        Guid id;
        return Guid.TryParseExact(s,"D",out id) && id!=Guid.Empty;
    }

    public static void Configure(int port)
    {
        if(stop!=null) { stop.Cancel(); stop=null; }
        Port=port>=1024 && port<=65535 ? port : 0;
        Online=false;
        Reset();
        if(Port==0) return;
        stop=new CancellationTokenSource();
        var cancel=stop.Token;
        Task.Run(()=>Listen(port,cancel));
    }

    static async Task Send(ClientWebSocket socket,string s,CancellationToken cancel)
    {
        await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(s)),WebSocketMessageType.Text,true,cancel);
    }

    static async Task<string> Frame(ClientWebSocket socket,CancellationToken cancel)
    {
        var buffer=new byte[16384];
        using(var data=new MemoryStream())
        {
            while(data.Length<1024*1024)
            {
                var r=await socket.ReceiveAsync(new ArraySegment<byte>(buffer),cancel);
                if(r.MessageType!=WebSocketMessageType.Text) throw new IOException();
                data.Write(buffer,0,r.Count);
                if(r.EndOfMessage) return Encoding.UTF8.GetString(data.ToArray());
            }
        }
        throw new IOException("Frame size");
    }

    static async Task Listen(int port,CancellationToken cancel)
    {
        int delay=2;
        while(!cancel.IsCancellationRequested)
        {
            try
            {
                using(var ws=new ClientWebSocket())
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel))
                {
                    ws.Options.Proxy=new WebProxy();
                    timeout.CancelAfter(6500);
                    await ws.ConnectAsync(new Uri("ws://127.0.0.1:"+port+"/"),timeout.Token);
                    await Send(ws,@"{""id"":1,""method"":""initialize"",""params"":{""clientInfo"":{""name"":""chatrelay"",""title"":""ChatRelay"",""version"":""0.4.0""}}}",timeout.Token);
                    var init=await Frame(ws,timeout.Token);
                    using(var db=new TipStore(ClientFiles.History))
                        if(db.Query("SELECT 1 WHERE json_valid(?1) AND json_extract(?1,'$.id')=1 AND json_type(?1,'$.result')='object'",init).Count==0)
                            throw new IOException();
                    timeout.CancelAfter(Timeout.Infinite);
                    await Send(ws,@"{""method"":""initialized""}",cancel);
                    cancel.ThrowIfCancellationRequested();
                    Online=true;
                    delay=2;
                    int id=3;
                    var timer=Task.Delay(0,cancel);
                    var input=Frame(ws,cancel);
                    while(!cancel.IsCancellationRequested)
                    {
                        await Task.WhenAny(timer,input);
                        if(timer.IsCompleted)
                        {
                            await Send(ws,@"{""id"":2,""method"":""thread/loaded/list"",""params"":{""limit"":128}}",cancel);
                            timer=Task.Delay(3500,cancel);
                        }
                        if(input.IsCompleted)
                        {
                            string message=await input;
                            cancel.ThrowIfCancellationRequested();
                            foreach(var thread in Apply(message))
                                await Send(ws,"{\"id\":"+(id++)+",\"method\":\"thread/read\",\"params\":{\"threadId\":\""+
                                    thread+"\",\"includeTurns\":false}}",cancel);
                            input=Frame(ws,cancel);
                        }
                    }
                }
            }
            catch(Exception) { /* Local history continues without this optional connection. */ }
            if(cancel.IsCancellationRequested) break;
            Online=false;
            Reset();
            try { await Task.Delay(delay*1000,cancel); } catch(OperationCanceledException) { break; }
            delay=Math.Min(45,delay*2);
        }
    }
}
