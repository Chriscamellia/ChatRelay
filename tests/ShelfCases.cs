using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

static partial class Suite
{
    static void ShelfCases()
    {
        Ui.English=true;
        using(var p=new Profile())
        {
            var now=DateTime.UtcNow;
            var rows=Catalog.List(true,ChatData.Owner());
            var original=rows.Single(r=>r.Id==p.Id);
            var a=RelayDraft.Read(original,ShareKind.Markdown,false);
            var b=RelayDraft.Read(rows.Single(r=>r.Id==p.OtherId),ShareKind.Last,true);
            var c=RelayDraft.Snippet("Source C","Third message");
            var shelf=new Shelf();
            var first=shelf.Put(a,now);
            var second=shelf.Put(b,now);
            var third=shelf.Put(c,now);
            Expect(shelf.Count==3 && shelf.List[0].Text==a.Text && shelf.List[1].Text==b.Text && shelf.List[2].Text==c.Text,
                "new imports never consume a prior draft");
            Expect(!shelf.Shift(first,-1) && !shelf.Shift(third,1) && shelf.Shift(third,-1),"shelf order bounds");
            string group=Shelf.Together(shelf.List);
            Expect(group.IndexOf("### User",StringComparison.Ordinal)<group.IndexOf("Third message",StringComparison.Ordinal)
                && group.EndsWith(b.Text),"merged shelf order");
            Expect(!File.Exists(Library.Location),"staging does not persist text");
            p.SetWorkspace("guest");
            Expect(first.Text.Contains("Example question 11") && !Catalog.Valid(original,true),"text staged before switch");
            var after=Catalog.List(true,ChatData.Owner()).Single(r=>r.Id==p.Id);
            Equal(RelayDraft.Read(after,ShareKind.Markdown,true).Text,a.Text);
            Equal(RelayDraft.Read(after,ShareKind.Link,true).Text,original.Link);
            Expect(!Catalog.Valid(after,false),"other-account lookups require opt-in");
            Equal(Library.Source(original),Library.Source(after));
            var delta=RelayDraft.Read(after,ShareKind.Delta,true);
            Equal(delta.Text,a.Text);
            Expect(!Library.Seen(a.Mark.Key).Any(),"reading a delta never acknowledges it");
            shelf.Revoke();
            Expect(!shelf.Has(second) && shelf.Has(first) && shelf.Has(third),"revoked cross-workspace origin removed");
            Expect(shelf.Confirm(new[]{first}) && !shelf.Has(first) && shelf.Count==1,"only verified transfers are consumed");
            bool empty=false;
            try {RelayDraft.Read(after,ShareKind.Delta,true);}
            catch(InvalidOperationException ex){empty=ex.Message.Contains("No new");}
            Expect(empty,"no duplicate messages after confirmed transfer");
            p.Item("agentMessage",82,"{\"text\":\"New part only\"}",p.Now);
            delta=RelayDraft.Read(after,ShareKind.Delta,true);
            Expect(delta.Text.Contains("New part only") && !delta.Text.Contains("question 11"),"only new messages");
            p.Item("agentMessage",83,"{\"text\":\"Arrived while dragging\"}",p.Now);
            Expect(Library.Confirm(new[]{delta.Mark}),"saved handoff receipt");
            Library.Reload();
            var during=RelayDraft.Read(after,ShareKind.Delta,true);
            Expect(!during.Text.Contains("New part only") && during.Text.Contains("Arrived while dragging"),
                "cannot acknowledge newly arrived text");
            p.Execute(Profile.History,"UPDATE thread_items SET item_json='{\"text\":\"Edited part\"}' WHERE item_id='item82'");
            Expect(RelayDraft.Read(after,ShareKind.Delta,true).Text.Contains("Edited part"),"same-id edits are visible");
            Expect(Library.ClearMarks() && !Library.Seen(a.Mark.Key).Any(),"receipt reset");
            Expect(!shelf.Expire(now.AddMinutes(29)) && shelf.Expire(now.AddMinutes(30)) && shelf.Count==0,"30-minute expiry");
            Expect(Library.Save("Design","Readable clip marker") && Library.Save("Design","Readable clip marker"),"save favorite");
            Library.Reload();
            var clips=Library.Saved();
            Expect(clips.Count==1 && clips[0].Text=="Readable clip marker","encrypted favorites deduplicated");
            Expect(!Encoding.UTF8.GetString(File.ReadAllBytes(Library.Location)).Contains("Readable clip marker"),"no plaintext");
            Expect(Library.Forget(clips[0].Id) && Library.Saved().Count==0,"delete favorite");
            Expect(Library.Follow(original,true) && Library.Followed().Contains(Library.Source(after)) && Library.ClearFollows(),
                "follow exact workspace and thread");
            p.Item("userMessage",85,@"{""content"":[{""type"":""text"",""text"":""No background networking""}]}",p.Now);
            p.Item("agentMessage",86,@"{""phase"":""final_answer"",""text"":""Updated UI.\nFailed first check.\nNext step: measure."" }",p.Now);
            p.Item("userMessage",87,@"{""content"":[{""type"":""text"",""text"":""continue""}]}",p.Now);
            var brief=RelayDraft.Read(after,ShareKind.Handoff,true).Text;
            Expect(brief.Contains("Example question 1") && brief.Contains("No background networking") &&
                brief.Contains("Panel.cs") && brief.Contains("Failed first check") && brief.Contains("Next step") &&
                !brief.Contains("- continue") && !brief.Contains("NO_DISPLAY") && !brief.Contains("NEVER_SHOW"),"multi-turn brief from visible text");
            File.WriteAllBytes(Library.Location,new byte[]{1,2,3});
            Library.Reload();
            Expect(!Library.Save("overwrite","must not overwrite") && new FileInfo(Library.Location).Length==3,
                "never overwrite a damaged store");
        }
        string phone="138"+"12345678";
        var review=Review.Inspect("person@example.org "+phone+" C:\\Users\\Demo\\file.cs api_key=secret_example"+
            " sk-"+"example_key_123456789");
        Expect(review.Sensitive && !review.Safe.Contains("secret_example") && !review.Safe.Contains("example_key_") &&
            !review.Masked.Contains("person@") && !review.Masked.Contains(phone) && !review.Masked.Contains("Demo"),"local privacy check");
        Expect(!Review.Inspect("hello world 2026-12-18").Sensitive,"normal text");
        Expect(SelectedText.Accept("   ")==null && SelectedText.Accept("a\0b")==null && SelectedText.Accept("selected")== "selected",
            "only actual selections");
        Expect(SelectedText.Accept("https://chatgpt.com/c/example")==null,"private URL cannot stand in for a selection");
        var data=new DataObject();data.SetText("可选内容",TextDataFormat.UnicodeText);
        Equal(SelectedText.Drop(data),"可选内容");
        data.SetData(DataFormats.FileDrop,new[]{"file.txt"});
        Expect(SelectedText.Drop(data)==null,"file drops are separate");
        string longText="GOAL "+String.Concat(Enumerable.Repeat("one two 三😀四\n",2400))+" END";
        foreach(int limit in new[]{512,2048,8192})
        {
            var fit=Budget.Fit(longText,limit);
            Expect(fit.StartsWith("GOAL") && fit.EndsWith("END") && fit.Contains("omitted") && Budget.Estimate(fit)<=limit,
                "explicit excerpts preserve both ends "+limit);
            Equal(new UTF8Encoding(false,true).GetString(Encoding.UTF8.GetBytes(fit)),fit);
        }
        Equal(Budget.Fit("no loss",10),"no loss");
    }
}
