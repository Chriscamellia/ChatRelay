using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Relay
{
    static void Snapshot(Surface form,bool dark,string kind)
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
        using(panel.useLink=new ToolStripMenuItem())
        using(panel.useMd=new ToolStripMenuItem())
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
                using(var prompt=new PromptWindow(panel,owner,p.Id,dark,new Rectangle(80,30,480,560)))
                {
                    prompt.FormBorderStyle=FormBorderStyle.None;
                    prompt.Show();
                    var field=prompt.Controls.OfType<TextBox>().Single(c=>!c.ReadOnly);
                    for(int i=0;!field.Enabled && i<100;i++) await Task.Delay(25);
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
                    Snapshot(prompt,dark,"answers");
                    buttons.Single(b=>b.Text=="›").PerformClick();
                    field.Text=pick("为底部预留安全距离。","Leave room for the bottom inset.");
                    Require(target.Question.Rows[1].Value==field.Text && buttons.Any(b=>b.Text==pick("发送回答","Send answers") && b.Enabled),
                        "free answer enables explicit send");
                    buttons.Single(b=>b.Text=="‹").PerformClick();
                    Require(field.Text==target.Question.Rows[0].Options[0] && !PromptDispatch.Busy,"page navigation preserves the whole draft");
                    target.Question=null;
                    target.Row.State="completed";
                    prompt.BindTarget(target);
                    field.Text=pick("把刚才的两个筛选项也加到平板布局里，再检查一遍。","Add both filters to the tablet layout and check the result.");
                    Require(buttons.Any(b=>b.Enabled && b.Text==pick("发送给 Codex","Send to Codex")) && !PromptDispatch.Busy,
                        "plain prompt ready but not sent");
                    Snapshot(prompt,dark,"prompt");
                    prompt.Close();
                }
                panel.Show();
                panel.ExitForUpdate();
                Require(panel.IsDisposed,"update really exits the tray form");
            }
            finally
            {
                panel.fonts.Dispose();
                panel.heartbeat.Dispose();
                panel.tray.Dispose();
            }
        }
    }
}
