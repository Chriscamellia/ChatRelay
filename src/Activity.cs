using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Only action labels and short leaf names survive a read. Never render command
// arguments, output, patches, search terms or unrecognised payload text.
sealed class ActivityFeed
{
    public sealed class Step
    {
        public string Label,
            State;
        public long At;
        public string Time
        {
            get
            {
                return At > 0 && At < 253402300800000L
                    ? DateTimeOffset.FromUnixTimeMilliseconds(At).ToLocalTime().ToString("HH:mm:ss")
                    : "";
            }
        }
        public string Heading
        {
            get
            {
                switch (State)
                {
                    case "live":
                        return Ui.T("正在", "Now  ·  ") + Label;
                    case "failed":
                        return Ui.T("操作失败  ·  ", "Failed  ·  ") + Label;
                    case "cancelled":
                        return Ui.T("已停止  ·  ", "Stopped  ·  ") + Label;
                    case "done":
                        return Ui.T("最近完成  ·  ", "Done  ·  ") + Label;
                    default:
                        return Ui.T("最近操作  ·  ", "Last  ·  ") + Label;
                }
            }
        }
    }

    public List<Step> Recent = new List<Step>();
    public Step Live;
    public List<Step> Running = new List<Step>();
    public string Summary
    {
        get
        {
            return Live != null ? Live.Heading + (Running.Count>1 ? "   +" + (Running.Count-1) : "")
                : Recent.Count != 0 ? Recent[0].Heading
                : Ui.T("等待操作记录", "Waiting for activity");
        }
    }
    const RegexOptions Options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    static Match Find(string s, string pattern)
    {
        return Regex.Match(s ?? "", pattern, Options, TimeSpan.FromMilliseconds(35));
    }

    static string Cut(string s, int n)
    {
        return s.Length <= n ? s : s.Substring(0, n);
    }

    internal static string Leaf(string path)
    {
        if (
            String.IsNullOrWhiteSpace(path)
            || path.IndexOfAny(new[] { '\n', '\r', '\0' }) >= 0
            || path.Contains("://")
        )
            return "";
        string value = path.Trim().Trim('\'', '"', '\u0060').Replace('\\', '/').TrimEnd('/');
        value = value.Substring(value.LastIndexOf('/') + 1).Trim();
        if (
            value == "."
            || value == ".."
            || !Find(value, @"^[\p{L}\p{M}\p{N}_ .()（）【】\[\]+@#,\-·]{1,240}$").Success
        )
            return "";
        if (
            Find(
                value,
                @"(?:^\.env(?:\.|$)|id_(?:rsa|ed25519)|password|passwd|secret|credential|api[_. -]?key|token|bearer|sk[-_]|[a-z0-9_-]{30,}|\.(?:pem|pfx|key|kdbx)$|密码|密钥)"
            ).Success
        )
            return "";
        return value.Length > 31 ? value.Substring(0, 18) + "…" + value.Substring(value.Length - 11) : value;
    }

    static string Named(string verb, string path)
    {
        string leaf = Leaf(path);
        return leaf == "" ? verb : verb + " " + leaf;
    }

    static string Changed(string kind, string path, string move, string second, int count)
    {
        string verb =
            move != "" ? Ui.T("移动", "Move")
            : kind == "add" ? Ui.T("新增", "Add")
            : kind == "delete" ? Ui.T("删除", "Delete")
            : kind == "update" ? Ui.T("修改", "Edit")
            : Ui.T("编辑", "Edit");
        string file = Leaf(move != "" ? move : path),
            other = Leaf(second);
        if (file == "")
            return verb + (count > 1 ? " " + count + Ui.T(" 个文件", " files") : Ui.T("文件", " files"));
        if (count > 1)
        {
            bool showBoth = other != "" && other != file && file.Length + other.Length < 26;
            if (showBoth)
                file += Ui.T("、", ", ") + other;
            if (count > 2 || !showBoth)
                file += Ui.English ? " (+" + (count - (showBoth ? 2 : 1)) + ")" : " 等 " + count + " 个文件";
            verb = Ui.T("编辑", "Edit");
        }
        return verb + " " + file;
    }

