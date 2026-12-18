using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

static partial class Suite
{
    static void AutoLinks()
    {
        using(var p=new Profile())
        {
            string owner=ChatData.Owner();
            var all=Catalog.List(true,owner);
            var empty=new SidebarHint();
            var local=SidebarHint.Parse("codex://threads/"+p.Id);
            var cloud=SidebarHint.Parse("https://chatgpt.com/c/"+p.Id);
            var shared=SidebarHint.Parse(ExampleWorkspace);
            Expect(local.Kind==SidebarKind.Local && local.Id==p.Id,"typed local");
            Expect(cloud.Kind==SidebarKind.Cloud && cloud.Link==null,"private URL identifies cloud only");
            Expect(shared.Kind==SidebarKind.Shared && shared.Link.Workspace,"existing workspace link");
            foreach(string prefix in new[]{"chatgpt-conversation://","chatgpt://c/","sidebar-chatgpt-conversation-",
                "https://chat.openai.com/c/","chatgpt-conversation:"})
            {
                var hint=SidebarHint.Parse(prefix+p.Id);
                Expect(hint.Kind==SidebarKind.Cloud && hint.Id==p.Id,"cloud hint "+prefix);
                Equal(SidebarRow.Identity(prefix+p.Id),"");
            }
            foreach(string prefix in new[]{"","thread-","sidebar-thread:","conversation_","thread-item-"})
                Equal(SidebarRow.Identity(prefix+p.Id),p.Id);
            foreach(string bad in new[]{null,"","codex://threads/"+Guid.Empty,"https://chatgpt.com/c/"+p.Id+"?download=1",
                "http://chatgpt.com/c/"+p.Id,"https://chatgpt.com.example/c/"+p.Id,"https://me@chatgpt.com/c/"+p.Id,
                "https://chatgpt.com/share/../c/"+p.Id,"thread-"+p.Id+"-name","abc"+ExampleShare,new string('a',257)})
            {
                var hint=SidebarHint.Parse(bad);
                Expect(hint.Kind==SidebarKind.Unknown && hint.Id=="" && hint.Link==null,"invalid metadata");
            }
            Expect(SidebarHint.Combine(local,cloud).Kind==SidebarKind.Conflict,"same ID, conflicting namespaces");
            Expect(SidebarHint.Combine(local,shared).Kind==SidebarKind.Conflict,"local vs shared");
            Expect(SidebarHint.Combine(shared,SidebarHint.Parse(ExampleShare)).Kind==SidebarKind.Conflict,"two shares");
            Expect(SidebarHint.Combine(NeutralId(p.Id),NeutralId(p.OtherId)).Kind==SidebarKind.Conflict,"different IDs");
            Expect(SidebarHint.Combine(cloud,NeutralId(p.Id)).Kind==SidebarKind.Cloud,"cloud metadata retained");
            Expect(SidebarHint.Combine(NeutralId(p.Id),local).Kind==SidebarKind.Local,"local corroborated");
            var data=new DataObject();
            data.SetData(DataFormats.UnicodeText,false,ExampleShare);
            Equal(SidebarHint.FromDrop(data).Link.Address,ExampleShare);
            data.SetData(DataFormats.UnicodeText,false,"chat-"+p.Id);
            Equal(SidebarHint.FromDrop(data).Id,"");
            data.SetData(DataFormats.UnicodeText,false,"chatgpt-conversation://"+p.Id);
            Expect(SidebarHint.FromDrop(data).Kind==SidebarKind.Cloud,"cloud drag payload");
            Expect(SidebarHint.FromDrop(null).Kind==SidebarKind.Unknown,"drag without data");
            Expect(Relay.DropEffect(DragDropEffects.Copy|DragDropEffects.Move)==DragDropEffects.Copy,"copy preferred");
            Expect(Relay.DropEffect(DragDropEffects.Link)==DragDropEffects.Link,"OLE link allowed");
            Expect(Relay.DropEffect(DragDropEffects.Move)==DragDropEffects.None,"no move request");
            Expect(SidebarDecision.Decide(cloud,Profile.Example,true,all,true,false).Route==LinkRoute.Cloud,"cloud beats matching title");
            Expect(SidebarDecision.Decide(local,"Changed",false,all,false,true).Row.Id==p.Id,"local ID beats stale cache");
            Expect(SidebarDecision.Decide(empty,Profile.Example,true,all,false,false).Row.Id==p.Id,"unique reliable name");
            Expect(SidebarDecision.Decide(empty,Profile.Example,false,all,false,false).Route==LinkRoute.Pick,"uncertain OCR");
            Expect(SidebarDecision.Decide(empty,"Equal names",true,all,true,false).Candidates.Count==2,"duplicates preserved");
            Expect(SidebarDecision.Decide(empty,"Equal names",true,all,true,false).Route==LinkRoute.Pick,"don't guess latest");
            Expect(SidebarDecision.Decide(empty,"Unindexed",true,all,true,false).Route==LinkRoute.Unverified,"no title match");
            Expect(SidebarDecision.Decide(empty,"Demo cloud",true,all,true,true).Route==LinkRoute.Cloud,"cached cloud");
            var both=SidebarDecision.Decide(empty,Profile.Example,true,all,true,true);
            Expect(both.Route==LinkRoute.Unverified && both.Candidates.Single().Id==p.Id,"cloud/local collision keeps choice");
            Expect(SidebarDecision.Decide(NeutralId(p.OtherId),"",false,all,false,false).Route==LinkRoute.Denied,"no implicit access");
            Expect(SidebarDecision.Decide(NeutralId(p.OtherId),"",false,all,true,false).Row.Local,"opted-in other workspace");
            Expect(SidebarDecision.Decide(shared,"",false,all,false,false).Link==shared.Link,"existing URL unchanged");
            Expect(SidebarDecision.Decide(NeutralId(Guid.NewGuid().ToString("D")),Profile.Example,true,all,true,false).Row==null,
                "unknown ID blocks name fallback");

            p.Execute(ClientFiles.Owner,"INSERT INTO settings VALUES('electron-owner-atoms:"+owner+
                "','chatgpt-search-results-v2',"+
                @"'{""a"":{""item"":{""source_type"":""conversation"",""title"":""Demo cloud"",""payload"":{""kind"":""conversation"",""is_archived"":false}}},
                ""b"":{""item"":{""source_type"":""conversation"",""title"":""Archived"",""payload"":{""kind"":""conversation"",""is_archived"":true}}},
                ""c"":{""item"":{""source_type"":""thread"",""title"":""Thread"",""payload"":{""kind"":""conversation""}}}}')");
            Expect(CloudTitles.Contains(owner," Demo cloud "),"account-scoped title cache");
            Expect(!CloudTitles.Contains(owner,"Archived") && !CloudTitles.Contains(owner,"Thread"),"skip archived and thread hits");
            Expect(!CloudTitles.Contains(owner,"Demo") && !CloudTitles.Contains(owner,"Demo cloud' OR 1=1 --"),"strict match only");
            p.Execute(ClientFiles.Owner,"UPDATE settings SET value='null' WHERE scope='global'");
            Expect(!CloudTitles.Contains(owner,"Demo cloud"),"previous account blocked");
        }

        var gate=new ShareCapture();
        gate.Arm(0,0);
        Expect(gate.Changed(20,1,()=>true,()=>ExampleShare)==null && gate.Armed,"no stale value after unknown baseline");
        Expect(gate.Changed(21,2,()=>true,()=>ExampleShare)!=null,"next value after baseline");
        gate.Arm(21,0);
        Func<string> locked=()=>{throw new IOException();};
        for(int i=0;i<3;i++) gate.Changed(22,100+i,()=>true,locked);
        gate.Changed(23,120,()=>true,locked);
        Expect(gate.Changed(23,130,()=>true,()=>ExampleShare)!=null,"lock retry budget per sequence");
        gate.Arm(24,170);
        for(int i=0;i<4;i++) gate.Changed(25,180+i,()=>true,locked);
        Expect(gate.Changed(25,190,()=>true,()=>ExampleShare)==null && gate.Armed,"bounded lock retries");
        Expect(gate.Changed(26,200,()=>true,()=>ExampleWorkspace).Workspace,"new sequence after lock");
    }

