# Privacy and security · 隐私与安全

MewRelay runs under your Windows user account. Use it on a trusted PC. Read and share only content you have permission to use, especially when changing accounts or organizations.

## Access and controls

| Feature | What happens |
| --- | --- |
| Local preview and search | Read-only database connections load compatible thread metadata, visible text, questions and file activity. Recent matching session events can supply activity summaries. MewRelay does not insert references into Codex databases. |
| Sidebar and windows | Windows accessibility can expose titles, selection and progress indicators. A cropped OCR fallback can inspect parts of the desktop client. The app does not save captures. Optional live previews use already-open matching windows. |
| Scope | Other local accounts require an explicit opt-in. Activity and the kitten share this local reading scope. Allowing automatic task lists may briefly expose permitted titles on the desktop. Proactive cross-workspace alerts require another opt-in. Pins and prompt editors close when access changes. A deliberately staged draft stays available across account changes. |
| Temporary shelf | Up to 40 items, 30 minutes each, in process memory. Remove individual entries, clear the shelf, enable privacy mode or quit to discard staged text. A deep link preserves the original access requirements. |
| Favorites and receipts | The current Windows user's DPAPI encrypts the library in `%LOCALAPPDATA%\ChatRelay\library.v1`. Explicit favorites contain text. Follow identifiers and receipts use hashes. This library belongs to the Windows profile, so favorites can be used across ChatGPT logins on that profile. Remove favorites from the shelf and reset follows or delivery history under **Privacy & accounts**. |
| Outbound drag | The application offers Unicode text to the target you choose. A titled local link also offers HTML containing the title and original thread URI. It can check a focused ChatGPT composer to verify insertion. For uncertain or external drops, check the target and confirm delivery yourself. Review the draft for private information, instructions and misleading content. Secret matching and token estimates are best effort. |
| Cloud content | A compatible visible selection can be read on request. A cloud title lookup may check for an exact title in the active account's local search cache. No request to create a public link is made. |
| Manual link reception | The explicit 60-second receiver looks for a new short Unicode value from the foreground ChatGPT desktop client. It checks the change counter and clipboard owner before reading a candidate. It cannot verify that a shared URL matches a title or a specific audience. Check the original Share notice. Anyone who gets a personal share link may be able to view its snapshot. |
| Legacy modes | Legacy import can move the pointer and operate native menus. It and paste compatibility may temporarily use the clipboard. Restoration is best effort. Clipboard managers may retain copies. |
| Desktop notifications | Off by default. While enabled, a count can include recent active local tasks across sign-ins even when their titles are unavailable. Titles, questions and file information can be visible on screen. Use privacy mode before screen sharing. Status is inferred from available records and may lag. |
| Prompts and answers | Click the arrow or press **Ctrl + Enter** to submit. **Queue next** defers an ordinary prompt. Without the optional connection, Windows UI Automation can fill the matched native editor and invoke its send button. Closing a bubble does not cancel submitted work. Quitting can interrupt a turn hosted by MewRelay. |
| Optional background replies | **Codex (MewRelay)** sets `CODEX_CLI_PATH` for the launched application's process tree only. MewRelay forwards the desktop protocol to the CLI in the registered Windows package. The stream may contain private chats, account data and tool output. It passes through process memory. The relay does not log it or expose a network listener. A local Windows pipe verifies the user, session and executable path. Its operations are limited to a pending non-secret question, direct submission, answering, and explicit queuing. The relay does not grant permissions. Use only a trusted build on a trusted machine. |
| Cross-account sending | Off by default. A user can permit sending with the current login without a separate prompt for each local chat. Disabling cross-account previews resets that choice. Check workspace rules before continuing. Codex may send context to the model, use plan allowance, run tools and access the workspace. |
| Permissions | Selecting an answer never grants system permission. MewRelay does not auto-approve keyboard, mouse, file or command requests. Unsupported privileged requests in a turn hosted by MewRelay are declined or may require returning to Codex. |
| Network | Codex handles its own model traffic. Optional observation uses a configured loopback service. Manual update checks and downloads use the project's GitHub release, GitHub API and GitHub release asset host. MewRelay sends no chat text or GitHub credentials to the updater. No analytics or automatic diagnostic uploads. |
| Updates | The installer is unsigned. The updater checks the expected repository and release, GitHub asset SHA-256, the checksum list and executable metadata. Matching hashes detect corruption. They cannot protect against a compromised publisher replacing all release assets. Use the public release page to compare downloads or build locally. |
| Cleanup | Settings can remain in `HKCU\Software\ChatRelay`. Uninstalling can leave the encrypted library and user-created shortcuts. A failed installation can leave a downloaded installer in `%LOCALAPPDATA%\MewRelay\Updates`. |

