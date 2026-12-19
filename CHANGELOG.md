# Changelog

## 1.2.1-background.1 · 2026-12-19 · Optional Windows download

- Keep a direct prompt visible until the target chat records the matching message. A delayed receipt can only clear the submitted text. When a check times out, the draft becomes editable again without an automatic retry.
- Show paused, failed and usage-limited turns separately. Match a native answer to the original question before confirming it.
- Confirm a one-time cross-account send or queue in the same bubble. Editing the text cancels that confirmation.
- To update from 1.2.0, finish running tasks and quit both apps from the system tray. Run the optional installer and start **Codex (MewRelay)**. Standard installs stay on the stable update channel.

## 1.2.0-background.1 · 2026-12-18 · Optional Windows download

- Use **Codex (MewRelay)** to send from a pinned preview or the kitten while Codex is minimized or showing a different chat. The original shortcut keeps ordinary behavior.
- Submit to the current turn, explicitly queue a later prompt, or return a selection and a typed answer together. The local connection checks the account, thread, turn and original question. It preserves unconfirmed drafts and does not retry automatically.
- The installer updates MewRelay in place. It leaves existing Codex settings untouched. The control center shows connection status. Finish your work and quit both applications before updating or uninstalling.
- The optional launch forwards desktop communication locally to the registered Codex package. Handle permission requests and secret inputs in Codex. Standard v1.1.1 stays the default download.

## 1.1.1 · 2026-12-18

- Send now and Queue next are separate actions. A question never waits behind its own turn. MewRelay checks the active desktop page and exact question before submitting to the native controls. Unconfirmed delivery keeps the draft and never retries on its own.
- Added optional cross-account sending alongside local previews. The active login is always checked. Access changes invalidate existing editors. Quota failures and a newly running retry have distinct status labels.
- Fixed long question wrapping and a Windows Traditional Chinese label conversion issue.
- Fixed the control center staying hidden after a background launch. A click on the tray icon, the tray menu or the desktop shortcut now checks whether Windows actually displayed the window. Restoring a hidden or minimized manager keeps its page and settings.
- Kept the first open request during startup and recovered windows left on a disconnected display. The same visibility check covers Quick search, Shelf, Activity and file changes. Passive previews and the kitten keep their existing focus behavior.
- If you cannot open the 1.1.0 updater, finish transfers, save drafts, quit MewRelay from the tray and run the [latest installer](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe). Existing settings are retained.

**中文**　气泡里点箭头或按 Ctrl + Enter 直接发送，普通提示词可另选「排到下轮」。问答不再自动排队，未确认时保留草稿。支持在「隐私与账号」单独开启跨账号直接发送。改善长问题显示，区分额度用尽和重新运行。

修复从后台启动后管理台点不开的问题。托盘左键、右键「功能管理台」和桌面快捷方式都能恢复窗口。旧版打不开时，请先完成中转并保存草稿，右键托盘退出 MewRelay，直接运行新版安装程序，无需先卸载。

## 1.1.0 · MewRelay for Codex (喵传) · 2026-12-18

