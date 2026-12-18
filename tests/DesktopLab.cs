using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

// Deliberately isolated from the production entry point, tray, clipboard, and
// account. Run --desktop-lab only on a dedicated test desktop.
static partial class Suite
{
    static void ExampleActivity(Profile p,bool english)
    {
        var now=p.Now;
        var review=english?"Review the new checkout page":"检查新版结算页";
        var search=english?"Refine the mobile filters":"优化移动端筛选器";
        var test=english?"Run the dashboard tests":"运行仪表盘测试";
        var docs=english?"Refresh the getting started guide":"更新项目使用说明";
        var q=english?"Should the order summary stay visible on mobile?":"在手机上，需要把订单摘要固定在页面底部吗？";
        p.Item("agentMessage",57,"{\"questions\":[{\"title\":\""+q+"\"}]}",now);
        p.Execute(Profile.Index,"ALTER TABLE threads ADD COLUMN cwd TEXT;"+
            "UPDATE threads SET updated_at="+now/1000+"-(8-updated_at)*60,cwd='demo/storefront';"+
            "UPDATE threads SET name='"+review+"' WHERE id='"+p.Id+"';"+
            "UPDATE threads SET name='"+search+"' WHERE id='cpp';"+
            "UPDATE threads SET name='"+test+"' WHERE id='cs';"+
            "UPDATE threads SET name='"+docs+"',updated_at="+now/1000+" WHERE id='"+p.OtherId+"';");
        p.Execute(Profile.History,"UPDATE thread_turns SET status='inProgress' WHERE thread_id IN ('cpp','cs');"+
            "UPDATE thread_turns SET started_at="+(now/1000-110)+" WHERE thread_id='cs';"+
            "INSERT INTO thread_items VALUES ('cpp','r1','fileChange','a',"+
            "'{\"status\":\"inProgress\",\"changes\":[{\"path\":\"src/Filters.tsx\",\"kind\":{\"type\":\"update\"}}]}',2,2,"+
            now+","+now+",NULL);"+
            "INSERT INTO thread_items VALUES ('cs','r1','commandExecution','b',"+
            "'{\"status\":\"inProgress\",\"command\":\"npm test\"}',2,2,"+now+","+now+",NULL);");
    }

