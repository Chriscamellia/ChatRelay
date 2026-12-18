using System;
using System.Linq;
using System.Windows.Forms;

partial class Relay
{
    internal string UpdateMessage="";
    internal FeatureSet Features {get;private set;}
    static readonly string[] languages={"auto","zh","zh-TW","en","ja","ko"};
    static readonly string[] themes={"auto","light","dark"};
    static string T(string zh,string en) {return Ui.T(zh,en);}
    internal bool HasTransfer {get{return payload.Length>0 || choices!=null || waiting!=null;}}
    internal bool Locked {get{return busy || previewing || picking || moving || loading || IsDisposed;}}
    string PrivateReason()
    {
        return Preferences.Privacy?T("先关闭隐私模式","Turn off privacy mode first"):"";
    }
    string NeedDesktop()
    {
        return Preferences.Privacy?PrivateReason():tips.Desktop.Enabled?"":T("先开启桌面提醒","Turn on desktop status first");
    }
    string NeedAlerts()
    {
        return tips.Alerts || tips.Desktop.Enabled?"":T("先开启待处理提醒或桌面提醒","Enable attention alerts or desktop status first");
    }
    static void Require(Feature item,Func<string> why,string related)
    {
        item.Reason=why;
        item.Needs=related;
    }
    void ConfigureLanguage(int index)
    {
        var value=languages[index];
        if(value==Ui.Language) return;
        Preferences.SetText("Language",value);
#if RELAY_TESTS
        Ui.TestLanguage=value;
#endif
        Locale.Code=Locale.Resolve(value);
        Ui.English=Ui.IsEnglish(value);
        Text=T("MewRelay for Codex · 喵传","MewRelay for Codex");
        // Rebuild translated descriptions only. Do not replace TipService or
        // destroy pins, unread notifications, active transfers or drafts.
        CreateFeatures();
        UpdateTrayTitle();
        if(waiting==null && !busy && !HasTransfer)
            Hint(T("从左侧拖入一条聊天","Drag a chat from the sidebar"));
    }
    void ConfigureLocal(bool on)
    {
        if(on && !Confirm(T("在这台电脑上预览其他账号的本机聊天？请确认你有权读取这些记录。这个设置不会自动开启跨工作区提醒。",
            "Preview other accounts' local chats? Only enable this with permission. Cross-workspace alerts stay separate."))) return;
        if(!on && HasDrafts && !Confirm(T("关闭跨账号预览可能关闭其他工作区的草稿。继续吗？",
            "Disabling cross-account previews may close drafts from other workspaces. Continue?"))) return;
        if(!on) Preferences.Set("LocalSend",false);
        tips.SetOption("LocalPreview",on);
    }
    void ChangeTransfer(int index)
    {
        var type=(ShareKind)index;
        if(loaded!=null) LoadTransfer(null,loaded,type);
        else if(index<=1) SelectMode(index==0);
    }
    void CreateFeatures()
    {
        var set=new FeatureSet();
        var desktop=tips.Desktop;
        Feature f;
        f=set.Add(Section.Transfer,"find",T("快速搜索","Quick search"),
            T("搜聊天标题、回答、代码、文件和收藏。","Find chats, replies, code, files and favorites."),
            "查找 老聊天 历史 旧聊天 搜聊天 search find history",OpenQuick);
        f.Shortcut=true;Require(f,PrivateReason,"privacy");
        f=set.Add(Section.Transfer,"shelf",T("暂存架","Shelf"),
            T("多选、排序、合并拖出。暂存 30 分钟。","Select, reorder and combine items. Kept for 30 minutes."),
            "批量 合并 一起拖 暂存板 长度 脱敏 敏感 预算 clipboard stage shelf",()=>ShowShelf());
        f.Count=()=>Preferences.Privacy?"":shelf.Count.ToString();
        f.Shortcut=true;Require(f,PrivateReason,"privacy");
        f=set.Add(Section.Transfer,"saved",T("收藏夹","Favorites"),
            T("查看用当前 Windows 用户加密保存的正文。","Open text saved under your Windows profile."),
            "收藏 保存 加密 favorites saved",()=>ShowShelf(null,true));
        f.Shortcut=true;Require(f,PrivateReason,"privacy");
        f=set.Select(Section.Transfer,"primary",T("拖进大区时接收什么","Main drop zone"),
            T("链接需要原聊天的访问权。换账号接续工作，选正文。","Links need access to the original chat. Choose text to switch accounts."),
            "深度链接 本地 云端 跨账号 换号 MD markdown 自动 link drag format",
            new[]{T("自动链接","Auto link"),T("正文","Text"),T("上次格式","Last used")},
            ()=>primaryAuto?0:primaryText?1:2,i=>
            {
                Preferences.Set("PrimaryAuto",primaryAuto=i==0);
                Preferences.Set("PrimaryText",primaryText=i==1);
            });
        Require(f,()=>legacy?T("先关闭旧版菜单接收","Turn off legacy import first"):"","legacy");
        f=set.Toggle(Section.Transfer,"named",T("用聊天标题显示链接","Show chat titles in links"),
            T("拖出本机聊天时带上标题。关闭后只拖出原始地址。","Drag local links with a title. Turn off to send the address alone."),
            "蓝色 引用 原始 地址 名称 标题 链接 raw URL link title codex",()=>!Preferences.Flag("RawLink"),v=>Preferences.Set("RawLink",!v));
        f.Shortcut=true;
        f=set.Select(Section.Transfer,"range",T("更改这次中转的内容","Current transfer"),
            T("只影响已拖入的这条本机聊天。","Change only the local chat currently on the shelf."),
            "增量 交接 摘要 修改文件 最近五轮 截取 格式 MD delta handoff range",
            Enum.GetValues(typeof(ShareKind)).Cast<ShareKind>().Select(k=>Handoff.Label(k)).ToArray(),
            ()=>loaded==null?-1:(int)kind,ChangeTransfer);
        Require(f,()=>Preferences.Privacy?PrivateReason():loaded==null?
            T("先从侧栏拖入一条本机聊天，或从快速搜索暂存。","Drag in a local chat or stage one from Quick search."):"","find");
        f=set.Add(Section.Transfer,"text",T("接收选中的正文","Receive selected text"),
            T("30 秒内回到 ChatGPT，把选中文字拖到接收区。无需公开分享。","Return to ChatGPT within 30 seconds and drop selected text. No sharing needed."),
            "云端 选区 隐私 粘贴 跨账号 换号 cloud selection",ReceiveText);
        Require(f,PrivateReason,"privacy"); f.Shortcut=true;
        f=set.Add(Section.Transfer,"share",T("接收分享链接","Receive a shared link"),
            T("拖入已有链接，或手动接收 60 秒。请先在 ChatGPT 核对分享范围。","Drop a link or listen for 60 seconds. Check who can access it in ChatGPT first."),
            "云端 公开 复制 链接 剪贴板 cloud share",ReceiveLink);
        Require(f,PrivateReason,"privacy"); f.Shortcut=true;
        f=set.Add(Section.Transfer,"reveal",T("展开中转条","Show transfer bar"),
            T("点这里后切回 ChatGPT 或 Codex，就能看到中转条。","Switch back to ChatGPT or Codex to see the transfer bar."),
            "贴窗 拖动 小窗 找不到 panel show",Reveal);
        Require(f,PrivateReason,"privacy"); f.Shortcut=true;
        f=set.Toggle(Section.Transfer,"legacy",T("旧版菜单接收","Legacy import"),
            T("仅在拖入失败时尝试。会移动鼠标、打开菜单并暂用剪贴板。","For failed imports only. Moves your pointer, opens menus and uses the clipboard."),
            "兼容模式 右键 接收失败 OCR mouse legacy",()=>legacy,on=>
            {
                if(!on || Confirm(T("启用后，拖入聊天会操作鼠标、右键菜单和剪贴板。启用吗？",
                    "Imports will use your pointer, context menu and clipboard. Enable?")))
                    Preferences.Set("LegacyMenu",legacy=on);
            });
        f.Warn=true;
        f=set.Toggle(Section.Transfer,"paste",T("拖不进去时自动粘贴","Paste on drop"),
            T("替代正常拖出。释放时会使用剪贴板和粘贴快捷键，不会发送。","Replaces normal drops with a clipboard paste. Never sends the message."),
            "拖出失败 兼容 粘贴 控制键盘 键鼠 paste clipboard",()=>manualMode,on=>
            {
                if(!on || Confirm(T("改用剪贴板和粘贴快捷键拖出内容？","Use the clipboard and paste shortcut when dropping?")))
                    Preferences.Set("PasteOnDrop",manualMode=on);
            });
        f.Warn=true;

        f=set.Toggle(Section.Preview,"hover",T("悬停预览","Hover previews"),
            T("鼠标停在左侧聊天标题上就能看内容，滚轮可翻看历史。","Point at a chat title to read it. Scroll inside the preview for history."),
            "悬浮 气泡 小窗 滚轮 预览 历史 hover bubble preview",()=>tips.HoverEnabled,on=>tips.SetOption("HoverEnabled",on));
        f.Shortcut=true; Require(f,PrivateReason,"privacy");
        f=set.Add(Section.Preview,"linked",T("用喵传启动 Codex","Start Codex with MewRelay"),
            T("后台直发，最小化或切换聊天也能回复。","Reply while minimized or viewing another chat."),
            "运行 后台 最小化 直接发送 联动 启动 连接 切换 background launch linked minimized",LinkedCodex.Open);
        f.Detail=LinkedCodex.Description;
        f.Count=()=>DesktopChannel.Ready?T("已连接","Connected"):T("启动","Start");
        f.Shortcut=true;
        f=set.Add(Section.Preview,"reply",T("找聊天并回复","Find a chat to reply"),
            T("选中聊天，点「固定预览」后写提示词或回答问题。Ctrl + Enter 发送。","Pick a chat, then Pin preview to write or answer questions. Ctrl + Enter sends."),
            "prompt 发送 等我回复 选项 答题 回答问题 输入 AI 写提示词 send reply",OpenQuick);
        Require(f,PrivateReason,"privacy");
        f=set.Toggle(Section.Preview,"pins",T("切到其他应用时保留固定预览","Keep pinned previews visible"),
            T("关掉后，只有回到客户端才显示固定的气泡。","When off, pins reappear when you return to the client."),
            "后台 消失 固定 窗口 置顶 pinned desktop",()=>pins.OnDesktop,on=>
                {Preferences.Set("DesktopPins",on);pins.SetDesktop(on);});
        f.Shortcut=true;
        f=set.Toggle(Section.Preview,"scene",T("预览已打开的真实窗口","Live view for open chats"),
            T("只显示已打开的聊天画面。其他聊天继续显示本机记录。","Mirror open windows. Other chats still use local history."),
            "自动实景 实时 画面 缩小 live view",()=>tips.Live,on=>tips.SetOption("AutoScene",on));
        Require(f,()=>!tips.HoverEnabled?T("先开启悬停预览","Enable hover previews first"):"","hover");
        f=set.Add(Section.Preview,"filter",T("搜索本机聊天","Search local chats"),
            T("按工作区、项目和日期筛选，分清同名聊天。","Filter by workspace, project and date to tell chats apart."),
            "查找 重名 最近 置顶 账号 查聊天 过滤 filter workspace",()=>OpenHub(2));
        Require(f,PrivateReason,"privacy");f.Shortcut=true;
        f=set.Add(Section.Preview,"unpin",T("关闭所有固定预览","Close pinned previews"),
            T("只收起固定的小窗，保留原聊天。","Close just the pinned windows. Chats remain available."),
            "隐藏 收起 取消固定 close pins",pins.Clear);
        f.Count=()=>pins.Count.ToString();
        f.Reason=()=>pins.Count==0?T("目前没有固定的聊天","No pinned chats"):"";
        f.Shortcut=true;

        f=set.Add(Section.Alerts,"tasks",T("任务中心","Activity"),
            T("查看哪些聊天在运行、等回复或已经暂停。","See running, waiting and paused chats."),
            "task run running 转圈 AI在干嘛 状态 暂停 进行中 activity tasks",()=>OpenHub(0));
        Require(f,PrivateReason,"privacy");f.Shortcut=true;
        f=set.Add(Section.Alerts,"inbox",T("消息中心","Inbox"),
            T("查看等待你处理的问题和最近收到的提醒。","Review pending questions and recent alerts."),
            "待处理 问题 消息 权限 同意 inbox question",()=>OpenHub(1));
        f.Count=()=>Preferences.Privacy?"":tips.Inbox.Count.ToString();
        Require(f,PrivateReason,"privacy");f.Shortcut=true;
        f=set.Toggle(Section.Alerts,"desktop",T("桌面提醒","Desktop status"),
            T("切到其他应用后显示本机 Codex 任务数。切换账号也继续统计。","Count local Codex tasks across account switches while using other apps."),
            "小猫 猫咪 桌宠 桌面精灵 宠物 后台 状态条 kitten pet desktop",()=>desktop.Mode!=DeskMode.Off,
            on=>desktop.Select(on?desktop.Style:DeskMode.Off));
        f.Shortcut=true;Require(f,PrivateReason,"privacy");
        f=set.Select(Section.Alerts,"style",T("桌面提醒外观","Desktop style"),
            T("选择一只小猫，或只保留一条简洁的状态栏。","Choose a kitten or a compact status strip."),
            "小猫 皮肤 桌宠 形象 切换 kitten mascot skin",
            new[]{T("杏桃绒帽","Apricot bonnet"),T("奶油花猫","Cream kitten"),T("极简状态条","Compact strip")},
            ()=>(int)desktop.Style-1,i=>desktop.Select((DeskMode)(i+1)));
        Require(f,NeedDesktop,"desktop");
        f=set.Toggle(Section.Alerts,"list",T("点击小猫查看运行任务","Show tasks on click"),
            T("沿用任务中心的本机预览权限。点聊天名就能看进度和正文。","Uses the same local access as Activity. Select a chat to see its progress and messages."),
            "点击 查看详情 转圈 列出任务 桌面列表 task list",()=>desktop.ShowTasks,desktop.SetList);
        Require(f,NeedDesktop,"desktop");
        f=set.Toggle(Section.Alerts,"revealTasks",T("有新任务时展开列表","Show new tasks"),
            T("新任务开始或切换账号时，短暂显示可预览的聊天标题。","Briefly show readable chat titles when a task starts or you switch accounts."),
            "自动 账号 小猫 展开 标题 列表 show tasks kitten",()=>Preferences.Flag("DeskAutoList"),desktop.SetAutoList);
        Require(f,()=>NeedDesktop()!=""?NeedDesktop():!desktop.ShowTasks?T("先开启点击小猫查看运行任务","Enable the task list first"):"","list");
        f=set.Toggle(Section.Alerts,"details",T("桌面提醒显示聊天内容","Show desktop details"),
            T("直接显示标题、操作和问题摘要。共享屏幕时建议关闭。","Show titles, actions and questions. Turn off when sharing your screen."),
            "预览 详情 暴露 正文 桌面内容 titles details privacy",()=>desktop.ShowDetails,desktop.SetDetails);
        Require(f,NeedDesktop,"desktop");
        set.Add(Section.Alerts,"position",T("重置小猫位置","Reset desktop position"),
            T("找不到小猫或状态条时，把它移回屏幕右下角。","Return the kitten or strip to the lower right corner."),
            "找不到小猫 屏幕外 位置 还原 边缘 reset position",desktop.ResetPosition);
        f=set.Toggle(Section.Alerts,"alerts",T("待处理提醒","Attention alerts"),
            T("需要你回答问题或确认权限时，显示一条提醒。","Get a reminder when a reply or permission is needed."),
            "问我 弹窗 键鼠 等我回复 批准 需要我 通知 notification alerts",()=>tips.Alerts,on=>tips.SetOption("TipsEnabled",on));
        f.Shortcut=true;
        f=set.Toggle(Section.Alerts,"finish",T("完成和失败提醒","Completion and failure alerts"),
            T("任务真正结束时提醒。暂停或等你回答不算完成。","Notice finished and failed tasks. Paused and waiting turns stay separate."),
            "结束 完成 通知 暂停 task done",()=>Preferences.Flag("CompletionAlerts",true),
            on=>{Preferences.Set("CompletionAlerts",on);tips.ResetPreview();});
        Require(f,NeedAlerts,"alerts"); f.Shortcut=true;
        f=set.Toggle(Section.Alerts,"follow",T("只提醒已关注的聊天","Only followed chats"),
            T("点预览里的星号关注聊天。未关注的任务仍可在任务中心查看。","Star chats in previews. Activity still shows all permitted tasks."),
            "星标 关注 筛选 不提醒 静音 follow star",
            ()=>Preferences.Flag("FollowOnly"),on=>{Preferences.Set("FollowOnly",on);tips.ChangedFilter();});
        f.Shortcut=true;
        f=set.Toggle(Section.Alerts,"quiet",T("每天免打扰","Quiet hours"),
            T("在选定时段隐藏提醒和小猫，消息仍可在消息中心查看。","Mute popups and hide desktop status during these hours. Keep the inbox."),
            "静音 免打扰 时间 晚上 勿扰 休息 关闭声音 quiet hours mute",
            ()=>QuietSchedule.On,on=>{QuietSchedule.Set(on);tips.ResetPreview();});
        f.Shortcut=true;
        string quietNote=f.Note;
        f.Detail=()=>QuietSchedule.On?QuietSchedule.Label+"  ·  "+
            (AttentionBook.Muted()?T("现在已静音","Muted now"):T("到点隐藏提醒和小猫","Hides alerts and the kitten")):quietNote;

        AddSystemFeatures(set);
        set.Load(Preferences.Text("TrayShortcuts",FeatureSet.Defaults));
        Features=set;
        Features.Changed=FeaturesEdited;
    }

}
