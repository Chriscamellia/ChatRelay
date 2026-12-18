using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// The default for cloud rows is a passive text target. Only an explicit
// click on the link button may start the short-lived clipboard listener.
partial class Relay
{
    sealed class SidebarRelease
    {
        internal IntPtr Window;
        internal SidebarHint Evidence;

    }
    sealed class PendingShare
    {
        internal IntPtr Window;
        internal string Owner,Title;
        internal bool Identified;
        internal List<ChatRef> Candidates;
        internal readonly ShareCapture Capture=new ShareCapture();
        internal int Seconds;
        internal long Next;
        internal bool Verifying, Away, CheckingOwner, Reading;
        internal string Note="";
        internal bool Passive {get {return Seconds<0;}}
        internal long NextOwnerCheck;
    }
    PendingShare waiting;
    bool primaryAuto=Preferences.Flag("PrimaryAuto",true);
    bool primaryText=Preferences.Flag("PrimaryText");
    bool MainLink {get {return legacy?link:primaryAuto || (!primaryText && link);}}

    void SidebarDrop(Task<DragSource> read,ShareKind mode,SidebarHint hint)
    {
        CloseReceiver();
        var ticket=new SidebarRelease{Window=host,Evidence=hint};
        LoadTransfer(read,null,mode,ticket);
    }

    static string SessionOwner()
    {
        try {return ChatData.Owner();}
        catch {return "";}
    }

    static SidebarDecision DecideDrop(DragSource source,SidebarRelease drop,bool permit)
    {
        string now=SessionOwner();
        if(source.Owner!=now) return new SidebarDecision{Route=LinkRoute.Stale};
        var hint=SidebarHint.Combine(source.Hint,drop.Evidence);
        if(!String.IsNullOrEmpty(source.ExactId))
            hint=SidebarHint.Combine(hint,new SidebarHint{Id=source.ExactId});
        var local=new List<ChatRef>();
        bool knownCloud=false;
        if(hint.Kind!=SidebarKind.Cloud && hint.Kind!=SidebarKind.Shared && hint.Kind!=SidebarKind.Conflict)
        {
            try { local=Catalog.List(true,source.Owner); }
            catch (System.IO.IOException)
            {
                // Some installations have cloud chats and no local index.
                // Only offer the share workflow. Do not invent a thread ID.
            }
            knownCloud=hint.Id=="" && CloudTitles.Contains(source.Owner,source.Title);
            if(source.Accessible && !knownCloud)
            {
                string title=SidebarActivity.Caption(source.Title,local.Select(r=>r.Title));
                if(title!=source.Title)
                {
                    source.Title=title;
                    source.Reliable=true;
                    knownCloud=hint.Id=="" && CloudTitles.Contains(source.Owner,title);
                }
            }
        }
        if(hint.Kind==SidebarKind.Local && drop.Evidence!=null && drop.Evidence.Kind==SidebarKind.Local &&
           String.IsNullOrEmpty(source.ExactId) && source.Reliable &&
           !local.Any(x=>x.Id.Equals(hint.Id,StringComparison.OrdinalIgnoreCase) &&
                x.Title.Trim().Equals(source.Title.Trim(),StringComparison.Ordinal)))
            return new SidebarDecision{Route=LinkRoute.Conflict};
        if(now!=SessionOwner()) return new SidebarDecision{Route=LinkRoute.Stale};
        return SidebarDecision.Decide(hint,source.Title,source.Reliable,local,permit,knownCloud);
    }

    void OfferText(DragSource source,SidebarRelease drop,SidebarDecision decision)
    {
        if(drop.Window==IntPtr.Zero)
        {
            Hint(Ui.T("请重新拖动聊天","Drag the chat again"));
            return;
        }
        if(Preferences.Privacy)
        {
            Hint(Ui.T("请关闭隐私模式后再拖入云端聊天","Disable privacy mode to receive a shared link"));
            return;
        }
        StopWaiting();
        waiting=new PendingShare{Window=drop.Window,Owner=source.Owner,
            Title=BubbleInfo.Clean(source.Title??"",64),Identified=decision.Route==LinkRoute.Cloud,
            Candidates=decision.Candidates};
        waiting.Seconds=-1;
        expandedUntil=session.ElapsedMilliseconds+120000;
        fold=false;
        kind=ShareKind.Link;
        Invalidate();
    }

    void StopWaiting()
    {
        if(waiting!=null) waiting.Capture.Cancel();
        waiting=null;
    }

    void RestartWait()
    {
        if(waiting==null || waiting.Verifying || Preferences.Privacy || host!=waiting.Window) return;
        var state=waiting;
        if(state.Owner!=SessionOwner()){Reset();return;}
        state.Capture.Start(session);
        state.Next=0;
        state.Seconds=60;
        Invalidate();
    }

    void LocalInstead()
    {
        if(waiting==null) return;
        var rows=waiting.Candidates;
        StopWaiting();
        if(rows!=null && rows.Count>0)
        {
            choices=rows;
            Hint(Ui.T("点击确认来源聊天","Click to confirm the source"));
            ChooseSource();
        }
        else
        {
            Reset();
            OpenHub(2);
        }
    }

