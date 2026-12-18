# Compatibility and troubleshooting · 兼容性与排查

[English](../README.md) · [简体中文](../README.zh-CN.md) · [Privacy](../SECURITY.md)

Use a Windows x64 desktop with .NET Framework 4.8. Sidebar integration requires a supported ChatGPT or Codex desktop window, a signed-in local owner and compatible desktop records. Web tabs, terminal-only profiles and remote records without local history may lack previews. For cloud content, drag selected text. Use the optional share-link receiver only when you intend to share a link.

使用 Windows x64 和 .NET Framework 4.8。侧栏功能需要兼容的桌面客户端窗口、可识别的本机登录身份和本机记录。纯网页、只有命令行的环境、未落盘的云端聊天可能无法预览。云端优先拖入选中的文字，已有分享链接可以手动接收。

## Check the tray first · 从托盘检查

Click the blue-green tray icon and open **General → Compatibility check**. Hover a sidebar row first to populate the layout measurements. The local report shows application and client versions when available, storage checks, OCR availability, sidebar width, scaling and aggregate outcomes. Export only if you choose to. A readable database can still lack a chat, an operation or a recent turn.

先在侧栏悬停一下，再单击托盘图标，打开「通用设置 → 兼容性检查」。报告列出可读取的版本、存储检查、OCR、侧栏宽度、缩放和本次运行的统计。导出由你决定。记录可读时也可能缺少某条聊天、某次操作或最近一轮。

