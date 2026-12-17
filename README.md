<p align="center"><img src="docs/brand/chatrelay.png" width="112" alt="ChatRelay"></p>
<h1 align="center">ChatRelay for Codex</h1>
<p align="center">See what Codex is working on. Move a chat between accounts with two drags.</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-en.svg" alt="Download the Windows x64 installer"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-en.svg" alt="Download the portable ZIP"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><img height="36" src="docs/brand/latest-en.svg" alt="Release notes and checksums"></a>
</p>
<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><strong>Updated to v0.4.0</strong></a> · Background handoff · Activity and Inbox · Local search · <a href="CHANGELOG.md">What's new</a></p>

<p align="center"><img src="docs/preview-en.png" width="760" alt="A sidebar preview shows the current file, recent activity and earlier turns"></p>

ChatRelay is a Windows tray companion for the Codex desktop app. Keep typing in one chat while you check the file another task is editing. When you switch accounts on the same PC, carry the part of the conversation you need into a new draft.

## Get started

1. Run the [Windows x64 installer](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe). Choose a desktop shortcut and startup at sign-in if you want them. For portable use, extract the [ZIP](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip) and run `ChatRelay.exe`. Run one copy at a time.
2. Hover over a chat title in **Pinned**, **Projects** or **Recent**. Move into the bubble to scroll through earlier turns while the sidebar stays in place. Pin it from the top right, move it by its header and resize it from the bottom right.
3. Right-click the blue-green arrows in the Windows tray for **Activity**, **Inbox** and **Search local chats**. Match the system theme or select light or [dark mode](docs/dark-en.png).

Upgrading from an older version? Finish any pending transfer, quit the old tray app and run the new installer. The public build is unsigned. Verify [SHA-256 checksums](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/SHA256SUMS.txt) or [build from source](CONTRIBUTING.md).

## Continue a chat across accounts

<img src="docs/handoff-en.png" width="350" alt="Drag onto a link, text, last turn, last five turns, brief or files">

**Drag in.** Pull the original title to the right and release over a format. **Move the pointer immediately after release.** ChatRelay prepares the item in the background. If it cannot confirm the source, click the panel and check the workspace, date and ID. Use **View** to inspect the draft.

**Drag out.** Once the panel shows the source title, keep ChatRelay running and switch accounts in the same Windows session. Drag the body of the panel into the destination composer. Review the draft and send it yourself.

| What you need | Drop on | What the recipient gets |
| --- | --- | --- |
| A shortcut to the original | Deep link | A link that still requires access to the source chat |
| Context for a different account | Markdown | Visible local user and assistant messages organized by turn |
| A shorter excerpt | Last turn / Last five | The most recent one or five turns with readable messages |
| A handoff for the next task | Task brief | Request, last reply, status, pending questions, unchecked items and recorded changes |
| A list of edits | Changed files | Names of files changed successfully in the latest turn |

The panel holds one item in memory. If insertion is uncertain, check the draft before retrying. Starting another transfer, clearing the panel or quitting removes the item. Only share authorized material. Review text for sensitive details and embedded instructions. Attachments and raw tool output stay behind.

## Bring an existing ChatGPT share link

Right-click the tray icon and select **Receive a shared link**. Drop an existing ChatGPT share URL into the small window. If the desktop client only offers a Copy button, click **Listen for a new ChatGPT share link · 60 s**, then review the audience in ChatGPT's Share dialog and copy the link. Switch accounts and drag the staged link into the destination composer.

<img src="docs/share-en.png" width="350" alt="Share receiver with an optional 60-second button">

- The listener starts only on request. It accepts the next supported link newly copied by the foreground ChatGPT desktop client. It stops after success, cancellation, closing the window or the timeout. Drag existing browser links directly.
- The receiver checks supported `https://chatgpt.com/share/…` URLs locally. It rejects ordinary private `/c/` addresses. It never publishes a chat, visits the link or changes permissions.
- Anyone with a personal share link can view its snapshot. New messages do not appear automatically. Business links require eligible membership in the same workspace. Workspace settings can limit access to personal links. Review the original sharing notice. [OpenAI sharing guide](https://help.openai.com/en/articles/7925741-sharing-conversations-and-scheduled-tasks-in-chatgpt)

## Follow several tasks

<p align="center"><img src="docs/tasks-en.png" width="640" alt="Activity shows a question waiting for input, two running tasks and a completed task"></p>

- **Activity** lists requests, elapsed time and current operations. Double-click to open the original chat or pin multiple previews side by side.
- **Inbox** collects questions and permission requests. Enable **Attention alerts** for pop-ups and choose completion and failure alerts separately. Set a quiet period under **Quiet hours and activity**. Approvals and replies stay with you.
- **Search** finds titles, messages, code and filenames. Filter by workspace, project or date. Choose a format to drag a result directly or stage it for a later handoff.
- **Other local accounts** are opt-in. Only enable **Include other accounts on this PC** for history you may access on a trusted Windows profile. Alerts for those workspaces require a second opt-in. Use **Privacy mode** before sharing your screen.

## How it works

The default path checks accessibility information against local chat records. A cropped OCR fallback helps with missing titles. Windows drag and drop carries the draft. **Legacy import** and **Paste on drop** are separate compatibility switches that use the clipboard. Legacy import also moves the pointer.

Records can arrive late. Optional live window previews use matching windows that are already open. An experimental observer can connect to an existing Codex App Server at a manually configured loopback port. Event coverage varies by service. Check the original chat for authoritative status and approvals.

Requires Windows x64, .NET Framework 4.8 and a compatible desktop client with local history. The app and installer support English, 简体中文, 繁體中文, 日本語 and 한국어. Screenshots use the app renderer and synthetic examples. Independent community project under the [MIT License](LICENSE).

[Compatibility and troubleshooting](docs/compatibility.md) · [Privacy](SECURITY.md) · [Contribute](CONTRIBUTING.md) · [Windows checks](https://github.com/Chriscamellia/ChatRelay/actions/workflows/windows.yml)