    static int DesktopLab(bool dark)
    {
        Ui.English=dark;
        using(var p=new Profile())
        using(var pins=new PinBoard(() => dark?"dark":"light"))
        {
            ExampleActivity(p,dark);
            // The transfer scenarios deliberately change the synthetic
            // account and privacy mode. Run them before Activity starts
            // watching that account, or its login guard can close the lab.
            string dir=AppDomain.CurrentDomain.BaseDirectory;
            var suffix=dark?"dark":"light";
            var report=Path.Combine(dir,"lab-"+suffix+".txt");
            File.WriteAllText(report,"INCOMPLETE transfer checks");
            Exception transferError=null;
            using(var host=new Form {ShowInTaskbar=false,Size=new Size(100,80)})
            {
                host.Shown+=async (s,e)=>
                {
                    try {await Relay.CheckTransfers(p);await Relay.SurfaceLab(p,dark);await Relay.CheckCenterWindow(dark);if(!dark) Relay.ControlExamples();}
                    catch(Exception ex) {transferError=ex;}
                    finally {host.Close();}
                };
                Application.Run(host);
            }
            if(transferError!=null)
            {
                File.WriteAllText(report,"FAIL "+transferError);
                return 1;
            }
            File.WriteAllText(report,"INCOMPLETE desktop checks");
            var inbox=new AttentionBook();
            var owner=ChatData.Owner();
            inbox.Reconcile(owner,TaskIndex.Read(owner,false,false),true);
            using(var form=new Hub(()=>true,inbox,(r,k)=>{},b=>pins.Add(b),dark))
            {
                // The guide captures only controls drawn by the isolated app.
                form.FormBorderStyle=FormBorderStyle.None;
                var rows=form.Controls.OfType<ListBox>().Single();
                form.ClientSize=new Size(form.ClientSize.Width,form.ClientSize.Height-rows.Height+4*rows.ItemHeight);
                var timer=new System.Windows.Forms.Timer {Interval=1000};
                bool pass=false;
                int index=0;
                timer.Tick+=(s,e)=>
                {
                    timer.Stop();
                    try
                    {
                        if(index==4)
                        {
                            if(pins.Count!=1) throw new Exception("Pin was not created");
                            if(!pins.SimulateForeground(false)) throw new Exception("Desktop pin disappeared outside the client");
                            pins.ExerciseDrag();
                            pins.OnDesktop=false;
                            if(pins.SimulateForeground(false) || !pins.SimulateForeground(true))
                                throw new Exception("Client-only pins did not hide or resume");
                            pins.OnDesktop=true;
                            if(!pins.SimulateForeground(false)) throw new Exception("Desktop pin failed on second switch");
                            p.SetWorkspace("guest");
                            if(pins.SimulateForeground(false) || pins.Count!=0) throw new Exception("A pin crossed a login boundary");
                            p.SetWorkspace("local");
                            pass=true;
                            form.Close();
                            return;
                        }
                        var list=form.Controls.OfType<ListBox>().Single();
                        if(list.Items.Count==0) throw new Exception("empty UI");
                        if(index==0 && list.Items.Count!=8 || index==1 && list.Items.Count!=1 ||
                           index==2 && list.Items.Count!=8 || index==3 && list.Items.Count!=1)
                            throw new Exception("Unexpected row count at page "+index+": "+list.Items.Count);
                        using(var bitmap=new Bitmap(form.Width,form.Height))
                        {
                            form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                            bitmap.Save(Path.Combine(dir,"lab-"+suffix+"-"+index+".png"));
                        }
                        index++;
                        if(index<=2) form.SelectTab(index);
                        if(index==3) form.Controls.OfType<TextBox>().Single(b=>!b.Multiline).Text="Panel.cs";
                        if(index==4) form.Controls.OfType<Button>().Single(b=>b.Text==Ui.T("固定预览","Pin preview")).PerformClick();
                        timer.Start();
                    }
                    catch(Exception error)
                    {
                        File.WriteAllText(Path.Combine(dir,"lab-"+suffix+".txt"),"FAIL "+error);
                        form.Close();
                    }
                };
                form.Shown+=async (s,e)=>
                {
                    try
                    {
                        DeskWindow.CheckOnTestDesktop(dark);
                        await DeskWindow.VerifyReader(p,dark);
                        timer.Start();
                    }
                    catch(Exception error)
                    {
                        File.WriteAllText(Path.Combine(dir,"lab-"+suffix+".txt"),"FAIL "+error);
                        form.Close();
                    }
                };
                Application.Run(form);
                timer.Dispose();
                if(pass) File.WriteAllText(Path.Combine(dir,"lab-"+suffix+".txt"),"PASS control center, tray editor, shelf, hover and pinned prompts, answers, delayed queue receipt, quick find, desktop kitten, click task, hover reader, wheel, live activity, back, strip, no activation, auto local/cloud, retry, cancel, privacy, stale owner, share links, timer, tasks, inbox, workspaces, search, pin, background transfer, rejected drop, A/B race");
                return pass?0:1;
            }
        }
    }

    static int ServerCheck(string raw)
    {
        int port;
        if(!Int32.TryParse(raw,out port) || port<1024 || port>65535) return 2;
        using(var p=new Profile())
        {
            ServerPulse.Configure(port);
            bool ready=SpinWait.SpinUntil(()=>ServerPulse.Online,10000);
            if(ready) Thread.Sleep(1500);
            bool ok=ready && ServerPulse.Online;
            ServerPulse.Configure(0);
            Console.WriteLine(ok?"PASS loopback initialize":"FAIL loopback");
            return ok?0:1;
        }
    }
}