## Report a problem

Use synthetic examples in public issues. Never attach private chat screenshots, names, IDs, database files, session logs, tokens or clipboard contents. For sensitive reports use **Report a vulnerability** in the GitHub Security tab when available. Otherwise request a private channel without publishing the details.

## 中文

- 预览和搜索通过只读方式查看本机记录。侧栏、选区和进度可能通过辅助功能或局部识别读取。程序不会在 Codex 聊天数据库里补写引用。只查看和分享你有权使用的资料。
- 桌面提醒默认关闭。开启后，任务计数可包含本机其他登录的活跃任务。小猫和任务中心共用跨账号预览设置，自动展开列表可能在桌面上短暂显示可读聊天的标题。其他工作区的主动提醒另有开关。切换登录会清除原来的固定预览和编辑窗。主动放进暂存架的正文可以跨账号使用，最多 40 项，每项 30 分钟。共享屏幕前建议开启隐私模式。
- 收藏正文、关注标记和增量记录保存在 `%LOCALAPPDATA%\ChatRelay\library.v1`，由当前 Windows 用户加密。同一 Windows 用户切换 ChatGPT 登录后仍可使用收藏。可以在收藏夹移除正文、在「隐私与账号」清空关注或送达记录。卸载可能保留加密库和注册表设置。
- 拖出只填草稿。带标题的深度链接会向接收方提供聊天标题和原链接，支持富文本与纯文本格式。外部应用或无法确认的拖出需要你核对。个人路径、联系方式、密钥检查可能有遗漏。云端私密选文不创建链接。手动接收分享链接时，仅在倒计时内检查原客户端新复制的候选内容，无法替你验证链接来自哪条聊天、谁能访问。
- 旧版菜单接收可能移动鼠标。它和兼容粘贴可能暂用系统剪贴板，历史工具可能保留副本。
- 点击发送或按 Ctrl + Enter 会真实提交，可能消耗额度、使用工作区和调用工具。已排队的消息可能稍后才执行。关闭预览不会撤销消息。命令、文件和键鼠权限仍需在原客户端处理。
- 可选的 **Codex (MewRelay)** 只为这次启动的进程设置 `CODEX_CLI_PATH`，调用 Windows 注册安装包里的 Codex。桌面通信会经过喵传进程内存，可能包含私密聊天、账号数据和工具输出。喵传不将转发内容记入日志，也不开网络监听端口。本机管道核对 Windows 用户、会话和程序路径，仅支持读取待答的非敏感问题、发送提示词、提交答案或明确排队。请只在可信电脑使用可信版本。完全退出 Codex 后用原图标启动即可停用。
- 更新检查需要访问 GitHub，不会发送聊天正文或 GitHub 登录凭据。公开版无数字签名，程序核对版本和 SHA-256 并向你确认。校验能发现文件损坏，不能防止发布账号失陷后安装包和校验值一起被替换。中断升级时可能在 `%LOCALAPPDATA%\MewRelay\Updates` 留下安装包。
- 公开反馈请使用虚构示例，删除姓名、聊天编号、文件路径、令牌和截图中的个人信息。