ChatRelay is now **MewRelay for Codex**. [Upgrading from ChatRelay](README.md#upgrading-from-chatrelay) · [旧版升级办法](README.zh-CN.md#从-chatrelay-升级)

- Click the tray icon to search settings, change themes or pick a desktop companion. Right-click for up to six editable shortcuts plus always-available controls. The desktop shortcut opens the same window.
- Hover, pinned and desktop task previews now keep the conversation visible while you type. Choose an answer, type your own, review multiple questions and explicitly submit them together. A delayed queue receipt only clears the matching draft when the intended chat records that message.
- Fixed pinned previews moving back to a stale position on a refresh, theme change or editor collapse. Move a pin by its header or grip.
- The kitten shares Activity’s local reading scope. Click a permitted task title after switching accounts to see the same turn. Optional automatic expansion shows titles once per new task or sign-in. A temporary read failure shows **Syncing**. Access to other workspaces' notifications stays separate.
- Repeated local link drags carry the chat title and URL in rich text, with a Markdown fallback. Use **Show chat titles in links** to switch back to the raw URI. Rendering depends on the receiving app.
- The Windows installer migrates a recognized ChatRelay installation. The profile keeps existing preferences and encrypted favorites. Release checks now use the renamed GitHub repository.

**中文**　单击托盘打开功能管理台，右键可用自选的六个快捷项。小猫和任务中心共用本机预览范围，换账号也能点任务看同一轮。可选在新任务开始或切号时自动展开列表。固定窗口拖动后保持位置，输入、选项和自填答案都在原气泡内。中转链接保留标题，纯文本输入框可收到 Markdown 链接。

**升级**　完成中转、保存草稿，在托盘退出 ChatRelay，直接运行新版安装程序。免安装版请更换程序和快捷方式。旧版的检查更新可能找不到改名后的安装包。

## 1.0.0 · 2026-12-18

### Continue across accounts

- Stage a chat before changing accounts, or change first and search the permitted history on this PC. Transfer selected messages, combine several chats on a 30-minute shelf or save encrypted favorites.
- Drag Unicode text into a compatible AI composer. Review detected identifiers, inspect an estimated token budget and shorten a draft without advancing the delivery record.
- Generate a rule-based brief across turns or bring just new and edited messages after confirmed delivery. Cloud chats now offer selected text first. Receiving a shared link for 60 seconds is an explicit fallback.

### Watch and reply

- Type prompts and answer questions in hover, pinned and desktop task previews. Submit with an explicit button or Ctrl + Enter. Show a separate queue receipt when the desktop owns the thread. Confirm privileged requests in the original client.
- Distinguish pending input, paused and failed turns from replies. A stopped spinner or async question cannot establish completion. Keep observed results for 10 minutes. Fixed pins can stay over other apps.
- View recorded file changes, follow chosen chats and surface repeated failures, quiet turns and overlapping paths. Five extra poses per original kitten. Desktop status remains off by default.
- Quick search covers chats, replies, fenced code, files and favorites. Ctrl + Alt + Space is opt-in.
- Installed builds offer a confirmed upgrade with release, size, hash and version checks. Limited API access can use GitHub's release asset rows. Public builds remain unsigned.

### 中文

- 跨账号支持先拖后换，也支持换号后再查找有权读取的本机聊天。暂存架可以合并多条，收藏使用 Windows 用户加密。新增选段、增量、交接摘要、敏感信息提示和长度预算。
- 云端优先选正文，不用公开分享。接收分享链接的 60 秒计时改为手动开启。
- 悬停、固定和小猫预览可以发送真实提示词，选择或自填多个问题的答案。已排队和已开始分开显示，权限仍在原生客户端确认。
- 等待输入、暂停和完成分开判断。近期结果保留 10 分钟，支持查看文件、关注聊天、异常提示和五种新动作。
- 快速搜索可选全局快捷键。安装版能在确认后下载、校验和升级，GitHub 接口限流时增加发布页校验方式。公开版未签名。

## 0.6.3 · 2026-12-18 · Local fix

Explicitly pinned previews now stay visible over other apps. Choose client-only pins from the tray to hide them when you switch away. Privacy mode, revoked local access and login changes still clear pins.

固定预览可在切换应用或最小化客户端后继续查看。托盘可切回仅在客户端内显示。切换账号、撤回本机权限或开启隐私模式仍会清除固定窗。

## 0.6.2 · 2026-12-18 · Local fix

Keep recently active work visible when a sidebar row temporarily loses its status control. A finished turn or a quiet, abandoned history entry still drops out of the running count.

修复侧栏偶尔读不到转圈控件时，小猫把刚有操作的任务误报为「休息中」的问题。仍按当前轮次排除长期未更新的旧任务。

## [0.6.1](https://github.com/Chriscamellia/ChatRelay/releases/tag/v0.6.1) · 2026-12-17

**Desktop kittens with live chat previews.** Click a running task to open the same read-only preview as sidebar hover. See the user request, assistant updates, live operations and recent file activity. Scroll without losing your place, jump to the latest turn, or return to the task list with the top-left arrow. The preview can move and resize. Changing account or switching on Privacy mode clears it.

**已升级到 v0.6.1。** 点小猫列表中的聊天名，可以直接看对话和操作进度。滚轮翻历史时，新进度不会把你拉回底部。点「回到最新」继续跟进。左上角箭头或点小猫返回任务列表，右上角 × 收起预览。拖动标题栏移动，拖右下角调整大小。

This release includes the desktop companion introduced in the [0.6.0 source tag](https://github.com/Chriscamellia/ChatRelay/tree/v0.6.0). The public installer goes directly from 0.5.1 to 0.6.1.

## [0.6.0](https://github.com/Chriscamellia/ChatRelay/tree/v0.6.0) · 2026-12-17 · Source only

**Desktop status is optional and off by default.** Follow Codex in the background with two original plush kittens or a compact status strip.

- See a typing pose for active work, a raised paw for questions and short notices for completed or failed turns. Hover to expand, drag to move, click for Activity and right-click to hide.
- Keep titles, operations and questions hidden until you choose to show them. Privacy mode and quiet hours suppress the overlay. The optional list follows the local preview scope. Proactive alerts for other workspaces still require a separate opt-in.
- Click a task to follow its status and latest operation in place. Match the sidebar spinner on chat rows, skip group icons and filter abandoned turns even if the conversation has just been reopened.
- Includes 18 transparent Blender renders and the modeling script. The executable carries all poses and needs no runtime renderer.
- Added Windows checks for artwork cropping, secondary monitors, skin selection, non-activation, task transitions and privacy. Auto link and the v0.5.1 update fix are included.

**已升级到 v0.6.0。** 托盘新增「桌面提醒（后台）」。切到其他应用时，杏桃绒帽、奶油花猫或极简状态条可以显示正在进行和需要你处理的任务。提醒与详情默认关闭。悬停展开，拖动换位置，单击看任务，右键关闭。

开启任务列表后，可点一条聊天看状态、用时和最近操作。优先识别聊天标题旁的转圈，跳过分组图标。仅重新打开旧聊天不会让已经停下的任务重新计入。列表按允许预览的范围展示，跨工作区的主动消息提醒仍需单独开启。

## [0.5.1](https://github.com/Chriscamellia/ChatRelay/releases/tag/v0.5.1) · 2026-12-17

**Auto link and a fix for Check for updates.** This is the first public installer with the automatic handoff described below. The v0.5.0 source tag records the local test build.

- Target .NET Framework 4.8 explicitly so Windows negotiates TLS using its system defaults. Refresh the system proxy for each manual check.
- If the latest-release redirect fails, try the public GitHub Releases API. Verify the repository URL and tag, reject drafts and prereleases, and show a separate message for timeouts, TLS errors and invalid responses. No automatic downloads or installs.

**已升级到 v0.5.1。** 本版包含下方的自动链接功能，并修复托盘「检查更新」在部分 Windows 环境下无法连接 GitHub 的问题。检查时读取当前系统代理，发布页不可用时再查询 GitHub 公开接口。程序不会自动安装更新。

## [0.5.0](https://github.com/Chriscamellia/ChatRelay/releases/tag/v0.5.0) · 2026-12-17

**Auto link is the main drop zone.** Drag a chat from the sidebar and release. You can move the pointer right away.

- Confirmed local threads get a deep link. Cloud chats start a one-minute wait for a new link copied through the original desktop window. Check the audience and click **Copy link** in ChatGPT Share. ChatRelay never creates a share or sends a message.
- Check uncertain local matches in the panel, retry an expired timer in place, or cancel with Esc or ×. Changing accounts cancels a pending wait. A link already staged stays available across a switch.
- Keep using the separate Markdown and excerpt zones, or turn off **Auto link in the main drop zone** to restore the previous layout. The tray receiver still accepts existing links.
- Added isolated regression tests for title collisions, source changes, rapid A/B drags, clipboard sequencing, privacy mode and cancellation.

**已升级到 v0.5.0。** 拖到「自动链接」即可。本地聊天直接生成深度链接，云端聊天自动等待 60 秒。你在原窗口的「分享」中核对范围并点「复制链接」，收到后就能切换账号拖出，无需每次打开托盘。识别不清时可选本地记录，超时可原地重试。分享范围由原聊天和工作区设置决定。

## [0.4.0](https://github.com/Chriscamellia/ChatRelay/releases/tag/v0.4.0) · 2026-12-17

**Background handoff is the default.** Release a sidebar chat over a format and move your mouse immediately. New transfers use a source snapshot, local records and native Windows drag and drop.

- Choose a deep link, Markdown text, one turn, five turns, a task brief or changed filenames. Confirm ambiguous sources by workspace, date and ID. Retain an unverified drop and preserve staged text if a format change fails.
- Drag existing official ChatGPT share links into the receiver. Optionally listen for one new link copied by the foreground desktop app for 60 seconds. The receiver never creates a public link.
- Open Activity, Inbox and Search from the tray. Filter local search by workspace, project and date. Opt into other local accounts and their alerts separately.
- Pin, move and resize previews. Scroll through earlier turns, read tables and code, follow concurrent actions and see elapsed time. Improve handling of duplicate names, clipped titles, multi-part messages and empty turns.
- Keep pending questions queued. Add completion and failure notices, quiet hours, privacy mode and stronger redaction. Add an optional local App Server observer and a manual GitHub update check.
- Add compatibility diagnostics, five UI languages, an optional desktop shortcut, installer tests, signing support and Windows CI. Public binaries remain unsigned.

**已升级到 v0.4.0。** 默认在后台中转，松手后可以立即移动鼠标。支持拖入已有的云端分享链接，或手动开启 60 秒接收。新增六种传递范围、任务与消息中心、跨账号本机搜索、多个固定气泡、并行操作进度、免打扰、隐私模式和诊断导出。修复连续拖动串内容、切换格式失败丢草稿、提醒遗漏和部分缩放下菜单识别失败等问题。

## 0.1.1

- Introduce a green, cyan and blue glass icon across the Windows app, tray, hover previews and installer. Use brighter arrows at 16, 20 and 24 pixels.
- Add nine icon sizes and check the embedded resources, including transparency, in the Windows test suite.
- Refresh the English and Simplified Chinese project pages. Add quick starts in eight more languages and direct links for both Windows packages.

## 0.1.0

First public Windows x64 release.

- Preview local conversations in a scrollable, non-activating bubble. Navigate by turn or jump back to the latest update.
- Read sidebar button labels through Windows UI Automation, including grouped pinned rows. Fall back to local OCR and glyph matching when a label is clipped.
- Match unnamed conversations by their short first-message label. Show the newest meaningful turn for identical names.
- Track current operations separately from the last three finished steps. Show a filename when the source identifies one.
- Hand off a native link or a Markdown draft with two drags. Reject a stale payload when the source changes.
- Switch between English and Simplified Chinese, follow the system theme and run a local compatibility check.

The release targets the packaged Windows Codex desktop client. The storage schema, visible controls and copy menu can vary between client builds. See [compatibility notes](docs/compatibility.md).
