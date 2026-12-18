using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class PromptWindow : Surface
{
    readonly Relay app;
    readonly string owner,id;
    readonly Label top,context,status,count;
    readonly TextBox prompt,question;
    readonly Button send,open,previous,next,refresh;
    readonly FlowLayoutPanel choices;
    readonly Timer guard=new Timer{Interval=850};
    PromptTarget target;
    bool sending,checking,initializing,loaded,offerQueue;
    int index;
    bool Asking {get{return target!=null && target.Question!=null;}}
    Choice Active {get{return Asking?target.Question.Rows[index]:null;}}
    internal bool HasInput {get{return sending || prompt.TextLength>0 || Asking && target.Question.Rows.Any(q=>q.Value!="");}}

    internal PromptWindow(Relay relay,string account,string chat,bool dark,Rectangle anchor)
        :base(dark,Ui.T("写给 Codex","Write to Codex"),454,286,386,255)
    {
        app=relay;owner=account;id=chat;
        top=LabelFor(T("正在核对聊天…","Checking chat…"));top.Font=heading;top.BackColor=BackColor;
        context=LabelFor("");context.ForeColor=muted;context.BackColor=BackColor;context.Font=small;
        count=LabelFor("");count.TextAlign=ContentAlignment.MiddleCenter;count.BackColor=BackColor;count.Font=strong;
        question=Attach(new TextBox {ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,ScrollBars=ScrollBars.Vertical,
            TabStop=false,Font=strong,AccessibleName=T("原问题","Question")});
        choices=Attach(new FlowLayoutPanel{AutoScroll=true,FlowDirection=FlowDirection.TopDown,
            WrapContents=false,AccessibleName=T("可选回答","Answer options")});
        choices.BackColor=BackColor;
        previous=ButtonFor("‹",()=>Page(-1));next=ButtonFor("›",()=>Page(1));
        Explain(previous,T("上一题","Previous question"));Explain(next,T("下一题","Next question"));
        prompt=Attach(new TextBox {Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Vertical,
            BorderStyle=BorderStyle.None,MaxLength=32768,AccessibleName=T("输入提示词或自定义回答","Type a prompt or a custom answer")});
        prompt.TextChanged+=(s,e)=>
        {
            if(initializing || !loaded) return;
            if(Asking) Active.Value=prompt.Text;
            UpdateSend();
        };
        prompt.KeyDown+=(s,e)=>
        {
            if(e.KeyCode==Keys.Enter && e.Control && !e.Alt)
            {
                e.SuppressKeyPress=true;
                if(send.Enabled) Submit();
            }
        };
        status=LabelFor("");status.ForeColor=muted;status.Font=small;status.BackColor=BackColor;
        open=ButtonFor(T("原聊天","Open chat"),GoToChat);
        refresh=ButtonFor(T("刷新","Refresh"),()=>LoadTarget());
        send=ButtonFor(T("发送","Send"),Submit);
        send.Enabled=false;
        Primary(send);
        guard.Tick+=Check;
        FormClosing+=(s,e)=>{if(sending && !Preferences.Privacy && e.CloseReason==CloseReason.UserClosing) e.Cancel=true;};
        FormClosed+=(s,e)=>guard.Dispose();
        Resize+=(s,e)=>Arrange();
        StartPosition=FormStartPosition.Manual;
        var area=Screen.FromRectangle(anchor).WorkingArea;
        Location=DeskLayout.Fit(new Point(anchor.Left+(anchor.Width-Width)/2,anchor.Bottom-Height),Size,area).Location;
        Shown+=(s,e)=>{guard.Start();LoadTarget();};
        Arrange();
    }

    async void Check(object sender,EventArgs args)
    {
        if(checking || IsDisposed) return;
        checking=true;
        try
        {
            var snap=target;
            bool permit=app.MayReadLocal;
            bool valid=!Preferences.Privacy && await Task.Run(()=>ChatData.Owner()==owner &&
                (snap==null || Catalog.Valid(snap.Row,permit)));
            if(!valid && !IsDisposed) {sending=false;Close();}
        }
        catch {if(!IsDisposed){sending=false;Close();}}
        finally{checking=false;}
    }

    void Arrange()
    {
        if(send==null) return;
        Place(top,16,8,W-126,30);Place(open,W-106,9,90,29);
        Place(context,16,38,W-32,25);
        bool ask=Asking;
        question.Visible=choices.Visible=ask;
        previous.Visible=count.Visible=next.Visible=ask && target.Question.Rows.Count>1;
        int y=67;
        if(ask)
        {
            int h=Math.Max(50,Math.Min(104,(H-275)/3));
            int nav=target.Question.Rows.Count>1?90:0;
            Place(question,16,y,W-32-nav,h);
            if(nav>0)
            {
                Place(count,W-100,y,80,23);Place(previous,W-98,y+25,38,30);Place(next,W-56,y+25,38,30);
            }
            y+=h+7;
            int limit=Math.Max(0,Math.Min(H-y-179,Active.Options.Count*54));
            Place(choices,14,y,W-28,Math.Max(1,limit));
            y+=limit+6;
            foreach(Button b in choices.Controls)
            {
                b.Width=choices.ClientSize.Width-D(23);
                b.Height=Math.Max(D(35),TextRenderer.MeasureText(b.Text,normal,new Size(Math.Max(60,b.Width-D(18)),0),
                    TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+D(12));
            }
        }
        Place(prompt,16,y,W-32,Math.Max(36,H-y-103));
        Place(status,16,H-99,W-32,42);
        Place(refresh,16,H-53,89,37);
        Place(send,113,H-53,W-129,37);
    }

    internal void BindTarget(PromptTarget value)
    {
        target=value;index=0;loaded=true;offerQueue=false;
        initializing=true;
        prompt.Clear();
        initializing=false;
        top.Text=target.Name;
        Explain(top,target.Name);
        context.Text=target.Row.Local?T("其他工作区 · 发送前会再次确认","Another workspace · confirm before sending"):
            Asking && target.Queued && PromptDispatch.Status(id)==""?
                T("可点选或自己填写 · 交给 Codex 排队处理","Choose or type an answer · queues in Codex"):
            Asking?T("可点选，也能在下方自由输入","Choose an option or enter your own answer"):
            target.Queued?T("此聊天正在运行 · Codex 可能排队处理","Active turn · Codex may queue the message"):
            T("将向原聊天发起新一轮","Start a new turn in this chat");
        var area=Screen.FromControl(this).WorkingArea;
        MinimumSize=SizeFromClientSize(new Size(D(386),Math.Min(D(Asking?398:255),area.Height-D(62))));
        ClientSize=new Size(ClientSize.Width,Math.Min(D(Asking?492:286),area.Height-D(62)));
        Location=DeskLayout.Fit(Location,Size,area).Location;
        Page(0);
        prompt.Enabled=choices.Enabled=true;
        prompt.Focus();
    }

    async void LoadTarget()
    {
        if(sending || initializing) return;
        if(HasInput && MessageBox.Show(this,T("刷新会放弃未发送的文字，继续吗？","Discard unsent text to refresh?"),Text,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
        loaded=send.Enabled=refresh.Enabled=prompt.Enabled=false;
        try
        {
            bool local=app.MayReadLocal;
            var nextTarget=await Task.Run(()=>PromptTarget.Resolve(owner,id,local));
            if(IsDisposed) return;
            if(nextTarget==null) throw new InvalidOperationException();
            BindTarget(nextTarget);
        }
        catch
        {
            if(!IsDisposed) {top.Text=T("无法核对聊天","Could not verify chat");status.Text=T("请回到原聊天检查登录和本机记录","Check login and local history.");}
        }
        finally {if(!IsDisposed) refresh.Enabled=true;}
    }

    void Page(int step)
    {
        if(!loaded) return;
        initializing=true;
        try
        {
            while(choices.Controls.Count>0) choices.Controls[0].Dispose();
            if(Asking)
            {
                int n=target.Question.Rows.Count;
                index=Math.Max(0,Math.Min(n-1,index+step));
                question.Text=Active.Title;
                count.Text=(index+1)+" / "+n;
                previous.Enabled=index>0;next.Enabled=index+1<n;
                foreach(var option in Active.Options)
                {
                    string text=option;
                    var b=new Button{Text=text,UseMnemonic=false,Font=normal,FlatStyle=FlatStyle.Flat,BackColor=card,ForeColor=ink,
                        TextAlign=ContentAlignment.MiddleLeft,Cursor=Cursors.Hand,Margin=new Padding(1,D(2),1,D(2)),Padding=new Padding(D(6),0,0,0)};
                    b.FlatAppearance.BorderSize=0;
                    b.Click+=(s,e)=>{if(loaded && !sending){prompt.Text=text;prompt.SelectionStart=prompt.TextLength;prompt.Focus();}};
                    choices.Controls.Add(b);
                }
                prompt.Text=Active.Value;
            }
        }
        finally {initializing=false;}
        Arrange();
        UpdateSend();
    }

    void UpdateSend()
    {
        if(!loaded || sending) return;
        int missing=Asking?target.Question.Rows.Count(c=>String.IsNullOrWhiteSpace(c.Value)):0;
        send.Text=Asking?(missing>0?T("还有 ","Remaining · ")+missing+T(" 题",""):T("发送回答","Send answers")):
            (offerQueue || target.Queued && PromptDispatch.Status(id)=="")?T("加入 Codex 队列","Queue in Codex"):T("发送给 Codex","Send to Codex");
        if(offerQueue && missing==0) send.Text=T("加入 Codex 队列","Queue in Codex");
        send.Enabled=missing==0 && !String.IsNullOrWhiteSpace(prompt.Text);
        foreach(Button b in choices.Controls)
        {
            b.BackColor=b.Text==prompt.Text?tint:card;b.ForeColor=b.Text==prompt.Text?accent:ink;
        }
        status.ForeColor=muted;
        status.Text=Asking?T("可编辑选项内容。权限和键鼠请求请在原窗口确认。","Answers are editable. Confirm permissions in Codex."):
            T("Enter 换行 · Ctrl + Enter 发送。提示词会真实提交。","Enter for newline · Ctrl + Enter submits to Codex.");
        if(Asking && missing>0 && prompt.TextLength>0)
            status.Text=T("点右上的箭头切题，所有问题答完后一次发送。","Use the arrows to change question. Submit all answers together.");
        if(offerQueue) status.Text=T("原聊天被占用，尚未发送。可手动加入队列，执行时间由 Codex 决定。",
            "Chat in use. Nothing sent. You may queue the message and check Codex.");
    }

    void GoToChat()
    {
        try
        {
            if(target!=null && Catalog.Valid(target.Row,app.MayReadLocal))
                Process.Start(new ProcessStartInfo(target.Row.Link){UseShellExecute=true});
        }
        catch {status.Text=T("无法打开原聊天","Cannot open that chat");}
    }

    async void Submit()
    {
        if(!loaded || !send.Enabled || sending || Preferences.Privacy) return;
        var selected=target;
        bool answer=Asking;
        bool allow=app.MayReadLocal;
        if(selected.Row.Local && (!allow ||
            MessageBox.Show(this,T("这条本机记录来自其他账号或工作区。要用当前登录向该聊天提交并允许 Codex 使用它的历史吗？",
                "This local thread belongs to a different account or workspace. Submit using your current login and let Codex use its history?")+
                "\n\n"+selected.Name,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)) return;
        sending=true;
        send.Enabled=prompt.Enabled=choices.Enabled=previous.Enabled=next.Enabled=refresh.Enabled=false;
        status.Text=T("正在核对目标并等待 Codex 回执…","Checking destination and waiting for Codex…");
        try
        {
            var result=await PromptDispatch.Submit(selected,answer?selected.Question.Answer():prompt.Text,answer,allow,offerQueue);
            if(IsDisposed) return;
            loaded=false;
            bool sure=result!=PromptDispatch.Result.Unknown;
            status.ForeColor=sure?accent:warning;
            status.Text=result==PromptDispatch.Result.Started?T("Codex 已开始新一轮。可在预览中跟进。","Codex started a new turn. Follow the preview."):
                result==PromptDispatch.Result.Steered?T("Codex 已接收，正在当前轮次处理。","Codex accepted the message in the active turn."):
                result==PromptDispatch.Result.Replied?T("回答已交回 Codex，请核对后续回复。","Answers returned to Codex. Check the next reply."):
                result==PromptDispatch.Result.Queued?T("Codex 已排队，尚未确认执行。请在原聊天核对。","Queued in Codex. Execution unconfirmed. Check the chat."):
                T("没有可靠回执，请先核对原聊天，避免重复发送。","No reliable receipt. Check the original before retrying.");
            if(sure)
            {
                prompt.Clear();
                if(answer) foreach(var row in selected.Question.Rows) row.Value="";
                while(choices.Controls.Count>0) choices.Controls[0].Dispose();
            }
            send.Text=sure?T("已提交","Submitted"):T("请核对","Check chat");
        }
        catch(Exception ex)
        {
            if(IsDisposed) return;
            status.ForeColor=warning;
            status.Text=ex is InvalidOperationException?Transcript.Abbreviate(ex.Message,150):
                T("未能提交，请检查桌面版和登录状态","Could not submit. Check the desktop version and account.");
            var rejection=ex as CodexRejected;
            if(!offerQueue && !selected.Queued && rejection!=null && rejection.Occupied)
            {
                offerQueue=true;
                context.Text=T("此聊天仍在桌面版中打开","This thread is open in Codex");
                status.Text=T("尚未发送。若选择加入队列，请在原聊天核对是否执行。",
                    "Nothing sent. If you queue this, check the original chat for execution.");
                send.Text=T("加入 Codex 队列","Queue in Codex");
            }
            send.Enabled=prompt.Enabled=choices.Enabled=true;
            if(answer){previous.Enabled=index>0;next.Enabled=index+1<selected.Question.Rows.Count;}
        }
        finally {sending=false;if(!IsDisposed) refresh.Enabled=true;}
    }
}
