# Changelog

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
