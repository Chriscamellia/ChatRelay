# Privacy and reporting · 隐私和问题报告

ChatRelay is a local Windows companion. Its runtime has no telemetry service, account login, built-in updater or outbound chat API. Opening the desktop client and using the destination chat are separate actions subject to that client’s own policies.

| Feature | Data used | Boundary |
| --- | --- | --- |
| Hover | Sidebar accessibility labels, small screen regions, local conversation index and history | Runs for a supported foreground window. Current account and workspace by default. |
| Activity | Local history and up to the last 128 KiB of the matching session file | Displays short action labels and selected basenames. Raw commands, diffs and outputs are excluded from activity labels. |
| Optional alerts | Current-scope questions and visible client regions | Does not approve, reply or grant input control. |
| Optional live view | Visible content from an already open matching window | No additional chat is opened to make a preview. |
| Handoff | Selected native copy command and clipboard, one pending transfer in memory | Can move the pointer and invoke paste after an explicit drag. Does not press Send. |

The preview includes conversation text, and filenames can themselves be sensitive. Text filtering is incomplete. Keep previews off while screen sharing sensitive material. Cross-account preview is opt-in and can expose another account’s local messages to someone using the same Windows profile. Only enable it for authorized content on a trusted machine.

A Markdown export is a copy. The destination receives the text if you share it. Review it for private data and instructions before sending. Native links preserve the original access rules. Clipboard sync, clipboard managers and Windows history can capture the original export, and restoring the previous clipboard is best effort.

## Report a problem

Use invented data in public issues. Do not upload screenshots of private chats, account IDs, database files, session logs, tokens or clipboard contents. For a security issue, use **Report a vulnerability** in the GitHub Security tab if available. Otherwise ask the maintainer for a private channel without posting sensitive details.

## 中文

程序不内置遥测、账号登录、自动更新或对外发送聊天的接口。悬停预览会读取侧栏标题、局部画面和本机记录。运行进度还会尝试读取对应会话尾部最多 128 KiB，仅提取已知工具动作的摘要。正文和文件名本身仍可能包含隐私，过滤无法保证覆盖所有敏感信息。

跨账号本机预览、待处理提醒和实景预览需要分别开启。共用 Windows 登录的电脑不宜开启跨账号预览。提醒不会代为确认权限。拖入时会操作复制菜单并短暂使用剪贴板，拖出可执行粘贴，发送由你完成。剪贴板历史、同步或第三方剪贴板工具可能保留原文。分享前请检查内容和授权范围。

公开反馈只使用虚构资料。请勿上传真实聊天截图、账号标识、数据库、会话日志、令牌或剪贴板内容。安全问题请优先通过 GitHub Security 的私密报告入口提交；入口不可用时，请先向维护者索取私下联系渠道。
