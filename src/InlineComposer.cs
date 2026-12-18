using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// A child control in the preview. No second top-level window, web service,
// clipboard automation or simulated typing. Only Submit crosses into Codex.
sealed class InlineComposer : UserControl
{
    readonly Relay app;
    readonly TipCard host;
    readonly string owner,id;
    readonly Label status,count,notice;
    readonly HintBox prompt;
    readonly TextBox question;
    readonly ComposerPill send,back,mode,previous,next,refresh,queue;
    readonly FlowLayoutPanel choices;
    readonly Timer guard=new Timer{Interval=1000};
    readonly ToolTip hint=new ToolTip{InitialDelay=300,ShowAlways=true};
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    Color ink,muted,accent,soft,tint,warning;
    float zoom=1;
    int index;
    PromptTarget target;
    string message="";
    bool loading,initializing,sending,checking,offerQueue,asMessage,ready,dark,receiptLocked,wasQueued,review,linkReady;
    string lastSubmitted="";
    bool CanQueue {get{return ready && !receiptLocked && !Asking && target!=null &&
        (target.Question==null || target.Question.RequestId==null) && (offerQueue || target.Running);}}
    bool Asking {get{return target!=null && target.Question!=null && !asMessage;}}
    Choice Active {get{return Asking?target.Question.Rows[index]:null;}}
    int Missing {get{return Asking?target.Question.Rows.Count(row=>String.IsNullOrWhiteSpace(row.Value)):0;}}
    internal bool HasInput {get{return sending || message.Length!=0 ||
        target!=null && target.Question!=null && target.Question.Rows.Any(q=>q.Value!="");}}
    internal bool Sending {get{return sending;}}
    int NoticeHeight {get{return String.IsNullOrEmpty(notice.Text)?0:52;}}
    internal int IdealHeight
    {
        get
        {
            if(!Asking) return 97+NoticeHeight;
            int space=target.Question.Rows.Count>1?269:389;
            int caption=question.IsHandleCreated && question.Text==Active.Title &&
                Math.Abs(question.Width-D(space+5))<=D(2)?NativeCaptionHeight():
                CaptionHeight(Active.Title,Face(13.6f,true),space);
            int rows=0,width=0;
            foreach(var label in Active.Options)
            {
                Size s=Measure(label,Face(12.5f,true),D(349));
                if(width==0 || width+s.Width+D(35)>D(385)) {rows++;width=0;}
                width+=s.Width+D(35);
                if(s.Height>D(23)) rows++;
            }
            return 106+NoticeHeight+Math.Max(31,Math.Min(114,caption))+Math.Min(2,rows)*39;
        }
    }
    int CaptionHeight(string text,Font font,int width)
    {
        // The native EDIT uses GDI metrics, not Graphics.MeasureString.
        int line=font.Height;
        var extent=TextRenderer.MeasureText(text,font,new Size(Math.Max(1,D(width-8)),Int32.MaxValue),
            TextFormatFlags.TextBoxControl|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.WordBreak);
        return (int)Math.Ceiling((Math.Max(line,extent.Height)+6)/zoom);
    }
    int NativeCaptionHeight()
    {
        int lines=question.GetLineFromCharIndex(Math.Max(0,question.TextLength-1))+1;
        return (int)Math.Ceiling((Math.Max(1,lines)*question.Font.Height+6)/zoom);
    }
    static Size Measure(string text,Font font,int width)
    {
        using(var bmp=new Bitmap(1,1))
        using(var g=Graphics.FromImage(bmp))
            return Size.Ceiling(g.MeasureString(text,font,Math.Max(1,width)));
    }
    internal TipCard Card {get{return host;}}
    static string T(string zh,string en){return Ui.T(zh,en);}
    int D(float px){return (int)Math.Round(px*zoom);}
    int H {get{return (int)(Height/zoom);}}
    int W {get{return (int)(Width/zoom);}}
    Font Face(float size,bool bold=false)
    {
        int pixels=Math.Max(9,D(size));
        string key=pixels+(bold?"b":"r");
        Font f;
        if(!fonts.TryGetValue(key,out f))
            fonts.Add(key,f=new Font(Ui.FontFamily,pixels,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel));
        return f;
    }
    void Place(Control c,int x,int y,int w,int h)
    {
        c.SetBounds(D(x),D(y),Math.Max(1,D(w)),Math.Max(1,D(h)));
    }
    ComposerPill ButtonFor(string label,Action action,string description="")
    {
        var button=new ComposerPill{Text=label,AccessibleName=description==""?label:description};
        button.Click+=(s,e)=>action();
        if(description!="") hint.SetToolTip(button,description);
        Controls.Add(button);
        return button;
    }
    internal InlineComposer(Relay relay,TipCard parent,string account,string chat)
    {
        app=relay;host=parent;owner=account;id=chat;
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;
        TabStop=false;
        Name="reply";
        AccessibleName=T("在这条聊天里回复","Reply in this chat");
        back=ButtonFor(T("收起","Back"),()=>host.FoldComposer());
        mode=ButtonFor("",Alternate);
        queue=ButtonFor(T("排到下轮","Queue next"),()=>Submit(true),
            T("本轮结束后再处理","Queue for the next turn"));
        refresh=ButtonFor(T("刷新","Refresh"),()=>LoadTarget());
        previous=ButtonFor("‹",()=>Page(-1),T("上一题","Previous question"));
        next=ButtonFor("›",()=>Page(1),T("下一题","Next question"));
        status=new Label{TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
        count=new Label{TextAlign=ContentAlignment.MiddleCenter,UseMnemonic=false};
        notice=new Label{TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false,AutoEllipsis=true,Visible=false};
        question=new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,
            TabStop=false,ScrollBars=ScrollBars.Vertical,AccessibleName=T("原问题","Question")};
        choices=new FlowLayoutPanel{WrapContents=true,AutoScroll=true,FlowDirection=FlowDirection.LeftToRight,
            AccessibleName=T("可选回答","Answers")};
        prompt=new HintBox {Multiline=true,AcceptsReturn=true,MaxLength=32768,Enabled=false,TabIndex=0,
            AccessibleName=T("输入提示词或自定义回答","Type a prompt or a custom answer")};
        prompt.TextChanged+=(s,e)=>{
            if(initializing || !ready) return;
            if(Asking) Active.Value=prompt.Text; else message=prompt.Text;
            UpdateSend();
        };
        prompt.KeyDown+=(s,e)=>{
            if(e.KeyCode!=Keys.Enter || !e.Control || e.Alt) return;
            e.SuppressKeyPress=true;
            if(send.Enabled) Submit();
        };
        Controls.AddRange(new Control[]{status,count,notice,question,choices,prompt});
        send=ButtonFor(T("发送","Send"),()=>Submit(false));
        send.Enabled=false;send.Send=true;
        guard.Tick+=Check;
    }
    internal void Begin()
    {
        guard.Start();
        if(target==null || !ready && !loading && !receiptLocked) LoadTarget(); else FocusInput();
    }
    internal void FocusInput()
    {
        if(!IsDisposed && Visible && prompt.Enabled) prompt.Focus();
    }
    internal void Close() {host.CloseComposer();}
    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==Keys.Escape && !sending) {host.FoldComposer();return true;}
        return base.ProcessCmdKey(ref msg,keyData);
    }
    internal void Configure(float scale,bool night,Rectangle bounds)
    {
        bool changed=zoom!=scale || dark!=night || bounds.Size!=Size || ink.IsEmpty;
        zoom=scale;dark=night;
        Bounds=bounds;
        if(!changed) return;
        BackColor=dark?Color.FromArgb(27,32,36):Color.FromArgb(247,249,251);
        ink=dark?Color.FromArgb(246,247,249):Color.FromArgb(25,30,36);
        muted=dark?Color.FromArgb(185,195,206):Color.FromArgb(83,95,110);
        accent=dark?Color.FromArgb(114,231,205):Color.FromArgb(0,108,93);
        soft=dark?Color.FromArgb(48,55,63):Color.FromArgb(232,237,241);
        tint=dark?Color.FromArgb(26,72,66):Color.FromArgb(211,239,233);
        warning=dark?Color.FromArgb(255,192,122):Color.FromArgb(159,68,22);
        foreach(Control c in Controls) {c.Font=Face(12);c.BackColor=BackColor;c.ForeColor=ink;}
        foreach(var b in Controls.OfType<ComposerPill>())
        {
            b.Surround=BackColor;b.Accent=accent;b.ForeColor=muted;b.BackColor=soft;
        }
        prompt.Font=Face(14);
        prompt.BackColor=soft;
        prompt.HintColor=muted;
        question.Font=Face(13.6f,true);
        count.Font=Face(12,true);
        previous.Font=next.Font=Face(19);
        status.Font=Face(11.5f);status.ForeColor=muted;
        notice.ForeColor=warning;
        send.BackColor=dark?Color.FromArgb(121,230,204):Color.FromArgb(0,108,93);
        send.ForeColor=dark?Color.FromArgb(19,49,43):Color.White;
        send.Surround=soft;
        mode.BackColor=tint;mode.ForeColor=accent;
        queue.BackColor=soft;queue.ForeColor=muted;
        LayoutInput();
        PaintOptions();
    }
    void LayoutInput()
    {
        SuspendLayout();
        try
        {
            bool ask=Asking;
            bool multi=ask && target.Question.Rows.Count>1;
            bool switchMode=receiptLocked ||
                target!=null && target.Question!=null && target.Question.RequestId==null && ready;
            previous.Visible=count.Visible=next.Visible=multi;
            question.Visible=ask;
            choices.Visible=ask && Active.Options.Count>0;
            mode.Visible=switchMode;
            Place(back,2,3,57,26);Place(refresh,W-63,3,61,26);
            int right=W-67;
            if(switchMode) {int w=CanQueue?73:94; Place(mode,right-w,3,w,26);right-=w+4;}
            queue.Visible=CanQueue;
            if(CanQueue) {Place(queue,right-82,3,82,26);right-=86;}
            int top=34;
            int extra=Math.Min(NoticeHeight,Math.Max(0,H-(ask?174:96)));
            notice.Visible=extra>=19;
            if(notice.Visible) {Place(notice,9,top,W-18,extra-3);top+=extra;}
            int nav=multi?120:0;
            if(multi)
            {
                Place(previous,W-118,top,32,29);Place(count,W-86,top,48,29);Place(next,W-37,top,32,29);
            }
            int sh=H<160?50:56;
            int bottom=H-sh-4;
            Place(status,66,0,right-68,32);
            if(ask)
            {
                bool options=Active.Options.Count>0;
                int qWidth=W-nav-22;
                if(question.Width!=D(qWidth)) question.ScrollBars=ScrollBars.None;
                int want=CaptionHeight(question.Text,question.Font,qWidth);
                int h=Math.Min(Math.Max(29,want),Math.Max(27,bottom-top-(options?44:6)));
                Place(question,7,top,qWidth,h);
                if(question.IsHandleCreated && question.TextLength>0)
                {
                    want=NativeCaptionHeight();
                    h=Math.Min(Math.Max(29,want),Math.Max(27,bottom-top-(options?44:6)));
                    Place(question,7,top,qWidth,h);
                }
                question.ScrollBars=want>h?ScrollBars.Vertical:ScrollBars.None;
                top+=h+2;
                Place(choices,2,top,W-4,Math.Max(1,bottom-top-3));
                int available=Math.Max(D(60),choices.ClientSize.Width-SystemInformation.VerticalScrollBarWidth-D(12));
                choices.SuspendLayout();
                using(var bmp=new Bitmap(1,1))
                using(var g=Graphics.FromImage(bmp))
                    foreach(ComposerPill b in choices.Controls)
                    {
                        b.Font=Face(12.5f,true);
                        b.Margin=new Padding(D(2),D(1),D(3),D(2));
                        var size=g.MeasureString(b.Text,b.Font,Math.Max(1,available-D(31)));
                        b.Size=new Size(Math.Min(available,Math.Max(D(56),(int)Math.Ceiling(size.Width)+D(28))),
                            Math.Max(D(33),(int)Math.Ceiling(size.Height)+D(13)));
                    }
                choices.ResumeLayout(true);
            }
            Place(prompt,20,bottom+8,W-86,sh-15);
            Place(send,W-47,bottom+(sh-36)/2,36,36);
        }
        finally {ResumeLayout(false);Invalidate();}
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if(send==null || Width<40) return;
        int h=D(H<160?50:56);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        ControlArt.Round(e.Graphics,new Rectangle(D(2),Height-h-D(4),Width-D(4),h),h/2-1,soft,soft);
    }

    internal void Failure(string detail)
    {
        notice.Text=detail;
        notice.AccessibleName=detail;
        hint.SetToolTip(notice,detail);
        host.LayoutComposer();
        LayoutInput();
        Info(T("未发出 · 已保留","Not sent · Draft kept"),true);
        hint.SetToolTip(status,detail);
    }
    void ClearNotice()
    {
        if(notice.Text=="") return;
        notice.Text="";
        host.LayoutComposer();
        LayoutInput();
    }
    void Info(string text,bool error=false)
    {
        status.Text=text;
        status.ForeColor=error?warning:muted;
        hint.SetToolTip(status,target==null?text:text+"\n"+target.Name);
        status.AccessibleName=text;
    }
    void Alternate()
    {
        if(sending || loading || target==null) return;
        if(receiptLocked)
        {
            // Leave the previous submission alone. A separate empty draft
            // must not inherit the old answer or resend the old message.
            receipt=null; receiptLocked=false;
            initializing=true;
            if(Asking) foreach(var item in target.Question.Rows) item.Value="";
            else message="";
            prompt.Clear();
            initializing=false;
            ready=false;
            asMessage=true;
            LoadTarget();
            return;
        }
        if(target.Question==null) return;
        asMessage=!asMessage;
        Page(0);
        FocusInput();
    }
    void ClearChoices()
    {
        while(choices.Controls.Count>0)
        {
            var c=choices.Controls[0];
            hint.SetToolTip(c,null);
            c.Dispose();
        }
    }
    void Page(int step)
    {
        if(!ready || sending) return;
        notice.Text="";
        initializing=true;
        try
        {
            ClearChoices();
            mode.Text=Asking?T("写提示词","Prompt"):T("回答问题","Answers");
            mode.AccessibleName=mode.Text;
            hint.SetToolTip(mode,mode.Text);
            if(Asking)
            {
                int n=target.Question.Rows.Count;
                index=Math.Max(0,Math.Min(n-1,index+step));
                question.ScrollBars=ScrollBars.None;
                question.Text=Active.Title;
                question.Select(0,0);
                count.Text=(index+1)+" / "+n;
                previous.Enabled=index>0;next.Enabled=index+1<n;
                foreach(string option in Active.Options)
                {
                    var b=new ComposerPill{Text=option,AccessibleName=option,Option=true};
                    hint.SetToolTip(b,option);
                    b.Click+=(s,e)=>{if(ready && !sending && !receiptLocked){
                        prompt.Text=option;
                        prompt.SelectionStart=prompt.TextLength;
                        FocusInput();
                    }};
                    choices.Controls.Add(b);
                }
                prompt.Text=Active.Value;
            }
            else {prompt.Text=message;question.Text="";}
            prompt.Hint=Asking?T("也可以自己写答案…","Or type your answer…"):T("给这条聊天发消息…","Message this chat…");
        }
        finally {initializing=false;}
        host.LayoutComposer();
        LayoutInput();
        // The Windows editor now knows exactly where the native lines wrap.
        if(Asking && Math.Abs(IdealHeight-H)>1) host.LayoutComposer();
        UpdateSend();
        prompt.Invalidate();
    }
    void PaintOptions()
    {
        foreach(ComposerPill button in choices.Controls)
        {
            bool selected=prompt.Text==button.Text;
            button.Surround=BackColor;
            button.Accent=accent;
            button.Selected=selected;
            button.ForeColor=selected?accent:ink;
            button.BackColor=selected?tint:soft;
            button.AccessibleDescription=selected?T("已选","Selected"):"";
            button.Invalidate();
        }
    }
    void UpdateSend()
    {
        if(!ready || sending || receiptLocked) return;
        bool more=Missing>0;
        bool desktop=target.Running;
        send.Text=more?T("下一题","Next question"):Asking?T("发送回答","Send answers"):
            desktop?T("发到本轮","Send now"):T("发送给 Codex","Send to Codex");
        send.AccessibleName=send.Text;
        send.Forward=more;
        bool linked=linkReady=DesktopChannel.Ready;
        hint.SetToolTip(send,send.Text+"  ·  Ctrl + Enter"+(linked?
            T("\n后台已连接，无需打开对应聊天","\nConnected. No need to open this chat."):
            desktop?T("\n要后台回复，请用喵传启动 Codex","\nFor background replies, start Codex with MewRelay."):""));
        send.Enabled=!String.IsNullOrWhiteSpace(prompt.Text);
        queue.Enabled=CanQueue && send.Enabled;
        send.Invalidate();
        PaintOptions();
        string info=Asking?(more?T("还需回答 ","To answer · ")+Missing+T(" 题",""):T("发送全部回答","Send answers")):
            desktop?T("↑ 发到本轮","↑ Send now"):T("Ctrl + Enter 发送","Ctrl + Enter to send");
        if(asMessage && target.Question!=null) info=CanQueue?T("↑ 直接发","↑ Send now"):T("普通消息","New message");
        if(target.Row.Local) info=PromptTarget.LocalSend(app.MayReadLocal)?
            (CanQueue && target.Question!=null?T("↑ 直接发","↑ Send now"):CanQueue?T("本机 · ↑ 直接发送","Local · ↑ Send now"):T("本机 · 当前账号发送","Local · Current login")):T("跨账号 · 需确认","Confirm account");
        if(linked && !more && (!target.Row.Local || PromptTarget.LocalSend(app.MayReadLocal)))
            info=Asking?T("后台 · 发送回答","Reply in background"):target.Row.Local?
                T("后台 · 当前账号","Current login"):T("后台已连接","Connected");
        if(review) info=T("未确认 · 编辑前请核对","Unconfirmed · Check");
        Info(info,review || target.Row.Local && !PromptTarget.LocalSend(app.MayReadLocal));
    }
    internal void BindTarget(PromptTarget value)
    {
        var old=target;
        bool same=old!=null && old.Question!=null && old.Question.Same(value.Question);
        if(same)
        {
            for(int i=0;i<old.Question.Rows.Count;i++) value.Question.Rows[i].Value=old.Question.Rows[i].Value;
        }
        else
        {
            index=0;
            asMessage=value.Question!=null && value.Question.RequestId==null && message.Length>0;
        }
        target=value;
        ready=true;offerQueue=receiptLocked=review=wasQueued=false;
        receipt=null;lastSubmitted="";
        prompt.ReadOnly=false;
        prompt.Enabled=choices.Enabled=mode.Enabled=true;
        Page(0);
        if(host.ContainsFocus || Form.ActiveForm==host) FocusInput();
    }
    async void LoadTarget()
    {
        if(sending || loading || IsDisposed) return;
        loading=true;
        ClearNotice();
        send.Enabled=queue.Enabled=refresh.Enabled=prompt.Enabled=choices.Enabled=mode.Enabled=false;
        Info(T("核对聊天中…","Checking chat…"));
        try
        {
            bool permit=app.MayReadLocal;
            var nextTarget=await Task.Run(()=>PromptTarget.Resolve(owner,id,permit));
            if(IsDisposed) return;
            if(nextTarget==null || permit!=app.MayReadLocal || Preferences.Privacy)
                throw new InvalidOperationException();
            if(target!=null && target.Question!=null && !target.Question.Same(nextTarget.Question)
                && target.Question.Rows.Any(c=>c.Value!="") && !receiptLocked && !review)
            {
                if(MessageBox.Show(host,T("原问题已经改变。放弃这组未发回答，查看新状态？",
                    "The question changed. Discard these answers to see the new state?"),T("问题已更新","Question changed"),
                    MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                {
                    Info(T("问题已变，草稿保留","Changed · Draft kept"),true);
                    prompt.Enabled=true;
                    ready=false;
                    return;
                }
            }
            var pending=receipt;
            if((receiptLocked || review) && pending!=null && await Task.Run(()=>pending.Observed()))
            {
                if(IsDisposed) return;
                if(receiptLocked || SameSubmission()) Accepted(T("原聊天已收到","Received in chat"));
                else BindTarget(nextTarget);
                return;
            }
            if(IsDisposed) return;
            if((receiptLocked || review) && HasInput && MessageBox.Show(host,T("上次的内容可能已提交。确认核对过原聊天，仍要编辑草稿？",
                "The last message may already be submitted. Have you checked the chat and want to edit this draft?"),
                T("避免重复发送","Avoid sending twice"),MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
            {
                prompt.Enabled=choices.Enabled=mode.Enabled=true;
                if(!receiptLocked) UpdateSend();
                else choices.Enabled=false;
                Info(T("请在原聊天核对","Check original chat"));
                return;
            }
            BindTarget(nextTarget);
        }
        catch
        {
            if(!IsDisposed)
            {
                ready=false;
                Info(T("暂时无法核对，请刷新","Cannot verify · Refresh"),true);
            }
        }
        finally {loading=false;if(!IsDisposed) refresh.Enabled=true;}
    }
    async void Check(object sender,EventArgs args)
    {
        if(checking || IsDisposed) return;
        checking=true;
        try
        {
            var snap=target;
            bool permit=app.MayReadLocal;
            var pending=receipt;
            bool valid=!Preferences.Privacy && await Task.Run(()=>ChatData.Owner()==owner &&
                (snap==null || Catalog.Valid(snap.Row,permit)));
            if(IsDisposed) return;
            if(!valid || Preferences.Privacy) {host.Dismiss();return;}
            if(loading || sending || target!=snap) return;
            if(pending!=null && (receiptLocked || review))
            {
                bool observed=await Task.Run(()=>pending.Observed());
                if(IsDisposed || sending || loading || receipt!=pending || target!=snap) return;
                if(observed)
                {
                    if(receiptLocked || SameSubmission()) Accepted(T("原聊天已收到","Received in chat"));
                    else {receipt=null;review=false;lastSubmitted="";UpdateSend();}
                    return;
                }
                if(receiptLocked && pending.Delayed && !wasQueued)
                {
                    // No lasting read-only field after a missing desktop
                    // acknowledgement. Keep the original draft editable.
                    receiptLocked=false;review=true;
                    prompt.ReadOnly=false;choices.Enabled=mode.Enabled=true;
                    Page(0);
                    Info(T("未确认 · 草稿已保留","Unconfirmed · Draft kept"),true);
                }
            }
            if(IsDisposed || receiptLocked || !ready || !Visible || snap==null) return;
            if(!review && DesktopChannel.Ready!=linkReady) UpdateSend();
            if(!HasInput && !offerQueue && !review)
            {
                var latest=await Task.Run(()=>PromptTarget.Resolve(owner,id,permit));
                if(IsDisposed || loading || sending || HasInput || snap!=target || !Visible || latest==null ||
                    permit!=app.MayReadLocal || Preferences.Privacy) return;
                if(snap.Row.Workspace!=latest.Row.Workspace || snap.Row.Local!=latest.Row.Local) {host.Dismiss();return;}
                if(snap.Row.Turn!=latest.Row.Turn || snap.Row.State!=latest.Row.State ||
                    (snap.Question==null?latest.Question!=null:!snap.Question.Same(latest.Question)))
                    BindTarget(latest);
            }
        }
        catch {if(!IsDisposed) host.Dismiss();}
        finally {checking=false;}
    }
    DispatchReceipt receipt;

    bool SameSubmission()
    {
        if(Asking && Missing!=0) return false;
        return DispatchReceipt.Matches(lastSubmitted,Asking?target.Question.Answer():prompt.Text,Asking);
    }
    internal void AwaitReceipt(DispatchReceipt pending,bool queued)
    {
        receipt=pending;wasQueued=queued;review=false;
        receiptLocked=true;
        send.Enabled=choices.Enabled=previous.Enabled=next.Enabled=false;
        mode.Enabled=true;
        mode.Text=mode.AccessibleName=T("写新消息","New message");
        hint.SetToolTip(mode,T("保留已提交内容，另写一条","Leave the submission alone and start a new message"));
        prompt.Enabled=true;
        prompt.ReadOnly=true;
        Info(queued?T("已排队 · 本轮结束后处理","Queued · Next turn"):
            pending.Desktop?T("核对原聊天中…","Checking chat…"):T("回执未知，请核对","Check delivery"),!pending.Desktop && !queued);
        LayoutInput();
    }
    void Accepted(string text)
    {
        receipt=null;receiptLocked=wasQueued=review=false;
        lastSubmitted="";
        initializing=true;
        if(Asking) foreach(var row in target.Question.Rows) row.Value="";
        else message="";
        prompt.Clear();
        initializing=false;
        asMessage=true;
        ready=false;
        ClearChoices();
        send.Enabled=false;
        send.Forward=false;
        prompt.Enabled=false;
        Info(text);
        status.ForeColor=accent;
        host.LayoutComposer();
        LayoutInput();
        host.ComposerSent();
        ReloadAfterSend();
    }
    async void Submit(bool queueOnly=false)
    {
        if(sending || loading || !ready || !send.Enabled || Preferences.Privacy || receiptLocked || !Visible) return;
        if(Asking && Missing>0)
        {
            int desired=target.Question.Rows.FindIndex(c=>String.IsNullOrWhiteSpace(c.Value));
            Page(desired-index);
            FocusInput();
            return;
        }
        if(queueOnly && !CanQueue) return;
        if(review && SameSubmission())
        {
            Info(T("请先点刷新，核对后再发","Refresh to review first"),true);
            return;
        }
        var selected=target;
        bool answer=Asking;
        bool allow=app.MayReadLocal;
        if(selected.Row.Local && !PromptTarget.LocalSend(allow) && (!allow ||
            MessageBox.Show(host,T("这条记录来自其他账号或工作区。确认用当前登录向这条聊天提交，并允许 Codex 使用它的历史？",
                "This chat belongs to another workspace. Submit with your current login and allow Codex to use that history?")+
                "\n\n"+selected.Name,T("确认发送对象","Confirm destination"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2)!=DialogResult.Yes)) return;
        if(IsDisposed || Preferences.Privacy || app.MayReadLocal!=allow || target!=selected) return;
        sending=true;
        ClearNotice();
        review=false;
        send.Enabled=queue.Enabled=prompt.Enabled=choices.Enabled=previous.Enabled=next.Enabled=refresh.Enabled=mode.Enabled=back.Enabled=false;
        Info(T("等待 Codex 回执…","Waiting for Codex…"));
        try
        {
            receipt=new DispatchReceipt();
            lastSubmitted=answer?selected.Question.Answer():prompt.Text;
            var result=await PromptDispatch.Submit(selected,lastSubmitted,answer,allow,queueOnly,receipt);
            if(IsDisposed || Preferences.Privacy) return;
            if(result==PromptDispatch.Result.Queued || result==PromptDispatch.Result.Unknown || result==PromptDispatch.Result.Desktop)
                AwaitReceipt(receipt,result==PromptDispatch.Result.Queued);
            else Accepted(answer?T("已交回答案","Answers returned"):result==PromptDispatch.Result.Started?T("已开始新一轮","Turn started"):
                result==PromptDispatch.Result.Steered?T("本轮已接收","Message received"):T("已交回答案","Answers returned"));
        }
        catch(Exception ex)
        {
            if(IsDisposed) return;
            receipt=null;
            offerQueue=!answer && !selected.Running && selected.Question==null &&
                (ex is CodexRejected && ((CodexRejected)ex).Occupied || ex is InvalidOperationException && !(ex is CodexRejected));
            send.Enabled=prompt.Enabled=choices.Enabled=mode.Enabled=true;
            if(answer){previous.Enabled=index>0;next.Enabled=index+1<selected.Question.Rows.Count;}
            queue.Enabled=CanQueue;
            LayoutInput();
            Failure(ex is InvalidOperationException?Transcript.Abbreviate(ex.Message,155):
                T("发送失败，草稿已保留","Failed · Draft kept"));
        }
        finally
        {
            sending=false;
            if(!IsDisposed)
            {
                refresh.Enabled=back.Enabled=true;
            }
        }
    }
    async void ReloadAfterSend()
    {
        // Include delayed confirmations observed by Check(), not just direct acknowledgments.
        await Task.Delay(2000);
        if(!IsDisposed && !loading && !sending && !ready && !receiptLocked) LoadTarget();
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing && !IsDisposed)
        {
            guard.Dispose();
            hint.Dispose();
            foreach(var f in fonts.Values) f.Dispose();
            fonts.Clear();
        }
        base.Dispose(disposing);
    }
}
