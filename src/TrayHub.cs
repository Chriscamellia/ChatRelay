using System;
using System.Drawing;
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
    void BuildHubMenu()
    {
        if(hub!=null && !hub.IsDisposed) hub.Close();
        if(pins!=null) pins.Dispose();
        pins=new PinBoard(()=>tips.Theme,()=>PermitLocal);
        tips.PinRequested+=message=>{try{pins.Add(message);}catch{}};
        tips.LocalAccessChanged+=()=>
        {
            pins.Clear();
            if(hub!=null && !hub.IsDisposed) hub.Close();
            if(!PermitLocal) RevokeLocal();
            if(!PermitLocal && (loading || choices!=null || (loaded!=null && loaded.Local))) Reset();
        };
        var tasks=new ToolStripMenuItem(Ui.T("任务中心","Activity"),null,(s,e)=>OpenHub(0));
        var inbox=new ToolStripMenuItem(Ui.T("消息中心","Inbox"),null,(s,e)=>OpenHub(1));
        var search=new ToolStripMenuItem(Ui.T("搜索本机聊天","Search local chats"),null,(s,e)=>OpenHub(2));
        menu.Items.Insert(0,new ToolStripSeparator());
        menu.Items.Insert(0,search);
        menu.Items.Insert(0,inbox);
        menu.Items.Insert(0,tasks);
        tips.InboxChanged+=n=>
        {
            string suffix=n>0?"  ("+n+")":"";
            inbox.Text=Ui.T("消息中心","Inbox")+suffix;
            tray.Text=Transcript.Abbreviate("ChatRelay  ·  "+inbox.Text,62);
        };
        menu.Items.Add(FlagItem("Privacy",Ui.T("隐私模式（隐藏预览）","Privacy mode"),Preferences.Privacy,value=>
        {
            Preferences.Privacy=value;
            CloseReceiver();
            if(hub!=null && !hub.IsDisposed) hub.Close();
            pins.Clear();
            tips.ResetPreview();
            if(value) {CloseWorkspaces();EmptyShelf();}
        }));
        menu.Items.Add(FlagItem("DesktopPins",Ui.T("固定预览留在桌面","Keep pinned previews on the desktop"),
            pins.OnDesktop,x=>pins.SetDesktop(x)));
        menu.Items.Add(Ui.T("关闭所有固定气泡","Close pinned previews"),null,(s,e)=>pins.Clear());
        menu.Items.Add(FlagItem("CompletionAlerts",Ui.T("任务完成与失败提醒","Completion and failure alerts"),
            Preferences.Flag("CompletionAlerts",true),x=>tips.ResetPreview()));
        var alerts=new ToolStripMenuItem(Ui.T("关注与记录","Following and history"));
        var only=FlagItem("FollowOnly",Ui.T("只提醒已关注的聊天","Notify only followed chats"),
            Preferences.Flag("FollowOnly"),x=>tips.ChangedFilter());
        alerts.DropDownItems.Add(only);
        alerts.DropDownItems.Add(Ui.T("清空关注","Clear follows"),null,(s,e)=>
        {
            if(MessageBox.Show(Ui.T("清空所有关注，并恢复普通提醒？","Clear all follows and restore normal alerts?"),
                "ChatRelay",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            if(!Library.ClearFollows()) {Hint(Ui.T("无法更新本机记录","Could not update local records"));return;}
            only.Checked=false;
            Preferences.Set("FollowOnly",false);
            tips.ChangedFilter();
        });
        alerts.DropDownItems.Add(Ui.T("清空增量送达标记","Reset delivery history"),null,(s,e)=>
        {
            if(MessageBox.Show(Ui.T("下次选择增量时会重新包含旧内容。继续吗？","The next delta may include older content. Continue?"),
                "ChatRelay",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes &&
                !Library.ClearMarks()) Hint(Ui.T("无法更新本机记录","Could not update local records"));
        });
        menu.Items.Add(alerts);
        menu.Opened+=(s,e)=>{tasks.Enabled=inbox.Enabled=search.Enabled=!Preferences.Privacy && !busy;};
    }
}
