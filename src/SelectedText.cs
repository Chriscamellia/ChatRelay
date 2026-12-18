using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

// Read the one explicit selection in a foreground client document. Never
// request DocumentRange, enumerate replies, read a password, or copy via keys.
static class SelectedText
{
    internal const int Limit=512*1024;
    internal static string Accept(string value)
    {
        if(String.IsNullOrWhiteSpace(value) || value.Length>Limit || value.Contains('\0')) return null;
        string text=value.Trim();
        if(Relay.IsDeepLink(text) || text.StartsWith("chatgpt-conversation://",StringComparison.OrdinalIgnoreCase))
            return null;
        return value;
    }

    internal static bool CanDrop(IDataObject data,DragDropEffects effects)
    {
        try
        {
            return (effects&DragDropEffects.Copy)!=0 && data!=null &&
                data.GetDataPresent(DataFormats.UnicodeText,false) &&
                !data.GetDataPresent(DataFormats.FileDrop,false);
        }
        catch {return false;}
    }
    internal static string Drop(IDataObject data)
    {
        try
        {
            if(!CanDrop(data,DragDropEffects.Copy)) return null;
            return Accept(data.GetData(DataFormats.UnicodeText,false) as string);
        }
        catch {return null;}
    }

    internal static string Read(IntPtr window)
    {
#if RELAY_TESTS
        return null;
#else
        try
        {
            if(window==IntPtr.Zero || Native.GetForegroundWindow()!=window ||
                !Native.IsChat(window) || Native.IsIconic(window)) return null;
            var top=AutomationElement.FromHandle(window);
            int pid=Native.Pid(window);
            var focused=AutomationElement.FocusedElement;
            if(focused!=null && (focused.Current.IsPassword || focused.Current.ControlType==ControlType.Edit)) return null;
            var docs=top.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Document));
            string selected=null;
            foreach(AutomationElement doc in docs)
            {
                object pattern;
                if(doc.Current.ProcessId!=pid || doc.Current.IsOffscreen || doc.Current.IsPassword ||
                    !doc.TryGetCurrentPattern(TextPattern.Pattern,out pattern)) continue;
                var p=(TextPattern)pattern;
                if(p.SupportedTextSelection==SupportedTextSelection.None) continue;
                var ranges=p.GetSelection();
                if(ranges.Length!=1 || ranges[0].GetBoundingRectangles().Length==0) continue;
                var element=ranges[0].GetEnclosingElement();
                if(element==null || element.Current.ProcessId!=pid || element.Current.IsPassword ||
                    element.Current.IsOffscreen || element.Current.ControlType==ControlType.Edit) continue;
                var value=Accept(ranges[0].GetText(Limit+1));
                if(value==null) continue;
                if(selected!=null && selected!=value) return null;
                selected=value;
            }
            return Native.GetForegroundWindow()==window?selected:null;
        }
        catch {return null;}
#endif
    }
}

partial class Relay
{
    long showSelection;
    bool CanReceiveText(DragEventArgs e)
    {
        return !Preferences.Privacy && !busy && !previewing && !picking && !fromSidebar &&
            waiting!=null && waiting.Passive && !waiting.Reading &&
            waiting.Window==Native.GetForegroundWindow() && SelectedText.CanDrop(e.Data,e.AllowedEffect);
    }
    void ShowSelectionPad(IntPtr window)
    {
        if(window==IntPtr.Zero || busy || picking || previewing || Preferences.Privacy) return;
        showSelection=0;
        ClearItem();
        OfferText(new DragSource{Owner=SessionOwner()},new SidebarRelease{Window=window},
            new SidebarDecision{Route=LinkRoute.Cloud});
        if(waiting!=null) Adjust();
        Invalidate();
    }

    async void TakeSelection(PendingShare state)
    {
        if(state==null || state!=waiting || state.Reading || !state.Passive || Preferences.Privacy) return;
        state.Reading=true;
        state.Note="";
        Invalidate();
        string value=null;
        try
        {
            var read=Task.Run(()=>SelectedText.Read(state.Window));
            if(await Task.WhenAny(read,Task.Delay(1400))==read) value=await read;
        }
        catch {}
        if(IsDisposed || waiting!=state) return;
        state.Reading=false;
        ReceiveSelection(state,value);
    }

    bool ReceiveSelection(PendingShare state,string text)
    {
        if(state==null || state!=waiting || !state.Passive || Preferences.Privacy || busy || IsDisposed ||
            Native.GetForegroundWindow()!=state.Window || state.Owner!=SessionOwner()) return false;
        if(SelectedText.Accept(text)!=null)
        {
            if(StageText(text)) return true;
        }
        state.Note=Ui.T("未读取到选区，请直接拖文字","No selection. Drag text here.");
        Invalidate();
        return false;
    }

    internal bool StageText(string text)
    {
        if(Preferences.Privacy || busy || previewing || picking || IsDisposed || SelectedText.Accept(text)==null)
            return false;
        var existing=SharedLink.Parse(text);
        if(existing!=null) return StageShared(existing);
        try
        {
            var draft=RelayDraft.Snippet(Ui.T("选中的文字","Selected text"),text);
            ClearItem();
            StageDraft(draft,null);
            Reveal();
            return true;
        }
        catch(InvalidOperationException ex){Hint(ex.Message);Reveal();return false;}
    }
}
