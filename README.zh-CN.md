<p align="center"><img src="docs/brand/mewrelay.png" width="112" alt="MewRelay"></p>
<h1 align="center">MewRelay for Codex</h1>
<p align="center"><strong>喵传</strong> · 悬停看进度，两次拖动跨账号传正文</p>
<p align="center">
  <a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe"><img height="36" src="docs/brand/setup-zh.svg" alt="下载 Windows x64 安装程序"></a>
  <a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-windows-x64.zip"><img height="36" src="docs/brand/portable-zh.svg" alt="下载免安装 ZIP"></a>
  <a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest"><img height="36" src="docs/brand/latest-zh.svg" alt="版本说明和校验文件"></a>
</p>
<p align="center"><a href="README.md">English</a> · <strong>简体中文</strong> · <a href="docs/i18n/zh-TW.md">繁體中文</a> · <a href="docs/i18n/ja.md">日本語</a> · <a href="docs/i18n/ru.md">Русский</a> · <a href="docs/i18n/id.md">Bahasa Indonesia</a> · <a href="docs/i18n/de.md">Deutsch</a> · <a href="docs/i18n/fr.md">Français</a> · <a href="docs/i18n/ko.md">한국어</a> · <a href="docs/i18n/ar.md">العربية</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest"><strong>普通版 v1.1.1</strong></a> · <a href="#从-chatrelay-升级">旧版升级办法</a> · 桌面小猫 · 气泡内直接回复 · <a href="CHANGELOG.md">更新记录</a></p>

<p align="center"><a href="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/download/v1.2.0-background.1/MewRelay-Background-Setup-x64.exe"><strong>可选下载 · 后台回复版</strong></a> · 最小化或切到其他聊天也能发送 · <a href="docs/background-replies.md#用气泡在后台回复">安装与隐私</a></p>

<p align="center"><img src="docs/preview-zh.png" width="740" alt="悬停聊天预览，查看本轮操作、文件和历史消息"></p>

**换账号，工作不断档。** MewRelay 是适用于 Windows 的独立小工具，贴在 Codex 和 ChatGPT 桌面窗口旁。你可以一边写当前对话，一边看其他任务、回复问题，或把几条聊天的正文一起带到新账号。

## 单击打开管理台，右键用快捷项

<p align="center"><img src="docs/control-zh.png" width="760" alt="功能管理台，包含搜索、任务中心、常用开关和托盘快捷项"></p>

单击托盘蓝绿图标，或打开桌面快捷方式。按 **Ctrl + F** 搜「换号」「小猫」「免打扰」就能找到对应开关，灰色功能会提示先开哪一项。右键托盘可用最多 6 个常用项，在「托盘快捷项」里替换、排序。隐私模式和退出入口始终保留。

## 跨账号引用，先拖还是先换号都可以

**同一 Windows 用户下，只要本机还保留着可读的聊天记录，并且你有权使用，就能把正文带到其他账号。** 不需要创建公开分享链接。

| 你的习惯 | 怎么操作 |
| --- | --- |
| **先拖，再换账号** | 在 A 账号把左侧聊天拖进 **MD**，或从预览挑几条消息。核对标题，保持 MewRelay 运行。切到 B 账号，从中转条或暂存架拖进目标聊天的输入框。 |
| **先换账号，再拖** | 在 B 账号打开「隐私与账号 → 跨账号预览」。从「快速搜索」或「搜索本机聊天」找到旧聊天，核对工作区和标题，直接拖正文或先放到暂存架。如果侧栏还能看见旧聊天，也可直接拖它。 |
| **多个聊天一起带走** | 连续拖入 A、B、C。在「暂存架」按住 Ctrl 多选，点 ↑ ↓ 排序，一次拖出。也可以在右侧或下方的正文区只选需要的几句话。 |

想让目标 AI 读到内容，选**正文或片段**。深度链接只定位原聊天，换号后能否打开仍取决于原有权限。拖出只填入草稿，请核对内容再发送。工作区有分享限制时，请遵守所属组织的规定。

## 安装后第一次用

