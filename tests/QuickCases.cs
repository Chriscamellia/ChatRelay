using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

static partial class Suite
{
    static void FindChecks()
    {
        using(var p=new Profile())
        {
            string account=ChatData.Owner();
            Func<FindKind,string,List<Hit>> read=(k,s)=>QuickFind.Read(account,false,k,s,CancellationToken.None);
            var json=new JavaScriptSerializer();
            p.Item("agentMessage",31,json.Serialize(new{phase="final_answer",text="Viewport check\n```css\n.item{width:88px}\n```"}),p.Now);
            p.Item("agentMessage",32,json.Serialize(new{text="<environment_context>notvisible</environment_context>"}),p.Now);
            var chat=read(FindKind.Title,"dashboard layout").Single();
            Expect(chat.Row.Id==p.Id && chat.Kind==FindKind.Title,"chat title search");
            var example=read(FindKind.Code,"88px").Single();
            Expect(example.Kind==FindKind.Code && example.Text==".item{width:88px}","only the code block");
            Expect(read(FindKind.Reply,"Viewport").Single().Text.Contains("88px"),"reply with code");
            Expect(read(FindKind.File,"Panel.cs").Single().Text=="Panel.cs","file names without local paths");
            Expect(read(FindKind.All,"notvisible").Count==0 && read(FindKind.All,"NO_DISPLAY").Count==0 &&
                read(FindKind.All,"NEVER_SHOW").Count==0,"no system context, command outputs or diffs");
            Expect(read(FindKind.All,"Other workspace").Count==0 &&
                QuickFind.Read(account,true,FindKind.Title,"Other workspace",CancellationToken.None).Single().Row.Local,
                "local access required");
            Expect(Library.Save("Reminder","The blue theme") && read(FindKind.Favorite,"blue").Single().Text=="The blue theme",
                "explicitly saved favorite");
            var cancelled=false;
            try {QuickFind.Read(account,false,FindKind.All,"example",new CancellationToken(true));}
            catch(OperationCanceledException){cancelled=true;}
            Expect(cancelled,"superseded search does not overwrite current results");
            var row=chat.Row;row.Turn="r11";row.State="inProgress";row.Folder=@"C:\studio";
            var a=new TaskEntry{Row=row};
            var b=new TaskEntry{Row=new ChatRef{Id="other",Workspace="sample",Owner=account,Turn="b",State="inProgress"}};
            var batch=new List<TaskEntry>{a,b};
            using(var db=new TipStore(ClientFiles.History)) a.Changes=Change.Read(db,row,row.Turn);
            Expect(a.Changes.Count==1 && a.Changes[0].Name=="Panel.cs" && a.Changes[0].FileKey!="","accepted file trace");
            b.Changes.Add(new Change{Name="Panel.cs",FileKey=Change.Identity(@"C:\studio","project/src/Demo/../PANEL.cs")});
            WorkSignals.Overlap(batch);
            Expect(a.Overlap.Count==1 && b.Overlap.Count==1 && a.Warning!="","canonical path overlap");
            var desk=new DeskTracker();
            Expect(desk.Read(account,batch,false,true,0).Announce && !desk.Read(account,batch,false,true,350).Announce,
                "only one alert per conflict");
            Expect(Library.Follow(row,true),"follow a single chat");
            WatchFilter.Apply(batch,Library.Followed());
            Expect(batch.Count==1 && batch[0]==a && a.Overlap.Count==0,"only followed tasks and no leaked conflict");
            a.SecondsQuiet=305;
            Expect(a.Warning!="","inactivity signal");
            for(int i=0;i<3;i++) p.Item("commandExecution",40+i,json.Serialize(new{status="failed",command="build",exitCode=1}),p.Now);
            using(var db=new TipStore(ClientFiles.History)) Expect(WorkSignals.Repeating(db,row),"third consecutive failure");
            p.Item("commandExecution",45,json.Serialize(new{status="completed",command="build",exitCode=0}),p.Now);
            using(var db=new TipStore(ClientFiles.History)) Expect(!WorkSignals.Repeating(db,row),"success clears failure signal");
            p.SetWorkspace("guest");
            Expect(read(FindKind.All,"example").Count==0,"switch invalidates query");
            var wire=json.DeserializeObject(json.Serialize(new{queuedSubmission=new{id="message",clientUserMessageId="request",
                input=new[]{new{type="text",text="hello"}}}}));
            Expect(Wire.QueueReceipt(wire,"request","hello") && !Wire.QueueReceipt(wire,"stale","hello") &&
                !Wire.QueueReceipt(wire,"request","wrong"),"queue receipt matches the exact message");
            var query=json.DeserializeObject(json.Serialize(new{threadId=p.Id,turnId="b",itemId="one",questions=new[]{
                new{id="color",question="Choose",isSecret=false,options=new[]{new{label="red"},new{label="green"}}}}}));
            var ask=ChatQuestion.FromRequest(query,15);
            ask.Rows[0].Value="green";
            Expect(ask.Rows[0].Options.Count==2 && json.Serialize(ask.NativeAnswer()).Contains("green"),
                "supported Codex input request");
            var copy=ask.Copy();
            Expect(copy.Same(ask) && copy.Rows[0].Value=="","each editor starts without someone else's answers");
            copy.Rows[0].Options.Add("blue");
            Expect(!copy.Same(ask) && ask.Rows[0].Options.Count==2,"a new set of options invalidates the old answer");
            var secret=json.DeserializeObject(json.Serialize(query).Replace("false","true"));
            Expect(ChatQuestion.FromRequest(secret,16)==null,"secret fields stay out of the preview editor");
        }
    }
}
