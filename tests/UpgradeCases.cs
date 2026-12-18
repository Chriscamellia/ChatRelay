using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading;
using System.IO;

static partial class Suite
{
    static void UpgradeChecks()
    {
        Locale.Code="zh-TW";
        Equal(Ui.T("链接","Link"),"鏈接");
        Locale.Code="ja";
        Equal(Ui.T("任务","Tasks"),"タスク");
        Locale.Code="ko";
        Equal(Ui.T("设置","Quiet hours and activity"),"방해 금지 및 활동");
        Expect(Locale.Labels.Count>=327 && Locale.Labels.All(x=>x.Value.All(v=>v.Length>0)),"language coverage");
        foreach(string key in new[]{
            "Click the tray icon for controls. Right-click to search, check tasks or toggle alerts.",
            "2   Drop selected cloud text, or select it in the source window and click Selected text. Link · 60s is an optional share-link receiver.",
            "3   Stage Markdown before switching accounts, or switch first and search allowed local history. Combine items on the shelf. Check the destination draft.",
            "Links do not grant access. Share only authorized material. Drags create drafts. Send in a preview submits to Codex."
        }) Expect(Locale.Labels.ContainsKey(key),"tray and transfer hints translated");
        Locale.Code="en";
        Ui.English=true;
        Expect(!Relay.ContainsDrop(null,"expected"),"unreadable composer keeps transfer");
        Expect(Relay.ContainsDrop("draft: alpha\nbeta","alpha\r\nbeta"),"composer normalizes newlines");
        Expect(!Relay.ContainsDrop("wrong","right"),"different composer text");
        SharedLinks();
        AutoLinks();
        ReleaseCases();
        DeskChecks();
        using(var p=new Profile()) Handoffs(p);
        using(var p=new Profile()) Pages(p);
        using(var p=new Profile()) Alerts(p);
        using(var p=new Profile()) ConcurrentActivity(p);
        using(var p=new Profile()) PrivacyChecks(p);
        using(var p=new Profile()) Events(p);
        using(var p=new Profile()) LoadChecks(p);
    }