    static string Tool(string tool)
    {
        switch (tool.ToLowerInvariant())
        {
            case "view_image":
                return Ui.T("查看图片", "View image");
            case "imagegen":
            case "generate_image":
                return Ui.T("生成图片", "Generate image");
            case "search_plugins":
                return Ui.T("搜索插件", "Find plugins");
            case "take_screenshot":
            case "screenshot":
                return Ui.T("截取画面", "Capture screen");
            case "take_snapshot":
                return Ui.T("检查页面", "Inspect page");
            case "navigate_page":
            case "open_url":
                return Ui.T("打开网页", "Open page");
            case "evaluate_script":
            case "js":
                return Ui.T("运行脚本", "Run script");
            case "read_file":
                return Ui.T("读取文件", "Read file");
            case "list_directory":
            case "list_files":
                return Ui.T("查看目录", "List folder");
            case "write_file":
                return Ui.T("写入文件", "Write file");
            case "apply_patch":
            case "edit_file":
                return Ui.T("编辑文件", "Edit file");
            case "web_search":
            case "search_query":
                return Ui.T("搜索网页", "Search the web");
            case "write_stdin":
                return Ui.T("查看命令进度", "Check command");
            default:
                return Ui.T("调用工具", "Use tool");
        }
    }

    const string Arg = @"(?:'([^'\r\n]+)'|""([^""\r\n]+)""|([^\s;,|&'""()]+))";

    static string Argument(string args)
    {
        var pos = Find(args, @"(?:^|\s)-(?:LiteralPath|Path|FilePath|Destination|File)\s+");
        var m = Find(pos.Success ? args.Substring(pos.Index + pos.Length) : args.TrimStart(), "^" + Arg);
        return m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value;
    }

    static string ShellName(string verb, string args, string plain)
    {
        string name = Leaf(Argument(args));
        return name == "" || name.StartsWith("-") || !name.Contains(".") ? plain : verb + " " + name;
    }

    // The history command is often quoted for display as a sequence of
    // adjacent single- and double-quoted pieces, even on Windows.
    static string Unwrap(string s)
    {
        if (s.Length == 0 || (s[0] != '"' && s[0] != '\''))
            return s;
        var joined = new StringBuilder();
        int i = 0;
        while (i < s.Length && (s[i] == '\'' || s[i] == '"'))
        {
            char quote = s[i++];
            while (i < s.Length && s[i] != quote)
            {
                if (quote == '"' && s[i] == '\\' && i + 1 < s.Length && "\\\"$".IndexOf(s[i + 1]) >= 0)
                    i++;
                joined.Append(s[i++]);
            }
            if (i < s.Length)
                i++;
        }
        if (i == s.Length)
            return joined.ToString().TrimStart();
        string plain = s.Substring(1);
        if (plain.EndsWith(s[0].ToString(), StringComparison.Ordinal))
            plain = plain.Substring(0, plain.Length - 1);
        return s[0] == '\'' ? plain.Replace("''", "'") : plain;
    }

    static string FileMethod(string text)
    {
        var match = Find(
            text,
            @"^(?:\$\w+\s*=\s*)?\[(?:System\.)?IO\.File\]::(WriteAll(?:Text|Lines|Bytes)|AppendAll(?:Text|Lines)|ReadAll(?:Text|Lines|Bytes)|ReadLines)\s*\(\s*"
        );
        if (!match.Success)
            return "";
        bool read = match.Groups[1].Value.StartsWith("Read", StringComparison.OrdinalIgnoreCase);
        string arg = text.Substring(match.Length).TrimStart();
        var expr = Find(
            arg,
            @"^\((?:Join-Path\s+\(Resolve-Path\s+[^()\r\n]{1,240}\)\.Path\s+|Resolve-Path\s+(?:-LiteralPath\s+)?)"
        );
        if (expr.Success)
            arg = arg.Substring(expr.Length);
        var target = Find(arg, "^" + Arg);
        string file = target.Groups[1].Value + target.Groups[2].Value + target.Groups[3].Value;
        return Leaf(file) == ""
            ? (read ? Ui.T("读取文件", "Read file") : Ui.T("写入文件", "Write file"))
            : Named(read ? Ui.T("读取", "Read") : Ui.T("写入", "Write"), file);
    }

