<p align="center"><img src="docs/brand/mewrelay.png" width="112" alt="MewRelay"></p>
<h1 align="center">MewRelay for Codex</h1>
<p align="center">See what Codex is working on. Carry authorized chat history between accounts with two drags.</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-en.svg" alt="Download the Windows x64 installer"></a>
  <a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-en.svg" alt="Download the portable ZIP"></a>
  <a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest"><img height="36" src="docs/brand/latest-en.svg" alt="Release notes and checksums"></a>
</p>
<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest"><strong>Standard v1.1.1</strong></a> · <a href="#upgrading-from-chatrelay">Upgrade from ChatRelay</a> · Desktop kittens · Inline replies · <a href="CHANGELOG.md">Release notes</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/download/v1.2.0-background.1/MewRelay-Background-Setup-x64.exe"><strong>Optional download · Background replies</strong></a> · Send while minimized or viewing another chat · <a href="docs/background-replies.md#reply-in-the-background">Setup & privacy</a></p>

<p align="center"><img src="docs/preview-en.png" width="740" alt="Preview of a second Codex chat with its latest file activity and navigation between turns"></p>

**Switch accounts. Keep the context.** MewRelay is an independent Windows utility for Codex and the ChatGPT desktop client. Preview a second conversation, answer questions in place and move permitted text between accounts. The companion runs alongside the desktop client.

## One place to find the controls

<p align="center"><img src="docs/control-en.png" width="760" alt="Control center with search, Activity, common toggles and editable tray shortcuts"></p>

**Click** the blue-green tray icon or open the desktop shortcut. Find a setting by name or with **Ctrl + F**. A disabled action explains how to enable it. **Right-click** the tray icon for up to six shortcuts. Reorder them in **Tray shortcuts**. Privacy mode and Quit stay within reach.

## Continue across accounts in either order

If the chat has **readable local history on this Windows profile** and you have permission to use it, both orders work. Use text when the destination needs the actual conversation. No public share link is required.

| When you change accounts | How to carry the conversation |
| --- | --- |
| **Drag first** | In account A, drag the sidebar title onto **MD** or stage a selection from the preview. Wait for the correct title to appear. Keep MewRelay open, switch to B and drag the item from the shelf into the destination draft. |
| **Switch first** | In B, enable **Privacy & accounts → Cross-account previews** for authorized history. Open **Quick search** or **Search local chats**, find the old title and verify its workspace. Drag the matching text or stage it first. If the old chat is still visible in the sidebar, you can drag it there too. |
| **Several chats** | Stage A, B and C. In **Shelf**, Ctrl-click the ones you need, adjust the order with ↑ and ↓ and drag them out together. You can also select a few lines in the review pane. |

A deep link identifies the original chat. It does not grant access or import history. Text creates a copy of visible messages in the destination. Check the draft before you send it. Your organization’s rules still apply.

## Install and try it

1. Run [Setup for Windows x64](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe). Choose whether to create a desktop shortcut and start MewRelay at sign-in. For the [portable build](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-windows-x64.zip), extract the ZIP and run `MewRelay.exe`. Use one copy at a time.
2. Open the desktop client. Hover over a title under **Pinned**, **Projects** or **Recent**. Scroll inside the bubble, pin it with the top-right button or move it by its header. Pins can stay visible while you use another app. [Dark mode preview](docs/dark-en.png) · [Prompt editor](docs/prompt-en.png)
3. Open **Shelf**, **Quick search**, **Activity** or **Inbox** from **Essentials**. The optional global search shortcut is **Ctrl + Alt + Space**. Search can match titles, replies, fenced code, filenames and favorites. Use the full search for workspace, project and date filters. [Quick search](docs/quick-en.png)

## Send a prompt or answer a question

<p align="center"><img src="docs/answers-en.png" width="400" alt="A sample question with selectable answers, a free text editor and the number of unanswered questions"></p>

Choose **Prompt** or **Answer** in a hover, pinned or kitten preview. The editor opens at the bottom of that same preview. Check the title and hover over the status line for the short ID. Select an option or type your own answer. Use the arrows for multiple questions. Choosing an option only fills the editor.

**Send now** with the green arrow or Ctrl + Enter. Enter adds a line break. To wait until the current turn finishes, choose **Queue next** for a regular prompt. Answers go to the current question. MewRelay never queues an answer automatically.

<p align="center"><img src="docs/prompt-en.png" width="360" alt="A local chat with separate Send now and Queue next controls"></p>

**Standard v1.1.1**　An idle chat can start a new turn. For work already running in the desktop client, keep that chat open in one visible, non-minimized window. MewRelay checks the login, chat ID, title and question before using the matching native controls. If a draft conflicts, the controls are unavailable or Codex only offers Queue, the preview keeps your draft and explains why. Check unconfirmed delivery in the original chat before retrying. Confirm permissions in Codex.