    static void Handoffs(Profile p)
    {
        var owner=ChatData.Owner();
        var mine=Catalog.List(false,owner);
        var all=Catalog.List(true,owner);
        var a=mine.Single(x=>x.Id==p.Id);
        var b=all.Single(x=>x.Id==p.OtherId);
        Expect(!mine.Any(x=>x.Id==p.OtherId) && b.Local,"local access opt-in");
        Equal(Handoff.Create(a,ShareKind.Link,false),"codex://threads/"+p.Id);
        Expect(!Catalog.Valid(b,false),"other workspace cannot be transferred implicitly");
        var text=Handoff.Create(a,ShareKind.Markdown,false);
        Expect(text.Contains("question 1") && text.Contains("question 11"),"full local transcript");
        Expect(!text.Contains("NO_DISPLAY") && !text.Contains("NEVER_SHOW"),"exclude command output and patch");
        var last=Handoff.Create(a,ShareKind.Last,false);
        Expect(!last.Contains("question 10") && last.Contains("question 11"),"one turn");
        var five=Handoff.Create(a,ShareKind.Five,false);
        Expect(!five.Contains("question 6") && five.Contains("question 7") && five.Contains("question 11"),"five turns");
        var files=Handoff.Create(a,ShareKind.Files,false);
        Expect(files.Contains("Panel.cs") && !files.Contains("project/"),"only file names");
        p.Item("agentMessage",45,@"{""text"":""- [ ] follow up""}",p.Now);
        string brief=Handoff.Create(a,ShareKind.Handoff,false);
        Expect(brief.Contains("follow up") && brief.Contains("Panel.cs") && brief.Contains("In progress"),"task brief");
        Expect(!Handoff.Corroborates(a,"arbitrary text"),"unrelated clipboard rejected");
        var repeated=new Relay.RecentReceipt();
        Expect(repeated.Accept("old","C++","a") && !repeated.Accept("old","C#","b"),"punctuation in titles");
        Expect(!repeated.Accept("old","C++","b"),"same title different row");
        Expect(!Relay.IsDeepLink("codex://settings") && !Relay.IsDeepLink("https://chatgpt.com/settings"),"settings are not chats");
        Expect(!Relay.IsDeepLink("codex://threads/new") && !Relay.IsDeepLink("codex://threads/"+Guid.Empty),"no new chat as existing");
        Expect(!Relay.IsDeepLink("codex://threads/"+Guid.NewGuid()+"/foo"),"no unrelated routes");
        Equal(SidebarRow.Identity("thread-"+p.Id),p.Id);
        Equal(SidebarRow.Identity("not-a-thread-"+p.Id),"");
        Equal(Catalog.Match(all,"C++",null).Single().Id,"cpp");
        Expect(Catalog.Match(all,"Equal names",null).Count==2,"duplicate title needs selection");
        Expect(Catalog.Match(all,"Review dashboard",null).Count==2,"clipped title is not an exact match");
        p.Execute(Profile.Index,"UPDATE threads SET name='"+Profile.Example+"' WHERE id='"+p.OtherId+"'");
        Expect(ChatData.WrongThread(Profile.Example,"codex://threads/"+p.OtherId),"same title across logins, wrong ID");
        Expect(!ChatData.WrongThread(Profile.Example,"codex://threads/"+p.Id),"verified self ID");
        Equal(ChatData.Hover(Profile.Example,true,false,true,p.Id).ChatId,p.Id);
        Equal(ChatData.Hover(Profile.Example,true,false,true,p.OtherId).ChatId,p.OtherId);
        Expect(ChatData.Hover(Profile.Example,false,false,true,p.OtherId)==null,"exact ID obeys local opt-in");
        for(int i=0;i<4;i++) Expect(Relay.DropKind(20+i*70,119,true)==(ShareKind)(i+2),"extra drop zone "+i);
        Expect(Relay.DropKind(70,65,true)==ShareKind.Link && Relay.DropKind(240,65,true)==ShareKind.Markdown,"default drop zones");
        Expect(Relay.DropKind(70,65,false)==ShareKind.Markdown && Relay.DropKind(240,65,false)==ShareKind.Link,"reversed drop zones");
        Expect(Relay.Inserted("ab","ahello\nb","hello\r\n"),"confirmed insertion");
        Expect(!Relay.Inserted("ab","ab","b") && !Relay.Inserted("a","ba","c"),"unchanged or unexpected input");
        Expect(!Relay.Inserted(null,"abc","abc") && !Relay.Inserted("b",null,"b"),"readback unavailable");
        Expect(Catalog.Search(mine,"panel.CS",CancellationToken.None).Single().Id==p.Id,"file search");
        Expect(Catalog.Search(mine,"Question 11",CancellationToken.None).Single().Id==p.Id,"case insensitive text search");
        Expect(!Catalog.Search(mine,"NEVER_SHOW",CancellationToken.None).Any(),"tool output excluded from search");
        p.SetWorkspace("guest");
        Expect(!Catalog.Valid(a,true),"do not re-read old account after switch");
        Expect(!Catalog.List(true,owner).Any(),"old search invalid after switch");
        Expect(text.Contains("Example question 11"),"explicitly staged text survives a login change");
        var other=Catalog.List(false,ChatData.Owner()).Single(r=>r.Id==p.OtherId);
        var second=Handoff.Create(other,ShareKind.Markdown,false);
        Expect(!second.Contains("question 11") && second.Contains("question 1"),"second local source independent from first");
    }

    static void Pages(Profile p)
    {
        p.Execute(Profile.History,"UPDATE thread_items SET item_json='{\"content\":[{\"type\":\"image\"},{\"type\":\"text\",\"text\":\"<button> HTML\"},{\"type\":\"text\",\"text\":\"more\"}]}' WHERE item_id='msg11'");
        var view=ChatData.Hover(Profile.Example,false,false,true);
        var message=view.History.Turns.Last().Items.First().Text;
        Expect(message.Contains("<button>") && message.Contains("more"),"image and multipart HTML");
        p.Item("agentMessage",42,"{\"text\":\"Round alpha\"}",p.Now);
        var old=MiniHistory.Read(view,view.History,false);
        p.Execute(Profile.History,"UPDATE thread_items SET item_json='{\"text\":\"Round omega\"}' WHERE item_id='item42'");
        var updated=MiniHistory.Read(view,old,false);
        Expect(updated.Turns.Last().Items.Any(x=>x.Text=="Round omega"),"same-length edits refresh");
        p.Execute(Profile.History,"UPDATE thread_turns SET status='interrupted' WHERE thread_id='"+p.Id+"' AND rollout_ordinal>=4;DELETE FROM thread_items WHERE thread_id='"+p.Id+"' AND rollout_ordinal>=4;");
        view=ChatData.Hover(Profile.Example,false,false,true);
        Expect(view.History.Turns.Count==3 && !view.History.More,"skip eight invisible turns");
        Equal(ChatData.Hover("Review dashboard navigation",false,false,true).Source,"Chat summary");
    }

