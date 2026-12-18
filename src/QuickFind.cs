using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

enum FindKind { All,Title,Reply,Code,File,Favorite,Message }

sealed class Hit
{
    internal ChatRef Row;
    internal FindKind Kind;
    internal string Title="",Text="",Sample="",Clip="";
    internal string Caption
    {
        get
        {
            switch(Kind)
            {
                case FindKind.Code: return Ui.T("代码","Code");
                case FindKind.File: return Ui.T("文件","File");
                case FindKind.Reply: return Ui.T("回复","Reply");
                case FindKind.Message: return Ui.T("提问","Prompt");
                case FindKind.Favorite: return Ui.T("收藏","Saved");
                default: return Ui.T("聊天","Chat");
            }
        }
    }
}

static class QuickFind
{
    internal const int Limit=80;
    static bool Has(string value,string term) {return (value??"").IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0;}
    static string Snip(string value,string term)
    {
        int start=Math.Max(0,value.IndexOf(term,StringComparison.OrdinalIgnoreCase)-24);
        if(start>0 && Char.IsLowSurrogate(value[start])) start--;
        return (start==0?"":"…")+BubbleInfo.Clean(value.Substring(start,Math.Min(value.Length-start,350)),200);
    }
    static IEnumerable<string> Code(string message)
    {
        string marker="";
        int start=0,offset=0;
        foreach(var line in message.Split('\n'))
        {
            var s=line.TrimStart();
            if(marker=="")
            {
                if(s.StartsWith("```") || s.StartsWith("~~~"))
                {
                    marker=s.Substring(0,3);
                    start=offset+line.Length+1;
                }
            }
            else if(s.StartsWith(marker))
            {
                if(offset>start) yield return message.Substring(start,offset-start).TrimEnd();
                marker="";
            }
            offset+=line.Length+1;
        }
    }

