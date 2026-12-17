# Compatibility and troubleshooting · 兼容性与排障

[English home](../README.md) · [中文首页](../README.zh-CN.md)

## Check the local environment · 检查本机环境

Right-click the tray icon and choose **Compatibility check**. The report lists the app version, thread index, history, active account scope and Windows OCR availability. It omits profile paths, conversation titles, identifiers and messages. A readable database does not guarantee that the client exposes every title or operation.

右键托盘图标，选择「兼容性检查」。结果包含程序版本、聊天目录、会话记录、账号范围和 OCR 的可用状态，不含路径、聊天标题、账号标识和消息。数据库可读时，仍有可能遇到客户端没有提供的标题或操作。

| Symptom · 现象 | What to try · 处理方式 |
| --- | --- |
| No panel at startup · 启动时没窗口 | Check the tray. The panel wakes when you drag a title to the right in the supported desktop client. 看蓝绿色双箭头托盘图标。向右拖动左侧聊天标题时才显示接收区。 |
| One long title fails · 某个长标题没反应 | Keep the row visible, move off the menu dots and pause over the title. Try widening the sidebar if the visible prefix is ambiguous. 移开菜单，停在标题文字上。若多个标题前半段相同，可加宽侧栏。 |
| Duplicate names · 多个聊天同名 | The preview uses the most recent matching turn with real text. Check the date and content. For a handoff, drag the intended row and inspect the draft. 核对时间和内容。拖动时选定原来的那一行，分享前检查正文。 |
| Missing history after switching accounts · 切换账号后看不到记录 | The normal view checks the current account and workspace. Only enable other-account previews on a trusted PC for history you may access. 默认只看当前账号和工作区。仅在可信电脑上，为有权查看的记录开启跨账号预览。 |
| Link will not open · 链接打不开 | Check the target account’s access. For authorized text sharing, export Markdown from the source instead. 检查目标账号权限。允许分享正文时，从原账号重新拖入 MD。 |
| No progress or only completed steps · 进度不连续 | Records are local and can arrive late. Reopen the original chat for the authoritative status. 部分操作结束后才写入，完整状态以原聊天为准。 |
| Copy menu missing · 找不到复制菜单 | Check that the client actually offers Copy and a deep-link or Markdown action. Match the Windows OCR language to the client. Menus in other languages may not be recognized. 确认原生菜单有对应选项，安装匹配的 OCR 语言包。 |
| Drop cancelled · 拖出被取消 | Hold still while the native menu opens. Drop on the editable composer in the lower part of the same foreground window. Use View to toggle paste mode. 菜单打开时保持鼠标不动。在目标窗口下方可输入文字的位置松开，点预览可切换兼容拖出。 |

## How the preview finds the right chat · 定位原理

1. Identify the foreground packaged desktop process. Read the accessible name of the wide chat button in the row under the pointer. If the provider returns a whole group, hit-test its children by bounds. The helper does not click to inspect the row.
2. If accessibility data is unavailable, use a narrow screen crop, Windows OCR and local title masks. A clipped prefix must identify a sufficiently distinct candidate. The fallback can miss a row.
3. Resolve the title against the local index. Unnamed threads can use the client’s abbreviated first-message label. A title is not a guaranteed unique identifier. The latest matching conversation is a convenience rule.
4. Load eight turns at a time. Refresh active history at roughly 420 ms intervals while visible. A bounded tail of the matching local session can identify a public tool request before the matching history entry is complete. A return record or an expired hint clears that live label. Command descriptions are best-effort classifications.
5. Keep the current turn and relative scroll position when activity changes. On an account change, stop showing a preview from the prior scope.

程序先读鼠标所在行的按钮标题。系统只返回整组时，按行边界定位。读不到时，才尝试局部 OCR 和本机字形匹配。无独立标题时会比对首条消息的短标题。标题无法保证唯一，因此同名时需要核对日期。每次读取八轮，运行中约每 420 毫秒检查一次；事件写入晚时不会凭空补进度。滚动查看旧消息时保留阅读位置。

## Release boundaries · 版本边界

- The reference environment is Windows x64 with the packaged OpenAI.Codex app and local SQLite history. UI strings are English and Simplified Chinese. Menu OCR understands selected English and Chinese labels. Other builds, DPI settings and language packs require real-device verification.
- Local data is resolved from an absolute local `CODEX_HOME` or the current Windows user’s `.codex` directory. A different database version may still be incompatible. Do not rename, edit or upload client databases to address a missing preview.
- Uninstall via Windows Settings → Apps → ChatRelay after quitting the tray app. Preferences remain under `HKEY_CURRENT_USER\Software\ChatRelay`. Portable users can quit and remove the extracted files. ChatRelay does not manage the client’s chat files.

验证环境为 Windows x64 和带本机 SQLite 历史的商店版桌面客户端。其他客户端版本、缩放比例和语言包还需实机验证。支持本地绝对路径 `CODEX_HOME`，默认使用当前 Windows 用户的 `.codex`。遇到兼容性问题请保留原数据库，不要改名、修改或上传。卸载前退出托盘程序，再到 Windows 设置的应用列表卸载。个人选项保留在当前用户的 ChatRelay 注册表项中。