1. 运行 [Windows x64 安装程序](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe)。可选桌面快捷方式和登录时启动。使用[免安装版](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-windows-x64.zip)时，解压后运行 `MewRelay.exe`。同一时间只开一个版本。
2. 在客户端的「置顶」「项目」「最近」里悬停聊天标题，把鼠标移入气泡，用滚轮上下看历史。点右上角固定后，可以拖动标题栏、调整大小，切到其他软件也能看进度。[深色示例](docs/dark-zh.png) · [气泡内输入示例](docs/prompt-zh.png)
3. 在「常用功能」打开「暂存架」「快速搜索」「任务中心」或「消息中心」。可在「通用设置」启用 **Ctrl + Alt + 空格**，查聊天、历史回答、代码块、文件名和收藏。需要按工作区、项目和日期筛选时用「搜索本机聊天」。[快速搜索示例](docs/quick-zh.png)

## 在气泡里发送提示词和回答问题

<p align="center"><img src="docs/answers-zh.png" width="400" alt="预览里的待答问题，可选择选项、翻题和手动输入"></p>

在悬停、固定预览或小猫任务预览里点「写提示词」或「回答问题」。输入框在气泡底部展开，上方保留原对话。核对标题，悬停状态文字可看聊天编号末尾。点圆角选项，或者自己输入。多题用左右箭头切换，选项只填到编辑框，答完再统一提交。

**普通提示词可以直接发送，也可以排队。** 点绿色箭头或按 Ctrl + Enter 直接发，单按 Enter 换行。希望等这一轮结束再处理时，点「排到下轮」。点选项只填入答案，确认后点箭头提交。回答问题不会自动排到下一轮。

<p align="center"><img src="docs/prompt-zh.png" width="360" alt="跨账号发送气泡，绿色箭头直接发送，另有排到下轮按钮"></p>

**普通版 v1.1.1**　空闲聊天可开始新一轮。对于 Codex 桌面端正在处理的聊天，请让对应页面在一个未最小化的窗口里打开。喵传会核对账号、聊天编号、标题和当前问题，再操作原窗口的发送控件。遇到草稿冲突、控件不可用或只有排队按钮时，气泡会保留内容并说明原因。收到「未确认」提示时请先检查原聊天，喵传不会自动重发。权限、键鼠控制等请求仍在原客户端处理。

