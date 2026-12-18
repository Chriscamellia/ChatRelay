<p align="center"><img src="docs/brand/chatrelay.png" width="112" alt="ChatRelay"></p>
<h1 align="center">ChatRelay for Codex</h1>
<p align="center">See what Codex is working on. Carry authorized chat history between accounts with two drags.</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-en.svg" alt="Download the Windows x64 installer"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-en.svg" alt="Download the portable ZIP"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><img height="36" src="docs/brand/latest-en.svg" alt="Release notes and checksums"></a>
</p>
<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><strong>v1.0.0</strong></a> · Cross-account handoff · Desktop kittens · Replies from previews · <a href="CHANGELOG.md">Release notes</a></p>

<p align="center"><img src="docs/preview-en.png" width="740" alt="Preview of a second Codex chat with its latest file activity and navigation between turns"></p>

**Switch accounts. Keep the context.** ChatRelay is an independent Windows utility for Codex and the ChatGPT desktop client. It adds a floating preview, a temporary shelf and an optional desktop task list. It runs alongside the client and leaves its installed files alone.

## Continue across accounts in either order

If the chat has **readable local history on this Windows profile** and you have permission to use it, both orders work. Use text when the destination needs the actual conversation. No public share link is required.

| When you change accounts | How to carry the conversation |
| --- | --- |
| **Drag first** | In account A, drag the sidebar title onto **MD** or stage a selection from the preview. Wait for the correct title to appear. Keep ChatRelay open, switch to B and drag the item from the shelf into the destination draft. |
| **Switch first** | In B, enable **Include other accounts on this PC** for authorized history. Open **Quick search** or **Search local chats**, find the old title and verify its workspace. Drag the matching text or stage it first. If the old chat is still visible in the sidebar, you can drag it there too. |
| **Several chats** | Stage A, B and C. In **Shelf**, Ctrl-click the ones you need, adjust the order with ↑ and ↓ and drag them out together. You can also select a few lines in the review pane. |

A deep link identifies the original chat. It does not grant access or import history. Text creates a copy of visible messages in the destination. Check the draft before you send it. Your organization’s rules still apply.

## Install and try it

1. Run [Setup for Windows x64](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe). Choose whether to create a desktop shortcut and start ChatRelay at sign-in. For the [portable build](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip), extract the ZIP and run `ChatRelay.exe`. Use one copy at a time.
2. Open the desktop client. Hover over a title under **Pinned**, **Projects** or **Recent**. Scroll inside the bubble, pin it with the top-right button or move it by its header. Pins can stay visible while you use another app. [Dark mode preview](docs/dark-en.png) · [Prompt editor](docs/prompt-en.png)
3. Right-click the blue-green tray icon to open **Shelf**, **Quick search**, **Activity** or **Inbox**. The optional global search shortcut is **Ctrl + Alt + Space**. Search can match titles, replies, fenced code, filenames and favorites. Use the full search for workspace, project and date filters. [Quick search](docs/quick-en.png)

## Send a prompt or answer a question

<p align="center"><img src="docs/answers-en.png" width="400" alt="A sample question with selectable answers, a free text editor and the number of unanswered questions"></p>

Choose **Prompt** or **Answer** in a hover, pinned or kitten preview. Check the chat title and short ID. Select an option or type your own answer. Use the arrows for multiple questions. Choosing an option only fills the editor.

**Send** or **Ctrl + Enter** submits real text to Codex. Enter inserts a line break. An idle thread can start a new turn. A turn managed by ChatRelay can accept follow-up text. A busy desktop thread can queue a message. **Queued** means the queue acknowledged it. Check execution in the original chat. An uncertain receipt never triggers an automatic retry. Confirm system access, keyboard or mouse control and other permissions in Codex.

This feature requires a supported Windows Codex package and matching active login. A different local workspace needs separate confirmation. Dragging an item to another app always leaves sending up to you.

## Keep an eye on work in the background

<p align="center"><img src="docs/desktop-en.png" width="660" alt="Activity strip and two original plush kitten companions"></p>

**Desktop status (background)** starts off. Choose Apricot bonnet, Cream kitten or the compact strip. Leave the desktop client running, then switch to another app. Turn on **List running tasks from allowed previews** to click through to a chat. Automatic details and other-workspace alerts have separate switches.

- Pending input, permissions, pauses, failure and confirmed replies have distinct states. A disappearing spinner alone never signals completion. A recently observed result stays in the list for ten minutes when completion notifications are enabled.
- Open **Files** for the selected turn’s recorded edits. Warnings cover two tasks touching the same known path, three consecutive failures of the same command and a gap in recorded activity. These are signals to review. Long operations can legitimately stay quiet.
- Click ☆ in the preview and enable **Notify only followed chats** to narrow alerts. **Activity** keeps the full permitted overview. Use **Privacy mode** or quiet hours to reduce interruptions.

[Activity example](docs/tasks-en.png) · [How the 3D kittens were made](art/README.md)

## Control what travels

<p align="center"><img src="docs/shelf-en.png" width="400" alt="Three synthetic chat excerpts in the shelf, one selected for review"></p>

| Choose | What the destination receives |
| --- | --- |
| Auto link | A verified local deep link. Cloud or ambiguous sources offer selected text or a local match. |
| Full text, Last turn or Last five turns | Visible local messages in Markdown. Raw tool output and attachments stay behind. |
| Task brief | A local, rule-based handoff using early goals, recent decisions, checks, failed attempts, files and next steps. Review the extracted lines. |
| New messages | Unconfirmed messages or edits since the last confirmed full transfer or delta. Cancelled drops and excerpts never advance the receipt. |
| Changed files | Recorded filenames from the latest turn. |
| Select | One message or several selected passages. Drag into any input accepting Unicode text, including compatible Claude, Gemini or DeepSeek composers. |

The shelf holds up to 40 items in memory for 30 minutes each. Save favorites explicitly for later. ChatRelay uses Windows user encryption for favorites, follow settings and delivery records. If a drop cannot be verified, check the destination before confirming delivery on the shelf. Review marks potential personal data and masks recognized secrets. Token counts and length presets are approximate.

**Cloud chat without local history** — drag selected text into the shelf, or select it in the original window and click the [selected-text panel](docs/auto-share-en.png) if the client exposes it. Unloaded chat history is unavailable. For an existing shared URL, drag it in directly. **Link · 60s** is a manual fallback. Check the audience in the original Share dialog before copying. A personal share link may expose the snapshot to anyone who gets it. [Sharing guide](https://help.openai.com/en/articles/7925741-sharing-conversations-and-scheduled-tasks-in-chatgpt)

## Updates and limits

- Use **Check for updates**. The installed build offers a verified download, then asks before closing ChatRelay and upgrading. Portable users get the release page. Upgrading from 0.x requires a manual install. Public builds are unsigned. [Checksums](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/SHA256SUMS.txt)
- Requires Windows x64, .NET Framework 4.8 and compatible desktop data. The default path uses accessibility, local records and a cropped OCR fallback. Legacy import may move the pointer. Paste compatibility uses the clipboard. Optional live views show only already-open windows.
- Local records can lag. Verify important results in Codex. Screenshots use fictional examples. The MIT license covers this project, including the original kitten assets.

[Compatibility and troubleshooting](docs/compatibility.md) · [Privacy and security](SECURITY.md) · [Build and contribute](CONTRIBUTING.md) · [MIT](LICENSE) · [Windows checks](https://github.com/Chriscamellia/ChatRelay/actions/workflows/windows.yml)