    static SidebarHint NeutralId(string id) { return SidebarHint.Parse(id); }
}

partial class Relay
{
    // Drive the actual state transitions on the test form. All clipboard
    // sequences, titles, handles, identities and links are synthetic.
    async Task CheckAuto(Profile p)
    {
        var first=ChatData.Owner();
        var local=new DragSource{Owner=first,ExactId=p.Id,Title="Example",Reliable=true};
        var cloud=new DragSource{Owner=first,Title="Cloud",Reliable=true,
            Hint=SidebarHint.Parse("chatgpt-conversation://"+p.Id)};
        var none=new DragSource{Owner=first,Title="No match"};
        host=new IntPtr(123);
        try
        {
            link=false;
            Require(MainLink,"prior Markdown preference displaced primary auto link");
            primaryAuto=false;
            Require(!MainLink,"primary opt-out");
            primaryAuto=true;
            SidebarDrop(Task.FromResult(local),ShareKind.Link,null);
            await AwaitIdle();
            Require(payload=="codex://threads/"+p.Id && waiting==null,"local path started a receiver");
            SidebarDrop(Task.FromResult(cloud),ShareKind.Link,null);
            await AwaitIdle();
            Require(payload=="" && loaded==null && shared==null && waiting!=null && waiting.Identified &&
                !waiting.Capture.Armed && waiting.Passive,"cloud must wait for an explicit selection");
            Require(WaitClick(new Point(210,16)) && waiting.Capture.Armed && waiting.Seconds==60,
                "only explicit fallback arms the listener");
            var state=waiting;
            for(int i=0;i<150;i++) OnMouseMove(new MouseEventArgs(MouseButtons.None,0,2*i,i,0));
            Require(state==waiting && state.Capture.Armed,"pointer movement cancelled wait");
            var now=session.ElapsedMilliseconds;
            Require(state.Capture.Changed(1,now,()=>true,()=>Suite.ExampleShare)==null,"prior share reused");
            Require(state.Capture.Changed(2,now,()=>false,()=>Suite.ExampleShare)==null,"foreign copy");
            CompleteAutomaticShare(state,SharedLink.Parse(Suite.ExampleShare),new IntPtr(124));
            Require(state.Capture.Armed && payload=="","wrong target");
            var value=state.Capture.Changed(3,now,()=>true,()=>Suite.ExampleWorkspace);
            CompleteAutomaticShare(state,value,host);
            for(int i=0;waiting!=null && i<100;i++) await Task.Delay(10);
            Require(waiting==null && shared!=null && shared.Workspace && payload==Suite.ExampleWorkspace &&
                rowTitle==shared.Label && !state.Capture.Armed,"workspace handoff");
            p.SetWorkspace("guest");
            Require(payload==Suite.ExampleWorkspace,"staged URL lost across switch");
            p.SetWorkspace("local");
            SidebarDrop(Task.FromResult(none),ShareKind.Link,null);
            await AwaitIdle();
            Require(waiting!=null && !waiting.Identified && payload=="","unverified fallback");
            waiting.Capture.Arm(1,session.ElapsedMilliseconds-61000);
            waiting.Seconds=waiting.Capture.Remaining(session.ElapsedMilliseconds);
            Require(waiting.Seconds==0 && WaitClick(new Point(70,50)) && waiting.Capture.Armed,"inline retry");
            var expired=waiting;
            Require(WaitClick(new Point(268,20)) && waiting==null && !expired.Capture.Armed,"close receiver");
            CompleteAutomaticShare(expired,value,host);
            Require(payload=="","late share after cancellation");
            SidebarDrop(Task.FromResult(cloud),ShareKind.Markdown,null);
            await AwaitIdle();
            Require(waiting!=null && waiting.Passive && !waiting.Capture.Armed && payload=="","cloud Markdown uses the private selection pad");
            SidebarDrop(Task.FromResult(none),ShareKind.Link,SidebarHint.Parse(Suite.ExampleShare));
            await AwaitIdle();
            Require(waiting==null && payload==Suite.ExampleShare && shared!=null,"existing share needs no timer");
            SidebarDrop(Task.FromResult(local),ShareKind.Link,SidebarHint.Parse("codex://threads/"+p.OtherId));
            await AwaitIdle();
            Require(payload=="" && waiting==null,"conflicting release IDs accepted");
            var uncertain=new DragSource{Owner=first,Title="Equal names",Reliable=false};
            SidebarDrop(Task.FromResult(uncertain),ShareKind.Link,null);
            await AwaitIdle();
            Require(waiting!=null && !waiting.Identified && waiting.Candidates.Count==2 &&
                !waiting.Capture.Armed && waiting.Passive && payload=="","partial name must not start clipboard");
            uncertain.Reliable=true;
            SidebarDrop(Task.FromResult(uncertain),ShareKind.Link,null);
            await AwaitIdle();
            Require(waiting==null && choices!=null && choices.Count==2,"duplicate local names did not ask");
            Preferences.Privacy=true;
            SidebarDrop(Task.FromResult(cloud),ShareKind.Link,null);
            await AwaitIdle();
            Require(payload=="" && waiting==null,"privacy mode auto receiver");
            Preferences.Privacy=false;
            SidebarDrop(Task.FromResult(cloud),ShareKind.Link,null);
            await AwaitIdle();
            RestartWait();
            var stale=waiting;
            CompleteAutomaticShare(stale,value,host);
            SidebarDrop(Task.FromResult(local),ShareKind.Link,null);
            await AwaitIdle();
            Require(!stale.Capture.Armed && payload=="codex://threads/"+p.Id,"late cloud overwrote local");
            SidebarDrop(Task.FromResult(cloud),ShareKind.Link,null);
            await AwaitIdle();
            p.SetWorkspace("guest");
            CheckOwner(waiting);
            for(int i=0;waiting!=null && i<100;i++) await Task.Delay(10);
            Require(waiting==null && payload=="","account switch kept pending request");
        }
        finally
        {
            Preferences.Privacy=false;
            p.SetWorkspace("local");
            host=IntPtr.Zero;
            Reset();
        }
    }
}
