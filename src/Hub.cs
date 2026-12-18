using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;

sealed class Hub : Form
{
    readonly ListBox list=new ListBox {DrawMode=DrawMode.OwnerDrawFixed,BorderStyle=BorderStyle.None,IntegralHeight=false};
    readonly TextBox search=new TextBox{MaxLength=180};
    readonly ComboBox account=Picker(),project=Picker(),period=Picker(),mode=Picker();
    readonly Button[] tabs=new Button[3];
    readonly Label title=new Label(),status=new Label(),empty=new Label();
    readonly Button open,preview,stage,clear;
    readonly TextBox detail=new TextBox {Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None};
    readonly Timer refresh=new Timer{Interval=3200};
    readonly Timer debounce=new Timer{Interval=270};
    readonly Timer guard=new Timer{Interval=770};
    readonly Func<bool> permit;
    readonly AttentionBook inbox;
    readonly Action<ChatRef,ShareKind> transfer;
    readonly Action<BubbleInfo> pin;
    readonly Color ink,muted,card,accent,selection;
    readonly Font heading,normal,small,bold;
    readonly float scale;
    readonly List<string> accounts=new List<string>();
    int page;
    string owner="",lastQuery="";
    bool working,binding;
    CancellationTokenSource cancel;
    Point down;
    string dragId="";
    bool dragging;

