using System;
using System.Windows.Forms;

static class QuietSchedule
{
    internal static bool On
    {
        get
        {
            int a=Preferences.Number("QuietStart",-1),b=Preferences.Number("QuietEnd",-1);
            return a>=0 && a<24 && b>=0 && b<24 && a!=b;
        }
    }
    static int Recall(string key,int fallback)
    {
        int n=Preferences.Number(key,fallback);
        return n>=0 && n<24?n:fallback;
    }
    internal static int Start {get{return Recall("QuietStart",Recall("LastQuietStart",22));}}
    internal static int End {get{return Recall("QuietEnd",Recall("LastQuietEnd",8));}}
    internal static string Label {get{return Start.ToString("00")+":00 – "+End.ToString("00")+":00";}}
    internal static bool Change(int start,int end)
    {
        if(start==end || start<0 || start>23 || end<0 || end>23) return false;
        Preferences.SetNumber("QuietStart",start);
        Preferences.SetNumber("QuietEnd",end);
        return true;
    }
    internal static void Set(bool enabled)
    {
        if(enabled) {if(!Change(Start,End)) Change(22,8);return;}
        Preferences.SetNumber("LastQuietStart",Start);
        Preferences.SetNumber("LastQuietEnd",End);
        Preferences.SetNumber("QuietStart",-1);
        Preferences.SetNumber("QuietEnd",-1);
    }
}

partial class Relay
{
    internal void SetQuietHour(bool first,int hour)
    {
        if(!Locked && QuietSchedule.On &&
            QuietSchedule.Change(first?hour:QuietSchedule.Start,first?QuietSchedule.End:hour)) tips.ResetPreview();
    }

