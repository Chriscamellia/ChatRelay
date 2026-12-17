<p align="center"><img src="docs/brand/chatrelay.png" width="112" alt="ChatRelay"></p>
<h1 align="center">ChatRelay for Codex</h1>
<p align="center"><strong>聊天中转窗</strong> · 悬停看进度，两次拖动跨账号传正文</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-zh.svg" alt="下载 Windows x64 安装程序"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-zh.svg" alt="下载免安装 ZIP"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><img height="36" src="docs/brand/latest-zh.svg" alt="版本说明和校验文件"></a>
</p>
<p align="center"><a href="README.md">English</a> · <strong>简体中文</strong> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><img src="docs/preview-zh.png" width="760" alt="悬停在优化搜索页面上，气泡里显示正在改的文件、最近操作和历史聊天轮次"></p>

图中的气泡由程序实际绘制。侧栏和对话均为演示数据。[查看深色效果](docs/dark-zh.png)

## 关于 ChatRelay

ChatRelay 是贴在 Windows 版 Codex 旁边的独立小工具。鼠标停在左侧的聊天标题上，就能看到本机保存的对话。

- **查看任务进度**。留在当前聊天里，查看其他任务正在改的文件、最近三步操作和待回复的问题。进度以客户端提供的记录为准。
- **翻看历史对话**。鼠标移进气泡，用滚轮向上翻，左侧聊天列表停在原位。
- **在同一台电脑上跨账号接着聊**。用 Markdown 带走正文。目标账号有权限打开原聊天时，也可以只传深度链接。

上面的语言入口通向各语种使用指南。程序和安装包支持简体中文与英语。[兼容性与排障](docs/compatibility.md) · [参与开发](CONTRIBUTING.md)

## 快速开始

1. 运行 **ChatRelay-Setup-x64.exe**。安装完成时保留「启动 ChatRelay 并打开 ChatGPT 或 Codex」的勾选。蓝绿色双箭头图标会出现在系统托盘。
2. 悬停在「置顶」「项目」或「最近」的聊天标题上。把鼠标移进气泡，滚轮只翻气泡里的记录。也能点「上一轮」「下一轮」「回到最新」。
3. 任务进行中，标题下面会显示当前动作。下方保留最近三步、文件名、时间和失败状态。客户端只在完成后提供的操作，会显示为「最近完成」。

安装只影响当前 Windows 用户，可以取消登录后自动待命。免安装版解压后运行 `ChatRelay.exe` 即可。两种方式选一种。当前版本未做代码签名，可以核对 [SHA-256 校验文件](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/SHA256SUMS.txt) 或自行编译。

## 跨账号怎么传

<img src="docs/handoff-zh.png" width="350" alt="中转窗显示深度链接和 MD 正文两个区域，切换账号继续分析时选 MD 正文">

| 你想做什么 | 选哪种 | 对方能得到什么 |
| --- | --- | --- |
| 留一个回到原聊天的入口 | **链接** | 客户端的深度链接。目标账号仍需原聊天的访问权限。 |
| 切到另一个账号，让它读到原文继续分析 | **MD 正文** | 客户端导出的 Markdown，可在中转窗里删改。原附件不随正文传递。 |

**第一次拖动**　从账号 A 的左侧把聊天标题向右拖。要传正文就松在「MD 正文」上。松手后稍等片刻，程序会短暂操作原生复制菜单和剪贴板。看到接收成功后再切换账号。

**第二次拖动**　在同一台电脑、同一 Windows 登录会话中切到账号 B，保持中转窗运行。把右上角短条拖进目标聊天输入框。核对后自己发送。拖动时按 `Esc` 可以取消。

接收的内容暂存在内存中。开始拖入下一条时，上一条失效。点「预览」能检查链接、删减正文或切换兼容拖出。系统剪贴板历史或同步可能保留内容，请只传递你有权分享的资料。

### 三个可以单独开启的选项

右键托盘蓝绿色双箭头，可选语言和气泡外观。新安装默认开启悬停预览，以下三项默认关闭。

| 托盘选项 | 开启后 |
| --- | --- |
| 悬停时预览其他账号的本机聊天 | 主动悬停时可显示已经保存在本机的对应记录。跨账号传 MD 不需要打开这项。 |
| 待处理消息提醒 | 提醒你回复问题、确认权限或键鼠请求。确认仍在原聊天完成。 |
| 自动实景 | 只显示已经打开且能确认归属的独立聊天窗口，其他聊天继续显示记录气泡。 |

同名聊天默认显示有实际消息的最新一轮。遇到个别聊天没有气泡，先试托盘的「兼容性检查」。[查看排障方式](docs/compatibility.md) · [隐私说明](SECURITY.md)

## 支持范围

- Windows x64、.NET Framework 4.8、Windows UI 自动化和系统 SQLite。拖入时的菜单识别需要对应的 Windows OCR 语言包。
- 面向使用本机 Codex 历史的 Windows 商店版 Codex 桌面客户端，也包括应用包为 OpenAI.Codex、界面名为 ChatGPT 的版本。不支持网页版、手机端或只有云端记录的聊天。
- 这是独立的贴窗工具，仅读取本机记录，不改客户端和聊天数据库，不改变账号权限，也不替你发送消息。客户端更新可能改变菜单、控件或存储格式。

## 从源码运行

在项目根目录打开 Windows PowerShell 或 PowerShell 7，运行以下命令。

```powershell
.\scripts\Build.ps1 -Test
.\build\ChatRelay.exe
```

构建使用 Windows 自带的 .NET Framework 编译器。测试只使用隔离的虚构数据。[打包和参与开发](CONTRIBUTING.md)

[MIT 许可证](LICENSE) · 社区独立项目，与 OpenAI 无官方关联。
