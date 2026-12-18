using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

static class Preferences
{
    public static bool Flag(string name, bool fallback=false)
    {
#if RELAY_TESTS
        return fallback;
#else
        try { return (int)Registry.GetValue(ClientFiles.Settings,name,fallback?1:0)!=0; }
        catch { return fallback; }
#endif
    }
    public static void Set(string name,bool value)
    {
#if !RELAY_TESTS
        try {Registry.SetValue(ClientFiles.Settings,name,value?1:0,RegistryValueKind.DWord);} catch {}
#endif
    }
    public static int Number(string name,int fallback)
    {
#if RELAY_TESTS
        return fallback;
#else
        try { return (int)Registry.GetValue(ClientFiles.Settings,name,fallback); }
        catch { return fallback; }
#endif
    }
    public static void SetNumber(string name,int value)
    {
#if !RELAY_TESTS
        try { Registry.SetValue(ClientFiles.Settings,name,value,RegistryValueKind.DWord); } catch {}
#endif
    }
    public static bool Privacy = Flag("Privacy");
}

partial class Relay
{
    sealed class DragSource
    {
        internal string Owner="", Title="", ExactId="";
        internal bool Reliable,Accessible;
        internal SidebarHint Hint;
    }

    Task<DragSource> sourceRead;
    ChatRef loaded;
    List<ChatRef> choices;
    int revision;
    bool loading;
    bool legacy=Preferences.Flag("LegacyMenu");
    ShareKind kind=ShareKind.Markdown;
    bool PermitLocal { get { return tips!=null && tips.PermitLocal; } }