**Optional background edition**　To reply to A while reading B or with Codex minimized, [install the background edition](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v1.2.0-background.1). It updates MewRelay in place. Fully quit Codex, open **Codex (MewRelay)** and look for **Connected**. Standard update checks skip this version. [How to enable or turn it off](docs/background-replies.md#reply-in-the-background)

**Continuing after an account switch** requires a supported Windows Codex package. In **Control center → Privacy & accounts**, enable **Cross-account previews**. Optionally enable **Cross-account sending** to skip repeated confirmation when you press Send. This is off by default and resets when local previews are disabled. Reopen the preview after switching accounts. Codex can use the original history under the current login. Only use conversations you have permission to continue.

## Keep an eye on work in the background

<p align="center"><img src="docs/desktop-en.png" width="660" alt="Activity strip and two original plush kitten companions"></p>

In **Desktop & alerts**, turn on **Desktop status**. Choose a kitten or the compact strip, then switch to another app. This feature starts off.

- Turn on **Show tasks on click** and select the task title to read its current turn, actions and earlier messages. The list uses the same local access as **Activity**, including after an account switch. **Show new tasks** briefly opens the list when a task starts or you switch accounts.
- The count can include active tasks with no readable title. Turn on **Cross-account previews** only for local chats you can use. Automatic details and other-workspace notifications have separate controls.

- Pending input, permissions, pauses, failure and confirmed replies have distinct states. A disappearing spinner alone never signals completion. A recently observed result stays in the list for ten minutes when completion notifications are enabled.
- Open **Files** for the selected turn’s recorded edits. Warnings cover two tasks touching the same known path, three consecutive failures of the same command and a gap in recorded activity. These are signals to review. Long operations can legitimately stay quiet.
- Click ☆ in the preview and enable **Only followed chats** to narrow alerts. **Activity** keeps the full permitted overview. Use **Privacy mode** or quiet hours to reduce interruptions.

[Activity example](docs/tasks-en.png) · [How the 3D kittens were made](art/README.md)

## Control what travels

<p align="center"><img src="docs/shelf-en.png" width="400" alt="Three synthetic chat excerpts in the shelf, one selected for review"></p>

| Choose | What the destination receives |
| --- | --- |
| Auto link | A local deep link with the chat title in compatible editors. Text-only inputs receive a Markdown link. Disable **Show chat titles in links** to drag the raw URL. Cloud or ambiguous sources offer selected text or a local match. |
| Full text, Last turn or Last five turns | Visible local messages in Markdown. Raw tool output and attachments stay behind. |
| Task brief | A local, rule-based handoff using early goals, recent decisions, checks, failed attempts, files and next steps. Review the extracted lines. |
| New messages | Unconfirmed messages or edits since the last confirmed full transfer or delta. Cancelled drops and excerpts never advance the receipt. |
| Changed files | Recorded filenames from the latest turn. |
| Select | One message or several selected passages. Drag into any input accepting Unicode text, including compatible Claude, Gemini or DeepSeek composers. |

The shelf holds up to 40 items in memory for 30 minutes each. Save favorites explicitly for later. MewRelay uses Windows user encryption for favorites, follow settings and delivery records. If a drop cannot be verified, check the destination before confirming delivery on the shelf. Review marks potential personal data and masks recognized secrets. Token counts and length presets are approximate.

**Cloud chat without local history** — drag selected text into the shelf, or select it in the original window and click the [selected-text panel](docs/auto-share-en.png) if the client exposes it. Unloaded chat history is unavailable. For an existing shared URL, drag it in directly. **Link · 60s** is a manual fallback. Check the audience in the original Share dialog before copying. A personal share link may expose the snapshot to anyone who gets it. [Sharing guide](https://help.openai.com/en/articles/7925741-sharing-conversations-and-scheduled-tasks-in-chatgpt)

## Upgrading from ChatRelay

The repository and downloads have new names. ChatRelay 0.x and 1.0.0 may miss the new release in the old updater.

1. Finish active transfers and turns started in ChatRelay. Save drafts or favorites you want to keep. Quit ChatRelay from the tray.
2. Run [MewRelay-Setup-x64.exe](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe) under the same Windows account. Leave the old installation in place. Setup recognizes the standard per-user installation and migrates its shortcuts. Existing settings and encrypted favorites stay in the same profile.
3. For a portable copy, extract the new ZIP and point your shortcuts to `MewRelay.exe`. Click the tray icon and check **General → Check for updates**.

## Updates and limits

- Use **Check for updates**. The installed build offers a verified download, then asks before closing MewRelay and upgrading. Portable users get the release page. Public builds are unsigned. [Checksums](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/SHA256SUMS.txt)
- Requires Windows x64, .NET Framework 4.8 and compatible desktop data. The default path uses accessibility, local records and a cropped OCR fallback. Legacy import may move the pointer. Paste compatibility uses the clipboard. Optional live views show only already-open windows.
- Local records can lag. Verify important results in Codex. Screenshots use fictional examples. The MIT license covers this project, including the original kitten assets.

[Compatibility and troubleshooting](docs/compatibility.md) · [Privacy and security](SECURITY.md) · [Build and contribute](CONTRIBUTING.md) · [MIT](LICENSE) · [Windows checks](https://github.com/Chriscamellia/MewRelay-for-Codex/actions/workflows/windows.yml)
