<p align="center"><img src="docs/brand/chatrelay.png" width="112" alt="ChatRelay"></p>
<h1 align="center">ChatRelay for Codex</h1>
<p align="center">See what Codex is working on. Move a chat between accounts with two drags.</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-en.svg" alt="Download the Windows x64 installer"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-en.svg" alt="Download the portable ZIP"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><img height="36" src="docs/brand/latest-en.svg" alt="Release notes and checksums"></a>
</p>
<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><strong>Updated to v0.6.1</strong></a> · Desktop kittens · Auto link · Cross-account handoff · <a href="CHANGELOG.md">What's new</a></p>

<p align="center"><img src="docs/preview-en.png" width="760" alt="A sidebar preview shows the current file, recent activity and earlier turns"></p>

ChatRelay is a Windows tray companion for the Codex desktop app. Keep typing in one chat while you check the file another task is editing. When you switch accounts on the same PC, carry the part of the conversation you need into a new draft.

## Get started

1. Run the [Windows x64 installer](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe). Choose a desktop shortcut and startup at sign-in if you want them. For portable use, extract the [ZIP](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip) and run `ChatRelay.exe`. Run one copy at a time.
2. Hover over a chat title in **Pinned**, **Projects** or **Recent**. Move into the bubble to scroll through earlier turns while the sidebar stays in place. Pin it from the top right, move it by its header and resize it from the bottom right.
3. Right-click the blue-green arrows in the Windows tray for **Activity**, **Inbox** and **Search local chats**. Match the system theme or select light or [dark mode](docs/dark-en.png).

Upgrading from an older version? Finish any pending transfer, quit the old tray app and run the new installer. The public build is unsigned. Verify [SHA-256 checksums](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/SHA256SUMS.txt) or [build from source](CONTRIBUTING.md).

## See progress while working in other apps

<p align="center"><img src="docs/desktop-en.png" width="720" alt="Cream kitten lists two running tasks. Apricot bonnet opens the selected conversation with messages and file operations. Both chats are examples."></p>

Desktop status is **off by default**. Right-click the tray icon, open **Desktop status (background)** and choose **Apricot bonnet**, **Cream kitten** or **Compact strip**. Keep the desktop client running. The indicator appears when you switch to another app and hides when you return to Codex or ChatGPT. No Blender installation is needed.

- **Inspect a task.** Enable **List running tasks from allowed previews**. Hover over the kitten or click it to see task names. Click a task to open the same read-only chat preview as sidebar hover. It shows your requests, assistant updates, elapsed time and recent operations. The selection tracks a specific chat and turn across changes in order.
- **Read earlier turns.** Scroll inside the preview or use **Previous** and **Next**. Updates preserve your reading position. Choose **Latest** to follow progress. Use the top-left arrow or click the kitten to return to the list. The × button closes the preview. Drag its title bar to move it and the lower-right corner to resize it.
- **Follow the spinner.** ChatRelay checks the processing indicator on individual sidebar rows and ignores group headings. If the sidebar is unavailable, live server signals and the last 15 minutes of turn activity help estimate progress. Reopening a chat does not extend this period. Records can lag and long silent jobs may drop out.
- **Move or dismiss.** Drag the kitten to remember a position. Click **Activity** for the full list or right-click to turn the overlay off. Use **Reset desktop position** to bring it back into view.
- **Choose the scope.** The list and automatic details are off by default. Enable **Include other accounts on this PC** only for authorized local history. This expands the list when enabled. **Alerts from other local workspaces** controls proactive notifications separately. **Show titles, activity and questions** can expose filenames and question text over other apps. Use Privacy mode before sharing your screen.

## Continue a chat across accounts

<p><img src="docs/handoff-en.png" width="340" alt="Drop a sidebar chat on Auto link, Markdown or a shorter excerpt"> <img src="docs/auto-share-en.png" width="340" alt="A cloud chat starts a countdown for a new shared link"></p>

**Drag in.** Drop a sidebar title on **Auto link**. You can move the pointer as soon as you release.

- **Local Codex chat.** ChatRelay prepares a deep link once it confirms the source.
- **Cloud ChatGPT chat.** A 60-second countdown starts automatically. In the original desktop window, choose **Share** for that chat, check the audience and click **Copy link**. Wait for **Public link** or **Workspace link**. If the drag already contains a supported share URL, the panel accepts it directly.
- **Clipped title or a name shared by local and cloud chats.** While the panel waits for a link, you can choose **Local** to check the available records. For identical local names, check the workspace, date and ID.

**Drag out.** Wait for the title or link type to appear. Keep ChatRelay running and switch accounts in the same Windows session. Use **View** to check the staged item, then drag the panel body into the destination composer. Review the draft and send it yourself.

| What you need | Drop on | What the recipient gets |
| --- | --- | --- |
| Open a local Codex chat | Auto link | A deep link that still requires access to the original |
| View a cloud chat snapshot | Auto link | The link you copied from ChatGPT Share, with its existing access limits |
| Context for a different account | Markdown | Visible local user and assistant messages organized by turn |
| A shorter excerpt | Last turn / Last five | The most recent one or five turns with readable messages |
| A handoff for the next task | Task brief | Request, last reply, status, pending questions, unchecked items and recorded changes |
| A list of edits | Changed files | Names of files changed successfully in the latest turn |

The panel holds one item in memory. If insertion is uncertain, check the draft before retrying. Starting another transfer, clearing the panel or quitting removes the item. Only share authorized material. Review text for sensitive details and embedded instructions. Attachments and raw tool output stay behind.

## Cloud sharing and privacy

- Auto link waits for **one new share link copied in the original foreground desktop window**. Share IDs and conversation IDs differ. ChatRelay cannot verify which title a shared link represents. Copy only the intended link during this interval and use **View** to check it.
- Reception stops on success, cancellation, account change or timeout. Click the timeout prompt to retry, or press Esc or × to cancel. Privacy mode disables cloud reception.
- To let the main zone follow the previous format, uncheck **Transfer options → Auto link in the main drop zone**. The Markdown and excerpt zones use local history only.
- For an existing browser link, use [Receive a shared link](docs/share-en.png) in the tray. This fallback window still supports direct drops and a manual 60-second timer.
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