    // Accept the actual OLE drop coordinate when the client offers a drag.
    // The polling path below also handles clients that just move sidebar rows.
    // Never deserialize arbitrary drag objects or trust an external text payload.
    bool CanTakeDrop(DragEventArgs e)
    {
        return !busy && !legacy && picking && fromSidebar && sourceRead!=null &&
            DropEffect(e.AllowedEffect)!=DragDropEffects.None && Bounds.Contains(e.X,e.Y)
            && host==Native.GetForegroundWindow() && !Native.Down(27);
    }
    internal static DragDropEffects DropEffect(DragDropEffects allowed)
    {
        return (allowed & DragDropEffects.Copy)!=0?DragDropEffects.Copy:(allowed & DragDropEffects.Link);
    }
    protected override void OnDragEnter(DragEventArgs e) { OnDragOver(e); }
    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effect=CanReceiveText(e)?DragDropEffects.Copy:CanTakeDrop(e)?DropEffect(e.AllowedEffect):DragDropEffects.None;
    }
    protected override void OnDragDrop(DragEventArgs e)
    {
        if(CanReceiveText(e))
        {
            e.Effect=ReceiveSelection(waiting,SelectedText.Drop(e.Data))?DragDropEffects.Copy:DragDropEffects.None;
            return;
        }
        if(!CanTakeDrop(e)) { e.Effect=DragDropEffects.None;return; }
        e.Effect=DropEffect(e.AllowedEffect);
        var spot=Units(PointToClient(new Point(e.X,e.Y)));
        var snapshot=sourceRead;
        sourceRead=null;
        fromSidebar=picking=dragTarget=pressed=false;
        SidebarDrop(snapshot,DropKind(spot.X,spot.Y,MainLink),SidebarHint.FromDrop(e.Data));
    }

    // Capture the original row at button-down. All continuations work from this
    // snapshot. A pointer move cannot retarget an import after button-up.
    async Task<DragSource> Snapshot(IntPtr window, Rectangle sidebar, Point origin, float dpi)
    {
        var source=new DragSource();
        Bitmap frame=null;
        try
        {
            var scope=Task.Run(()=>SessionOwner());
            var reading=SidebarRow.Lookup(window,sidebar,origin,dpi);
            var strip=Rectangle.Intersect(sidebar,new Rectangle(sidebar.Left+U(9),origin.Y-U(19),
                Math.Max(1,sidebar.Width-U(38)),U(38)));
            if(strip.Width>60 && strip.Height>10 && Native.GetForegroundWindow()==window)
                frame=Grab(strip);
            source.Owner=await scope;
            var row=await reading;
            if(row!=null && row.Contains(origin.Y))
            {
                source.Title=row.Name;
                source.Accessible=true;
                source.ExactId=row.ChatId;
                source.Hint=row.Hint;
                source.Reliable=!row.Name.EndsWith("…") && !row.Name.EndsWith("...");
            }
            else if(frame!=null)
            {
                var text=(await TipVision.Read(frame)).Where(x=>Math.Abs(x.Y-frame.Height/2)<16*dpi)
                    .OrderBy(x=>Math.Abs(x.Y-frame.Height/2)).ThenBy(x=>x.X).FirstOrDefault();
                if(text!=null)
                {
                    source.Title=text.Text.TrimEnd(' ','·','•','…');
                    // OCR may be clipped. Only exact, corroborated titles can
                    // bypass the picker when UI Automation is unavailable.
                    source.Reliable=source.Title.Length>=4 && text.Right<frame.Width-12*dpi &&
                        tips!=null && tips.Corroborates(window,origin,source.Title);
                }
            }
        }
        catch { /* No chance of exporting a guessed source. Offer a picker. */ }
        finally { if(frame!=null) frame.Dispose(); }
        return source;
    }

    internal static ShareKind DropKind(int x,int y,bool preferLink)
    {
        if(y<=103) return (x>=194?!preferLink:preferLink)?ShareKind.Link:ShareKind.Markdown;
        return x<75?ShareKind.Last:x<145?ShareKind.Five:x<215?ShareKind.Handoff:ShareKind.Files;
    }

    async void LoadTransfer(Task<DragSource> read,ChatRef selected,ShareKind mode,SidebarRelease drop=null)
    {
        StopWaiting();
        int generation=++revision;
        bool permit=PermitLocal;
        busy=loading=true;
        choices=null;
        // A new source invalidates A immediately. A conversion of the same
        // staged item only replaces it after successfully validating the scope.
        var replacing=selected!=null && selected==loaded && payload.Length!=0?staged:null;
        if(replacing==null)
        {
            staged=null;
            shared=null;
            payload=url=body=rowTitle="";
            loaded=null;
        }
        fold=false;
        Hint(Ui.T("正在后台接收…","Loading in background…"));
        expandedUntil=session.ElapsedMilliseconds+12000;
        if(active && Native.GetForegroundWindow()==host) Adjust();
        try
        {
            if(selected==null)
            {
                if(read==null) throw new InvalidOperationException(Ui.T("请重新拖动聊天","Drag the chat again"));
                var source=await read;
                if(generation!=revision || IsDisposed) return;
                if(drop==null) throw new InvalidOperationException(Ui.T("请重新拖动聊天","Drag the chat again"));
                var decision=await Task.Run(()=>DecideDrop(source,drop,permit));
                if(generation!=revision || IsDisposed) return;
                switch(decision.Route)
                {
                    case LinkRoute.Local:
                        selected=decision.Row;
                        break;
                    case LinkRoute.ExistingShare:
                        if(Preferences.Privacy || mode!=ShareKind.Link)
                            throw new InvalidOperationException(Ui.T("请用自动链接接收分享","Use Auto link for shares"));
                        InstallShare(decision.Link);
                        return;
                    case LinkRoute.Unverified:
                    case LinkRoute.Cloud:
                        OfferText(source,drop,decision);
                        return;
                    case LinkRoute.Pick:
                        // A clipped or OCR-only name can overlap a local chat
                        // even when the dragged row is a cloud conversation.
                        if(mode==ShareKind.Link && !Preferences.Privacy &&
                            (!source.Reliable || !decision.Candidates.Any(item=>
                                String.Equals(item.Title.Trim(),source.Title.Trim(),StringComparison.Ordinal))))
                            OfferText(source,drop,decision);
                        else OfferChoices(decision.Candidates,mode);
                        return;
                    case LinkRoute.Denied:
                        throw new InvalidOperationException(Ui.T("无可用的本地来源，请核对工作区","Check the source workspace"));
                    case LinkRoute.Stale:
                        throw new InvalidOperationException(Ui.T("来源已改变，请重选聊天","Source changed. Choose the chat again."));
                    default:
                        throw new InvalidOperationException(Ui.T("来源信息不一致，请重新拖动","Conflicting sources. Drag again."));
                }
            }
            if(replacing!=null && permit && selected.Owner!=SessionOwner())
            {
                var original=selected;
                selected=await Task.Run(()=>Catalog.List(true,SessionOwner())
                    .SingleOrDefault(r=>r.Id==original.Id && r.Workspace==original.Workspace));
            }
            var draft=await Task.Run(()=>RelayDraft.Read(selected,mode,permit));
            if(generation!=revision || IsDisposed || (selected.Local && !PermitLocal)) return;
            StageDraft(draft,replacing);
        }
        catch(InvalidOperationException e)
        {
            Diagnostics.Failed();
            if(generation==revision) Hint(Transcript.Abbreviate(e.Message,52));
        }
        catch(Exception)
        {
            Diagnostics.Failed();
            if(generation==revision) Hint(Ui.T("本机读取失败 · 见兼容性检查","Cannot read history · See diagnostics"));
        }
        finally
        {
            if(generation==revision && !IsDisposed)
            {
                busy=loading=false;
                pressed=Native.Down(1);
                Reveal();
            }
        }
    }

    void OfferChoices(List<ChatRef> rows,ShareKind mode)
    {
        Diagnostics.Choice();
        choices=rows;
        kind=mode;
        Hint(rows.Count>1?Ui.T("同名聊天 · 点击选择来源","Same name · Choose source"):
            Ui.T("点击确认来源聊天","Click to confirm the source"));
    }

    void ChooseSource()
    {
        if(choices==null || choices.Count==0) return;
        try
        {
            if(choices[0].Owner!=ChatData.Owner() || (!PermitLocal && choices.Any(c=>c.Local)))
            { Reset();return; }
        }
        catch { Reset();return; }
        var popup=new ContextMenuStrip { ShowImageMargin=false };
        var batch=choices;
        if(kind==ShareKind.Link && !Preferences.Privacy)
        {
            var window=host;
            var cloud=popup.Items.Add(Ui.T("云端聊天 · 接收选区","Cloud chat · Receive selection"));
            cloud.Click+=(s,e)=>
            {
                if(choices!=batch || busy || Preferences.Privacy || batch[0].Owner!=SessionOwner()) return;
                choices=null;
                OfferText(new DragSource{Owner=batch[0].Owner},new SidebarRelease{Window=window},
                    new SidebarDecision{Route=LinkRoute.Cloud,Candidates=batch});
                Reveal();
            };
            popup.Items.Add(new ToolStripSeparator());
        }
        foreach(var candidate in batch.Take(14))
        {
            var item=popup.Items.Add((Preferences.Privacy?Ui.T("聊天","Chat"):BubbleInfo.Clean(candidate.Title,44)).Replace("&","&&")+
                "     "+candidate.Caption.Replace("&","&&"));
            item.Click+=(s,e)=>{if(choices==batch && !busy) LoadTransfer(null,candidate,kind);};
        }
        popup.Items.Add(Ui.T("搜索全部聊天…","Search all chats…"),null,(s,e)=>OpenHub(2));
        bgMenu=true;
        popup.Closed+=(s,e)=>{bgMenu=false;BeginInvoke((MethodInvoker)(()=>popup.Dispose()));};
        popup.Show(this,new Point(0,Height));
    }

    ToolStripMenuItem FlagItem(string name,string title,bool value,Action<bool> action)
    {
        var item=new ToolStripMenuItem(title){Checked=value,CheckOnClick=true};
        item.Click+=(s,e)=>{Preferences.Set(name,item.Checked);action(item.Checked);};
        return item;
    }

    void TransferMenu()
    {
        var options=new ToolStripMenuItem(Ui.T("中转选项","Transfer options"));
        options.DropDownItems.Add(FlagItem("PrimaryAuto",Ui.T("大区优先使用自动链接","Auto link in the main drop zone"),
            primaryAuto,x=>primaryAuto=x));
        options.DropDownItems.Add(FlagItem("LegacyMenu",Ui.T("旧版菜单接收（会操作鼠标）","Legacy import (moves pointer)"),
            legacy,x=>legacy=x));
        options.DropDownItems.Add(FlagItem("PasteOnDrop",Ui.T("兼容拖出（自动粘贴）","Paste on drop"),
            manualMode,x=>manualMode=x));
        foreach(ShareKind value in Enum.GetValues(typeof(ShareKind)))
        {
            var option=options.DropDownItems.Add(Handoff.Label(value));
            option.Click+=(s,e)=>{if(loaded!=null && !busy) LoadTransfer(null,loaded,value);};
            options.DropDownOpening+=(s,e)=>option.Enabled=loaded!=null && !busy;
        }
        menu.Items.Add(options);
    }

    // Some rich editors accept an OLE drop before inserting it. Only clear
    // content automatically on positive evidence from the focused composer.
    internal static bool ContainsDrop(string draft,string text)
    {
        return !String.IsNullOrWhiteSpace(text) && !String.IsNullOrEmpty(draft) &&
            draft.Replace("\r","").Contains(text.Replace("\r",""));
    }

    async Task<bool> DropVisible(IntPtr target,Point point,string text,bool limitToPanel=true)
    {
        if(target==IntPtr.Zero || !Native.IsChat(target)) return false;
        foreach(int delay in new[]{40,110,210})
        {
            await Task.Delay(delay);
            if(IsDisposed || limitToPanel && payload!=text || Native.GetForegroundWindow()!=target ||
               Native.GetAncestor(Native.WindowFromPoint(point),2)!=target) return false;
            var check=Task.Run(()=>ContainsDrop(Composer.Read(target,point),text));
            if(await Task.WhenAny(check,Task.Delay(240))!=check) return false;
            if(await check) return true;
        }
        return false;
    }

    internal static bool Inserted(string before,string after,string text)
    {
        if(before==null || after==null || String.IsNullOrWhiteSpace(text)) return false;
        before=before.Replace("\r","");
        after=after.Replace("\r","");
        text=text.Replace("\r","");
        if(after.Length!=before.Length+text.Length) return false;
        int at=0;
        while(at<=before.Length)
        {
            at=after.IndexOf(text,at,StringComparison.Ordinal);
            if(at<0) return false;
            if(after.Remove(at,text.Length)==before) return true;
            at++;
        }
        return false;
    }
}