    internal static string Command(string command, string action = "", string path = "")
    {
        switch (action)
        {
            case "read":
                return Leaf(path) != "" ? Named(Ui.T("读取", "Read"), path) : Ui.T("读取文件", "Read file");
            case "listFiles":
            case "list_files":
                return Ui.T("查看目录", "List folder");
            case "search":
                return Ui.T("搜索文件", "Find files");
        }
        string s = Cut(command ?? "", 5376).Trim();
        var launcher = Find(
            s,
            @"^(?:""[^""\r\n]{0,600}(?:powershell|pwsh|bash|sh|cmd)(?:\.exe)?""|(?:[\w.:/\\-]+[/\\])?(?:powershell|pwsh|bash|sh|cmd)(?:\.exe)?)\s+(?:-NoProfile\s+)?(?:-Command|-lc|-c|/c)\s+"
        );
        if (launcher.Success)
            s = Unwrap(s.Substring(launcher.Length).Trim());
        // Skip only known shell setup directives. A quoted script body is not a command.
        for (int i = 0; i < 6; i++)
        {
            var pre = Find(
                s,
                @"^(?:\[Console\]::OutputEncoding|\$OutputEncoding|\$ErrorActionPreference|\$ProgressPreference)\s*=[^;\r\n]{1,150}[;\r\n]+\s*"
            );
            if (!pre.Success)
                break;
            s = s.Substring(pre.Length);
        }
        if (Find(s, @"^(?:\$\w+\s*=\s*)?@['""]\r?\n").Success)
        {
            var end = Find(s, @"\r?\n['""]@\s*");
            if (end.Success)
            {
                string after = s.Substring(end.Index + end.Length).TrimStart(';', ' ', '\t', '\r', '\n');
                if (Find(after, @"^\|\s*(?:python3?|py)\b").Success)
                    return Ui.T("运行 Python 脚本", "Run Python script");
                string written = FileMethod(after);
                if (written != "")
                    return written;
            }
            return Ui.T("执行脚本", "Run script");
        }
        string method = FileMethod(s);
        if (method != "")
            return method;
        if (Find(s, @"^\$\w+\s*=\s*Split-Path\s+(?:-LiteralPath\s+)?\(Get-Process\b").Success)
            return Ui.T("检查程序路径", "Check app path");
        var exe = Find(s, @"^(?:&\s*)?" + Arg);
        string app = (exe.Groups[1].Value + exe.Groups[2].Value + exe.Groups[3].Value).Replace('\\', '/');
        app = app.Substring(app.LastIndexOf('/') + 1).ToLowerInvariant();
        if (app.EndsWith(".exe"))
            app = app.Substring(0, app.Length - 4);
        string args = s.Substring(exe.Length).TrimStart();
        switch (app)
        {
            case "get-content":
            case "cat":
            case "type":
            case "head":
            case "tail":
                return ShellName(Ui.T("读取", "Read"), args, Ui.T("读取文件", "Read file"));
            case "get-childitem":
            case "ls":
            case "dir":
            case "tree":
                return Ui.T("查看目录", "List folder");
            case "get-item":
            case "test-path":
            case "stat":
                return ShellName(Ui.T("检查", "Check"), args, Ui.T("检查路径", "Check path"));
            case "rg":
            case "grep":
            case "findstr":
            case "select-string":
                return Ui.T("搜索文件内容", "Search in files");
            case "set-content":
            case "add-content":
            case "out-file":
            case "tee":
                return ShellName(Ui.T("写入", "Write"), args, Ui.T("写入文件", "Write file"));
            case "new-item":
            case "mkdir":
                return ShellName(
                    Ui.T("创建", "Create"),
                    args,
                    Ui.T("创建文件或目录", "Create file or folder")
                );
            case "copy-item":
            case "copy":
            case "cp":
                return ShellName(Ui.T("复制", "Copy"), args, Ui.T("复制文件", "Copy file"));
            case "move-item":
            case "mv":
            case "rename-item":
                return ShellName(Ui.T("移动", "Move"), args, Ui.T("移动文件", "Move file"));
            case "remove-item":
            case "rm":
            case "del":
                return ShellName(Ui.T("删除", "Delete"), args, Ui.T("删除文件", "Delete file"));
            case "get-filehash":
            case "sha256sum":
                return ShellName(Ui.T("校验", "Verify"), args, Ui.T("校验文件", "Verify file"));
            case "get-process":
            case "tasklist":
            case "ps":
                return Ui.T("检查进程", "Check processes");
            case "add-type":
                return Ui.T("加载 PowerShell 组件", "Load PowerShell component");
            case "resolve-path":
            case "split-path":
            case "get-location":
            case "pwd":
                return Ui.T("检查路径", "Check path");
            case "start-sleep":
            case "sleep":
                return Ui.T("等待操作", "Wait");
            case "start-process":
                return ShellName(Ui.T("启动", "Start"), args, Ui.T("启动程序", "Start app"));
            case "compress-archive":
            case "zip":
            case "tar":
                return Ui.T("打包文件", "Pack files");
            case "expand-archive":
            case "unzip":
                return Ui.T("解压文件", "Extract files");
            case "invoke-webrequest":
            case "curl":
            case "wget":
                return Ui.T("请求网络资源", "Fetch resource");
            case "csc":
            case "msbuild":
            case "gcc":
            case "g++":
            case "clang":
            case "tsc":
                return Ui.T("编译项目", "Compile");
            case "pytest":
            case "nunit":
            case "jest":
            case "vitest":
            case "vstest.console":
                return Ui.T("运行测试", "Run tests");
            case "git":
                var git = Find(
                    args,
                    @"^(status|diff|log|show|checkout|switch|add|commit|pull|fetch|merge|rebase|push|branch|ls-files|rev-parse|worktree)\b"
                );
                return git.Success
                    ? Ui.T("运行 git ", "Run git ") + git.Groups[1].Value.ToLowerInvariant()
                    : Ui.T("运行 Git", "Run Git");
            case "node":
            case "python":
            case "python3":
            case "py":
            case "pwsh":
            case "powershell":
                if (Find(args, @"^(?:-m\s+)?(?:pytest|unittest|--test)\b").Success)
                    return Ui.T("运行测试", "Run tests");
                if (Find(args, @"^-m\s+pip\b").Success)
                    return Ui.T("管理 Python 依赖", "Manage Python packages");
                return ShellName(
                    Ui.T("运行", "Run"),
                    args,
                    app == "node" ? Ui.T("运行 Node.js 脚本", "Run Node.js script")
                        : app.StartsWith("pyt") || app == "py" ? Ui.T("运行 Python 脚本", "Run Python script")
                        : Ui.T("运行 PowerShell 脚本", "Run PowerShell script")
                );
            case "npm":
            case "pnpm":
            case "yarn":
            case "npx":
            case "dotnet":
            case "cargo":
            case "go":
            case "bun":
                if (Find(args, @"^(?:run\s+)?(?:build|publish|check|compile)\b").Success)
                    return Ui.T("构建项目", "Build");
                if (Find(args, @"^(?:run\s+)?(?:test|vitest|jest|playwright\s+test)\b").Success)
                    return Ui.T("运行测试", "Run tests");
                if (Find(args, @"^(?:run\s+)?lint\b").Success)
                    return Ui.T("检查代码", "Lint code");
                if (Find(args, @"^(?:install|add|ci|restore)\b").Success)
                    return Ui.T("安装依赖", "Install dependencies");
                return Ui.T("运行 ", "Run ") + app + Ui.T(" 命令", " command");
        }
        if (Find(s, @"^(?:\$fw=|&\s*""[^""]*csc\.exe"")").Success && Find(s, @"\bcsc\.exe\b").Success)
            return Ui.T("编译项目", "Compile");
        return Ui.T("执行命令", "Run command");
    }

