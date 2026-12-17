# Privacy and reporting · 隐私与报告

ChatRelay runs under your Windows account. It uses read-only local database connections. It can display private conversations on screen and can move selected text to another app at your request. Only use it on trusted devices and for content you are allowed to access and share.

| Area | Data and controls |
| --- | --- |
| Sidebar | Windows UI Automation and temporary screen crops can identify a row or an approval prompt. The app does not save those images. When a sidebar drop lacks an ID, it can check for an exact conversation title in the active account’s local search cache. That query returns a yes or no. Optional live previews use an already-open matching window. |
| History | Local thread metadata, messages, operation summaries and up to 128 KiB from the end of a matching session log can be read. Search uses local data. ChatRelay does not add references to client databases. |
| Account boundaries | The default scope is the recognized current account and workspace. Other local history requires opt-in. Its proactive alerts require another opt-in. An intentionally staged item stays in memory across an account switch so you can drag it out. |
| Transfer | Windows drag and drop offers Unicode text to the target you choose. The app may check a focused, editable composer for the inserted text. An unverifiable drop retains the item. Clear it before leaving the PC. A deep link keeps the source access requirements. |
| Auto link | A sidebar drop with a cloud or unverified source can start a visible 60-second wait. A local deep link and a text-only drop need no clipboard text. The automatic wait is bound to the original foreground window and account. Switching accounts cancels a pending wait. Privacy mode disables the receiver. |
| Existing share links | The tray fallback supports direct drops and an optional timer. Both timers check the Windows change counter, clipboard owner and foreground desktop app before examining a new short Unicode value for the official share prefix. They ignore the initial value, never write to the clipboard and stop after one link, expiry or cancellation. |
| Compatibility | Legacy import temporarily controls native menus and may move the pointer. That mode and paste compatibility can use the clipboard. Restoration is best effort. Clipboard managers, history and synchronization can retain text. |
| Desktop status | Off by default. An enabled companion uses local task status in the background even if ordinary attention alerts are disabled. It can show counts and request categories over other apps. The optional task list shows titles, reads per-row Windows accessibility status, and opens chat history **only after you click a task**. The read-only preview can reveal messages, questions, file names and recent operations over other apps, even when automatic details are off. Including other local accounts in the list requires local previews. Automatic question details and proactive alerts from other workspaces have separate switches. Cross-workspace alerts require local previews. The overlay respects privacy mode and quiet hours. Skin and position are stored in user preferences. |
| Alerts | Local activity and, when visible, cropped approval areas may expose questions and filenames. Respond in the original app. ChatRelay never approves requests or submits messages. |
| Network | A manual update check contacts the project's latest release at github.com. If that fails, it checks the public api.github.com endpoint for the same repository. Neither request sends chat data or GitHub credentials. Opening the download page requires confirmation. The optional local observer contacts only a configured loopback port, asks for loaded thread metadata and consumes available status events. Use a trusted service. No analytics or automatic upload of chats or diagnostics. |
| Settings | Preferences persist in the current user's registry. Uninstalling can leave preferences and shortcuts you created yourself. Exported diagnostic reports are saved only on request. |

## Before sharing

ChatRelay does not create, fetch or revoke share links. It cannot verify whether a copied link belongs to the dragged title, its live audience or whether another account can open it. Use ChatGPT’s own Share dialog and copy only the intended URL while the timer runs. Review the link before dropping it into another account.

Review drafts, especially Markdown, for private data, secrets and embedded instructions. Redaction covers common patterns and can miss a secret or hide legitimate text. File names, titles and local history may themselves be sensitive. Enable privacy mode before screen sharing and clear pending transfers. Anyone with the same unlocked Windows session may see content you enable.

Downloads include SHA-256 checksums. The public v0.6.1 binaries are unsigned. Use the project's release page or build locally. The optional signing path requires your own trusted signing identity and the Windows SDK.

## Report a problem

Use synthetic examples in public issues. Never attach private chat screenshots, names, IDs, database files, session logs, tokens or clipboard contents. For sensitive reports use **Report a vulnerability** in the GitHub Security tab when available. Otherwise request a private channel without publishing the details.

## 中文

程序以当前 Windows 用户运行，只读访问本机聊天记录。识别标题、审批区域时可能临时读取局部画面，查看进度可能读取对应会话日志末尾最多 128 KiB。聊天、文件名和问题本身可能包含隐私。跨账号预览与主动提醒分别授权，请只在可信电脑上使用。

桌面提醒默认关闭。开启后即使关闭普通消息提醒，仍可在其他应用上方显示任务数量、请求类别和计时。开启任务列表会读取侧栏聊天行的辅助功能状态，显示标题，点选任务后才打开只读聊天预览。即使自动详情已关闭，主动打开的预览也会显示消息、问题、文件名和最近操作。列表展示其他账号的任务需另开本机预览。主动提醒其他工作区的消息还需开启「其他工作区也提醒」。问题摘要单独控制。隐私模式和免打扰时段会隐藏桌面提醒。请在共享屏幕前核对设置。

中转内容暂存在内存中，主动切换账号后仍可拖出。拖出后可能检查目标输入框里是否出现对应文本。旧版菜单接收会操作鼠标，旧版菜单接收和兼容拖出都可能短暂使用剪贴板，恢复无法保证消除历史记录。离开电脑前请清空待传内容。共享屏幕前开启隐私模式。

拖入「自动链接」时，程序可查询当前账号的本机搜索缓存是否有同名云端聊天。云端或无法确认来源时，小窗会显示 60 秒倒计时，只接收原桌面窗口在前台时新复制的受支持分享链接。成功、取消、换账号或超时即停止。托盘仍可手动接收。计时接收不写剪贴板，隐私模式下无法开启。程序不会创建、访问或撤销链接，也无法从分享编号判断对应标题和实际权限。请在原生「分享」中核对范围，只复制目标链接。

手动检查更新会访问 GitHub 发布页，失败时查询同一仓库的公开接口。不会发送聊天或 GitHub 凭证。打开下载页需要你确认。可选本机事件只连接设置的回环端口。程序不会自动上传聊天或诊断报告，也不会替你批准权限或发送消息。脱敏只能覆盖常见格式，发送前请检查。请用虚构数据报告问题，敏感问题请通过私密渠道提交。
