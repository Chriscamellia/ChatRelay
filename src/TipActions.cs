using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class TipCard
{
    sealed class Slice
    {
        internal float Start,End;
        internal string Key,Text,Role;
    }
    readonly List<Slice> slices=new List<Slice>();
    readonly HashSet<string> picked=new HashSet<string>();
    bool choosing,draggingText,ignoreClick,following;
    Point textDown;
    Slice candidate;
    string messageNote="";
    long noteUntil;
    internal bool Handling {get{return movingPin || resizingPin || draggingText || candidate!=null;}}
    void ClearChoices()
    {
        picked.Clear();
        slices.Clear();
        candidate=null;
        choosing=ignoreClick=following=false;
        messageNote="";
    }
    internal void ReadFollowing(ChatRef r) {following=r!=null && Library.Followed().Contains(Library.Source(r));}
    void AddSlice(MiniHistory.Round round,MiniHistory.Message message,float start,int position)
    {
        slices.Add(new Slice {Start=start,End=cursorY,Key=round.Id+"/"+position+"/"+Library.Hash(message.Text),
            Text=message.Text,Role=message.Type=="user"?Ui.T("用户","User"):"Codex"});
    }
    Slice AtText(Point p)
    {
        var loc=Logical(p);
        if(!Interactive || ShowingScene || loc.X<13 || loc.X>425 || loc.Y<TopBar || loc.Y>TopBar+page) return null;
        float y=loc.Y-TopBar+offset;
        return slices.FirstOrDefault(s=>y>=s.Start && y<s.End);
    }
    void PickDown(MouseEventArgs e)
    {
        ignoreClick=false;
        candidate=null;
        if(!Interactive || e.Button!=MouseButtons.Left || ShowingScene) return;
        textDown=e.Location;
        candidate=AtText(e.Location);
        if(choosing && Target(e.Location)==10 && picked.Count>0)
            candidate=slices.FirstOrDefault(s=>picked.Contains(s.Key));
    }
    internal string Chosen()
    {
        var value=slices.Where(s=>picked.Contains(s.Key)).ToList();
        if(value.Count==1) return value[0].Text;
        return String.Join("\r\n\r\n",value.Select(s=>"### "+s.Role+"\r\n\r\n"+s.Text));
    }
    async void TransferSlice(Slice one,bool drag)
    {
        var app=Relay.Current;
        if(app==null || !app.Ready || draggingText || !Interactive) return;
        var snapshot=info;
        var text=choosing?Chosen():one==null?"":one.Text;
        if(String.IsNullOrWhiteSpace(text)) return;
        candidate=null;
        draggingText=true;
        Capture=false;
        CancelProbe();
        try
        {
            var row=ResolveTarget(app);
            if(row==null) return;
            var draft=RelayDraft.Snippet(snapshot.Title,text);
            draft.Context=row;
            await app.Direct(this,draft,drag);
            if(!IsDisposed && info==snapshot)
            {
                choosing=false;picked.Clear();
                if(Visible) Present(Location);
            }
        }
        catch {Note(Ui.T("无法拖出，请核对本机记录","Check local history"));}
        finally {draggingText=false;}
    }
    bool MoveText(MouseEventArgs e)
    {
        if(draggingText) return true;
        if(e.Button!=MouseButtons.Left) {candidate=null;return false;}
        if(candidate==null || Native.CloseTo(textDown,e.Location)) return false;
        if(choosing && !picked.Contains(candidate.Key)) picked.Add(candidate.Key);
        ignoreClick=true;
        TransferSlice(candidate,true);
        return true;
    }
    void Note(string text)
    {
        if(IsDisposed || !Interactive) return;
        messageNote=text;
        noteUntil=clock.ElapsedMilliseconds+2900;
        if(Visible) Present(Location);
    }
    ChatRef ResolveTarget(Relay relay)
    {
        if(!Interactive || !relay.Ready || Preferences.Privacy) return null;
        var r=DeskTarget;
        if(r==null) r=Catalog.List(relay.MayReadLocal,info.OwnerKey).SingleOrDefault(c=>c.Id==info.ChatId);
        if(r==null || r.Owner!=info.OwnerKey || r.Id!=info.ChatId || !Catalog.Valid(r,relay.MayReadLocal)) return null;
        return r;
    }
    void TipAction(int key)
    {
        var app=Relay.Current;
        if(key==10)
        {
            if(choosing && picked.Count>0) {TransferSlice(null,false);return;}
            choosing=!choosing;picked.Clear();messageNote="";
            if(Visible) Present(Location);
            return;
        }
        if(choosing && key==11) {choosing=false;picked.Clear();if(Visible) Present(Location);return;}
        if(app==null || !app.Ready || !Interactive) return;
        try
        {
            var row=ResolveTarget(app);
            if(row==null) {Note(Ui.T("来源已改变，请重新打开","Source changed. Reopen."));return;}
            if(key==11) {app.ShowTrace(row,info.History.Turns[Current()].Id,Bounds);return;}
            if(key==12)
            {
                bool enabled=!Library.Followed().Contains(Library.Source(row));
                if(Library.Follow(row,enabled)) {following=enabled;app.FollowingChanged();Note(enabled?Ui.T("已关注","Following"):Ui.T("已取消关注","Unfollowed"));}
                else Note(Ui.T("关注状态未保存","Could not save"));
                return;
            }
            if(key==13) Process.Start(new ProcessStartInfo(row.Link){UseShellExecute=true});
            if(key==14) app.WritePrompt(row.Owner,row.Id,this);
        }
        catch {Note(Ui.T("请检查聊天与登录状态","Check chat and login"));}
    }
    void MarkSelection(Graphics g,Color ink)
    {
        if(!choosing) return;
        foreach(var s in slices)
        {
            if(!picked.Contains(s.Key) || s.End<offset || s.Start>offset+page) continue;
            float y=Math.Max(TopBar,TopBar+s.Start-offset);
            float height=Math.Min(TopBar+page,TopBar+s.End-offset)-y;
            using(var bar=new SolidBrush(ink)) g.FillRectangle(bar,13,y,3,Math.Max(1,height-4));
            using(var fill=new SolidBrush(Color.FromArgb(24,ink))) g.FillRectangle(fill,17,y,406,Math.Max(1,height-4));
        }
    }
    void Actions(Graphics g,float h,Color ink,Color muted,Color accent,Color bg,bool ask)
    {
        float y=h-38;
        if(messageNote!="" && noteUntil>clock.ElapsedMilliseconds)
        {
            Print(g,messageNote,accent,12,true,22,y,386,26);return;
        }
        string count=choosing && picked.Count>0?Ui.T("拖出 ","Drag ")+picked.Count:
            choosing?Ui.T("点消息","Select"):Ui.T("选片段","Select");
        Print(g,count,choosing?accent:ink,11.6f,true,20,y,72,26);
        Print(g,choosing?Ui.T("取消","Cancel"):Ui.T("文件","Files"),muted,11.6f,true,100,y,64,26);
        Print(g,following?Ui.T("★ 已关注","★ Following"):Ui.T("☆ 关注","☆ Follow"),following?accent:muted,11.5f,true,164,y,78,26);
        Print(g,Ui.T("原聊天 ↗","Open ↗"),muted,11.5f,true,248,y,71,26);
        using(var path=Box(320,y,99,26,12))
        using(var b=new SolidBrush(Color.FromArgb(30,accent))) g.FillPath(b,path);
        Print(g,ask?Ui.T("回答问题","Answer"):Ui.T("写提示词","Prompt"),accent,12,true,320,y,99,26,false,false,true);
    }
}

partial class Relay
{
    readonly Dictionary<string,InlineComposer> editors=new Dictionary<string,InlineComposer>();
    internal void WritePrompt(string owner,string chat,TipCard card)
    {
        if(!Ready || Preferences.Privacy) return;
        string key=owner+"/"+chat;
        InlineComposer value;
        if(editors.TryGetValue(key,out value) && !value.IsDisposed && value.Card.Visible)
        {
            value.Card.BeginComposer(this,owner,chat);
            return;
        }
        value=card.BeginComposer(this,owner,chat);
        if(value==null) return;
        editors[key]=value;
        value.Disposed+=(s,e)=>{
            InlineComposer current;
            if(editors.TryGetValue(key,out current) && current==value) editors.Remove(key);
        };

    }
}