    internal static List<Step> CompletedAndRunning(TipStore db, string chat, string turn)
    {
        var rows = db.Query(
            @"SELECT item_type, json_extract(item_json,'$.status'),completed_at_ms,
       coalesce(started_at_ms,created_at_ms),json_extract(item_json,'$.exitCode'),
       CASE item_type WHEN 'commandExecution' THEN
         CASE WHEN length(json_extract(item_json,'$.command'))>5312 THEN substr(json_extract(item_json,'$.command'),1,4096)||char(10)||substr(json_extract(item_json,'$.command'),-1216)
         ELSE json_extract(item_json,'$.command') END
         WHEN 'fileChange' THEN json_extract(item_json,'$.changes[0].path')
         WHEN 'imageView' THEN json_extract(item_json,'$.path')
         WHEN 'mcpToolCall' THEN json_extract(item_json,'$.tool') END,
       CASE item_type WHEN 'fileChange' THEN json_extract(item_json,'$.changes[0].kind.type')
         WHEN 'commandExecution' THEN json_extract(item_json,'$.commandActions[0].type')
         WHEN 'webSearch' THEN json_extract(item_json,'$.action.type') END,
       CASE item_type WHEN 'fileChange' THEN json_extract(item_json,'$.changes[0].kind.move_path')
         WHEN 'commandExecution' THEN coalesce(json_extract(item_json,'$.commandActions[0].path'),json_extract(item_json,'$.commandActions[0].name')) END,
       CASE item_type WHEN 'fileChange' THEN json_extract(item_json,'$.changes[1].path') END,
       CASE item_type WHEN 'fileChange' THEN json_array_length(item_json,'$.changes') END
     FROM thread_items WHERE thread_id=? AND turn_id=? AND json_valid(item_json) AND item_type IN
       ('commandExecution','fileChange','webSearch','mcpToolCall','imageView','collabAgentToolCall')
     ORDER BY (CASE WHEN coalesce(completed_at_ms,0)<=0 AND json_extract(item_json,'$.status') IN ('inProgress','running')
       THEN 1 ELSE 0 END) DESC, rollout_ordinal DESC",
            chat,
            turn
        );
        var list = new List<Step>();
        foreach (var row in rows)
        {
            long ended,
                started;
            long.TryParse(row[2], out ended);
            long.TryParse(row[3], out started);
            if(list.Count(r=>r.State!="live")>=3) break;
            string label;
            try
            {
                switch (row[0])
                {
                    case "commandExecution":
                        label = Command(row[5], row[6], row[7]);
                        break;
                    case "fileChange":
                        int n;
                        int.TryParse(row[9], out n);
                        label = Changed(row[6], row[5], row[7], row[8], n);
                        break;
                    case "webSearch":
                        label =
                            row[6] == "openPage" ? Ui.T("打开网页", "Open page")
                            : row[6] == "findInPage" ? Ui.T("查找网页内容", "Find on page")
                            : Ui.T("搜索网页", "Search the web");
                        break;
                    case "imageView":
                        label =
                            Leaf(row[5]) != ""
                                ? Named(Ui.T("查看", "View"), row[5])
                                : Ui.T("查看图片", "View image");
                        break;
                    case "mcpToolCall":
                        label = Tool(row[5]);
                        break;
                    default:
                        label = Ui.T("协作处理", "Work with agent");
                        break;
                }
            }
            catch (RegexMatchTimeoutException)
            {
                label = Ui.T("执行操作", "Run action");
            }
            string state = State(row[1], ended, row[4]);
            list.Add(
                new Step
                {
                    Label = label,
                    State = state,
                    At = ended > 0 ? ended : started,
                }
            );
        }
        return list;
    }

