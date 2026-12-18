using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Dedicated desktop only. Exercise the production entry handlers starting
// with no foreground form. Never register a tray icon or use the live signal.
partial class Relay
{
    static bool Exposed(Form f)
    {
        return f!=null && !f.IsDisposed && f.IsHandleCreated && f.Visible &&
            Native.IsWindowVisible(f.Handle) && !Native.IsIconic(f.Handle) &&
            Screen.AllScreens.Any(s=>s.WorkingArea.IntersectsWith(Native.Rect(f.Handle)));
    }
    void AssertCenter(string step)
    {
        if(!Exposed(controls) || Application.OpenForms.OfType<ControlCenter>().Count()!=1)
            throw new Exception(step+": managed="+(controls!=null && controls.Visible)+
                " native="+(controls!=null && controls.IsHandleCreated && Native.IsWindowVisible(controls.Handle)));
    }
    async Task WaitForShortcut()
    {
        using(var launcher=ControlRequests()) RequestControls(launcher);
        for(int n=0;n<80 && !Exposed(controls);n++) await Task.Delay(25);
        AssertCenter("shortcut to running instance");
    }
    async Task CheckLaunchPaths()
    {
        for(int n=0;n<80 && !Exposed(controls);n++) await Task.Delay(25);
        AssertCenter("shortcut during background startup");
        var first=controls;
        // Windows can hide the native window even if the form remains
        // allocated and non-minimized (e.g. a hidden startup request).
        const uint hide=0x80 | 0x10 | 0x04 | 0x02 | 0x01;
        if(!Native.SetWindowPos(first.Handle,IntPtr.Zero,0,0,0,0,hide) ||
            Native.IsWindowVisible(first.Handle)) throw new Exception("Cannot stage hidden form");
        menu.Items["center"].PerformClick();
        AssertCenter("tray menu restored a native-hidden window");
        first.Hide();
        await WaitForShortcut();
        first.Location=new Point(SystemInformation.VirtualScreen.Right+120,SystemInformation.VirtualScreen.Bottom+100);
        TrayClicked(tray,new MouseEventArgs(MouseButtons.Left,1,0,0,0));
        AssertCenter("left click recovers a disconnected monitor");
        first.WindowState=FormWindowState.Minimized;
        await Task.Delay(60);
        menu.Items["center"].PerformClick();
        AssertCenter("tray restored a minimized window");
        if(controls!=first) throw new Exception("Changed manager on reopen");
        first.Close();
        await WaitForShortcut();
        if(controls==first) throw new Exception("Disposed manager reused");
        controls.Close();
        // The tray can open these directly before the manager has been shown.
        foreach(string command in new[]{"find","shelf","tasks"})
        {
            menu.Items[command].PerformClick();
            Form tool=command=="find"?(Form)finder:command=="shelf"?(Form)desk:hub;
            await Task.Delay(100);
            if(!Exposed(tool)) throw new Exception("First open failed: "+command);
            if(!Native.SetWindowPos(tool.Handle,IntPtr.Zero,0,0,0,0,hide))
                throw new Exception("Cannot stage hidden "+command);
            menu.Items[command].PerformClick();
            if(!Exposed(tool)) throw new Exception("Reopen failed: "+command);
            tool.Close();
        }
    }

    internal static int LaunchLab()
    {
        var report=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"lab-launch.txt");
        File.WriteAllText(report,"INCOMPLETE opening paths");
        int result=1;
        using(var channel=ControlRequests())
        using(var profile=new Profile())
        {
            var panel=TestCenter("zh",false);
            try
            {
                var unused=panel.Handle;
                if(panel.controls!=null || panel.Visible) throw new Exception("Background startup displayed UI");
                using(var launcher=ControlRequests()) RequestControls(launcher);
                panel.Listen(channel);
                panel.BeginInvoke((MethodInvoker)(async ()=>{
                    try
                    {
                        await panel.CheckLaunchPaths();
                        File.WriteAllText(report,"PASS background, shortcut, native hidden, tray menu, hidden form, disconnected monitor, tray left click, minimize, reopen, quick search, shelf, activity");
                        result=0;
                    }
                    catch(Exception ex) {File.WriteAllText(report,"FAIL "+ex);}
                    finally {Application.ExitThread();}
                }));
                Application.Run();
            }
            finally {panel.FinishCenterTest();}
        }
        return result;
    }
}
