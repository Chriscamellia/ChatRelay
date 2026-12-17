# Changelog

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
