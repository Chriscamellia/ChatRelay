using System;
using System.Linq;
using System.Windows.Forms;

partial class Relay
{
    Hub hub;
    PinBoard pins;
    void OpenHub(int page)
    {
        if(busy || previewing || Preferences.Privacy) return;
        if(hub==null || hub.IsDisposed)
        {
            hub=new Hub(()=>PermitLocal,tips.Inbox,(r,k)=>LoadTransfer(null,r,k),
                message=>pins.Add(message),TipCard.DarkMode(tips.Theme));
            hub.SelectTab(page);
            hub.Show();
        }
        else
        {
            hub.WindowState=FormWindowState.Normal;
            hub.SelectTab(page);
            hub.Activate();
        }
    }
    internal void FollowingChanged()
    {
        if(tips!=null && Preferences.Flag("FollowOnly")) tips.ChangedFilter();
    }
    void ConnectHub()
    {
        pins=new PinBoard(()=>tips.Theme,()=>PermitLocal);
        tips.PinRequested+=message=>{try{pins.Add(message);}catch{}};
        tips.LocalAccessChanged+=()=>
        {
            pins.Clear();
            if(hub!=null && !hub.IsDisposed) hub.Close();
            if(!PermitLocal) RevokeLocal();
            if(!PermitLocal && (loading || choices!=null || (loaded!=null && loaded.Local))) Reset();
        };
        tips.InboxChanged+=n=>UpdateTrayTitle();
    }
    bool HasDrafts {get{return editors.Values.Any(w=>!w.IsDisposed && w.HasInput);}}
    static bool Confirm(string text)
    {
        return MessageBox.Show(text,"MewRelay",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
            MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    }
    void SetPrivacy(bool value)
    {
        if(value && (HasDrafts || shelf.Count>0 || waiting!=null || payload.Length>0 || choices!=null) &&
            !Confirm(Ui.T("隐私模式会关闭预览并清空暂存、接收和未发草稿。原聊天和收藏不受影响。继续吗？",
                "Privacy mode closes previews and clears transfers and unsent drafts. Original chats and favorites stay. Continue?"))) return;
        Preferences.Set("Privacy",Preferences.Privacy=value);
        if(!value && heartbeat.Enabled) heartbeat.Interval=10;
        CloseReceiver();
        if(hub!=null && !hub.IsDisposed) hub.Close();
        pins.Clear();
        tips.ChangedFilter();
        if(value)
        {
            showSelection=0;
            CloseWorkspaces();
            EmptyShelf();
        }
        UpdateTrayTitle();
    }
    void ClearFollows()
    {
        if(!Confirm(Ui.T("清空所有关注，并恢复普通提醒？","Clear all follows and restore normal alerts?"))) return;
        if(!Library.ClearFollows()) {RecordError();return;}
        Preferences.Set("FollowOnly",false);
        tips.ChangedFilter();
    }
    void ClearHistory()
    {
        if(Confirm(Ui.T("下次选择增量时会重新包含旧内容。继续吗？","The next delta may include older content. Continue?")) &&
           !Library.ClearMarks()) RecordError();
    }
    static void RecordError()
    {
        MessageBox.Show(Ui.T("无法更新本机记录","Could not update local records"),"MewRelay");
    }

}
