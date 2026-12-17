<p align="center"><img src="docs/brand/chatrelay.png" width="112" alt="ChatRelay"></p>
<h1 align="center">ChatRelay for Codex</h1>
<p align="center">See what Codex is working on. Move a chat between accounts with two drags.</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-en.svg" alt="Download the Windows x64 installer"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-en.svg" alt="Download the portable ZIP"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><img height="36" src="docs/brand/latest-en.svg" alt="Release notes and checksums"></a>
</p>
<p align="center"><strong>English</strong> · <a href="README.zh-CN.md">简体中文</a> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><img src="docs/preview-en.png" width="760" alt="Hovering over Search results shows the file being edited, recent activity and previous chat turns"></p>

The bubble uses the app’s renderer. The sidebar and conversation are examples. [See dark mode](docs/dark-en.png).

## About ChatRelay

ChatRelay is a Windows companion for the Codex desktop app. It reads local conversations and shows a preview beside the title you hover over.

- **Follow a task** while you keep typing in another chat. See the current file, the last three recorded steps and requests for input when available.
- **Read earlier turns** with the wheel inside the bubble. The chat list stays where you left it.
- **Switch accounts on the same PC** with a Markdown draft. Choose a deep link when the destination already has access to the original.

The tray menu and installer support English and Simplified Chinese. The language links above lead to the guides. [Check compatibility](docs/compatibility.md) · [Contribute](CONTRIBUTING.md)

## Quick start

1. Run **ChatRelay-Setup-x64.exe**. Leave **Start ChatRelay and open ChatGPT / Codex** selected. The app sits in the Windows notification area.
2. Hover over a title in **Pinned**, **Projects** or **Recent**. Move into the bubble to scroll independently. Use **Previous**, **Next** or **Latest** to move between turns.
3. While a task runs, the header shows the current operation when available. The last three recorded steps show filenames, times and failures. If the client only reports completion, ChatRelay labels it **Done**.

The installer works per user. You can opt out of starting at sign-in. For portable use, unzip the archive and run `ChatRelay.exe`. Use one copy at a time. The community build is unsigned. Check the [SHA-256 file](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/SHA256SUMS.txt) or build from source.

## Moving a chat across accounts

<img src="docs/handoff-en.png" width="350" alt="The transfer panel offers Deep link and MD text. Drop on MD text to carry the conversation itself.">

| What the destination needs | Choose | What gets transferred |
| --- | --- | --- |
| A shortcut back to a conversation | **Link** | A native deep link. The destination still needs permission to open it. |
| Text it can read with a different account | **MD** | The client’s Markdown export. You can edit it before dropping. Original attachments stay behind. |

**First drag** — Drag your source title right and drop on the desired format. Keep your pointer still while the helper uses the native Copy menu. Wait until the panel confirms receipt.

**Second drag** — Switch accounts in the same Windows session. Keep ChatRelay running. Drag the small panel to the destination composer. Review the draft and send it yourself. Press `Esc` to cancel a drag.

The pending item lives in memory. Beginning another import clears the first item. **View** lets you inspect a link, remove private text from Markdown or change paste compatibility. Clipboard history and sync may retain content. Only transfer material you’re allowed to share.

### Separate controls for separate tasks

Right-click the blue-green arrows in the tray to choose English or Simplified Chinese, follow the system theme, or enable any of these optional features.

| Option | What happens |
| --- | --- |
| **Include other accounts on this PC** | A deliberate hover can preview matching history already stored locally. This is independent of Markdown transfer. |
| **Attention alerts** | Show questions and requests for approval or input control. You always respond in the original chat. |
| **Live view for open chat windows** | Show a read-only view of an already open, verifiable window. Other chats keep their history bubble. |

All three options are off on a fresh install. Hover preview is on. If a title is missing, try **Compatibility check**. For repeated names the newest matching conversation is used. [Troubleshooting and limitations](docs/compatibility.md) · [Privacy](SECURITY.md)

## System requirements

- Windows x64 with .NET Framework 4.8, Windows UI Automation, Windows SQLite and the appropriate Windows OCR language pack for menu recognition.
- The packaged Windows Codex desktop client, including builds labelled ChatGPT that use the OpenAI.Codex package and local Codex history. Web browsers, mobile clients and cloud-only conversations are outside this release.
- ChatRelay is an independent companion. It reads local records in read-only mode and draws its own window. It does not patch the client, change account permissions or send messages. Client updates can change the controls or data format.

## Build and test

In Windows PowerShell or PowerShell 7, run these commands from the repository root.

```powershell
.\scripts\Build.ps1 -Test
.\build\ChatRelay.exe
```

The build uses the Windows .NET Framework compiler. The test runner creates an isolated fixture with invented chats. For release packaging, see [CONTRIBUTING.md](CONTRIBUTING.md).

[MIT license](LICENSE) · Community project, unaffiliated with OpenAI.