    static void Alerts(Profile p)
    {
        p.Item("agentMessage",35,@"{""questions"":[{""title"":""Which option?""},{""title"":""Anything else?""}],""delivery"":""async""}",p.Now-65000);
        var owner=ChatData.Owner();
        var q=ChatData.NewQuestions(p.Now-1000).Single();
        Expect(q.Text.Contains("Which") && q.Text.Contains("Anything"),"aggregate still-open questions after restart");
        p.Execute(Profile.Index,"UPDATE threads SET name=NULL WHERE id='"+p.Id+"'");
        Expect(ChatData.NewQuestions(0).Count==1,"unnamed question");
        p.Execute(Profile.Index,"UPDATE threads SET name=title,thread_source='chatgpt_handoff' WHERE id='"+p.Id+"'");
        Expect(ChatData.NewQuestions(0).Count==1,"handoff question");
        p.Execute(Profile.Index,"WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<22) INSERT INTO threads(id,name,creator_user_id,creator_account_id,updated_at,archived,source,thread_source) SELECT 'extra'||i,'Task '||i,'user','local',1000+i,0,'vscode','user' FROM n");
        var tasks=TaskIndex.Read(owner,false,false);
        Expect(tasks[0].Category=="waiting" && tasks[0].Row.Id==p.Id,"waiting chat beyond latest 18");
        Expect(tasks.All(t=>t.Row.Id!=p.OtherId),"task center limited to active account");
        var book=new AttentionBook();
        var batch=Enumerable.Range(1,6).Select(n=>new TaskEntry{ Row=new ChatRef{Id=n.ToString(),Owner=owner,Turn="q",State="inProgress",Title="Chat"},
            Pending=new BubbleInfo{Key="Q"+n,OwnerKey=owner,ChatId=n.ToString(),Text="test"} }).ToList();
        book.Reconcile(owner,batch,true);
        Expect(book.Count==6 && book.Waiting==6,"no four-message eviction");
        var first=book.Next();book.MarkShown(first.Key);
        book.Reconcile(owner,batch,true);
        Expect(book.Waiting==5 && book.Count==6 && book.Next().Key!=first.Key,"deduplicate after presentation");
        batch[2].Pending=null;batch[2].Row.State="failed";
        book.Reconcile(owner,batch,true);
        Expect(book.Count==6 && book.History.Any(x=>x.State=="Failed"),"resolved question replaced by failure");
        book.ClearFinished();
        Expect(book.Count==5,"clear finished leaves waiting items");
        book.Reconcile("different",new List<TaskEntry>(),true);
        Expect(book.Count==0,"queue clears on switch");
        Expect(AttentionBook.Quiet(23,22,8) && AttentionBook.Quiet(7,22,8) && !AttentionBook.Quiet(8,22,8),"overnight quiet interval");
        Expect(!AttentionBook.Quiet(3,-1,-1) && !AttentionBook.Quiet(5,0,0),"quiet hours off");
        string state;
        Expect(TipVision.FindRequest(new[]{"Input required","Which layout?"},out state)!="" && state=="Your turn","input required");
        Expect(TipVision.FindRequest(new[]{"等待你确认","现在可以吗？"},out state)!="" && state=="Permission","Chinese approval");
        Equal(TipVision.FindRequest(new[]{"Instructions: click Allow once to continue"},out state),"");
        p.Item("userMessage",36,@"{""content"":[{""type"":""text"",""text"":""OK""}]}",p.Now);
        Expect(ChatData.NewQuestions(0).Count==0,"answer clears prompt");
    }

    static void ConcurrentActivity(Profile p)
    {
        using(var db=new TipStore(ClientFiles.History))
        {
            Func<string,List<ActivityFeed.Step>> read=raw=>{
                var bytes=Encoding.UTF8.GetBytes(raw);
                return ActivityFeed.OpenCalls(db,bytes,bytes.Length,false,p.Now-300000,p.Now);
            };
            var at=DateTimeOffset.FromUnixTimeMilliseconds(p.Now-2000).UtcDateTime.ToString("o");
            var a="{\"type\":\"response_item\",\"timestamp\":\""+at+"\",\"payload\":{\"type\":\"function_call\",\"name\":\"exec_command\",\"call_id\":\"A\",\"arguments\":\"{\\\"cmd\\\":\\\"npm test\\\"}\"}}\n";
            var b=a.Replace("\"A\"","\"B\"").Replace("npm test","npm run build");
            var end=b.Replace("function_call","function_call_output");
            Expect(read(a+b).Count==2,"two distinct live operations");
            Equal(read(a+b+end).Single().Label,"Run tests");
            Equal(read(a+b+end.Replace("\"B\"","\"A\"")).Single().Label,"Build");
            Expect(read(a+b+end.Trim()).Count==2,"partial log write ignored");
            Expect(read(a+b+end+end.Replace("\"B\"","\"A\"")).Count==0,"all calls finished");
        }
        p.Item("commandExecution",40,@"{""status"":""inProgress"",""command"":""npm run build""}",p.Now);
        p.Execute(Profile.History,"UPDATE thread_items SET completed_at_ms=NULL WHERE item_id='item40'");
        for(int i=41;i<47;i++) p.Item("webSearch",i,@"{""status"":""completed""}",p.Now);
        var info=ChatData.Hover(Profile.Example,false,false,true);
        Equal(info.History.Feed.Live.Label,"Build");
        Expect(info.History.Feed.Recent.Count==3,"only display three recent completions");
    }