| Symptom · 现象 | What to check · 排查 |
| --- | --- |
| Control center stays hidden · 管理台打不开 | In 1.1.0, a background start can leave the manager hidden. Finish any pending work, quit MewRelay from the tray and run the [current installer](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe). In 1.1.1, a click on the tray icon or the desktop shortcut restores the manager. 如果 1.1.0 无法打开，请先保存草稿并完成中转，在托盘退出 MewRelay，运行新版安装程序。从 1.1.1 起，单击托盘图标或双击桌面快捷方式都能恢复隐藏的管理台。 |
| No transfer panel · 没有中转条 | Drag a visible chat title right inside the desktop app. Start from the title, clear of the menu dots. 从桌面客户端可见的聊天标题向右拖，避开菜单按钮。 |
| No desktop kitten · 看不到小猫 | Enable **Desktop & alerts → Desktop status** and switch to another app. Check privacy mode, quiet hours and presentation mode. Use **Reset desktop position** for an off-screen kitten. 在「小猫与提醒」开启「桌面提醒」后切到其他软件。检查隐私模式、免打扰和演示状态，必要时点「重置小猫位置」。 |
| Count without a clickable chat · 只有数字 | Enable **Show tasks on click** and open the task list. The same **Cross-account previews** setting controls access in Activity and on the kitten. A reader must be signed in to see titles. 开启「点击小猫查看运行任务」，在任务中心核对对应聊天。登录完成后，已允许「跨账号预览」的本机任务可直接点开。开启「有新任务时展开列表」可短暂显示可读任务标题。 |
| Missing task · 找不到任务 | Check **Only followed chats**. The sidebar can expose a chat spinner. For unavailable rows, recent turn activity or live status can count. Silent turns without a live signal may disappear after 15 minutes. 检查是否开启「只提醒已关注的聊天」。找不到聊天行时，参考本轮最近 15 分钟的记录和运行信号。长时间没有新记录的任务可能暂时不显示。 |
| Cannot check GitHub · 检查更新失败 | ChatRelay users can [upgrade manually](../README.md#upgrading-from-chatrelay). Check system time, network and Windows proxy settings. MewRelay tries GitHub and its API without disabling certificate checks. 旧版请按[升级说明](../README.zh-CN.md#从-chatrelay-升级)手动安装。核对系统时间、网络和代理设置。 |
| Pinned window moves back · 固定预览回弹 | Use 1.1.0 or later. Drag the title or the top grip. The lower-right handle resizes the window. 升级后拖标题栏或上方短横条，右下角用来调整大小。 |
| A raw link appears · 只有链接地址 | Enable **Transfers → Show chat titles in links**. A compatible client can render the chat title, while text-only targets receive a Markdown link. A blue chip is up to the destination. 打开「聊天中转 → 用聊天标题显示链接」。目标输入框决定是否显示成蓝色引用。纯文本模式会保留标题和链接。 |
| Pointer movement cancels the import · 一动鼠标就取消 | Check the version and leave **Transfers → Legacy import** off. Release inside the chosen zone. The default import continues after release. 确认版本，关闭「聊天中转 → 旧版菜单接收」，在指定区域松手后即可移开。 |
| Wrong or clipped title · 标题截断或重名 | Confirm the source using the date, workspace and short ID. For previews a recent match may be used. Search and pin an exact result if needed. 核对日期、工作区和编号。预览可能使用最近的匹配记录，可用搜索精确选择并固定。 |
| Missing preview · 预览空白 | Enable hover, disable privacy mode and pause over visible text. Try Search. Check the local index and history, then match the Windows OCR language to the desktop UI. 检查悬停开关、隐私模式、任务中心搜索、本机索引、消息记录与系统 OCR 语言。 |
| Changed accounts · 切换账号 | Stage Markdown before switching or switch first and search allowed history with **Cross-account previews**. 可先拖正文再换号，也可换号后允许其他账号的本机预览，从搜索结果拖出。 |
| Paused or needs input · 暂停或待回复 | Check the current turn. Stopping a spinner alone never proves completion. Structured questions, explicit input requests and interruptions are distinguished where records are available. 检查最新一轮，停止转圈不能单独证明完成。普通文字中的提问属于启发式识别。 |
| Background replies · 后台回复 | Quit Codex fully, open **Codex (MewRelay)** in the optional edition and check for **Connected**. Starting it after an ordinary Codex window is already running cannot attach to that session. 使用可选后台版时，先从系统托盘完全退出 Codex，再点 **Codex (MewRelay)**。已运行的普通窗口无法直接改成后台模式。 |
| Prompt unavailable · 无法发送 | Refresh after a login or turn change. Check the original thread before retrying uncertain delivery. An ordinary launch still needs a visible matching editor for desktop-owned work. 换号、问题更新或轮次改变后刷新。回执不明时先核对原聊天。普通启动仍要求显示对应输入框。 |
| Send now or Queue next · 直发与排队 | The arrow or Ctrl + Enter sends to the current turn. Queue next is for a regular prompt. In background mode Codex's default follow-up preference can stay unchanged. 箭头或 Ctrl + Enter 直接发送，普通提示词可主动选「排到下轮」。后台模式无需更改 Codex 后续消息设置。 |
| Missing receipt · 送达未确认 | Check the original chat before retrying. Delayed confirmation keeps your draft. An explicit queue receipt allows a new draft while waiting. 回执迟到时保留草稿。已排队时可点「写新消息」。请先在原聊天核对是否已经收到。 |
| Desktop questions · 原窗问答 | Background mode accepts a selection, free text or multiple answers to a matched question set. Ordinary UI mode handles one matching visible question. Keep permissions and secret input in Codex. 后台模式支持选项、自填和同组多题。普通窗口模式只支持能匹配的单题。权限确认与敏感输入请在原客户端完成。 |
| Update blocked · 更新被阻止 | Empty the shelf and finish app-hosted turns. Close prompt editors. Only installed copies can upgrade in place. Check the public release page if metadata or SHA-256 verification fails. 先完成任务和中转，关闭编辑窗。免安装版从发布页更新。 |
| Link cannot open · 链接打不开 | Check the client’s deep-link handler and original access. If sharing is permitted, stage the text on the source account. 核对链接关联与原聊天权限，有权分享时可从原账号中转正文。 |
| Drop was rejected or kept · 拖出后仍有中转条 | Check the destination first. Some rich editors hide their content from accessibility APIs. Retry only if the draft is missing. 先检查目标草稿。部分富文本输入框无法回读，成功后也可能保留中转条。 |
| No countdown · 没有倒计时 | This is expected for private selection. Use **Link · 60s** only if you want the original desktop window to supply a share link. 默认接收选中文字。需要链接时再点「链接 60 秒」。 |
| Missing local match · 未找到对应记录 | Choose **Local** to inspect matches or use Quick search. 点「选本地」核对或从快速搜索查找。 |
| Share URL rejected · 云端链接没接住 | Keep the original desktop window in front. Copy a standard ChatGPT Share URL during the countdown. A private address, tracking query or unrelated site is rejected. Click the timeout prompt to retry. If the owner cannot be verified, drag the URL into the tray receiver. 在原窗口的倒计时内复制带标准 UUID 的官方分享链接，超时可点提示重试。私人地址和附带参数的地址无法使用。浏览器或无法验证来源时可从托盘直接拖入标准分享链接。 |
| Wrong link · 链接不符 | Clear the item and drop the intended chat again. Share IDs do not identify chat titles. Copy only the intended link. 清空后重新拖入。分享编号无法核对标题，等待期间只复制目标聊天的分享链接。 |
| Missing alerts · 提醒不全 | Enable **Attention alerts**, check quiet hours and confirm the workspace scope. Requests visible only on screen may require the original window in front. 开启待处理提醒，核对免打扰和范围。只显示在画面上的请求需要原窗口可见。 |
| Delayed progress · 进度延迟 | Activity reflects recorded events. Some actions become visible only after completion. Use the original chat for definitive status. 部分动作完成后才会写入，以原聊天为准。 |

## Data sources · 数据来源

MewRelay checks the visible row using Windows UI Automation and may OCR a small crop. It prefers an exposed thread ID. A missing or ambiguous source can require confirmation. The default importer reads compatible local records in the background. Text transfer omits attachments, internal records and tool output. Very large histories may require choosing fewer turns. Text drops use Windows Unicode text. A titled local link includes both HTML and a Markdown fallback. A focused target that cannot confirm the text leaves the item available to retry.

Optional **Legacy import** uses native Copy actions and can move the pointer. Keep it still during that operation. **Paste on drop** requires a focused editable destination and temporarily uses the clipboard. Both switches are off by default. Clipboard managers can retain content.

默认接收会读取侧栏辅助功能，必要时对局部画面进行文字识别。优先使用能取得的聊天编号，无法确定时提示确认。超大记录可选择较少轮次。拖出支持 Windows 文本拖放，带标题的本机链接同时提供富文本与 Markdown，未确认内容时保留待传项。旧版菜单接收需要等待菜单操作结束，兼容拖出需要目标输入框已有焦点。两者默认关闭，启用后请注意剪贴板历史。

## Search, delivery and scope · 搜索与中转

Quick search is bounded to keep the preview responsive. It shows at most 80 matches and scans a limited number of candidates per chat. For a large archive, narrow the search, use project filters or open the original chat. Local text transfers require readable messages. Cloud-only conversations must supply selected text or a link. Switching logins invalidates an open prompt editor.

快速搜索最多显示 80 项，每条聊天只检查有限数量的候选消息。大记录可缩小关键词、使用项目筛选或回原聊天查看。本机正文需要可读的消息记录。只有云端数据时请主动拖入选区或分享链接。切换登录后原来的提示词编辑窗会关闭。

## Optional local events · 可选本机事件

In **General → Local service**, choose a port only if you already operate a trusted, compatible [Codex App Server](https://learn.chatgpt.com/docs/app-server) on the same PC. MewRelay connects to `ws://127.0.0.1` at that port and asks for loaded thread IDs and status metadata. It can use operation notifications delivered on that connection. A different server process may see none of the desktop app's sessions. The observer never starts a server, resumes a thread, sends a turn or grants approval. Turn it off to use local records alone.

「通用设置 → 连接本机服务」中的端口只用于你已运行的可信本机服务。不同服务实例可能看不到桌面版正在执行的任务，连接成功也不代表所有操作都会出现。关闭后继续使用本机记录。