    static ComboBox Picker() { return new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat}; }
    int D(int n){return (int)Math.Round(n*scale);}
    static string T(string zh,string en){return Ui.T(zh,en);}

    public Hub(Func<bool> allow,AttentionBook history,Action<ChatRef,ShareKind> send,Action<BubbleInfo> pinCard,bool dark)
    {
        permit=allow;inbox=history;transfer=send;pin=pinCard;
        scale=Math.Max(1,Native.GetDpiForWindow(Handle)/96f);
        AutoScaleMode=AutoScaleMode.None;
        BackColor=dark?Color.FromArgb(25,28,32):Color.FromArgb(241,245,247);
        card=dark?Color.FromArgb(37,41,46):Color.White;
        ink=dark?Color.WhiteSmoke:Color.FromArgb(28,36,44);
        muted=dark?Color.FromArgb(175,188,202):Color.FromArgb(84,100,114);
        accent=dark?Color.FromArgb(93,227,198):Color.FromArgb(0,108,90);
        selection=dark?Color.FromArgb(34,69,68):Color.FromArgb(220,245,239);
        heading=new Font(Ui.FontFamily,D(22),FontStyle.Bold,GraphicsUnit.Pixel);
        normal=new Font(Ui.FontFamily,D(13),FontStyle.Regular,GraphicsUnit.Pixel);
        small=new Font(Ui.FontFamily,D(12),FontStyle.Regular,GraphicsUnit.Pixel);
        bold=new Font(Ui.FontFamily,D(14),FontStyle.Bold,GraphicsUnit.Pixel);
        Font=normal; ForeColor=ink;
        Icon=Brand.Load(SystemInformation.IconSize.Width);
        Text="ChatRelay  ·  "+T("任务中心","Activity");
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(D(628),D(460));
        ClientSize=new Size(D(740),D(615));
        var work=Screen.FromPoint(Cursor.Position).WorkingArea;
        if(Height>work.Height) Height=work.Height;
        title.Font=heading;title.Text="ChatRelay";title.ForeColor=ink;
        DoubleBuffered=true;
        Paint+=(s,e)=>Brand.Draw(e.Graphics,D(19),D(16),D(31),scale);
        title.TextAlign=ContentAlignment.MiddleLeft;
        status.Font=small; status.ForeColor=muted;status.AutoEllipsis=true;
        status.TextAlign=ContentAlignment.MiddleRight;
        empty.TextAlign=ContentAlignment.MiddleCenter;empty.BackColor=card;empty.ForeColor=muted;
        list.ItemHeight=D(75);list.BackColor=card;list.ForeColor=ink;
        detail.BackColor=BackColor;detail.ForeColor=muted;detail.TabStop=false;
        foreach(var c in new Control[]{title,status,search,account,project,period,list,empty,detail,mode}) Controls.Add(c);
        foreach(var c in new Control[]{search,account,project,period,mode}) {c.BackColor=card;c.ForeColor=ink;}
        for(int i=0;i<3;i++)
        {
            int tab=i;
            tabs[i]=Make(new[]{T("任务","Tasks"),T("消息","Inbox"),T("搜索","Search")}[i],()=>SelectTab(tab));
        }
        open=Make(T("打开聊天","Open chat"),OpenSelected);
        preview=Make(T("固定预览","Pin preview"),PinSelected);
        stage=Make(T("放入中转窗","Stage transfer"),Stage);
        clear=Make(T("清除完成通知","Clear finished"),()=>{inbox.ClearFinished();LoadList();});
        stage.BackColor=Color.FromArgb(0,112,96);stage.ForeColor=Color.White;
        foreach(ShareKind k in Enum.GetValues(typeof(ShareKind))) mode.Items.Add(Handoff.Label(k));
        mode.SelectedIndex=0;
        period.Items.AddRange(new[]{T("全部日期","All dates"),T("今天","Today"),T("近七天","Last 7 days"),
            T("近三十天","Last 30 days"),T("今年","This year")});
        period.SelectedIndex=0;
        search.AccessibleName=T("搜索标题、内容或文件名","Search titles, messages or files");
        list.AccessibleName=T("聊天列表","Chats");
        foreach(var c in new[]{account,project,period}) c.SelectedIndexChanged+=(s,e)=>Schedule();
        search.TextChanged+=(s,e)=>Schedule();
        list.DrawItem+=DrawRow;
        list.SelectedIndexChanged+=(s,e)=>{if(!binding) Describe();};
        list.DoubleClick+=(s,e)=>OpenSelected();
        list.MouseDown+=(s,e)=>{down=e.Location;dragId=Selected!=null && Selected.Row!=null && e.Button==MouseButtons.Left?Selected.Row.Id:"";};
        list.MouseUp+=(s,e)=>dragId="";
        list.MouseMove+=DragMove;
        list.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter) OpenSelected();};
        refresh.Tick+=(s,e)=>{if(page!=2 && !working && !dragging) LoadList();};
        debounce.Tick+=(s,e)=>{debounce.Stop();LoadList();};
        guard.Tick+=CheckScope;
        Shown+=(s,e)=>{LayoutControls();refresh.Start();guard.Start();LoadList();};
        Resize+=(s,e)=>LayoutControls();
        KeyPreview=true;
        KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape) Close();if(e.Control && e.KeyCode==Keys.F){SelectTab(2);e.SuppressKeyPress=true;}};
        FormClosed+=(s,e)=>{if(cancel!=null) cancel.Cancel();refresh.Dispose();guard.Dispose();debounce.Dispose();
            heading.Dispose();small.Dispose();normal.Dispose();bold.Dispose();};
        SelectTab(0);
    }

    Button Make(string text,Action clicked)
    {
        var b=new GlassAction {Text=text,FlatStyle=FlatStyle.Flat,ForeColor=ink,BackColor=card,
            Cursor=Cursors.Hand,UseVisualStyleBackColor=false,AutoEllipsis=true};
        b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>clicked();Controls.Add(b);return b;
    }

    void LayoutControls()
    {
        int w=ClientSize.Width,h=ClientSize.Height,m=D(18);
        title.SetBounds(D(57),D(9),D(165),D(44));
        status.SetBounds(D(224),D(13),w-D(243),D(37));
        for(int i=0;i<3;i++) tabs[i].SetBounds(m+i*D(109),D(62),D(104),D(34));
        clear.SetBounds(w-m-D(150),D(62),D(150),D(34));
        int y=page==2?D(152):D(110);
        int width=w-2*m;
        int first=Math.Max(D(120),width-D(438));
        search.SetBounds(m,D(112),first,D(28));
        account.SetBounds(m+first+D(8),D(111),D(153),D(28));
        project.SetBounds(m+first+D(169),D(111),D(137),D(28));
        period.SetBounds(m+first+D(314),D(111),width-first-D(314),D(28));
        list.SetBounds(m,y,width,Math.Max(list.ItemHeight,h-y-D(154)));
        empty.Bounds=list.Bounds;
        detail.SetBounds(m+D(5),h-D(139),width-D(10),D(72));
        open.SetBounds(m,h-D(50),D(104),D(35));
        preview.SetBounds(m+D(112),h-D(50),D(120),D(35));
        mode.SetBounds(w-m-D(309),h-D(46),D(156),D(30));
        stage.SetBounds(w-m-D(145),h-D(50),D(145),D(35));
    }

    public void SelectTab(int n)
    {
        page=n;
        for(int i=0;i<3;i++)
        {
            tabs[i].BackColor=i==page?selection:card;
            tabs[i].ForeColor=i==page?accent:muted;
            tabs[i].Font=i==page?bold:normal;
        }
        clear.Visible=n==1;
        foreach(Control c in new Control[]{account,project,period,search}) c.Visible=n==2;
        LayoutControls();
        Blank();
        if(Visible) { LoadList(); if(n==2) search.Focus(); }
    }

    sealed class Result
    {
        public ChatRef Row;
        public string Title,Sub,Meta,Category,Badge,Description;
        public override string ToString() {return Title+" "+Badge;}
    }
    Result Selected { get{return list.SelectedItem as Result;} }

    void Blank()
    {
        if(cancel!=null) cancel.Cancel();
        list.Items.Clear();detail.Text="";
        empty.Text=T("正在读取本机记录…","Reading local records…");empty.Visible=true;empty.BringToFront();
        Describe();
    }

    async void CheckScope(object sender,EventArgs args)
    {
        if(owner=="" || IsDisposed) return;
        var previous=owner;
        string current="";
        try {current=await Task.Run(()=>ChatData.Owner());} catch{}
        if(IsDisposed || owner!=previous) return;
        if(previous!=current || Preferences.Privacy || !permit() && list.Items.Cast<Result>().Any(r=>r.Row!=null && r.Row.Local))
        {Blank();Close();}
    }

    void Schedule()
    {
        if(binding || page!=2) return;
        Blank();
        debounce.Stop();debounce.Start();
    }

    void SetOptions(List<ChatRef> rows)
    {
        binding=true;
        var pick=account.SelectedIndex>=0 && account.SelectedIndex<accounts.Count?accounts[account.SelectedIndex]:"";
        string folder=project.SelectedIndex>0?project.Text:"";
        accounts.Clear();account.Items.Clear();project.Items.Clear();
        accounts.Add("");account.Items.Add(T("可见工作区","All visible"));
        accounts.Add(owner);account.Items.Add(T("当前工作区","Current"));
        foreach(var key in rows.Where(r=>r.Local).Select(r=>r.Workspace).Distinct().OrderBy(x=>x))
        {
            if(key=="") continue;
            accounts.Add(key);account.Items.Add(T("其他工作区 ","Other ")+key.Substring(0,6));
        }
        account.SelectedIndex=Math.Max(0,accounts.IndexOf(pick));
        project.Items.Add(T("全部项目","All projects"));
        foreach(var name in rows.Select(r=>r.Project).Where(x=>x!="").Distinct().OrderBy(x=>x)) project.Items.Add(name);
        project.SelectedIndex=Math.Max(0,project.Items.IndexOf(folder));
        binding=false;
    }

    async void LoadList()
    {
        if(IsDisposed) return;
        if(cancel!=null) cancel.Cancel();
        var current=cancel=new CancellationTokenSource();
        var token=current.Token;
        int n=page;
        bool local=permit() && (n!=1 || Preferences.Flag("OtherAlerts"));
        working=true;
        try
        {
            string scope=await Task.Run(()=>ChatData.Owner(),token);
            if(token.IsCancellationRequested || IsDisposed) return;
            if(owner!="" && owner!=scope) {Blank();Close();return;}
            owner=scope;
            if(owner=="" || Preferences.Privacy) {Blank();empty.Text=T("请登录并关闭隐私模式","Sign in and disable privacy mode");return;}
            string summary="";
            var results=new List<Result>();
            if(n==2)
            {
                string query=search.Text.Trim();
                var rows=await Task.Run(()=>Catalog.List(local,scope),token);
                token.ThrowIfCancellationRequested();
                SetOptions(rows);
                string selected=accounts[account.SelectedIndex];
                string folder=project.SelectedIndex>0?project.Text:"";
                var today=DateTime.Today;
                var start=new[]{DateTime.MinValue,today,today.AddDays(-6),today.AddDays(-29),new DateTime(today.Year,1,1)}[period.SelectedIndex];
                long cutoff=start==DateTime.MinValue?0:new DateTimeOffset(start).ToUnixTimeSeconds();
                var filtered=rows.Where(r=>(selected==""||r.Workspace==selected) && (folder==""||r.Project==folder)
                    && r.Updated>=cutoff).ToList();
                var found=await Task.Run(()=>Catalog.Search(filtered,query,token),token);
                token.ThrowIfCancellationRequested();
                lastQuery=query;
                results.AddRange(found.Select(r=>new Result{Row=r,Title=BubbleInfo.Clean(r.Title,128),
                    Sub=r.Caption,Meta="",Badge=r.Local?T("本机记录","Local"):T("当前","Current"),Category="search",
                    Description=T("双击打开聊天。可选择中转范围，再把结果直接拖到输入框。","Double-click to open. Choose a format and drag a result to a composer.")}));
            }
            else
            {
                var tasks=await Task.Run(()=>TaskIndex.Read(scope,local,false,false,n==0),token);
                token.ThrowIfCancellationRequested();
                if(n==0) summary=WorkSignals.Summary(tasks);
                if(n==0)
                    foreach(var entry in tasks)
                    {
                        string body=entry.Pending!=null?entry.Pending.Text:entry.Activity;
                        if(entry.Warning!="") body=entry.Warning+" · "+(entry.Overlap.Count!=0?String.Join(", ",entry.Overlap):body);
                        var r=entry.Row;
                        results.Add(new Result{Row=r,Title=BubbleInfo.Clean(r.Title,128),Badge=entry.Badge,Category=entry.Category,
                            Sub=body!=""?(r.Local?T("本机记录  ·  ","Local  ·  "):"")+body:r.Caption,Meta=entry.Elapsed,Description=r.Caption+(body!=""?"\r\n"+body:"")});
                    }
                else
                {
                    var notes=tasks.Where(t=>t.Pending!=null).Select(t=>t.Pending).ToList();
                    if(inbox.Owner==scope) notes.AddRange(inbox.History.Where(q=>!notes.Any(v=>v.Key==q.Key)));
                    foreach(var note in notes)
                    {
                        var match=tasks.FirstOrDefault(t=>t.Row.Id==note.ChatId);
                        bool done=note.Key.Contains("#end-");
                        results.Add(new Result{Row=match==null?null:match.Row,Title=note.Title,Sub=note.Text,
                            Badge=note.State,Category=done?"done":"waiting",Meta="",Description=note.Text});
                    }
                }
            }
            bool safe=await Task.Run(()=>ChatData.Owner()==scope,token);
            if(!safe || IsDisposed || token.IsCancellationRequested || (local && !permit()) || Preferences.Privacy) return;
            Bind(results,summary);
        }
        catch(OperationCanceledException){}
        catch(Exception)
        {
            if(!token.IsCancellationRequested && !IsDisposed)
            {
                list.Items.Clear(); empty.Visible=true; empty.BringToFront();
                empty.Text=T("记录暂不可用 · 请从托盘检查兼容性","Records unavailable. Check diagnostics from the tray.");
            }
        }
        finally { if(cancel==current) working=false;current.Dispose(); if(cancel==current) cancel=null; }
    }

    void Bind(List<Result> rows,string summary)
    {
        var focus=Selected==null || Selected.Row==null?"":Selected.Row.Id;
        int top=Math.Max(0,list.TopIndex);
        binding=true;
        list.BeginUpdate();
        list.Items.Clear();
        list.Items.AddRange(rows.Cast<object>().ToArray());
        if(list.Items.Count>0)
        {
            list.SelectedIndex=Math.Max(0,rows.FindIndex(x=>x.Row!=null && x.Row.Id==focus));
            list.TopIndex=Math.Min(top,list.Items.Count-1);
        }
        list.EndUpdate();binding=false;
        empty.Visible=rows.Count==0;
        if(empty.Visible) empty.BringToFront();
        empty.Text=page==1?T("暂时没有待处理的消息","You're all caught up"):T("没有匹配的本机聊天","No matching local chats");
        status.Text=page==0?summary:
            page==1?rows.Count+T(" 条消息"," notifications"):
            (lastQuery==""?T("搜索标题、正文或文件名   ·   ","Titles, messages or files   ·   "):"")+rows.Count+T(" 条结果"," results");
        Describe();
    }

    void Describe()
    {
        var r=Selected;
        open.Enabled=preview.Enabled=stage.Enabled=mode.Enabled=r!=null && r.Row!=null;
        detail.Text=r==null?"":r.Description;
    }

    void DrawRow(object sender,DrawItemEventArgs e)
    {
        if(e.Index<0 || e.Index>=list.Items.Count) return;
        var item=(Result)list.Items[e.Index];
        var g=e.Graphics;
        var bounds=e.Bounds;
        bool selected=(e.State & DrawItemState.Selected)!=0;
        using(var fill=new SolidBrush(selected?selection:card)) g.FillRectangle(fill,bounds);
        Color tone=item.Category=="waiting"?Color.FromArgb(219,135,20):
            item.Category=="failed"?Color.FromArgb(212,76,71):
            item.Category=="running"?accent:muted;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var b=new SolidBrush(tone)) g.FillEllipse(b,D(15),bounds.Y+D(20),D(9),D(9));
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        var first=new Rectangle(D(35),bounds.Y+D(7),bounds.Width-D(192),D(29));
        var second=new Rectangle(D(35),bounds.Y+D(37),bounds.Width-D(155),D(26));
        var badge=new Rectangle(bounds.Width-D(160),first.Y,D(145),first.Height);
        DrawText(g,item.Title,bold,first,ink,false);
        DrawText(g,item.Sub.Replace("\n"," "),normal,second,muted,false);
        DrawText(g,item.Badge,normal,badge,tone,true);
        badge.Y=second.Y;
        DrawText(g,item.Meta,small,badge,muted,true);
        using(var pen=new Pen(Color.FromArgb(34,muted))) g.DrawLine(pen,D(35),bounds.Bottom-1,bounds.Right-D(14),bounds.Bottom-1);
    }

    static void DrawText(Graphics g,string text,Font font,Rectangle box,Color color,bool right)
    {
        using(var format=new StringFormat{FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter,
            LineAlignment=StringAlignment.Center,Alignment=right?StringAlignment.Far:StringAlignment.Near})
        using(var b=new SolidBrush(color)) g.DrawString(text,font,b,box,format);
    }
    sealed class GlassAction:Button
    {
        bool hot,pressed;
        protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=pressed=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.Clear(Parent.BackColor);
            int d=Math.Max(8,Height*2/3);
            using(var path=new GraphicsPath())
            {
                path.AddArc(1,1,d,d,180,90);
                path.AddArc(Width-d-2,1,d,d,270,90);
                path.AddArc(Width-d-2,Height-d-2,d,d,0,90);
                path.AddArc(1,Height-d-2,d,d,90,90);
                path.CloseFigure();
                using(var fill=new SolidBrush(BackColor))g.FillPath(fill,path);
                if(hot && Enabled) using(var b=new SolidBrush(Color.FromArgb(pressed?45:22,ForeColor)))g.FillPath(b,path);
                if(Focused && ShowFocusCues) using(var border=new Pen(ForeColor,1))g.DrawPath(border,path);
            }
            using(var fontColor=new SolidBrush(Enabled?ForeColor:Color.FromArgb(155,ForeColor)))
            using(var format=new StringFormat{LineAlignment=StringAlignment.Center,Alignment=StringAlignment.Center,
                Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(Text,Font,fontColor,new RectangleF(3,0,Width-6,Height),format);
        }
    }

    void OpenSelected()
    {
        var r=Selected;
        if(r==null || r.Row==null) return;
        try
        {
            if(!Catalog.Valid(r.Row,permit())) {Blank();return;}
            Process.Start(new ProcessStartInfo(r.Row.Link){UseShellExecute=true});
        }
        catch {detail.Text=T("请检查 Codex 链接关联","Check the Codex link handler");}
    }
    async void PinSelected()
    {
        var r=Selected;
        if(r==null || r.Row==null) return;
        try
        {
            bool allow=permit();
            var bubble=await Task.Run(()=>ChatData.Hover(r.Row.Title,allow,false,true,r.Row.Id));
            if(IsDisposed || Preferences.Privacy) return;
            if(bubble==null || bubble.History==null || bubble.History.Turns.Count==0 || !Catalog.Valid(r.Row,permit()))
            { detail.Text=T("没有可固定的历史消息","No local messages to pin");return; }
            pin(bubble);
        }
        catch { if(!IsDisposed) detail.Text=T("预览不可用","Preview unavailable"); }
    }
    void Stage()
    {
        var r=Selected;
        if(r==null || r.Row==null) return;
        transfer(r.Row,(ShareKind)mode.SelectedIndex);
        Close();
    }
    async void DragMove(object sender,MouseEventArgs e)
    {
        if(dragging || e.Button!=MouseButtons.Left || dragId=="" || Selected==null || Selected.Row==null ||
            Selected.Row.Id!=dragId || Native.CloseTo(e.Location,down)) return;
        dragging=true;
        var row=Selected.Row;
        var format=(ShareKind)mode.SelectedIndex;
        var allow=permit();
        try
        {
            var data=await Task.Run(()=>RelayDraft.Read(row,format,allow));
            if(IsDisposed || dragId!=row.Id || !Native.Down(1) || !Catalog.Valid(row,permit()) || Preferences.Privacy) return;
            if(Relay.Current==null || !await Relay.Current.Direct(list,data,true))
                detail.Text=T("未接收 · 可先放入中转窗","Not accepted. Stage the transfer to retry.");
        }
        catch(Exception) { if(!IsDisposed) detail.Text=T("中转不可用，请检查来源","Transfer unavailable. Check source."); }
        finally {dragging=false;dragId="";}
    }
}