    internal static List<Hit> Read(string owner,bool local,FindKind kind,string term,CancellationToken token)
    {
        var hits=new List<Hit>();
        term=term.Trim();
        if(Preferences.Privacy || String.IsNullOrEmpty(owner) || owner!=ChatData.Owner()) return hits;
        var all=kind==FindKind.All;
        var rows=Catalog.List(local,owner);
        if(all || kind==FindKind.Title)
            foreach(var r in rows.Where(r=>Has(r.Title,term)||Has(r.Project,term)).Take(all?16:Limit))
                hits.Add(new Hit{Row=r,Kind=FindKind.Title,Title=BubbleInfo.Clean(r.Title,120),Sample=r.Caption});
        if(all || kind==FindKind.Favorite)
        {
            List<Clip> clips;
            try {clips=Library.Saved();} catch {if(!all) throw;clips=new List<Clip>();}
            foreach(var clip in clips.Where(c=>Has(c.Text,term)||Has(c.Title,term)).Take(all?12:Limit))
                hits.Add(new Hit{Kind=FindKind.Favorite,Clip=clip.Id,Text=clip.Text,
                    Title=BubbleInfo.Clean(clip.Title,120),Sample=Snip(clip.Text,term)});
        }
        if((term!="" || !all) && kind!=FindKind.Title && kind!=FindKind.Favorite)
        using(var db=new TipStore(ClientFiles.History))
        {
            foreach(var row in rows)
            {
                token.ThrowIfCancellationRequested();
                if(hits.Count>=Limit) break;
                string label=BubbleInfo.Clean(row.Title,120);
                if(kind==FindKind.File || all)
                {
                    var names=db.Query(@"SELECT DISTINCT json_extract(j.value,'$.path'),json_extract(j.value,'$.kind.move_path'),
                        json_extract(j.value,'$.kind.movePath') FROM thread_items i, json_each(i.item_json,'$.changes') j
                        WHERE i.thread_id=? AND item_type='fileChange' AND json_valid(item_json) AND j.type='object'
                        ORDER BY i.rollout_ordinal DESC",row.Id);
                    foreach(var name in names.SelectMany(x=>x).Select(ActivityFeed.Leaf)
                        .Where(x=>x!="" && Has(x,term)).Distinct().Take(all?3:15))
                        hits.Add(new Hit{Kind=FindKind.File,Title=label,Sample=name,Text=name,Row=row});
                    if(!all) continue;
                }
                // No command arguments, tool outputs or reasoning. Check a
                // visible message again after client metadata is stripped.
                var candidates=db.Query(@"SELECT item_type,substr("+Transcript.Body+@",1,262144)
                    FROM thread_items WHERE thread_id=?1 AND item_type IN ('agentMessage','userMessage')
                    AND json_valid(item_json) AND (?2='' OR instr(lower(item_json),lower(?2))>0)
                    ORDER BY rollout_ordinal DESC LIMIT 128",row.Id,term);
                int matches=0;
                foreach(var item in candidates)
                {
                    token.ThrowIfCancellationRequested();
                    if(item[1].Length>=262144) continue;
                    bool assistant=item[0]=="agentMessage";
                    if(kind==FindKind.Reply && !assistant) continue;
                    string text=Transcript.Visible(item[1]);
                    if(text=="" || !Has(text,term)) continue;
                    var k=assistant?FindKind.Reply:FindKind.Message;
                    var part=kind==FindKind.Code || all?Code(text).FirstOrDefault(v=>Has(v,term)):null;
                    if(part!=null) {k=FindKind.Code;text=part;}
                    else if(kind==FindKind.Code) continue;
                    hits.Add(new Hit{Row=row,Kind=k,Title=label,Sample=Snip(text,term),Text=text});
                    if(++matches>=(all?3:12) || hits.Count>=Limit) break;
                }
            }
        }
        token.ThrowIfCancellationRequested();
        return !Preferences.Privacy && ChatData.Owner()==owner?hits.Take(Limit).ToList():new List<Hit>();
    }
}

sealed class QuickWindow : Surface
{
    readonly Relay app;
    readonly TextBox input;
    readonly ComboBox kind;
    readonly ListBox matches;
    readonly Label info;
    readonly Button pin,stage;
    readonly System.Windows.Forms.Timer delay=new System.Windows.Forms.Timer{Interval=220};
    readonly System.Windows.Forms.Timer guard=new System.Windows.Forms.Timer{Interval=1100};
    CancellationTokenSource lookup;
    string scope="";
    bool dragging,down,opening,local;
    Point start;
    Hit Pick {get{return matches.SelectedItem as Hit;}}

    internal QuickWindow(Relay relay,bool? dark=null):base(dark??relay.Dark,Ui.T("快速搜索","Quick search"),650,424,450,300)
    {
        app=relay;
        input=Attach(new TextBox{BorderStyle=BorderStyle.FixedSingle,Font=heading,MaxLength=200,
            AccessibleName=T("搜索本机聊天和收藏","Search local history and favorites")});
        kind=Attach(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat});
        kind.Items.AddRange(new[]{T("全部","All"),T("聊天","Chats"),T("历史回复","Replies"),T("代码块","Code blocks"),
            T("文件名","Files"),T("收藏","Favorites")});
        kind.SelectedIndex=0;
        matches=Attach(new ListBox{DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=D(57),
            IntegralHeight=false,BorderStyle=BorderStyle.None,AccessibleName=T("搜索结果","Results")});
        info=LabelFor("");info.BackColor=BackColor;info.ForeColor=muted;info.Font=small;
        pin=ButtonFor(T("固定预览","Pin preview"),()=>Act(true,false));
        stage=ButtonFor(T("放入暂存架","Stage"),()=>Act(false,false));
        Primary(stage);
        matches.DrawItem+=Draw;
        matches.SelectedIndexChanged+=(s,e)=>Buttons();
        matches.DoubleClick+=(s,e)=>Act(false,false);
        matches.MouseDown+=(s,e)=>{down=e.Button==MouseButtons.Left && matches.IndexFromPoint(e.Location)>=0;start=e.Location;};
        matches.MouseUp+=(s,e)=>down=false;
        matches.MouseMove+=(s,e)=>{
            if(!down || e.Button!=MouseButtons.Left || Native.CloseTo(start,e.Location)) return;
            down=false;matches.Capture=false;Act(false,true);
        };
        Shown+=(s,e)=>{input.Focus();BeginSearch();guard.Start();};
        Resize+=(s,e)=>Arrange();
        input.TextChanged+=(s,e)=>Changed();kind.SelectedIndexChanged+=(s,e)=>Changed();
        delay.Tick+=(s,e)=>{delay.Stop();BeginSearch();};
        guard.Tick+=(s,e)=>{
            if(scope=="" || dragging) return;
            try {if(Preferences.Privacy || local!=app.MayReadLocal || scope!=ChatData.Owner()) Close();}
            catch {Close();}
        };
        KeyDown+=(s,e)=>{
            if(kind.DroppedDown) return;
            if(e.KeyCode==Keys.Escape) Close();
            else if(e.KeyCode==Keys.Enter) Act(e.Shift,false);
            else if(input.Focused && (e.KeyCode==Keys.Up || e.KeyCode==Keys.Down) && matches.Items.Count>0)
                matches.SelectedIndex=Math.Max(0,Math.Min(matches.Items.Count-1,matches.SelectedIndex+(e.KeyCode==Keys.Up?-1:1)));
            else return;
            e.SuppressKeyPress=true;
        };
        Arrange();Buttons();
    }
    void Arrange()
    {
        Place(input,17,17,W-161,35);
        Place(kind,W-132,20,115,31);
        Place(matches,17,61,W-34,H-126);
        Place(info,17,H-54,W-272,38);
        Place(pin,W-244,H-52,107,35);
        Place(stage,W-129,H-52,112,35);
    }
    void Buttons()
    {
        pin.Enabled=Pick!=null && Pick.Row!=null;
        stage.Enabled=Pick!=null;
        stage.Text=Pick!=null && Pick.Kind==FindKind.Title?T("中转正文","Stage chat"):T("暂存片段","Stage text");
    }
    void Draw(object sender,DrawItemEventArgs e)
    {
        if(e.Index<0 || e.Index>=matches.Items.Count) return;
        var hit=(Hit)matches.Items[e.Index];
        var r=e.Bounds;
        using(var fill=new SolidBrush((e.State&DrawItemState.Selected)!=0?tint:card)) e.Graphics.FillRectangle(fill,r);
        Line(e.Graphics,hit.Caption,strong,accent,D(12),r.Y+D(6),D(59),D(20));
        Line(e.Graphics,hit.Title,strong,ink,D(78),r.Y+D(6),r.Width-D(174),D(20));
        string mark=hit.Row==null?"★":hit.Row.Local?T("其他工作区","Local"):T("当前","Current");
        Line(e.Graphics,mark,small,muted,r.Width-D(96),r.Y+D(6),D(82),D(20),true);
        Line(e.Graphics,hit.Sample,normal,muted,D(12),r.Y+D(27),r.Width-D(26),D(23));
    }
    void Changed()
    {
        if(lookup!=null) lookup.Cancel();
        matches.Items.Clear();Buttons();
        delay.Stop();delay.Start();
        info.Text=T("正在搜索…","Searching…");
    }
    internal async void BeginSearch()
    {
        if(lookup!=null) lookup.Cancel();
        var source=lookup=new CancellationTokenSource();
        var token=source.Token;
        string term=input.Text;
        bool permit=app.MayReadLocal;
        var type=(FindKind)kind.SelectedIndex;
        try
        {
            string owner=await Task.Run(()=>ChatData.Owner(),token);
            token.ThrowIfCancellationRequested();
            if(IsDisposed || owner=="" || scope!="" && owner!=scope || Preferences.Privacy || permit!=app.MayReadLocal)
            {if(!IsDisposed) Close();return;}
            scope=owner;local=permit;
            var found=await Task.Run(()=>QuickFind.Read(owner,permit,type,term,token),token);
            token.ThrowIfCancellationRequested();
            if(IsDisposed || permit!=app.MayReadLocal || Preferences.Privacy || owner!=ChatData.Owner()) return;
            matches.BeginUpdate();
            matches.Items.Clear();
            foreach(var item in found) matches.Items.Add(item);
            if(found.Count>0) matches.SelectedIndex=0;
            matches.EndUpdate();
            Buttons();
            info.Text=found.Count==0?T("未找到 · 试试短一点的词","No results. Try a shorter query."):
                found.Count+(found.Count==QuickFind.Limit?"+":"")+T(" 项 · 拖出或按 Enter 暂存",found.Count==1?" match · Drag or Enter to stage":" matches · Drag or Enter to stage");
        }
        catch(OperationCanceledException){}
        catch {if(!IsDisposed && !token.IsCancellationRequested) info.Text=T("读取失败，请检查本机权限","Check local access");}
        finally {if(lookup==source) lookup=null;source.Dispose();}
    }
    async void Act(bool preview,bool drag)
    {
        var hit=Pick;
        if(!app.Ready || hit==null || dragging || opening || preview && hit.Row==null) return;
        opening=true;dragging=drag;
        try
        {
            if(scope!=ChatData.Owner() || hit.Row!=null && !Catalog.Valid(hit.Row,app.MayReadLocal) ||
               hit.Clip!="" && !Library.Saved().Any(c=>c.Id==hit.Clip)) {Close();return;}
            if(preview)
            {
                var infoCard=await Task.Run(()=>ChatData.Hover(hit.Row.Title,local,false,true,hit.Row.Id));
                if(IsDisposed || Preferences.Privacy || !app.Ready || !Catalog.Valid(hit.Row,app.MayReadLocal)) return;
                if(infoCard==null || infoCard.History==null || infoCard.History.Turns.Count==0)
                {info.Text=T("没有可读的聊天记录","No readable messages");return;}
                app.PinQuick(infoCard);Close();return;
            }
            if(hit.Kind==FindKind.Title)
            {
                if(!drag) {app.StageRow(hit.Row,ShareKind.Markdown);Close();return;}
                var transcript=await Task.Run(()=>RelayDraft.Read(hit.Row,ShareKind.Markdown,local));
                if(!IsDisposed && app.Ready && Catalog.Valid(hit.Row,app.MayReadLocal)) await app.Direct(matches,transcript,true);
            }
            else
            {
                var draft=RelayDraft.Snippet(hit.Title,hit.Text);
                draft.Context=hit.Row;
                await app.Direct(matches,draft,drag);
                if(!drag && !IsDisposed) Close();
            }
        }
        catch {if(!IsDisposed) info.Text=T("暂时无法使用这条记录","This record is unavailable");}
        finally {dragging=opening=false;}
    }
    protected override void Dispose(bool disposing)
    {
        if(disposing) {delay.Dispose();guard.Dispose();if(lookup!=null) lookup.Cancel();}
        base.Dispose(disposing);
    }
}

partial class Relay
{
    const int FindKey=0x526;
    [DllImport("user32.dll", SetLastError=true)]
    static extern bool RegisterHotKey(IntPtr window,int id,uint modifiers,uint key);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr window,int id);
    QuickWindow finder;
    bool hotkey;
    internal void PinQuick(BubbleInfo info) {pins.Add(info);}
    void OpenQuick()
    {
        if(!Ready) return;
        if(finder==null || finder.IsDisposed) {finder=new QuickWindow(this);finder.Show();}
        else {finder.WindowState=FormWindowState.Normal;finder.Activate();}
    }
    void ClearKey()
    {
        if(hotkey && IsHandleCreated) UnregisterHotKey(Handle,FindKey);
        hotkey=false;
    }
    bool SetKey(bool enabled)
    {
        ClearKey();
        if(!enabled) return true;
        hotkey=RegisterHotKey(Handle,FindKey,0x4003,(uint)Keys.Space);
        return hotkey;
    }
    void QuickMenu()
    {
        var open=new ToolStripMenuItem(Ui.T("快速搜索","Quick search"),null,(s,e)=>OpenQuick());
        var toggle=new ToolStripMenuItem(Ui.T("启用 Ctrl + Alt + 空格","Enable Ctrl + Alt + Space"))
            {CheckOnClick=true,Checked=Preferences.Flag("QuickKey")};
        if(!SetKey(toggle.Checked)) toggle.Checked=false;
        toggle.Click+=(s,e)=>{
            if(!SetKey(toggle.Checked))
            {
                toggle.Checked=false;
                Hint(Ui.T("快捷键已占用，请从托盘搜索","Hotkey unavailable. Use the tray."));
            }
            Preferences.Set("QuickKey",toggle.Checked);
        };
        menu.Items.Add(toggle);
        menu.Items.Insert(0,open);
        menu.Opened+=(s,e)=>open.Enabled=Ready;
    }
    protected override void WndProc(ref Message m)
    {
        if(m.Msg==0x0312 && (int)m.WParam==FindKey && hotkey)
        {
            if(!IsDisposed && !Preferences.Privacy && !menu.Visible) OpenQuick();
            return;
        }
        base.WndProc(ref m);
    }
}