**可选后台回复版**　要在查看 B 时直接回复 A，或把 Codex 最小化后继续答题，可以[单独安装后台版](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v1.2.0-background.1)。它会更新喵传。完全退出 Codex 后，打开 **Codex (MewRelay)**，看到「已连接」即可使用。普通版更新检查会跳过此版本。[启动与停用方法](docs/background-replies.md#用气泡在后台回复)

**换号后继续本机聊天**　打开「功能管理台 → 隐私与账号」，开启「跨账号预览」。需要经常从气泡回复时，再开启「跨账号直接发送」，以后点发送即可，无需每条确认。此项默认关闭，关闭跨账号预览时也会关闭。换号后重新打开气泡，发送使用当前登录，Codex 可能将原聊天历史用于模型请求。只继续你有权使用的记录。

## 切到其他软件，小猫帮你看进度

<p align="center"><img src="docs/desktop-zh.png" width="660" alt="杏桃绒帽、奶油花猫与极简状态条"></p>

在「小猫与提醒」开启「桌面提醒」，选择杏桃绒帽、奶油花猫或极简状态条，切到其他软件就能看到。新安装默认关闭。

- **点标题看进度**。开启「点击小猫查看运行任务」，点聊天名就能看当前轮次、文件操作和之前的对话。小猫沿用任务中心的本机读取范围。打开「有新任务时展开列表」后，开始新任务或切换账号会短暂展开列表。
- **切换账号后继续查看**。开启「跨账号预览」就能查看有权使用的本机旧聊天。读取不到标题的运行任务可能只计入数量。自动显示聊天详情和其他工作区主动提醒可单独控制。

- **分清状态**。等你回答、等待授权、暂停、失败和完成分开显示。转圈停止不会单独触发完成。开启完成提醒后，刚刚跟踪过的结果可在列表再看 10 分钟。
- **查看文件和异常**。点「文件」看本轮记录的新增、修改、移动和删除。两个任务操作同一路径、同一命令连续失败三次、长时间没有新操作时会提示核对。长命令本身也可能暂时没有输出。
- **只关注需要的聊天**。在预览里点 ☆，再到「小猫与提醒」打开「只提醒已关注的聊天」。任务中心仍保留有权查看的总览。共享屏幕前可以开启隐私模式。

[任务中心示例](docs/tasks-zh.png) · [原创小猫和 3D 建模脚本](art/README.md)

## 控制带走多少内容

<p align="center"><img src="docs/shelf-zh.png" width="400" alt="三条虚构聊天放在暂存架上，可排序、截取和合并"></p>

| 功能 | 适合什么时候用 |
| --- | --- |
| 自动链接 | 本机聊天默认带标题拖出，支持富文本的输入框可显示为带名称的链接，纯文本输入框收到 Markdown 链接。需要原始地址可在「聊天中转」关闭「用聊天标题显示链接」。云端和来源不明确时，可选正文或手动匹配本机记录。 |
| 完整正文、最近一轮、最近五轮 | 以 Markdown 中转本机可见消息，附件、原始命令输出不会自动带走。 |
| 交接摘要 | 按本机规则整理最初目标、近期决定、测试、失败尝试、文件和下一步。发送前可自行检查。 |
| 仅新增内容 | 仅带上自上次确认中转全文或增量后的新增、修改消息。取消拖动、截取片段不会推进进度。 |
| 文件清单 | 取最近一轮成功变更的文件名。 |
| 选片段 | 从预览里挑一句、代码或多条消息，拖进能接收纯文本的输入框，也适用于支持拖放的 Claude、Gemini、DeepSeek 等界面。 |

暂存架在内存中最多放 40 项，每项保留 30 分钟。要长期保留，主动点「收藏」。收藏、关注和增量记录使用 Windows 当前用户加密。拖出后如果无法核实，请检查目标草稿，再到暂存架点「已送达」。检查工具会提示可能的邮箱、电话和私人路径，隐藏识别到的密钥。Token 估算和长度选项仅供参考。

**云端聊天没有本机正文时**，可把选中的文字拖到暂存架，也可在原窗口选好后点[私密选文](docs/auto-share-zh.png)。后一种方式依赖客户端提供选区，不能读取没加载的历史。已有标准分享链接可直接拖入。「链接 60 秒」仅作手动备用，点开后请在原生「分享」里核对范围再复制。个人分享链接可能让所有拿到它的人看到快照。[官方分享说明](https://help.openai.com/en/articles/7925741-sharing-conversations-and-scheduled-tasks-in-chatgpt)

## 从 ChatRelay 升级

仓库地址和安装包已经改名，ChatRelay 0.x 和 1.0.0 的旧更新入口可能找不到新版。

1. 完成中转和由旧版启动的任务，保存要保留的草稿或收藏，右键托盘退出 ChatRelay。
2. 用原来的 Windows 用户运行 [MewRelay-Setup-x64.exe](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/MewRelay-Setup-x64.exe)，无需先卸载。安装程序会识别原来的标准安装位置，迁移快捷方式，沿用设置和加密收藏。
3. 免安装版请解压新 ZIP，把快捷方式指向 `MewRelay.exe`。以后在「通用设置」里点「检查更新」。

## 更新和使用范围

- 安装版点「检查更新」，确认后下载并校验，安装前再确认一次。免安装版打开发布页。公开版没有 Windows 数字签名，可核对 [SHA-256](https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest/download/SHA256SUMS.txt)。
- 需要 Windows x64、.NET Framework 4.8 和兼容的桌面客户端。本地识别优先使用辅助功能和聊天记录，必要时只识别局部画面。「旧版菜单接收」可能移动指针，「拖不进去时自动粘贴」会使用剪贴板。「实景」仅适用于已打开的匹配窗口。
- 本机记录可能延迟，重要状态请回到原聊天确认。截图使用虚构示例。项目代码和原创小猫资源以 MIT 许可证发布。

[排障与兼容性](docs/compatibility.md) · [隐私与安全](SECURITY.md) · [构建与贡献](CONTRIBUTING.md) · [MIT](LICENSE) · [Windows 测试](https://github.com/Chriscamellia/MewRelay-for-Codex/actions/workflows/windows.yml)