    // A user may sign out in the same top-level window. Keep the title and
    // receiver tied to the original account, even when no copy is made.
    async void CheckOwner(PendingShare state)
    {
        state.CheckingOwner=true;
        string current=await Task.Run(()=>SessionOwner());
        state.CheckingOwner=false;
        if(!IsDisposed && waiting==state && current!=state.Owner) Reset();
    }

    void PollWaiting(IntPtr foreground)
    {
        var state=waiting;
        if(state==null || state.Verifying || state.Reading) return;
        if(Preferences.Privacy || Native.Down(27))
        {
            Reset();
            return;
        }
        long now=session.ElapsedMilliseconds;
        bool away=foreground!=state.Window || !Visible || busy || picking || previewing;
        if(away!=state.Away)
        {
            // Never consume content copied while another window had focus,
            // even when both focus transitions fit inside a polling interval.
            state.Capture.IgnoreCurrent();
            state.Away=away;
        }
        if(now<state.Next) return;
        state.Next=now+130;
        if(state.Passive)
        {
            if(now>expandedUntil) {Reset();return;}
            if(!state.CheckingOwner && now>=state.NextOwnerCheck)
            {
                state.NextOwnerCheck=now+1500;
                CheckOwner(state);
            }
            return;
        }
        int seconds=state.Capture.Remaining(now);
        if(state.Seconds!=seconds)
        {
            state.Seconds=seconds;
            Invalidate();
            if(seconds==0) expandedUntil=now+11000;
        }
        if(!state.CheckingOwner && now>=state.NextOwnerCheck)
        {
            state.NextOwnerCheck=now+1500;
            CheckOwner(state);
        }
        if(seconds==0)
        {
            if(now>expandedUntil) Reset();
            return;
        }
        // The clipboard reader has its own process, owner, format, length and
        // sequence checks. A same-app second window cannot satisfy this wait.
        if(away || state.CheckingOwner) return;
        var result=state.Capture.Poll(session,state.Window);
        if(result!=null) CompleteAutomaticShare(state,result,foreground);
    }

    async void CompleteAutomaticShare(PendingShare state,SharedLink value,IntPtr foreground)
    {
        if(state==null || state!=waiting || state.Verifying || state.Seconds<=0 || value==null || foreground!=state.Window) return;
        state.Verifying=true;
        state.Capture.Cancel();
        var generation=revision;
        var current=await Task.Run(()=>SessionOwner());
        if(generation!=revision || state!=waiting || IsDisposed) return;
        if(current!=state.Owner || Preferences.Privacy || busy || picking || previewing)
        {
            Reset();
            return;
        }
        // A share UUID is not a conversation ID. Attribute the result only
        // to the official link, never to a guessed title or old local record.
        if(!StageShared(value)) Reset();
    }

    void DrawWait(Graphics g)
    {
        var state=waiting;
        if(state.Passive)
        {
            Label(g,Ui.T("私密选文","Selected text"),13,36,5,123,26,Ink,true);
            Label(g,Ui.T("链接 60 秒","Link · 60s"),11,169,5,87,26,Teal,true);
            Label(g,"×",17,264,5,21,25,Ink);
            using(var shape=Shape(new RectangleF(9,36,272,60),10))
            using(var bg=new SolidBrush(Color.FromArgb(224,243,236))) g.FillPath(bg,shape);
            Label(g,state.Reading?Ui.T("正在读取选区…","Reading selection…"):
                Ui.T("拖入正文，或选好后点这里","Drop text or click after selecting"),12,18,37,255,26,Teal,true);
            Label(g,state.Note!=""?state.Note:Ui.T("仅读取当前选区，不创建链接","Selected text · No sharing"),10.8f,18,64,186,23,Ink);
            Label(g,Ui.T("选本地","Local"),11,209,64,68,23,Teal,true);
            return;
        }
        bool running=state.Seconds>0;
        Label(g,state.Identified?Ui.T("云端分享","Cloud share"):Ui.T("等待分享","Share link"),
            13,36,5,130,26,Ink,true);
        Label(g,running?state.Seconds+" s":Ui.T("已超时","Expired"),11,195,5,58,26,Teal,true);
        Label(g,"×",17,264,5,21,25,Ink);
        using(var path=Shape(new RectangleF(9,36,272,60),10))
        using(var brush=new SolidBrush(Color.FromArgb(224,243,236))) g.FillPath(brush,path);
        var prompt=running?Ui.T("在原聊天点「分享 → 复制链接」","Share → Copy link in that chat"):
            Ui.T("点这里重新接收","Click here to listen again");
        Label(g,prompt,12.4f,17,39,257,27,Teal,true);
        Label(g,state.Title==""?Ui.T("仅接收新分享链接","New share links only"):state.Title,11,17,65,176,23,Ink);
        Label(g,Ui.T("选本地","Local"),11,208,65,68,23,Teal,true);
    }

    bool WaitClick(Point p)
    {
        if(waiting==null) return false;
        if(p.Y<35 && p.X>=250) Reset();
        else if(waiting.Reading) return true;
        else if(waiting.Passive && p.Y<35 && p.X>=163) RestartWait();
        else if(p.Y>=65 && p.X>=194) LocalInstead();
        else if(waiting.Passive && p.Y>=35) TakeSelection(waiting);
        else if(waiting.Seconds==0 && p.Y>=35) RestartWait();
        return true;
    }
}