    void AddSystemFeatures(FeatureSet set)
    {
        Feature f;
        f=set.Toggle(Section.Privacy,"privacy",T("隐私模式","Privacy mode"),
            T("隐藏预览和小猫，暂停中转并清空暂存与未发草稿。收藏仍保留。","Hide previews and desktop status. Pause transfers, clear the shelf and drafts. Keep favorites."),
            "开会 共享屏幕 投屏 隐藏 暂停 保密 分享屏幕 privacy screen",()=>Preferences.Privacy,SetPrivacy);
        f=set.Toggle(Section.Privacy,"local",T("跨账号预览","Cross-account previews"),
            T("只读这台电脑上你有权查看的旧聊天。换号后可以搜索并拖出正文。","Search and drag text from authorized local chats after switching accounts."),
            "账号 帐号 旧账号 换号 跨号 跨账号 其他账号 历史 本机记录 本地聊天 工作区 team business switch account workspace",()=>PermitLocal,ConfigureLocal);
        Require(f,PrivateReason,"privacy");
        f=set.Toggle(Section.Privacy,"localSend",T("跨账号直接发送","Cross-account sending"),
            T("点发送时，用当前登录继续本机旧聊天，不再逐条询问。Codex 可能使用原聊天历史。",
              "Continue local chats with the current login on Send, without asking each time. Codex may use the original history."),
            "跨账号 发送 跨号 换号 直接回复 免确认 旧对话 答题 local send cross account",
            ()=>PermitLocal && Preferences.Flag("LocalSend"),on=>Preferences.Set("LocalSend",on));
        Require(f,()=>!PermitLocal?T("先开启跨账号预览","Enable cross-account previews first"):PrivateReason(),"local");
        f=set.Toggle(Section.Privacy,"other",T("其他工作区也提醒","Other workspace alerts"),
            T("允许已开启的提醒显示本机其他工作区的任务。","Include tasks from other local workspaces in active alerts."),
            "跨工作区 跨账号 通知 其他账户 其他账号 cross alerts",()=>tips.OtherAlerts,
            on=>tips.SetOption("OtherAlerts",on));
        Require(f,()=>!PermitLocal?T("先开启跨账号预览","Enable cross-account previews first"):NeedAlerts(),"local");
        f=set.Add(Section.Privacy,"clear",T("清空中转和暂存架","Clear transfers and shelf"),
            T("移除临时内容。原聊天和收藏不受影响。","Remove temporary content. Original chats and favorites stay."),
            "删除 清理 释放 清除 移除 清空 暂存 clear shelf",()=>
            {
                if(Confirm(T("清空全部暂存和正在接收的内容？收藏和原聊天不受影响。",
                    "Clear the shelf and pending transfers? Favorites and original chats stay.")))
                {CloseReceiver();showSelection=0;EmptyShelf();}
            });
        f.Reason=()=>shelf.Count==0 && !HasTransfer && (receiver==null || receiver.IsDisposed) && showSelection<=session.ElapsedMilliseconds?
            T("目前没有暂存内容","Nothing staged"):"";
        f.Warn=true;
        set.Add(Section.Privacy,"unfollow",T("清空关注","Clear follows"),
            T("取消所有星标，并恢复普通提醒。","Remove all stars and restore regular alerts."),
            "取消 关注 星标 clear follows",ClearFollows).Warn=true;
        set.Add(Section.Privacy,"reset",T("重置增量记录","Reset delivery history"),
            T("下次使用增量中转时，会重新包含之前送达的内容。","The next incremental transfer can include messages you've already delivered."),
            "增量 送达 标记 重置 delta delivery history",ClearHistory).Warn=true;

        set.Select(Section.General,"theme",T("外观","Appearance"),
            T("切换管理台和预览气泡的深浅色。","Change colors for controls and previews."),
            "主题 气泡 白色 黑色 夜间 深色 暗色 浅色 颜色 dark light theme",
            new[]{T("跟随系统","System"),T("浅色","Light"),T("深色","Dark")},
            ()=>Array.IndexOf(themes,tips.Theme),i=>tips.SetTheme(themes[i]));
        set.Select(Section.General,"language","语言 / Language",
            T("切换界面语言，聊天原文保持不变。","Change the interface language. Chats keep their original text."),
            "语言 中文 English 日本語 한국어 繁体 language translate",
            new[]{"跟随系统 / System","简体中文","繁體中文","English","日本語","한국어"},
            ()=>Math.Max(0,Array.IndexOf(languages,Ui.Language)),ConfigureLanguage);
        set.Toggle(Section.General,"key",T("快捷键打开快速搜索","Quick search shortcut"),
            T("在任意应用按 Ctrl + Alt + 空格，查找聊天或收藏。","Press Ctrl + Alt + Space in any app to find chats or favorites."),
            "热键 键盘 ctrl alt 空格 space hotkey shortcut",()=>hotkey,SetQuickKey);
        f=set.Add(Section.General,"guide",T("使用说明与中转预览","Guide and preview"),
            T("有中转内容时检查它，否则查看拖放教程。","Check staged content or read the drag-and-drop guide."),
            "如何使用 帮助 快速开始 操作说明 教程 help guide",ShowPreview);
        Require(f,PrivateReason,"privacy");f.Shortcut=true;
        f=set.Add(Section.General,"update",T("检查更新","Check for updates"),
            T("从 GitHub 检查新版。下载和安装前都会问你。","Check GitHub. Download and installation both need your confirmation."),
            "检查更新 升级 最新版本 安装 下载 version update github",()=>Diagnostics.CheckUpdate(this));
        f.Reason=()=>UpdateMessage; f.Shortcut=true;
        set.Add(Section.General,"health",T("兼容性检查","Compatibility check"),
            T("预览或拖动异常时，查看识别情况和不含聊天内容的诊断。","Troubleshoot previews and drops with a report that excludes chat content."),
            "故障 排查 诊断 看不到 拖不动 失败 识别 问题 bug help diagnostics",Diagnostics.Show);
        f=set.Add(Section.General,"port",T("连接本机服务","Local service"),
            T("仅供已手动启动 Codex 服务的人使用。日常使用不需要设置。","Optional for an existing local Codex service. Leave off for normal use."),
            "端口 本地 服务 实验 app server 127.0.0.1 port",Diagnostics.Options);
        f.Count=()=>ServerPulse.Port==0?T("未开启","Off"):ServerPulse.Online?T("已连接","Connected"):T("重试中","Retrying");
    }
}
