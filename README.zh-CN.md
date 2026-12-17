<p align="center"><img src="docs/brand/chatrelay.png" width="112" alt="ChatRelay"></p>
<h1 align="center">ChatRelay for Codex</h1>
<p align="center"><strong>聊天中转窗</strong> · 悬停看进度，两次拖动跨账号传正文</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-zh.svg" alt="下载 Windows x64 安装程序"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-zh.svg" alt="下载免安装 ZIP"></a>
  <a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><img height="36" src="docs/brand/latest-zh.svg" alt="版本说明和校验文件"></a>
</p>
<p align="center"><a href="README.md">English</a> · <strong>简体中文</strong> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/ChatRelay/releases/latest"><strong>已升级到 v0.4.0</strong></a> · 后台拖动 · 任务中心 · 跨账号搜索 · <a href="CHANGELOG.md">更新记录</a></p>

<p align="center"><img src="docs/preview-zh.png" width="760" alt="悬停聊天时查看正在修改的文件和最近操作"></p>

ChatRelay 是 Windows 版 Codex 桌面客户端的独立托盘助手。在当前聊天继续打字时，也能看另一个任务改到了哪个文件。想换账号继续工作，两次拖动就能把选定内容带进新草稿。

## 第一次使用

1. 安装 [Windows x64 版](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-Setup-x64.exe)，按需勾选桌面快捷方式和登录后待命。也可以解压 [免安装版](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/ChatRelay-windows-x64.zip) 运行 `ChatRelay.exe`。同一时间运行一份。
2. 在支持本机记录的 Codex 桌面窗口里，悬停「置顶」「项目」或「最近」里的聊天标题。移进气泡用滚轮看之前的轮次，侧栏保持原位。用右上角的固定按钮留下气泡，拖动顶部移动，拖右下角调整大小。
3. 从系统托盘右键点击蓝绿色双箭头，打开任务中心、消息中心或搜索。外观能跟随系统，也能单独选浅色或[深色](docs/dark-zh.png)。

从旧版升级时，先处理好中转条里的内容，再从托盘退出旧版，运行新版安装程序。现有聊天与客户端登录保持原样。公开构建未签名，可核对 [SHA-256](https://github.com/Chriscamellia/ChatRelay/releases/latest/download/SHA256SUMS.txt)。

## 跨账号接着聊

<img src="docs/handoff-zh.png" width="350" alt="上排可选深度链接或 Markdown，下排可选一轮、五轮、待办和文件">

**第一拖**　从左侧按住来源聊天标题向右拖，松在需要的区域。**松手就能移动鼠标**，程序在后台准备内容。若无法确认唯一来源，点中转窗，按工作区、日期和编号选择。分享前点「预览」检查正文。

**第二拖**　看到中转条显示来源标题后，保持 ChatRelay 运行。在同一台电脑、同一 Windows 用户下切换到目标账号，把中转条的正文区域拖进输入框。确认草稿后自己发送。

| 目标 | 松手的位置 | 传过去的内容 |
| --- | --- | --- |
| 回到原聊天 | 深度链接 | 指向原聊天的链接，仍需原账号或工作区的访问权限 |
| 换账号继续完整讨论 | MD 正文 | 本机记录里可读取的用户和助手文本，按轮次整理 |
| 只补最近的上下文 | 一轮 / 五轮 | 最新一轮或最多五轮有可见文本的消息 |
| 继续做当前任务 | 待办 | 当前请求、最近回复、状态、待答问题、未勾选事项和有记录的改动 |
| 了解代码改动 | 文件 | 最新轮次已完成的文件变更名称，文件本身留在本机 |

每次只保留一份待传内容。无法确认写入时，先检查输入框，缺少内容再拖一次。开始中转另一条聊天、清空或退出会移除上一份内容。跨账号传正文前请确认自己有权分享，检查隐私和敏感信息。原附件、工具输出和登录信息不会作为独立附件移交。

## 接收云端分享链接

右键托盘图标，选择 **接收云端分享链接**。可以把已有的 ChatGPT 官方分享链接拖进小窗。若原生界面只有「复制链接」按钮，点小窗底部的 **接收 ChatGPT 新复制的分享链接 · 60 秒**，再去 ChatGPT 桌面客户端的「分享」里确认受众、复制链接。收到后切换账号，把中转条拖进目标输入框。

<img src="docs/share-zh.png" width="350" alt="云端分享链接接收窗和手动开启的 60 秒接收按钮">

- 计时接收默认关闭。只处理开启之后前台 ChatGPT 桌面客户端新复制的官方分享链接。首次成功、取消、关闭或超时后停止。浏览器里的已有链接请直接拖入。
- 只识别受支持的 `https://chatgpt.com/share/…` 格式。普通 `/c/` 私人聊天地址无法当作分享链接。程序不会创建、公开、抓取或撤销分享，也不会替你更改权限。
- 个人账号的公开链接可由拿到链接的人查看，之后的新消息不会自动加入快照。Business 链接只对同一工作区有资格的成员开放，能否打开个人分享还取决于工作区设置。请先核对分享预览。[OpenAI 分享说明](https://help.openai.com/en/articles/7925741-sharing-conversations-and-scheduled-tasks-in-chatgpt)

## 同时看多个任务

<p align="center"><img src="docs/tasks-zh.png" width="640" alt="任务中心同时列出一个待答问题、两个运行任务和一个已完成的任务"></p>

- **任务中心** 按状态查看问题、文件操作和运行时长。双击打开原聊天，也能固定多个气泡并排查看。
- **消息中心** 汇总等待回复和授权的请求。开启「待处理消息提醒」后可接收气泡提示，任务结束和失败提醒可单独调节。点「免打扰与运行状态」设置静默时间。程序不会代替你批准、操作或发送。
- **搜索** 支持标题、正文、代码和文件名，能按工作区、项目和日期筛选。选定范围后，直接拖出搜索结果或点「放入中转窗」。
- **跨账号预览** 默认关闭。只在可信的电脑上为有权访问的记录开启「悬停时预览其他账号的本机聊天」。跨工作区的主动提醒还需另开「其他工作区也提醒」。屏幕共享时可启用隐私模式。

## 工作方式和边界

默认接收先读侧栏的辅助功能信息，再核对本机聊天记录。标题不完整时可能使用局部 OCR。默认拖出使用 Windows 原生拖放。「中转选项」里的旧版菜单接收或兼容拖出会暂用剪贴板，旧版菜单接收还会移动指针。云端链接的 60 秒接收只读新复制的链接。

本机记录有时写入较晚。可选的自动实景仅用于已经打开的匹配窗口。实验性的 App Server 观察功能只连接手动指定的本机端口，事件可见性取决于对应服务。完整进度和授权以原聊天为准。

需要 Windows x64、.NET Framework 4.8 和能提供兼容本机记录的桌面客户端。应用和安装器支持简体中文、繁體中文、English、日本語、한국어。上图使用程序界面和模拟聊天。独立社区项目，采用 [MIT](LICENSE) 许可证。

[兼容性与故障排查](docs/compatibility.md) · [隐私说明](SECURITY.md) · [从源码构建](CONTRIBUTING.md) · [Windows 自动检查](https://github.com/Chriscamellia/ChatRelay/actions/workflows/windows.yml)