static class Composer
{
    // Only read a focused editable control belonging to the drop target. Never
    // guess using the pointer shape, click another window, or submit anything.
    public static string Read(IntPtr host,Point p)
    {
        try
        {
            if(host==IntPtr.Zero || host!=Native.GetForegroundWindow()) return null;
            var e=System.Windows.Automation.AutomationElement.FocusedElement;
            if(e==null) return null;
            var c=e.Current;
            if(c.IsPassword || !c.IsEnabled || c.IsOffscreen || !c.HasKeyboardFocus ||
               !c.BoundingRectangle.Contains(p.X,p.Y) || c.ProcessId!=Native.Pid(host)) return null;
            object pattern;
            if(e.TryGetCurrentPattern(System.Windows.Automation.ValuePattern.Pattern,out pattern))
            {
                var value=((System.Windows.Automation.ValuePattern)pattern).Current;
                if(!value.IsReadOnly) return value.Value;
            }
            if(e.TryGetCurrentPattern(System.Windows.Automation.TextPattern.Pattern,out pattern))
            {
                var range=((System.Windows.Automation.TextPattern)pattern).DocumentRange;
                object readOnly=range.GetAttributeValue(System.Windows.Automation.TextPattern.IsReadOnlyAttribute);
                if(readOnly is bool && !(bool)readOnly) return range.GetText(1048576);
            }
        }
        catch {}
        return null;
    }
}
