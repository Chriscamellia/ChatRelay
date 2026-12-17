using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

// Diagnostics are an allowlist of coarse counters and health flags, never a
// dump of settings, prompts, titles, errors or file names.
static class Diagnostics
{
    static int missing,choice,imports,failures,retries;
    static string client="";
    static string health="";
    static bool reading;
    static DateTime next;
    static int sidebar,dpi;
    public static void Miss() { missing++; }
    public static void Choice() { choice++; }
    public static void Accepted() { imports++; }
    public static void Failed() { failures++; }
    public static void Retry() { retries++; }
    public static string Health {get{return health;}}
    public static Version Version {get{return typeof(Relay).Assembly.GetName().Version;}}

    public static async void Observe(IntPtr w,int width,float zoom)
    {
        sidebar=width;
        dpi=(int)Math.Round(zoom*100);
        if(reading || w==IntPtr.Zero || DateTime.UtcNow<next) return;
        next=DateTime.UtcNow.AddMinutes(2);
        reading=true;
        try
        {
            string version=await Task.Run(()=>
            {
                if(!Native.IsChat(w)) return "";
                using(var p=Process.GetProcessById(Native.Pid(w)))
                {
                    var m=Regex.Match(p.MainModule.FileName,@"(?i)OpenAI\.Codex_([0-9.]+)_");
                    return m.Success?m.Groups[1].Value:"";
                }
            });
            bool changed=client!="" && client!=version;
            if(version!="") client=version;
            if(changed) ClientFiles.Refresh();
            health=await Task.Run(()=>Ui.Health());
        }
        catch { health=Ui.T("检查暂不可用","Check unavailable"); }
        finally {reading=false;}
    }
    public static string Report()
    {
        var text=new List<string>();
        text.Add(Ui.Health());
        text.Add("");
        text.Add("Codex   "+(client==""?"—":client));
        text.Add(Ui.T("检测侧栏 / 缩放","Sidebar / scaling")+"   "+sidebar+" px / "+dpi+"%");
        text.Add(Ui.T("未匹配的悬停","Unmatched hovers")+"   "+missing);
        text.Add(Ui.T("接收 / 待选择 / 失败","Imports / choices / failures")+"   "+imports+" / "+choice+" / "+failures);
        text.Add(Ui.T("拖出待核对","Unconfirmed drops")+"   "+retries);
        text.Add("App Server   "+(ServerPulse.Online?Ui.T("已连接","Connected"):
            ServerPulse.Port==0?Ui.T("未开启","Off"):Ui.T("使用本地记录，正在重试","Using local history, retrying")));
        if(missing>0 || choice>0) text.Add(Ui.T("标题不完整或同名时，可从任务中心按日期选择。","Use dates in Activity for clipped or duplicate titles."));
        if(retries>0) text.Add(Ui.T("请先核对草稿，再从中转条重试。","Check your draft before retrying from the panel."));
        return String.Join(Environment.NewLine,text);
    }

