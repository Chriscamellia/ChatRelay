using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

sealed class ShelfWindow : Surface
{
    readonly Relay app;
    readonly ListBox list;
    readonly Label note,empty,size,privacy;
    readonly ComboBox budget;
    readonly RichTextBox preview;
    readonly Button shelf,saved,all,up,down,remove,favorite,drag,mask,keep,confirm;
    readonly Timer expiry=new Timer{Interval=10000};
    bool favorites,binding,moving;
    Point start;
    bool held;
    string raw="",shown="";
    Review check;
    bool approved;
    static readonly int[] targets={0,512,2048,8192};

    internal ShelfWindow(Relay owner,bool dark)
        : base(dark,Ui.T("暂存架","Shelf"),472,588,400,424)
    {
        app=owner;
        shelf=ButtonFor(T("暂存架","Shelf"),()=>Reload(null,false));
        saved=ButtonFor(T("收藏夹","Favorites"),()=>Reload(null,true));
        all=ButtonFor(T("全选","All"),SelectAllRows);
        up=ButtonFor("↑",()=>Shift(-1));
        down=ButtonFor("↓",()=>Shift(1));
        remove=ButtonFor(T("移除","Remove"),RemoveSelected);
        Explain(up,T("上移一项","Move up")); Explain(down,T("下移一项","Move down"));
        list=Attach(new ListBox{SelectionMode=SelectionMode.MultiExtended,DrawMode=DrawMode.OwnerDrawFixed,
            IntegralHeight=false,ItemHeight=D(46),BorderStyle=BorderStyle.None,AccessibleName=T("中转内容","Shelf items")});
        list.DrawItem+=DrawRow;
        list.SelectedIndexChanged+=(s,e)=>{if(!binding) UpdateContent();};
        list.DoubleClick+=(s,e)=>{if(!favorites && Items.Count==1) app.FocusItem(Items[0]);};
        empty=LabelFor(T("把选中的文字拖到这里","Drop selected text here"));
        empty.TextAlign=ContentAlignment.MiddleCenter;
        empty.ForeColor=muted;
        budget=Attach(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,
            AccessibleName=T("长度预算","Length budget")});
        budget.Items.AddRange(new[]{T("完整内容","Full length"),T("约 512 · 节选","≈ 512 · excerpt"),
            T("约 2K · 节选","≈ 2K · excerpt"),T("约 8K · 节选","≈ 8K · excerpt")});
        budget.SelectedIndex=0;
        budget.SelectedIndexChanged+=(s,e)=>UpdateContent();
        size=LabelFor(""); size.BackColor=BackColor;size.Font=strong;
        favorite=ButtonFor(T("收藏","Save"),SaveOrStage);
        preview=Attach(new RichTextBox{ReadOnly=true,BorderStyle=BorderStyle.None,DetectUrls=false,
            HideSelection=false,ShortcutsEnabled=false,EnableAutoDragDrop=false,ScrollBars=RichTextBoxScrollBars.Vertical,
            AccessibleName=T("核对正文，可选择其中几句拖出","Review text or select an excerpt")});
        preview.SelectionChanged+=(s,e)=>{if(!binding) Describe();};
        privacy=LabelFor("");privacy.BackColor=BackColor;privacy.ForeColor=warning;privacy.Font=small;
        mask=ButtonFor(T("隐去","Mask"),()=>ReviewChoice(true));
        keep=ButtonFor(T("保留","Keep"),()=>ReviewChoice(false));
        note=LabelFor("");note.BackColor=BackColor;note.ForeColor=muted;note.Font=small;
        confirm=ButtonFor(T("已送达","Confirm"),Confirm);
        Explain(confirm,T("仅在核对目标输入框后确认。会更新增量进度并从暂存架移除。","Confirm only after checking the target. This updates receipts and removes these drafts."));
        drag=ButtonFor(T("按住拖出","Drag out"));
        Primary(drag);
        drag.MouseDown+=(s,e)=>{start=e.Location;held=e.Button==MouseButtons.Left;};
        drag.MouseUp+=(s,e)=>held=false;
        drag.MouseMove+=Drag;
        Explain(drag,T("拖到任意接受文本的 AI 输入框，不自动发送","Drag to any AI input that accepts text. Nothing sends automatically."));
        foreach(var c in new Control[]{this,list,empty,preview})
        {
            c.AllowDrop=true;
            c.DragEnter+=DragOverText;c.DragOver+=DragOverText;c.DragDrop+=DropText;
        }
        KeyDown+=(s,e)=>
        {
            if(e.KeyCode==Keys.Escape && !moving) Close();
            else if(e.Control && e.KeyCode==Keys.A && list.Focused) {SelectAllRows();e.SuppressKeyPress=true;}
            else if(e.KeyCode==Keys.Delete && list.Focused) RemoveSelected();
        };
        expiry.Tick+=(s,e)=>{list.Invalidate();};
        expiry.Start();
        FormClosed+=(s,e)=>expiry.Dispose();
        Resize+=(s,e)=>Arrange();
        Arrange();
    }
    void Arrange()
    {
        int w=W-32,h=H,lh=Math.Max(72,Math.Min(284,(int)((h-172)*.44)));
        Place(shelf,16,13,82,32);Place(saved,101,13,86,32);
        Place(all,W-218,14,52,30);Place(up,W-162,14,34,30);Place(down,W-124,14,34,30);
        Place(remove,W-86,14,70,30);
        Place(list,16,56,w,lh);Place(empty,16,56,w,lh);
        int y=lh+66;
        Place(size,16,y,w-212,30);Place(budget,W-224,y+2,126,26);Place(favorite,W-92,y,76,29);
        Place(preview,16,y+39,w,h-y-166);
        Place(privacy,16,h-119,w-144,29);
        Place(mask,W-154,h-119,66,29);Place(keep,W-83,h-119,67,29);
        Place(note,16,h-89,w,25);
        Place(confirm,16,h-57,100,41);Place(drag,confirm.Visible?124:16,h-57,w-(confirm.Visible?108:0),41);
    }

    List<ShelfItem> Items {get{return list.SelectedItems.OfType<ShelfItem>().ToList();}}
    List<Clip> Clips {get{return list.SelectedItems.OfType<Clip>().ToList();}}
    internal void Reload(ShelfItem select,bool useSaved)
    {
        if(IsDisposed) return;
        binding=true;
        bool switchPage=favorites!=useSaved;
        var old=list.SelectedItems.Cast<object>().ToList();
        favorites=useSaved;
        Tab(shelf,!favorites);Tab(saved,favorites);
        up.Enabled=down.Enabled=!favorites;
        favorite.Text=favorites?T("放入","Stage"):T("收藏","Save");
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            empty.Text=useSaved?T("还没有收藏的片段","No saved snippets yet"):
                T("把选中的文字拖到这里，或从聊天列表拖入中转窗","Drop text here or drag a chat to the relay panel");
            if(favorites) list.Items.AddRange(Library.Saved().Cast<object>().ToArray());
            else list.Items.AddRange(app.shelf.List.Cast<object>().ToArray());
            if(select!=null && list.Items.Contains(select)) list.SelectedItem=select;
            else if(!switchPage) foreach(var o in old) if(list.Items.Contains(o)) list.SetSelected(list.Items.IndexOf(o),true);
            if(list.SelectedIndices.Count==0 && list.Items.Count>0)
                list.SelectedIndex=useSaved?0:list.Items.Count-1;
            if(switchPage || select!=null) budget.SelectedIndex=0;
        }
        catch {empty.Text=T("无法解密收藏夹，原文件已保留","Cannot unlock favorites. Original file preserved.");}
        finally {list.EndUpdate();binding=false;}
        empty.Visible=list.Items.Count==0;
        UpdateContent();
    }

    void DrawRow(object sender,DrawItemEventArgs e)
    {
        if(e.Index<0 || e.Index>=list.Items.Count) return;
        var a=list.Items[e.Index] as ShelfItem;
        var b=list.Items[e.Index] as Clip;
        bool chosen=(e.State&DrawItemState.Selected)!=0;
        var r=e.Bounds;
        using(var fill=new SolidBrush(chosen?tint:card)) e.Graphics.FillRectangle(fill,r);
        string title=a==null?b.Title:a.Draft.Title;
        string meta=a==null?new DateTime(b.Saved,DateTimeKind.Utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm"):
            a.Caption+(a.Draft.Turns>0?" · "+a.Draft.Turns+T(" 轮"," turns"):"")+" · ≈ "+a.Check.Tokens.ToString("N0")+" tokens";
        string when=a==null?"★":a.Pending?T("待确认","Check"):a.NeedsReview?T("请检查","Review"):
            Math.Max(0,Math.Ceiling((a.Expires-DateTime.UtcNow).TotalMinutes)).ToString()+T(" 分钟"," min");
        Line(e.Graphics,chosen?"✓":(e.Index+1).ToString("00"),strong,chosen?accent:muted,D(11),r.Y,D(26),r.Height);
        Line(e.Graphics,title,strong,chosen?accent:ink,D(39),r.Y+D(3),r.Width-D(125),D(21));
        Line(e.Graphics,meta,small,muted,D(39),r.Y+D(23),r.Width-D(120),D(19));
        Line(e.Graphics,when,small,a!=null && a.NeedsReview?warning:muted,r.Width-D(82),r.Y,D(70),r.Height,true);
    }
    void SelectAllRows()
    {
        binding=true;
        for(int i=0;i<list.Items.Count;i++) list.SetSelected(i,true);
        binding=false;UpdateContent();
    }
    void Shift(int direction)
    {
        var chosen=Items;
        if(chosen.Count==1 && app.shelf.Shift(chosen[0],direction)) Reload(chosen[0],false);
    }
    void RemoveSelected()
    {
        if(favorites)
        {
            var selected=Clips;
            if(selected.Count==0 || MessageBox.Show(this,T("删除选中的收藏？","Delete selected favorites?"),Text,
                MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
            foreach(var clip in selected)
                if(!Library.Forget(clip.Id)) {note.Text=T("未能删除收藏","Could not delete favorite");return;}
        }
        else foreach(var i in Items) app.Discard(i);
        Reload(null,favorites);
    }

    void UpdateContent()
    {
        if(binding || IsDisposed) return;
        binding=true;
        try
        {
            var lines=Items;
            int count=list.SelectedIndices.Count;
            bool link=lines.Count==1 && lines[0].Draft.IsLink;
            budget.Enabled=!link;
            up.Enabled=down.Enabled=!favorites && count==1;
            remove.Enabled=count!=0;
            raw=favorites?String.Join("\r\n\r\n---\r\n\r\n",Clips.Select(c=>c.Text)):Shelf.Together(lines);
            check=Review.Inspect(raw);
            approved=!check.Sensitive || !favorites && lines.All(i=>i.Approved || !i.NeedsReview);
            shown=Budget.Fit(check.Safe,link?0:targets[Math.Max(0,budget.SelectedIndex)]);
            preview.Text=shown;
            preview.SelectionStart=0;preview.SelectionLength=0;
            note.Text=T("Ctrl 多选，按顺序合并。选中正文可只拖几句。","Ctrl-click to combine in order. Select text for an excerpt.");
        }
        catch(InvalidOperationException ex)
        {
            raw=shown=preview.Text="";
            note.Text=ex.Message;
            approved=false;check=null;
        }
        finally {binding=false;}
        Describe();
    }
    string Payload {get{return preview.SelectionLength>0?preview.SelectedText:shown;}}
    void Describe()
    {
        if(IsDisposed) return;
        int n=list.SelectedIndices.Count;
        bool partial=preview.SelectionLength>0 || shown!=raw;
        drag.Enabled=favorite.Enabled=approved && !String.IsNullOrWhiteSpace(Payload);
        size.Text=n+T(" 项 · ≈ ",n==1?" item · ≈ ":" items · ≈ ")+Budget.Estimate(Payload).ToString("N0")+" tokens";
        drag.Text=!approved?T("先核对敏感信息","Review marked details first"):
            partial?T("按住拖出选段","Drag excerpt"):n>1?T("按住合并拖出","Drag combined text"):T("按住拖到 AI 输入框","Drag to an AI composer");
        mask.Visible=keep.Visible=!approved && check!=null;
        privacy.Text=check==null?"":!approved?check.Warning:partial?
            T("仅发送选段，不更新增量记录","Excerpt only · receipt unchanged"):
            T("本机暂存 30 分钟 · 不自动发送","30 min in memory · no automatic sending");
        if(favorites && approved) privacy.Text=T("仅保存在当前 Windows 用户下","Saved for this Windows user");
        privacy.ForeColor=approved?muted:warning;
        Explain(privacy,privacy.Text);
        PendingChanged();
    }
    internal void PendingChanged()
    {
        if(IsDisposed) return;
        confirm.Visible=!favorites && Items.Count>0 && Items.All(i=>i.Pending);
        Arrange();
        list.Invalidate();
    }
    void ReviewChoice(bool redact)
    {
        if(check==null) return;
        if(redact)
        {
            shown=Budget.Fit(check.Masked,targets[budget.SelectedIndex]);
            binding=true;preview.Text=shown;binding=false;
        }
        else if(!favorites) foreach(var i in Items) i.Approved=true;
        approved=true;
        Describe();
        list.Invalidate();
        note.Text=redact?T("仅本次使用隐去后的版本","Personal details masked for this drop"):
            T("已标记为核对过，密钥仍然隐藏","Reviewed. Detected keys remain hidden.");
    }
    void SaveOrStage()
    {
        if(!app.Ready || !approved || Payload.Length==0) return;
        string name=Items.Count==1?Items[0].Draft.Title:Clips.Count==1?Clips[0].Title:
            T("合并片段 ","Combined ")+DateTime.Now.ToString("MM/dd HH:mm");
        try
        {
            if(favorites) app.StageDraft(RelayDraft.Snippet(name,Payload),null);
            else note.Text=Library.Save(name,Payload)?T("已加密保存到收藏夹","Saved to encrypted favorites"):
                T("未保存，检查磁盘与大小限制","Not saved. Check storage and size limits.");
        }
        catch(InvalidOperationException ex){note.Text=ex.Message;}
    }
    void Confirm()
    {
        var selected=Items;
        if(app.Ready && selected.Count>0 && selected.All(i=>i.Pending) && !app.Delivered(selected))
            note.Text=T("记录未写入，仍在暂存架中","Could not record delivery. Kept on shelf.");
    }
    void DragOverText(object sender,DragEventArgs e)
    {
        e.Effect=app.Ready && !moving && SelectedText.CanDrop(e.Data,e.AllowedEffect)?DragDropEffects.Copy:DragDropEffects.None;
    }
    void DropText(object sender,DragEventArgs e)
    {
        DragOverText(sender,e);
        if(e.Effect==DragDropEffects.None || !app.StageText(SelectedText.Drop(e.Data)))
        {
            e.Effect=DragDropEffects.None;
            note.Text=T("请拖入选中的文字，不接收文件或私人网址","Drag selected text. Files and private links are excluded.");
        }
    }
    async void Drag(object sender,MouseEventArgs e)
    {
        if(!held || moving || e.Button!=MouseButtons.Left || Native.CloseTo(e.Location,start) || !app.Ready || !approved) return;
        held=false;moving=true;drag.Capture=false;
        try
        {
            string text=Payload;
            bool whole=preview.SelectionLength==0 && shown==raw;
            bool ok;
            if(favorites)
            {
                var entry=app.StageDraft(RelayDraft.Snippet(Clips.Count==1?Clips[0].Title:T("收藏片段","Saved text"),text),null);
                entry.Approved=true;
                ok=await app.Export(drag,new[]{entry},entry.Text,true);
            }
            else ok=await app.Export(drag,Items,text,whole,approved && !whole);
            if(!IsDisposed) note.Text=ok?T("请核对目标输入框，确认后再发送","Check the draft before sending."):
                T("未接收 · 已保留，可重新拖动","Drop not accepted. Try again.");
        }
        catch {if(!IsDisposed) note.Text=T("未拖出 · 请检查所选内容","Check the selection and try again.");}
        finally {moving=false;}
    }
}
