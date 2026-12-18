# Contributing · 参与开发

[Project guide](README.md) · [中文说明](README.zh-CN.md) · [Privacy](SECURITY.md)

### Build locally

Use a Windows x64 desktop with .NET Framework 4.8, Windows SDK metadata supplied by the operating system and Windows PowerShell 5.1 or PowerShell 7. The application has no NuGet restore step.

```powershell
.\scripts\Build.ps1 -Test
.\scripts\Build.ps1 -Test -Preview
.\scripts\Package.ps1 -PortableOnly
```

The first command builds `build\MewRelay.exe` and runs isolated checks. The second also regenerates the English and Chinese preview images using synthetic conversations. The third verifies each entry in the portable ZIP. To create the per-user installer, use [NSIS 3](https://nsis.sourceforge.io/Download) with Unicode support.

```powershell
.\scripts\Package.ps1 -MakeNsis (Get-Command makensis.exe).Source
.\scripts\Test-Installer.ps1 -MakeNsis (Get-Command makensis.exe).Source
```

This optional branch uses NSIS 3.13. Publish only the installer and SHA256SUMS.txt as a prerelease. Keep the standard release as latest. The ZIP is for local testing and the checksums cover the installer and its installed executable. The launch entry only affects the process tree started from Codex (MewRelay).

The [Windows workflow](.github/workflows/windows.yml) pins the build actions and NSIS archive, compiles on Windows Server, runs the synthetic tests, then checks a sandboxed install, upgrade, shortcut and uninstall. It uploads build artifacts for review. A push does not publish a release. Setup tests include migration of a synthetic ChatRelay profile and preserve unrelated shortcuts. Keep the legacy settings key and DPAPI purpose stable to avoid orphaning user data.

Additional Windows checks are optional. Run `build\MewRelay.Tests.exe --menus` with English and Chinese OCR support. This tests generated menus at four scales and reports unrecognized and incorrect rows separately. On a dedicated hidden desktop, run the test executable with `--desktop-lab launch` for first open, shortcut delivery, Windows visibility, tray actions and window recovery. Use `--desktop-lab light` and `--desktop-lab dark` for the remaining forms and simulated drag handlers. All three use an isolated profile and a separate wake event. Test builds omit the clipboard listener's system access. Synthetic sequences exercise stale values, foreign owners, lock retries, expiry, title collisions and account switches. No test should create a live share link. For an optional online check, run `build\MewRelay.Tests.exe --check-update`. It executes the app's release lookup without showing a dialog or opening a browser. Keep the .NET Framework 4.8 target attribute in the assembly so HTTPS uses Windows TLS defaults. Use `--loopback PORT` only against a disposable compatible App Server you control.

For a signed build provide `-SigningThumbprint` and optionally `-SignTool` to Package.ps1. Use a valid signing identity with a private key in the current user's certificate store and a signed Windows SDK tool. Signing includes a timestamp request. Never commit keys or signing credentials.

### Code map

| Area | Files |
| --- | --- |
| Background transfer and compatibility | `src/Relay.cs`, `src/RelayTransfers.cs`, `src/ThreadDrop.cs`, `src/MenuScan.cs` |
| Matching and local search | `src/Transcript.cs`, `src/QuickFind.cs` |
| Multi-item shelf and delivery | `src/RelayDraft.cs`, `src/Shelf.cs`, `src/Library.cs`, `src/Review.cs`, `src/RelayShelf.cs`, `src/ShelfWindow.cs` |
| Explicit Codex input | `src/TipActions.cs`, `src/InlineReply.cs`, `src/InlineComposer.cs`, `src/DispatchReceipt.cs`, `src/Questions.cs`, `src/PromptDispatch.cs`, `src/CodexPipe.cs` |
| Optional background replies | `src/LinkedCodex.cs`, `src/DesktopSession.cs`, `src/DesktopChannel.cs`, `src/DesktopDeliveryService.cs`, `src/DesktopQuestions.cs`, `tests/LinkedCases.cs` |
| Turn state, files and activity signals | `src/TurnEvidence.cs`, `src/Trace.cs`, `tests/TurnCases.cs` |
| Release checks and upgrades | `src/ReleaseCheck.cs`, `src/Upgrade.cs`, `tests/UpdateCases.cs`, `scripts/Test-Installer.ps1` |
| Control center and shortcuts | `src/ControlCenter.cs`, `src/Features.cs`, `src/Commands.cs`, `src/SystemCommands.cs`, `src/TrayControls.cs`, `tests/ControlChecks.cs` |
| Opt-in desktop status | `src/DeviceActivity.cs`, `src/DeskCompanion.cs`, `src/DeskStatus.cs`, `src/DeskWindow.cs`, `src/DeskArt.cs` |
| Original kitten models and renders | [Art notes](art/README.md), `art/kitten.py`, `src/kitten` |
| Sidebar identification and private text selection | `src/SidebarRouting.cs`, `src/AutoLink.cs`, `tests/AutoLinkCases.cs` |
| Existing share URL receiver | `src/SharedLinks.cs`, `src/ShareCapture.cs` |
| Activity, Inbox and pins | `src/Hub.cs`, `src/Watch.cs`, `src/TrayHub.cs`, `src/Pins.cs` |
| Diagnostics and optional observer | `src/Diagnostics.cs`, `src/ServerPulse.cs` |
| Five interface languages | `src/Locale.cs`, `src/ClientFiles.cs` |
| Application, tray and preview icons | `src/Brand.cs`, `src/chat.ico`, `docs/brand/mewrelay.png` |
| Sidebar hit testing and refresh | `src/TitleReader.cs`, `src/TipService.cs` |
| Read-only store selection and matching | `src/ClientFiles.cs`, `src/TipData.cs` |
| Turn pagination and activity | `src/Mini.cs`, `src/Activity.cs` |
| Bubble rendering and optional live view | `src/Bubble.cs`, `src/Scene.cs` |
| Isolated fixtures and visual examples | `tests/Profile.cs`, `tests/Suite.cs`, `tests/Demo.cs` |

### Before submitting changes

- Run the checks on Windows. Test data is created beneath a unique temporary directory. A test build refuses to use a real profile as its default.
- Reproduce title bugs with short, long, clipped and repeated **invented** names. Check rows in Pinned, Projects and Recent. Confirm that the app does not select or scroll a chat during hover.
- Check all five interface languages and both themes. For changes to input handling, verify cancellation, a changed clipboard and multiple chats on the shelf and a failed drag that must not advance a receipt. Automated tests must use synthetic profiles, with no live submission or privileged approvals. Run the desktop lab only in a dedicated isolated desktop. Review test screenshots for fictional content before adding them to the guide.
- When changing the icon, keep its transparent corners. Include 16, 20, 24, 32, 40, 48, 64, 128 and 256 px frames. The first three use brighter arrows to stay legible at tray size.
- Review `git diff --cached` for private data. Do not commit local captures, profiles, logs or build outputs. State which versions and real-device scenarios you actually verified.

### 中文

在 Windows x64 上运行上述命令即可构建、测试、生成虚构演示图和打包。安装程序额外依赖 NSIS 3。测试入口使用隔离的临时数据。不要提交本机聊天、数据库、会话日志、截图和编译输出。改动识别逻辑时请覆盖置顶、项目、最近、长标题及重名。改动拖放时请验证取消和连续拖入两条聊天。提交时写明实际验证环境与尚未覆盖的情况。