    public static Version ReleaseTag(string address)
    {
        var match=Regex.Match(address??"",@"\Ahttps://github\.com/Chriscamellia/ChatRelay/releases/tag/v(\d+\.\d+\.\d+)\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        Version v;
        return match.Success && Version.TryParse(match.Groups[1].Value,out v)?v:null;
    }

    const string Releases="https://github.com/Chriscamellia/ChatRelay/releases/latest";
    public static async void CheckUpdate()
    {
        try
        {
            var remote=await Task.Run(()=>
            {
                var request=(HttpWebRequest)WebRequest.Create(Releases);
                request.Method="GET";
                request.UserAgent="ChatRelay/0.4";
                request.Timeout=10000;
                request.AllowAutoRedirect=false;
                request.UseDefaultCredentials=false;
                using(var response=(HttpWebResponse)request.GetResponse())
                {
                    var location=response.Headers["Location"];
                    if(location!=null && location.StartsWith("/",StringComparison.Ordinal))
                        location=new Uri(new Uri(Releases),location).AbsoluteUri;
                    return ReleaseTag(location);
                }
            });
            if(remote==null) throw new IOException();
            if(remote>new Version(Version.ToString(3)))
            {
                if(MessageBox.Show(Ui.T("发现新版本 ","New release ")+"v"+remote+
                    Ui.T("，打开 GitHub 下载页？"," · Open GitHub?"),"ChatRelay",MessageBoxButtons.YesNo,
                    MessageBoxIcon.Information)==DialogResult.Yes)
                    Process.Start(new ProcessStartInfo(Releases){UseShellExecute=true});
            }
            else MessageBox.Show(Ui.T("已是最新版本","Up to date")+"  ·  v"+Version.ToString(3),"ChatRelay");
        }
        catch { MessageBox.Show(Ui.T("暂时无法连接 GitHub，请稍后重试。","Cannot check GitHub right now. Try again later."),"ChatRelay"); }
    }

    public static void Options()
    {
        using(var dlg=new Form{Text=Ui.T("提醒与运行状态","Alerts and activity"),StartPosition=FormStartPosition.CenterScreen,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ClientSize=new Size(457,307),
            Font=new Font(Ui.FontFamily,10)})
        {
            dlg.AutoScaleDimensions=new SizeF(96,96);dlg.AutoScaleMode=AutoScaleMode.Dpi;
            var start=new NumericUpDown{Left=212,Top=22,Width=78,Maximum=23,
                Value=Math.Max(0,Math.Min(23,Preferences.Number("QuietStart",22)))};
            var end=new NumericUpDown{Left=321,Top=22,Width=78,Maximum=23,
                Value=Math.Max(0,Math.Min(23,Preferences.Number("QuietEnd",8)))};
            var quiet=new CheckBox{Left=20,Top=21,Width=184,Height=28,Text=Ui.T("每天免打扰（小时）","Quiet hours (daily)"),
                Checked=Preferences.Number("QuietStart",-1)>=0};
            var live=new CheckBox{Left=20,Top=97,Width=273,Text=Ui.T("连接本机 App Server 端口","Local App Server port"),Checked=ServerPulse.Port>0};
            var port=new NumericUpDown{Left=312,Top=96,Width=106,Maximum=65535,Minimum=1024,Value=ServerPulse.Port>0?ServerPulse.Port:4500};
            var apply=new Button{Text=Ui.T("保存","Save"),Left=330,Top=253,Width=100,Height=34,DialogResult=DialogResult.OK};
            var close=new Button{Text=Ui.T("取消","Cancel"),Left=216,Top=253,Width=100,Height=34,DialogResult=DialogResult.Cancel};
            dlg.Controls.AddRange(new Control[]{quiet,start,end,live,port,apply,close,
                new Label{Left=297,Top=25,Text="–",AutoSize=true},
                new Label{Left=22,Top=56,Width=410,Height=36,Text=Ui.T("跨午夜可用。相同时间表示关闭，仅保留消息列表。","Overnight supported. Equal hours turn quiet mode off.")},
                new Label{Left=22,Top=137,Width=408,Height=110,Text=Ui.T(
                    "实验功能，仅连接你指定的 127.0.0.1 端口。需已有可信的 Codex 服务。不会启动服务、恢复聊天或批准请求。未收到桌面端事件时继续使用本机记录。",
                    "Experimental. Connect only to a trusted, existing Codex service on 127.0.0.1. Never starts a server, resumes chats or grants approvals. Falls back to local history.")}});
            dlg.AcceptButton=apply;dlg.CancelButton=close;
            if(dlg.ShowDialog()!=DialogResult.OK) return;
            Preferences.SetNumber("QuietStart",quiet.Checked?(int)start.Value:-1);
            Preferences.SetNumber("QuietEnd",quiet.Checked?(int)end.Value:-1);
            int nextPort=live.Checked?(int)port.Value:0;
            Preferences.SetNumber("ServerPort",nextPort);
            if(nextPort!=ServerPulse.Port) ServerPulse.Configure(nextPort);
        }
    }
    public static void Show()
    {
        string report;
        try { report=Report(); }
        catch {report=Ui.T("本机检查暂不可用","Local check unavailable");}
        if(MessageBox.Show(report+Environment.NewLine+Environment.NewLine+
            Ui.T("导出这份匿名诊断？","Export this anonymous report?"),"ChatRelay",
            MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        using(var save=new SaveFileDialog{Filter="Text (*.txt)|*.txt",FileName="ChatRelay-diagnostics.txt",DefaultExt="txt"})
        {
            if(save.ShowDialog()!=DialogResult.OK) return;
            try {File.WriteAllText(save.FileName,report,new UTF8Encoding(true));}
            catch {MessageBox.Show(Ui.T("未能保存诊断","Could not save report"),"ChatRelay");}
        }
    }
}
