# MewRelay · 后台回复 / Background replies

[简体中文](#用气泡在后台回复) · [English](#reply-in-the-background) · [v1.2.1-background.1](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v1.2.1-background.1)

## 用气泡在后台回复

正在看 B，A 却在等你选一个方案？在 A 的固定气泡里选好答案，点绿色箭头，就可以继续看 B。把 Codex 最小化后也可以这样回复。

**[下载后台回复版 · Windows x64](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/download/v1.2.1-background.1/MewRelay-Background-Setup-x64.exe)**　[校验值](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/download/v1.2.1-background.1/SHA256SUMS.txt) · [普通版 v1.1.1](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v1.1.1) · [管理台截图](https://github.com/Chriscamellia/MewRelay-for-Codex/blob/v1.2.1-background.1/docs/control-zh.png)

这是自选的预发布版。安装包包含适配的喵传，原位更新现有安装并保留设置。无需先装普通版。普通版的更新检查会跳过此版本。安装包未签名，安装前请核对来源和 SHA-256。

### 第一次使用

1. 等正在运行的任务结束，保存草稿并处理暂存的内容。完全退出 Codex 和喵传，包括系统托盘里的程序，再运行安装包。
2. 打开桌面或开始菜单里的 **Codex (MewRelay)**，也可以在喵传管理台首页点**用喵传启动 Codex**。管理台显示**已连接**后，可以切到其他聊天或最小化 Codex。
3. 在左侧悬停目标聊天，点右上角图钉固定气泡。也可以从小猫的任务列表里打开对应聊天的预览。核对标题，展开输入框。[查看输入框和选项](https://github.com/Chriscamellia/MewRelay-for-Codex/blob/v1.2.1-background.1/docs/prompt-zh.png)
4. **普通提示词**用绿色箭头或 **Ctrl + Enter** 直接发送，单按 Enter 换行。想让 AI 在本轮结束后处理这条消息，就选**排到下轮**。**回答问题**时选择选项或自行填写，检查每一题后点箭头提交。答案只交给当前问题。

### 1.2.1 怎样确认送达

点绿色箭头后，气泡会保留这条提示词。等目标聊天出现匹配的消息才清空。回答问题时，喵传会核对原问题的回执。

- 如果核对约 8 秒后仍未确认，草稿会恢复可编辑。先点「刷新」或核对原聊天。喵传不会自动重发，迟到的回执也不会清空新草稿。
- 如果收到了消息，但该轮已暂停、执行失败或账号额度不足，气泡会保留文字并显示原因。
- 如果你有权继续另一个账号的本机聊天，可以在气泡内点「确认发送」或「确认排队」。修改文字会取消本次确认。请核对当前登录，Codex 可能使用原聊天历史和当前账号额度。

### 未连接或未确认时

- 已经从普通图标打开的 Codex 无法中途接入。关闭窗口后如果托盘里还在运行，请从托盘退出，再用 **Codex (MewRelay)** 启动。每次完全退出后，要继续使用后台回复，都从这个入口启动。
- 切换账号后重新打开气泡。跨账号预览只控制本机记录的显示。若发送失败，请确认当前登录、目标聊天和待答问题。
- **停用后台连接**时，等任务结束，完全退出 Codex，再从它原来的图标启动。这样保留喵传和设置，恢复普通启动方式。

### 哪些内容经过喵传

仅通过专用入口启动时，喵传在本机转发桌面端与随附 CLI 的通信。聊天、账号数据和工具输出可能经过进程内存。转发器不记录通信正文，不开放网络监听端口。模型请求仍由 Codex 使用当前账号在线发送。权限、键鼠控制和密码等敏感请求请回原客户端处理。只在信任的电脑上使用信任的版本。[隐私说明](https://github.com/Chriscamellia/MewRelay-for-Codex/blob/v1.2.1-background.1/SECURITY.md) · [对应源码](https://github.com/Chriscamellia/MewRelay-for-Codex/tree/v1.2.1-background.1)

## Reply in the background

If chat A needs a decision while you are reading B, pick the answer in A’s pinned preview and click the green arrow. You can keep reading B, or even minimize Codex.

**[Download the background edition for Windows x64](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/download/v1.2.1-background.1/MewRelay-Background-Setup-x64.exe)** · [Checksums](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/download/v1.2.1-background.1/SHA256SUMS.txt) · [Standard v1.1.1](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v1.1.1) · [Control center screenshot](https://github.com/Chriscamellia/MewRelay-for-Codex/blob/v1.2.1-background.1/docs/control-en.png)

This optional pre-release includes the compatible version of MewRelay. It can install on its own or update an existing installation in place, keeping your settings. Standard update checks skip this release. The installer is unsigned. Check its source and SHA-256 before running it.

### Get connected

1. Let active tasks finish, save drafts and finish any transfers. Quit Codex and MewRelay fully, including their system tray icons, then run the installer.
2. Open **Codex (MewRelay)** from the desktop or Start menu, or select **Start Codex with MewRelay** in the control center. Once it says **Connected**, you can switch chats or minimize Codex.
3. Hover over the target chat in the sidebar and pin its preview using the top-right button. You can also open the preview from the kitten’s task list. Check the title and expand the editor. [See the editor and options](https://github.com/Chriscamellia/MewRelay-for-Codex/blob/v1.2.1-background.1/docs/prompt-en.png)
4. **For prompts**, click the green arrow or press **Ctrl + Enter** to send now. Enter adds a line break. Choose **Queue next** to wait for the turn to finish. **For questions**, choose an option or type a custom response. Review every answer, then click the arrow. Answers go directly to the pending question.

### How 1.2.1 confirms delivery

A direct prompt stays visible until the target chat records the matching message. For an answer, MewRelay checks the original question’s receipt.

- After about eight seconds without confirmation, the draft becomes editable. Refresh or check the target chat before retrying. MewRelay never retries automatically. A late receipt cannot erase a newer draft.
- If a message arrived but the turn paused, failed or reached a usage limit, the bubble keeps your text and explains the outcome.
- To continue an authorized local chat from another account, choose **Confirm send** or **Confirm queue** in the bubble. Editing the text cancels that confirmation. Check the active account as Codex may use the original history and the current account’s quota.

### If the connection or delivery is unclear

- MewRelay cannot attach to a Codex instance that is already running. If Codex remains in the system tray when you close the window, quit it there. Use **Codex (MewRelay)** each time you start a session where you want background replies.
- Reopen the preview after switching accounts. Cross-account preview controls what local history you see. If a send fails, check the current sign-in, target chat and question.
- **To turn off the connection**, let tasks finish, fully quit Codex and launch it from its original icon. Your MewRelay installation and settings stay in place.

### What passes through MewRelay

Only sessions launched through the dedicated shortcut route desktop communication to the bundled Codex CLI through MewRelay. Chats, account data and tool output may pass through process memory. The relay does not log the stream or open a network listener. Codex still sends model requests online using your signed-in account. Handle permissions, keyboard or mouse access and sensitive inputs such as passwords in Codex itself. Use a trusted build on a trusted computer. [Privacy details](https://github.com/Chriscamellia/MewRelay-for-Codex/blob/v1.2.1-background.1/SECURITY.md) · [Source for this build](https://github.com/Chriscamellia/MewRelay-for-Codex/tree/v1.2.1-background.1)