    static void PrivacyChecks(Profile p)
    {
        foreach(var value in new[]{"password=example_marker","{\"password\":\"example_marker\"}",
            "password=\"foo example_marker\"","api-key: example_marker","Bearer example_marker",
            "{\"access_token\": \"example_marker\"}","client_secret='example_marker'","https://x.test/?u=example_marker",
            "-----BEGIN PRIVATE KEY-----\nexample_marker\n-----END PRIVATE KEY-----"})
            Expect(!BubbleInfo.Clean(value,500).Contains("example_marker"),"redact synthetic secret");
        p.Item("agentMessage",43,"{\"text\":\"{\\\"password\\\":\\\"example_marker\\\"}\"}",p.Now);
        var r=Catalog.List(false,ChatData.Owner()).Single(x=>x.Id==p.Id);
        Expect(!Handoff.Create(r,ShareKind.Markdown,false).Contains("example_marker"),"redact export");
        Expect(!ChatData.Hover(Profile.Example,false,false,true).History.Turns.Last().Items.Any(x=>x.Text.Contains("example_marker")),"redact preview");
        Equal(Transcript.Visible("<environment_context>do not show</environment_context>"),"");
        Equal(Transcript.Visible("Draft\n<environment_context>\nprivate\n</environment_context>"),"Draft");
        Equal(Transcript.Visible("Draft\n# AGENTS.md instructions\nprivate"),"Draft");
        Equal(Transcript.Visible("Draft\n<image name='name'>\ndata\n</image>"),"Draft");
        var cells=TipCard.Cells("| a\\|b | "+(char)96+"a | b"+(char)96+" | c |");
        Expect(cells.SequenceEqual(new[]{"a|b","a | b","c"}),"escaped Markdown table cells");
        string diagnostic=Diagnostics.Report();
        Expect(!diagnostic.Contains(p.Root) && !diagnostic.Contains(p.Id) && !diagnostic.Contains(Profile.Example) &&
            !diagnostic.Contains("example_marker"),"diagnostics content allowlist");
        Expect(ReleaseCheck.ReleaseTag("https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v0.5.0").ToString()=="0.5.0","official update target");
        Expect(ReleaseCheck.ReleaseTag("https://evil.test/Chriscamellia/MewRelay-for-Codex/releases/tag/v3.2.1")==null,"foreign update rejected");
    }

    static void Events(Profile p)
    {
        ServerPulse.Reset();
        var ids=ServerPulse.Apply("{\"id\":2,\"result\":{\"data\":[\""+p.Id+"\",\"not-an-id\"]}}");
        Equal(ids.Single(),p.Id);
        var head="{\"method\":\"thread/status/changed\",\"params\":{\"threadId\":\""+p.Id+"\",";
        ServerPulse.Apply(head+"\"status\":{\"type\":\"active\",\"activeFlags\":[\"waitingOnApproval\"]}}}");
        Equal(ServerPulse.Peek(p.Id).Waiting,"Permission");
        Equal(TaskIndex.Read(ChatData.Owner(),false,true).First().Category,"waiting");
        ServerPulse.Apply(head.Replace("thread/status/changed","item/started")+"\"item\":{\"id\":\"a\",\"type\":\"commandExecution\",\"command\":\"npm test --secret NO_DISPLAY\"}}}");
        Equal(ServerPulse.Peek(p.Id).Operations.Single(),"Run tests");
        ServerPulse.Apply(head.Replace("thread/status/changed","item/completed")+"\"item\":{\"id\":\"a\"}}}");
        Expect(ServerPulse.Peek(p.Id).Operations.Length==0,"completed event");
        ServerPulse.Apply(head.Replace("thread/status/changed","turn/completed")+"\"turn\":{}}}");
        Expect(ServerPulse.Peek(p.Id)==null,"turn closed");
        ServerPulse.Configure(-1);
        Expect(!ServerPulse.Online && ServerPulse.Port==0,"disabled by default");
    }

    static void LoadChecks(Profile p)
    {
        p.Execute(Profile.Index,"WITH RECURSIVE n(i) AS (VALUES(1) UNION ALL SELECT i+1 FROM n WHERE i<1502) INSERT INTO threads(id,name,creator_user_id,creator_account_id,updated_at,archived,source,thread_source) SELECT 'extra'||i,'Item '||i,'user','guest',1000+i,0,'vscode','user' FROM n;");
        Equal(ChatData.Hover(Profile.Example,false,false,true).ChatId,p.Id);
    }
}
