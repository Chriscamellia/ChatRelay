using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

// Only a status control inside a chat ListItem represents that chat. The
// desktop client also puts identical busy glyphs on collapsible group headers.
// Nothing here selects a row, takes focus or reads the screen buffer.
sealed class SidebarActivity
{
    internal sealed class Mark
    {
        internal string Title="", Id="";
        internal bool Busy;
    }

    static readonly HashSet<string> labels=new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "处理中","處理中","正在处理","正在處理","进行中","進行中","工作中","运行中","執行中",
        "Working","Processing","In progress","Running","Working on it","処理中","実行中","작업 중","처리 중","실행 중",
        "En cours","En proceso","In Bearbeitung","In corso","Em andamento","В процессе","Memproses"
    };

    internal static bool IsBusy(string label)
    {
        return label!=null && labels.Contains(label.Trim().TrimEnd('.','…').Trim());
    }

    static readonly PropertyCondition items=new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem);
    static readonly Condition statuses=new OrCondition(
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.StatusBar),
        new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ProgressBar));
#if !RELAY_TESTS
    static int reading;
#endif

    static void Inspect(IntPtr handle,int pid,List<Mark> result)
    {
        if(handle==IntPtr.Zero || Native.Pid(handle)!=pid || !Native.IsChat(handle)) return;
        var window=AutomationElement.FromHandle(handle);
        var box=window.Current.BoundingRectangle;
        if(box.IsEmpty || box.Width<380) return;
        double dpi=Math.Max(1,Native.GetDpiForWindow(handle)/96d);
        var fields=new CacheRequest();
        fields.Add(AutomationElement.NameProperty);
        fields.Add(AutomationElement.BoundingRectangleProperty);
        fields.Add(AutomationElement.ProcessIdProperty);
        fields.Add(AutomationElement.AutomationIdProperty);
        fields.Add(AutomationElement.IsOffscreenProperty);
        using(fields.Activate())
        {
            var rows=window.FindAll(TreeScope.Descendants,items);
            foreach(AutomationElement element in rows)
            {
                if(result.Count>=256) return;
                try
                {
                    var row=element.Cached;
                    var r=row.BoundingRectangle;
                    if(row.ProcessId!=pid || r.IsEmpty || r.Width<75*dpi || r.Width>560*dpi ||
                        r.Height<14*dpi || r.Height>53*dpi || r.Left<box.Left-4*dpi ||
                        r.Left>box.Left+135*dpi || r.Right>box.Left+Math.Min(620*dpi,box.Width*.68)) continue;
                    string title=(row.Name??"").Trim();
                    if(title.Length==0 || title.Length>512 || title.Contains("\n")) continue;
                    var id=SidebarHint.Parse(row.AutomationId);
                    if(id.Kind==SidebarKind.Cloud || id.Kind==SidebarKind.Shared) continue;
                    bool busy=false,unknown=false;
                    foreach(AutomationElement control in element.FindAll(TreeScope.Descendants,statuses))
                    {
                        var status=control.Cached;
                        var rect=status.BoundingRectangle;
                        if(status.ProcessId!=pid || rect.IsEmpty || !r.IntersectsWith(rect) || rect.Width>64*dpi) continue;
                        if(IsBusy(status.Name)) busy=true;
                        else unknown=true;
                    }
                    if(!busy && (row.IsOffscreen || unknown || Native.IsIconic(handle))) continue;
                    result.Add(new Mark{Title=title,Id=id.Id,Busy=busy});
                }
                catch(ElementNotAvailableException) { }
            }
        }
    }

    static List<Mark> Capture()
    {
        var result=new List<Mark>();
        int session;
        using(var current=Process.GetCurrentProcess()) session=current.SessionId;
        foreach(string name in new[]{"ChatGPT","Codex"})
            foreach(var p in Process.GetProcessesByName(name))
                using(p)
                    try
                    {
                        if(p.SessionId!=session || p.MainWindowHandle==IntPtr.Zero) continue;
                        Inspect(p.MainWindowHandle,p.Id,result);
                    }
                    catch { /* The sidebar may be minimized, virtualized or gone. */ }
        return result;
    }

    // A slow accessibility provider must never block the tray or accumulate
    // background work. An unavailable snapshot falls back to turn activity.
    internal static List<Mark> Sample()
    {
#if RELAY_TESTS
        // Never query the user's desktop in the fixture suite.
        return new List<Mark>();
#else
        if(Preferences.Privacy || Interlocked.CompareExchange(ref reading,1,0)!=0) return new List<Mark>();
        var worker=Task.Run(()=>
        {
            try {return Capture();}
            catch {return new List<Mark>();}
            finally {Interlocked.Exchange(ref reading,0);}
        });
        return worker.Wait(480)?worker.Result:new List<Mark>();
#endif
    }

    // Some client builds expose "Complete titleComplete tit…" as the
    // accessible name. Accept only a full known title followed by a second
    // rendering of the *same* title. Literal titles always win.
    internal static string Caption(string raw,IEnumerable<string> titles)
    {
        string value=(raw??"").Trim();
        if(value.Length<6 || value.Length>1024) return value;
        int tail=value.EndsWith("…",StringComparison.Ordinal)?1:value.EndsWith("...",StringComparison.Ordinal)?3:0;
        string plain=value.Substring(0,value.Length-tail).TrimEnd(),found="";
        foreach(string t in titles)
        {
            string title=(t??"").Trim();
            if(title==value) return value;
            if(title.Length<3 || plain.Length<=title.Length || !plain.StartsWith(title,StringComparison.Ordinal)) continue;
            string extra=plain.Substring(title.Length).TrimStart();
            if(extra.Length<3 || !title.StartsWith(extra,StringComparison.Ordinal) ||
                (tail==0 && extra!=title)) continue;
            if(found!="" && found!=title) return value;
            found=title;
        }
        return found==""?value:found;
    }

    internal static void Match(List<TaskEntry> tasks,List<Mark> marks)
    {
        var names=tasks.ToLookup(t=>t.Row.Title.Trim(),StringComparer.Ordinal);
        foreach(var mark in marks)
        {
            // Never resolve a same-name pair by display order. A single
            // active turn can disambiguate a busy row from older chats.
            var candidates=mark.Id!="" ? tasks.Where(t=>String.Equals(t.Row.Id,mark.Id,StringComparison.OrdinalIgnoreCase)).ToList()
                : names[names.Contains(mark.Title)?mark.Title:Caption(mark.Title,names.Select(g=>g.Key))].ToList();
            if(candidates.Count>1 && mark.Busy)
                candidates=candidates.Where(t=>t.Row.State=="inProgress" && !t.Stale).ToList();
            if(candidates.Count!=1) continue;
            var entry=candidates[0];
            if(mark.Busy) entry.Spinner=true;
            else if(entry.Spinner!=true) entry.Spinner=false;
        }
    }
}
