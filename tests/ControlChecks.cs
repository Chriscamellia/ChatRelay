using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Relay
{
    static Relay TestCenter(string language,bool dark)
    {
        Preferences.TestSettings=new Dictionary<string,object>();
        Preferences.Privacy=false;
        Preferences.SetText("BubbleTheme",dark?"dark":"light");
        Ui.TestLanguage=Locale.Code=language;
        Ui.English=language=="en";
        var relay=new Relay(true);
        relay.picking=relay.dragTarget=false;
        relay.SetupControls();
        return relay;
    }
    void FinishCenterTest()
    {
        DisposeControls();
        tips.Dispose();
        pins.Dispose();
        tray.Dispose();
        menu.Dispose();
        heartbeat.Dispose();
        fonts.Dispose();
        Dispose();
        Preferences.Privacy=false;
        Preferences.TestSettings=null;
        Ui.TestLanguage=Locale.Code="en";
        Ui.English=true;
    }
    internal static void CheckControls(Action<bool,string> check)
    {
        var r=TestCenter("zh",false);
        try
        {
            var m=r.Features;
            check(WantsControls(new string[0]) && WantsControls(new[]{"--controls"}),"open manager on explicit launches");
            check(!WantsControls(new[]{"--updated=demo.exe"}) && !WantsControls(new[]{"--background"}) &&
                !WantsControls(new[]{"--open-client"}),"no manager on login, setup or update");
            check(m.Order==FeatureSet.Defaults && m.Size==6,"default quick entries");
            check(m.Search("换号").Any(x=>x.Id=="local") && m.Search("小猫").Any(x=>x.Id=="desktop") &&
                m.Search("开会").First().Id=="privacy","natural-language aliases");
            check(m.Search("后台 最小化").Any(x=>x.Id=="linked") && m.Search("background launch").First().Id=="linked",
                "the optional background launcher is easy to find");
            check(m.Search("ＰＲＯＭＰＴ").First().Id=="reply" && m.Search("Ctrl  空格").First().Id=="key" &&
                !m.Search("  ").Any() && !m.Search("zzzz-no-hits").Any(),"search does not require an exact label");
            foreach(var f in m.All)
            {
                check(f.Note!="" && f.Name!="" && m.Search(f.Name).Contains(f),"discover "+f.Id);
                check(!f.Shortcut || !f.Warn && f.Choices==null,"no destructive action in quick list");
            }
            check(m.All.Count()>30 && m.All.Select(x=>x.Id).Distinct().Count()==m.All.Count(),"complete catalog");
            m.Load("quit,clear,find,find,local,find,legacy,tasks,update");
            check(m.Order=="find,tasks,update","never trust arbitrary commands from settings");
            m.Load("bad");check(m.Order==FeatureSet.Defaults,"unknown saved ids");
            check(!m.Edit("legacy",0) && !m.Edit("saved",6) && !m.Edit("clear",1),"limit and safety");
            check(m.Edit("saved",2) && m.Size==6 && !m.Has("tasks") && m.Has("saved"),"explicit replacement");
            check(m.Edit("saved",0) && m.Pinned.First().Id=="saved","move up");
            check(m.Edit("saved",-1) && m.Edit("tasks",5) && m.Size==6,"remove and add");
            check(Preferences.Text("TrayShortcuts","")==m.Order,"shortcut persistence");
            m.Restore();
            r.FillMenu();
            check(r.menu.Items.OfType<ToolStripMenuItem>().Count()==9 &&
                r.menu.Items.OfType<ToolStripMenuItem>().All(x=>!x.HasDropDownItems),"single-level tray");
            check(!m["style"].Run(1) && !m["other"].Run(),"inactive dependencies");
            check(m["range"].Disabled!="" && !m["range"].Run(1),"no silent empty conversion");
            r.menu.Items["desktop"].PerformClick();
            check(r.tips.Desktop.Enabled && m["desktop"].Value==1,"tray to panel");
            check(r.InvokeFeature(m["style"],0) && r.tips.Desktop.Mode==DeskMode.Bonnet,"choose skin");
            check(r.InvokeFeature(m["desktop"]) && !r.tips.Desktop.Enabled,"toggle off");
            r.FillMenu();
            check(!((ToolStripMenuItem)r.menu.Items["desktop"]).Checked,"panel to tray");
            r.menu.Items["desktop"].PerformClick();
            check(r.tips.Desktop.Mode==DeskMode.Bonnet,"restore chosen skin");
            check(m["list"].Run() && r.tips.Desktop.ListTasks && !r.tips.Desktop.Details,"independent task opt-in");
            check(m["named"].Value==1 && m["named"].Run() && Preferences.Flag("RawLink") &&
                m["named"].Run() && !Preferences.Flag("RawLink"),"titled local link preference");
            check(m["primary"].Run(1) && !r.MainLink && m["primary"].Run(0) && r.MainLink,"primary drop");
            check(!m["primary"].Run(7) && !m["language"].Run(-1),"invalid selections fail closed");
            check(m["quiet"].Run() && QuietSchedule.On && QuietSchedule.Start==22 && QuietSchedule.End==8,"quiet default");
            r.SetQuietHour(true,19);r.SetQuietHour(false,9);r.SetQuietHour(false,19);
            check(QuietSchedule.Label=="19:00 – 09:00","editable overnight hours");
            check(m["quiet"].Run() && !QuietSchedule.On && m["quiet"].Run() && QuietSchedule.Start==19,"keep schedule on resume");
            check(m["privacy"].Run() && !r.tips.Desktop.Enabled && !m["find"].Run() && !m["share"].Run(),"privacy stops access");
            r.FillMenu();
            check(!r.menu.Items["shelf"].Enabled && r.menu.Items["privacy"].Enabled,"always able to leave privacy");
            r.menu.Items["privacy"].PerformClick();
            check(!Preferences.Privacy && r.tips.Desktop.Enabled,"restore previous settings");
            r.busy=true;
            check(!r.InvokeFeature(m["hover"]) && r.tips.HoverEnabled,"in-flight operation guard");
            r.busy=false;
            var original=r.tips;
            check(r.InvokeFeature(m["language"],3) && r.tips==original && r.Features["shelf"].Name=="Shelf","relabel without closing pins");
            check(!r.InvokeFeature(m["hover"]) && r.InvokeFeature(r.Features["hover"]) && !r.tips.HoverEnabled,"stale command guard");
            check(!r.InvokeFeature(r.Features["scene"]) && r.Features["scene"].Needs=="hover","explain prerequisite");
            r.ConfigureLanguage(1);
            check(!r.tips.HoverEnabled && r.Features.Order==FeatureSet.Defaults,"language changes preserve state");
            using(var form=new ControlCenter(r,1))
            {
                form.ValidatePages(check);
                check(!form.Visible,"render tests do not activate the desktop");
            }
        }
        finally {r.FinishCenterTest();}
        foreach(string language in new[]{"en","zh-TW","ja","ko"})
        {
            r=TestCenter(language,true);
            try
            {
                using(var form=new ControlCenter(r,1)) form.ValidatePages(check);
                foreach(var feature in r.Features.All)
                    check(feature.Name!="" && r.Features.Search(feature.Name).Contains(feature),
                        "find by translated name "+language+"/"+feature.Id);
            }
            finally {r.FinishCenterTest();}
        }
    }
    internal static void ControlExamples()
    {
        foreach(string lang in new[]{"zh","en"})
        {
            var r=TestCenter(lang,lang=="en");
            try
            {
                r.Features["desktop"].Run();
                r.Features["alerts"].Run();
                r.Features["list"].Run();
                using(var form=new ControlCenter(r,1))
                {
                    form.FormBorderStyle=FormBorderStyle.None;
                    form.ClientSize=new Size(956,750);
                    form.ShowInTaskbar=false;
                    form.Show();
                    form.Examples(lang);
                    form.Close();
                }
            }
            finally {r.FinishCenterTest();}
        }
    }
    internal static async Task CheckCenterWindow(bool dark)
    {
        var r=TestCenter(dark?"en":"zh",dark);
        try
        {
            r.controls=new ControlCenter(r,1.25f);
            r.controls.Show();
            await Task.Delay(100);
            r.controls.Exercise(dark);
            r.menu.Show(new Point(50,50));
            await Task.Delay(55);
            if(!r.menu.Visible || r.menu.Items.Count<9) throw new Exception("Tray menu failed to open");
            if(!((ToolStripMenuItem)r.menu.Items["desktop"]).Checked) throw new Exception("Missing desktop check");
            r.menu.Items["desktop"].PerformClick();
            r.menu.Close();
            if(r.tips.Desktop.Enabled) throw new Exception("Could not toggle from tray");
            r.controls.Close();
            if(r.IsDisposed || r.menu.IsDisposed) throw new Exception("Closing settings quit the application");
        }
        finally {r.FinishCenterTest();Ui.English=dark;}
    }
}