    internal static string State(string status, long ended, string exit)
    {
        if (status == "declined" || status == "cancelled" || status == "canceled" || status == "interrupted")
            return "cancelled";
        if (status == "failed" || status == "error" || (exit != "" && exit != "0"))
            return "failed";
        if (ended <= 0 && (status == "inProgress" || status == "running"))
            return "live";
        if (status == "completed" || ended > 0)
            return "done";
        return "observed";
    }

    // For clients that save shell items only when the operation finishes, the
    // current turn's public tool request can arrive first. It is a hint only.
    static string Rollout(string chat)
    {
        Guid guid;
        if (!Guid.TryParseExact(chat, "D", out guid))
            return "";
        string path;
        using (var db = new TipStore(ClientFiles.State))
        {
            var r = db.Query(
                "SELECT rollout_path FROM threads WHERE id=? AND " + ChatData.VisibleChats + " LIMIT 1",
                chat
            );
            if (r.Count != 1)
                return "";
            path = r[0][0];
        }
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
            path = path.Substring(4);
        string root = Path.Combine(ClientFiles.Home, "sessions") + Path.DirectorySeparatorChar;
        if (
            !path.StartsWith(root, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(Path.GetFullPath(path), path, StringComparison.OrdinalIgnoreCase)
        )
            return "";
        if (
            !Find(
                path.Substring(root.Length),
                @"^\d{4}\\\d{2}\\\d{2}\\rollout-\d{4}-\d{2}-\d{2}T\d{2}-\d{2}-\d{2}-"
                    + Regex.Escape(chat)
                    + @"\.jsonl\z"
            ).Success
        )
            return "";
        return path;
    }

    static bool LocalFile(string path)
    {
        var file = new FileInfo(path);
        if (!file.Exists || (file.Attributes & FileAttributes.ReparsePoint) != 0)
            return false;
        var dir = file.Directory;
        for (int i = 0; i < 5; i++, dir = dir.Parent)
            if (dir == null || (dir.Attributes & FileAttributes.ReparsePoint) != 0)
                return false;
        return true;
    }

    internal static string Request(string name, string input)
    {
        string text = Cut(input, 12000).TrimStart();
        if (
            name == "apply_patch"
            || name == "exec" && Find(text, @"^(?:await\s+)?tools\.apply_patch\s*\(").Success
        )
        {
            var paths = Regex.Matches(
                text,
                @"(?:^|\n|\u0060)\*\*\* (Update|Add|Delete) File: ([^\r\n]{1,600})(?:\r?$)",
                Options | RegexOptions.Multiline,
                TimeSpan.FromMilliseconds(35)
            );
            if (paths.Count == 0)
                return Ui.T("编辑文件", "Edit file");
            string path = paths[0].Groups[2].Value,
                second = paths.Count > 1 ? paths[1].Groups[2].Value : "";
            return Changed(paths[0].Groups[1].Value.ToLowerInvariant(), path, "", second, paths.Count);
        }
        if (name == "exec_command" || name == "shell_command")
            return Command(text);
        if (name == "view_image")
            return Leaf(text) != "" ? Named(Ui.T("查看", "View"), text) : Ui.T("查看图片", "View image");
        if (name == "exec")
        {
            var shell = Find(
                text,
                @"^(?:(?:const|let|var)\s+\w+\s*=\s*)?(?:text\(\s*)?(?:await\s+)?tools\.exec_command\(\s*\{\s*cmd\s*:\s*(String\.raw)?(['""\u0060])"
            );
            if (shell.Success)
            {
                string cmd = text.Substring(shell.Length);
                int end = cmd.IndexOf(shell.Groups[2].Value, StringComparison.Ordinal);
                if (end >= 0)
                    cmd = cmd.Substring(0, end);
                if (shell.Groups[1].Value == "")
                    cmd = cmd.Replace("\\\\", "\\").Replace("\\\"", "\"").Replace("\\'", "'");
                return Command(cmd);
            }
            var method = Find(
                text,
                @"^(?:(?:const|let|var)\s+\w+\s*=\s*)?(?:(?:text|image)\(\s*)?(?:await\s+)?tools\.(\w+)\("
            );
            if (method.Success)
            {
                string tool = method.Groups[1].Value;
                if (tool == "web__run")
                    return Ui.T("查询网页", "Look up web page");
                if (tool == "exec_command")
                    return Ui.T("执行命令", "Run command");
                int sep = tool.LastIndexOf("__", StringComparison.Ordinal);
                return Tool(sep < 0 ? tool : tool.Substring(sep + 2));
            }
            return Ui.T("执行工具操作", "Use tool");
        }
        return Tool(name);
    }

    const int TailBytes = 128 * 1024;
    // Match each response to its own call, including interleaved and reordered
    // JSON events. Ignore incomplete lines and uncorrelated trace fragments.
    internal static List<Step> OpenCalls(TipStore db,byte[] bytes,int count,bool partial,long began,long now)
    {
        var result=new List<Step>();
        var seen=new HashSet<string>(StringComparer.Ordinal);
        int end=count-1;
        while(end>=0 && bytes[end]!=10) end--;
        while(end>0)
        {
            int start=end-1;
            while(start>=0 && bytes[start]!=10) start--;
            if(start<0 && partial) break;
            int offset=start+1, len=end-offset;
            end=start;
            if(len<60) continue;
            string data=Encoding.UTF8.GetString(bytes,offset,len);
            if(!data.Contains("\"call_id\"") || !data.Contains("\"response_item\"")) continue;
            var args=db.Query(@"SELECT json_extract(?1,'$.timestamp'),json_extract(?1,'$.payload.call_id'),
                json_extract(?1,'$.payload.type'),substr(json_extract(?1,'$.payload.name'),1,120),
                CASE WHEN json_extract(?1,'$.payload.type')='custom_tool_call' THEN substr(json_extract(?1,'$.payload.input'),1,12000)
                  WHEN json_valid(json_extract(?1,'$.payload.arguments')) THEN
                  substr(coalesce(json_extract(json_extract(?1,'$.payload.arguments'),'$.cmd'),
                    json_extract(json_extract(?1,'$.payload.arguments'),'$.command'),
                    json_extract(json_extract(?1,'$.payload.arguments'),'$.path'),
                    json_extract(json_extract(?1,'$.payload.arguments'),'$.patch')),1,12000) END
                WHERE json_valid(?1) AND json_extract(?1,'$.type')='response_item'",data);
            if(args.Count==0) continue;
            string[] a=args[0];
            if(a[1]=="" || (a[2]!="custom_tool_call_output" && a[2]!="function_call_output" &&
                a[2]!="function_call" && a[2]!="custom_tool_call") || !seen.Add(a[1])) continue;
            if(a[2].EndsWith("_output",StringComparison.Ordinal)) continue;
            DateTimeOffset stamp;
            if(!DateTimeOffset.TryParse(a[0],CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out stamp)) continue;
            long at=stamp.ToUnixTimeMilliseconds();
            if(began<=0 || at<began || at>now+1000 || now-at>120000) continue;
            string name=a[3];
            if(name=="" || name=="request_user_input" || name=="request_user_input_async" ||
                name=="send_message_to_user_async" || name=="wait" || name=="sleep") continue;
            result.Add(new Step { Label=Request(name,a[4]),At=at,State="live" });
        }
        return result;
    }

    // Cache by size and mtime only for this one visible chat. No watcher,
    // network connection or transcript index is kept after the bubble closes.
    sealed class Tail
    {
        readonly string path;
        long length = -1,
            modified;
        List<Step> hints = new List<Step>();

        public Tail(string chat)
        {
            path = Rollout(chat);
        }

        public List<Step> Poll(TipStore db, long began)
        {
            if (path == "" || !LocalFile(path))
                return new List<Step>();
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var fi = new FileInfo(path);
            long size = fi.Length,
                stamp = fi.LastWriteTimeUtc.Ticks;
            if (size == length && stamp == modified)
                return hints.Where(x=>now-x.At<=120000 && x.At>=began).ToList();
            int n = (int)Math.Min(TailBytes, size);
            byte[] buffer = new byte[n];
            using (
                var stream = new FileStream(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete
                )
            )
            {
                stream.Seek(size - n, SeekOrigin.Begin);
                for (int i = 0; i < n; )
                {
                    int read = stream.Read(buffer, i, n - i);
                    if (read <= 0)
                        return new List<Step>();
                    i += read;
                }
            }
            hints = OpenCalls(db, buffer, n, size > n, began, now);
            length = size;
            modified = stamp;
            return hints;
        }
    }

    Tail tail;
    List<Step> explicitLive = new List<Step>();

    public static ActivityFeed Read(
        TipStore db,
        string chat,
        string turn,
        string started,
        ActivityFeed old,
        bool changed
    )
    {
        var feed = new ActivityFeed();
        if (old != null)
            feed.tail = old.tail;
        if (!changed && old != null)
        {
            feed.Recent = old.Recent;
            feed.explicitLive = old.explicitLive;
        }
        else
        {
            try
            {
                var rows = CompletedAndRunning(db, chat, turn);
                feed.explicitLive = rows.Where(r => r.State == "live").ToList();
                feed.Recent = rows.Where(t => t.State != "live").Take(3).ToList();
            }
            catch (IOException)
            {
                if (old != null)
                    feed.Recent = old.Recent;
            }
        }
        feed.Running.AddRange(feed.explicitLive);
        try
        {
            if (feed.tail == null) feed.tail = new Tail(chat);
            long sec;
            if (long.TryParse(started,out sec))
                foreach(var hint in feed.tail.Poll(db,sec*1000))
                    if(!feed.explicitLive.Any(x=>x.Label==hint.Label) &&
                        !feed.Recent.Any(r=>r.At>=hint.At && r.Label==hint.Label))
                        feed.Running.Add(hint);
        }
        catch (Exception) { /* Local history remains authoritative. */ }
        var rt=ServerPulse.Peek(chat);
        if(rt!=null)
            foreach(var op in rt.Operations)
                if(!feed.Running.Any(x=>x.Label==op))
                    feed.Running.Add(new Step{Label=op,State="live",At=DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()});
        feed.Live=feed.Running.FirstOrDefault();
        if(!changed && old!=null && feed.Running.Select(x=>x.Label).SequenceEqual(old.Running.Select(x=>x.Label)))
            return old;
        return feed;
    }
}
