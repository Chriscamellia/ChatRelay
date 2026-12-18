using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Relay
{
    static void Snapshot(Control form,bool dark,string kind)
    {
        var folder=AppDomain.CurrentDomain.BaseDirectory;
        using(var bitmap=new Bitmap(form.Width,form.Height))
        {
            form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
            bitmap.Save(Path.Combine(folder,"lab-"+kind+"-"+(dark?"dark":"light")+".png"));
        }
        foreach(Control c in form.Controls)
            if(c.Visible && (!form.ClientRectangle.Contains(c.Bounds) || c.Width<1 || c.Height<1))
                throw new Exception("Overflow "+c.GetType()+" on "+kind);
    }

    internal static async Task SurfaceLab(Profile p,bool dark)
    {
        using(var panel=new Relay(true))
        {
            try
            {
                panel.picking=panel.dragTarget=false;
                string owner=ChatData.Owner();
                Func<string,string,string> pick=(zh,en)=>dark?en:zh;
                using(var view=new ShelfWindow(panel,dark))
                {
                    view.FormBorderStyle=FormBorderStyle.None;
                    panel.StageDraft(RelayDraft.Snippet(pick("首页排版","Home layout"),pick("移动版先展示商品图片和标题。","Show the product and title first on phones.")),null);
                    var clip=panel.StageDraft(RelayDraft.Snippet(pick("优化移动端筛选器","Refine the mobile filters"),
                        pick("手机上保留价格和颜色两个筛选项，其他条件放进「更多筛选」。","Keep price and color visible on mobile. Move other filters under More.")+
                        "\r\n\r\n"+pick("下一步，检查小屏设备上的按钮间距。","Next, check the spacing between buttons on narrow screens.")),null);
                    panel.StageDraft(RelayDraft.Snippet(pick("结算页测试","Checkout tests"),pick("在两种屏幕宽度下检查。","Check both display widths.")),null);
                    view.Reload(clip,false);
                    view.Show();
                    await Task.Delay(125);
                    var box=view.Controls.OfType<RichTextBox>().Single();
                    Require(box.Text.Contains(pick("颜色","price")) && box.ReadOnly,"shelf review is exact");
                    Snapshot(view,dark,"shelf");
                    var list=view.Controls.OfType<ListBox>().Single();
                    list.SetSelected(0,true);
                    Require(box.Text.Contains(pick("商品","product")) && box.Text.Contains(pick("颜色","price")),"ordered combination");
                    clip=panel.StageDraft(RelayDraft.Snippet("Sample","help@example.org"),null);
                    view.Reload(clip,false);
                    var mask=view.Controls.OfType<Button>().Single(b=>b.Text==pick("隐去","Mask"));
                    Require(mask.Visible,"sensitive review");
                    mask.PerformClick();
                    Require(!box.Text.Contains("example.org"),"mask actually replaces the address");
                    view.Close();
                }
                panel.EmptyShelf();
                using(var find=new QuickWindow(panel,dark))
                {
                    find.FormBorderStyle=FormBorderStyle.None;
                    find.Show();
                    var rows=find.Controls.OfType<ListBox>().Single();
                    for(int i=0;rows.Items.Count==0 && i<100;i++) await Task.Delay(35);
                    Require(rows.Items.Count>0,"quick window loaded");
                    var field=find.Controls.OfType<TextBox>().Single();
                    field.Text="discard-me";
                    field.Text=pick("结算","checkout");
                    await Task.Delay(600);
                    Require(rows.Items.Count>0 && rows.Items.Cast<Hit>().All(v=>v.Row.Id==p.Id),"search cancels older reads");
                    Snapshot(find,dark,"quick");
                    find.Close();
                }
                using(var preview=new TipCard{Pinned=true})
                {
                    var info=new BubbleInfo{ChatId=p.Id,OwnerKey=owner,Title=pick("检查新版结算页","Review the checkout page"),
                        State=pick("聊天预览","Preview"),Source="demo",History=new MiniHistory{Total=1}};
                    var round=new MiniHistory.Round{Id="r11",Number=1,State="completed",Stamp="10:28"};
                    round.Items.Add(new MiniHistory.Message("user",pick("结算页在手机上太挤了，把订单金额和支付按钮放在一起。",
                        "Keep the total and pay button together on mobile.")));
                    round.Items.Add(new MiniHistory.Message("assistant",pick("我把金额和支付按钮放到了同一行。现在只剩下一个布局选择，确认后我会一起检查横屏和竖屏。",
                        "The total sits beside the payment button. One layout choice remains before I check both orientations.")));
                    info.History.Turns.Add(round);
                    preview.Prepare(info,1.25f,dark,705);
                    preview.Present(new Point(46,50));
                    var before=preview.Handle;
                    var start=preview.Location;
                    int open=Application.OpenForms.Count;
                    Current=panel;
                    preview.OpenInputByButton();
                    var prompt=preview.Controls.OfType<InlineComposer>().Single();
                    Require(prompt.FindForm()==preview && before==preview.Handle && preview.Editing && Application.OpenForms.Count==open,
                        "input stays in the original preview window");
                    var field=prompt.Controls.OfType<TextBox>().Single(c=>!c.ReadOnly);
                    for(int i=0;!field.Enabled && i<100;i++) await Task.Delay(25);
                    Require(field.Enabled && field.CanFocus && field.Focused,"prompt can take focus after deliberate click");
                    var target=PromptTarget.Resolve(owner,p.Id,false);
                    Require(target!=null && target.Question!=null,"resolve real fixture target");
                    target.Question.Rows[0].Options.Add(pick("固定在底部","Pin to the bottom"));
                    target.Question.Rows[0].Options.Add(pick("跟随页面滚动","Scroll with the page"));
                    target.Question.Rows.Add(new Choice{Title=pick("还有哪些细节需要调整？","What else should change?")});
                    prompt.BindTarget(target);
                    var options=prompt.Controls.OfType<FlowLayoutPanel>().Single();
                    var buttons=prompt.Controls.OfType<Button>();
                    ((Button)options.Controls[0]).PerformClick();
                    Require(field.Text==target.Question.Rows[0].Value && prompt.HasInput && !PromptDispatch.Busy,"option fills editor only");
                    Snapshot(preview,dark,"answers");
                    preview.FoldComposer();
                    Require(!preview.Editing && preview.Handle==before && preview.Visible,"collapse in place");
                    panel.WritePrompt(owner,p.Id,preview);
                    Require(preview.Editing && preview.Location==start && field.Text==target.Question.Rows[0].Value,"reopen keeps draft");
                    buttons.Single(b=>b.Text=="›").PerformClick();
                    field.Text=pick("为底部预留安全距离。","Leave room for the bottom inset.");
                    Require(target.Question.Rows[1].Value==field.Text && buttons.Any(b=>b.Text==pick("发送回答","Send answers") && b.Enabled) &&
                        !buttons.Any(b=>b.Visible && b.Text==pick("排到下轮","Queue next")),
                        "answers go to the current question with no deferred queue");
                    buttons.Single(b=>b.Text=="‹").PerformClick();
                    Require(field.Text==target.Question.Rows[0].Options[0] && !PromptDispatch.Busy,"page navigation preserves the whole draft");
                    target.Question=new ChatQuestion{Chat=p.Id,Turn=target.Row.Turn,Item="call_detailed"};
                    var longQuestion=new Choice{Title=pick(
                        "演示版已经发布。修复会先在本机验证，下一版会替换下载页面的默认安装包。是否也要把修复同步到公开发布页，并保留上个版本的安装说明？",
                        "The demo is live. After local verification, should we also publish the update and keep the installation notes for the previous version?")};
                    longQuestion.Options.Add(pick("验证后同步发布","Publish after testing"));
                    longQuestion.Options.Add(pick("仅更新本机","Local update only"));
                    target.Question.Rows.Add(longQuestion);
                    prompt.BindTarget(target);
                    var titleBox=prompt.Controls.OfType<TextBox>().Single(c=>c.ReadOnly);
                    Require(titleBox.ScrollBars==ScrollBars.Vertical ||
                        (titleBox.GetLineFromCharIndex(titleBox.TextLength-1)+1)*titleBox.Font.Height<=titleBox.Height,
                        "the last native question line is visible or scrollable");
                    Snapshot(preview,dark,"long-question");
                    target.Question=null;
                    prompt.BindTarget(target);
                    field.Text=pick("再检查一下这个步骤。","Check this step again.");
                    Require(buttons.Any(b=>b.Enabled && b.Text==pick("发到本轮","Send now")) &&
                        buttons.Any(b=>b.Enabled && b.Visible && b.Text==pick("排到下轮","Queue next")),
                        "separate immediate and deferred delivery for prompts");
                    bool wasLocal=target.Row.Local;
                    var originalSettings=Preferences.TestSettings;
                    var originalTips=panel.tips;
                    Preferences.TestSettings=new System.Collections.Generic.Dictionary<string,object>();
                    Preferences.Set("LocalPreview",true);
                    Preferences.Set("LocalSend",true);
                    panel.tips=new TipService(()=>true,()=>{});
                    target.Row.Local=true;
                    prompt.BindTarget(target);
                    Require(PromptTarget.LocalSend(panel.MayReadLocal) &&
                        prompt.Controls.OfType<Label>().Any(b=>b.Text==pick("本机 · ↑ 直接发送","Local · ↑ Send now")),
                        "opted-in cross-account prompts use both delivery actions without reconfirming");
                    Snapshot(preview,dark,"now-or-queue");
                    prompt.Failure(pick("Codex 当前只提供排队。要直接发送，请在 Codex 设置 → 常规 → 后续消息处理方式选「引导」。",
                        "Queue mode is on. For direct sending, choose Steer in Codex Settings → General → Follow-up behavior."));
                    Snapshot(preview,dark,"queue-only");
                    Require(field.Enabled && field.TextLength!=0 && !field.ReadOnly &&
                        buttons.Any(b=>b.Enabled && b.Visible && b.Text==pick("排到下轮","Queue next")),
                        "queue-only desktop explanation preserves draft and explicit queue action");
                    target.Row.Local=wasLocal;
                    panel.tips.Dispose();
                    panel.tips=originalTips;
                    Preferences.TestSettings=originalSettings;
                    target.Row.State="completed";
                    prompt.BindTarget(target);
                    field.Text=pick("把刚才的两个筛选项也加到平板布局里，再检查一遍。","Add both filters to the tablet layout and check the result.");
                    Require(buttons.Any(b=>b.Enabled && b.Text==pick("发送给 Codex","Send to Codex")) && !PromptDispatch.Busy,
                        "plain prompt ready but not sent");
                    Snapshot(preview,dark,"prompt");
                    preview.TestRefreshPosition();
                    var draft=field.Text;
                    prompt.BindTarget(target);
                    Require(field.Text==draft && prompt.HasInput && !PromptDispatch.Busy,"refresh preserves unsent prompt");
                    prompt.Close();
                    Require(!preview.Editing && panel.editors.Count==0,"editor unregisters on close");
                    preview.Dismiss();
                    using(var hover=new TipCard())
                    {
                        hover.Prepare(info,1f,dark,610);
                        hover.Present(new Point(34,50));
                        var handle=hover.Handle;
                        int beforeOpen=Application.OpenForms.Count;
                        hover.OpenInputByButton();
                        var inline=hover.Controls.OfType<InlineComposer>().Single();
                        var box=inline.Controls.OfType<TextBox>().Single(c=>!c.ReadOnly);
                        for(int i=0;!box.Enabled && i<100;i++) await Task.Delay(25);
                        Require(box.Focused && hover.Editing && !hover.Pinned && hover.Handle==handle &&
                            Application.OpenForms.Count==beforeOpen,"hover reply keeps the same window and focus");
                        box.Text=pick("检查字号","Check type sizes");
                        hover.FoldComposer();
                        hover.OpenInputByButton();
                        Require(box.Text==pick("检查字号","Check type sizes") && !PromptDispatch.Busy,
                            "hover draft survives collapsing the reply");
                        var receipt=new DispatchReceipt();
                        receipt.Begin(new ChatRef{Id=p.Id,Owner=owner},"lab-visible-id");
                        inline.AwaitReceipt(receipt,true);
                        Require(box.ReadOnly && box.TextLength!=0,"keep queued text locked until matching delivery");
                        p.Item("userMessage",62,@"{""clientId"":""lab-visible-id""}",p.Now);
                        try
                        {
                            for(int i=0;(box.ReadOnly || !box.Enabled) && i<130;i++) await Task.Delay(40);
                            Require(!box.ReadOnly && box.Enabled && box.TextLength==0 && !PromptDispatch.Busy,
                                "delayed receipt unlocks the next prompt without duplicate transmission");
                        }
                        finally {p.Execute(Profile.History,"DELETE FROM thread_items WHERE item_id='item62'");}
                        box.Text=pick("保留我的输入","Keep my text");
                        string held=box.Text;
                        var unconfirmed=new DispatchReceipt();
                        unconfirmed.Begin(new ChatRef{Id=p.Id,Owner=owner},"missing-id");
                        inline.AwaitReceipt(unconfirmed,false);
                        unconfirmed.SimulateDelay();
                        for(int i=0;box.ReadOnly && i<80;i++) await Task.Delay(40);
                        Require(!box.ReadOnly && box.Text==held && box.Enabled && !PromptDispatch.Busy,
                            "missing receipt restores editing with no automatic retry");
                        hover.Dismiss();
                        Require(panel.editors.Count==0 && !hover.Editing,"dismissed hover releases drafts");
                    }
                }
                panel.Show();
                panel.ExitForUpdate();
                Require(panel.IsDisposed,"update really exits the tray form");
            }
            finally
            {
                Current=null;
                panel.fonts.Dispose();
                panel.heartbeat.Dispose();
                panel.tray.Dispose();
            }
        }
    }
}