sealed partial class ControlCenter
{
    internal void ValidatePages(Action<bool,string> check)
    {
        foreach(int width in new[]{708,956})
        {
            ClientSize=new Size(width,width==708?482:672);
            foreach(Section key in Enum.GetValues(typeof(Section)))
            {
                Navigate(key);
                check(pane.Controls.Count>0 && pane.Controls.Cast<Control>().All(c=>c.Left>=0 && c.Right<=pane.Width && c.Height>0),
                    "control bounds "+key+"/"+width);
                check(Controls.Cast<Control>().All(c=>ClientRectangle.Contains(c.Bounds)),"window bounds "+key+"/"+width);
                check(pane.Controls.OfType<BoardButton>().All(c=>!String.IsNullOrEmpty(c.AccessibleName)),"accessible commands");
            }
        }
    }
    internal void Exercise(bool dark)
    {
        Action<string> click=id=>
        {
            var b=Controls.Find(id,true).OfType<BoardButton>().Single();
            if(!b.Enabled || !b.Visible) throw new Exception("Control unavailable "+id);
            b.PerformClick();
        };
        SaveControlArt((dark?"en":"zh")+"-opened");
        click("desktop");
        if(model["desktop"].Value!=1) throw new Exception("Desktop switch");
        click("nav-Alerts");click("skin-0");
        SaveControlArt((dark?"en":"zh")+"-skins");
        if(model["style"].Value!=0) throw new Exception("Skin selection");
        click("nav-Shortcuts");click("up-shelf");click("minus-inbox");click("add-saved");
        if(model.Pinned.First().Id!="shelf" || !model.Has("saved")) throw new Exception("Shortcut editing");
        click("header-action");
        if(model.Order!=FeatureSet.Defaults) throw new Exception("Reset");
        query.Text=dark?"quiet":"免打扰";
        click("quiet");
        if(!QuietSchedule.On || pane.Controls.Find("quiet-start",false).Length!=1) throw new Exception("Quiet hours inline");
        click("clear-search");
        if(Searching) throw new Exception("Reset query");
        query.Text=dark?"tray":"托盘";
        click("find-tray");
        if(page!=Section.Shortcuts || Searching) throw new Exception("Find tray editor");
        click("nav-General");
        Execute(model["theme"],night?1:2);
        if(night==dark) throw new Exception("Live appearance");
        Execute(model["theme"],dark?2:1);
        click("top-privacy");
        if(model["shelf"].Disabled=="") throw new Exception("Privacy");
        click("top-privacy");
        click("nav-Home");
        foreach(int w in new[]{716,940})
        {
            ClientSize=new Size(D(w),D(539));
            foreach(Section key in Enum.GetValues(typeof(Section)))
            {
                Navigate(key);
                if(pane.HorizontalScroll.Visible) throw new Exception("Horizontal overflow "+key+" width="+ClientSize.Width+
                    " content="+contentWidth+" panel="+pane.ClientSize+" display="+pane.DisplayRectangle);
                if(key==Section.Alerts && !pane.VerticalScroll.Visible) throw new Exception("Cannot scroll settings");
            }
        }
    }
    internal void Examples(string lang)
    {
        foreach(Section key in Enum.GetValues(typeof(Section)))
        {
            Navigate(key);
            SaveControlArt(lang+"-"+key);
        }
        query.Text=lang=="zh"?"换号":"switch accounts";
        SaveControlArt(lang+"-find");
    }
    void SaveControlArt(string key)
    {
        using(var b=new Bitmap(Width,Height))
        {
            DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
            b.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"controls-"+key+".png"));
        }
    }
}
