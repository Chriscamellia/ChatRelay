using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

// All paths are resolved against a local profile. A missing store never
// triggers initialization, migration of client data, or a network request.
static class ClientFiles
{
    internal const string Settings = @"HKEY_CURRENT_USER\Software\ChatRelay";
    internal const string Owner = ".codex-global-state.sqlite";
    internal const string State = "state";
    internal const string History = "thread_history";
    static readonly object Gate = new object();
    static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
    static string folder;
    static DateTime expires;
    internal static string Home
    {
        get
        {
#if RELAY_TESTS
            if (String.IsNullOrEmpty(TestHome))
                throw new InvalidOperationException("Missing isolated fixture root");
            return TestHome;
#else
            string configured = Environment.GetEnvironmentVariable("CODEX_HOME");
            if (String.IsNullOrWhiteSpace(configured))
                configured = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                    ".codex"
                );
            if (!Regex.IsMatch(configured, @"^[A-Za-z]:[\\/]"))
                throw new IOException("Local CODEX_HOME required");
            string full = Path.GetFullPath(configured);
            var drive = new DriveInfo(Path.GetPathRoot(full));
            if (drive.DriveType == DriveType.Network)
                throw new IOException("Network profile unsupported");
            return full;
#endif
        }
    }
#if RELAY_TESTS
    internal static string TestHome;
#endif

    internal static void Refresh()
    {
        lock (Gate)
        {
            Cache.Clear();
            expires = DateTime.MinValue;
        }
    }

    internal static string Database(string kind)
    {
        string home = Home;
        if (kind == Owner)
            return Path.Combine(home, Owner);
        if (kind != State && kind != History)
            throw new ArgumentException("Unexpected store");
        lock (Gate)
        {
            if (folder != home || DateTime.UtcNow >= expires)
            {
                Cache.Clear();
                folder = home;
                expires = DateTime.UtcNow.AddSeconds(15);
            }
            string path;
            if (Cache.TryGetValue(kind, out path) && File.Exists(path))
                return path;
            int best = -1;
            path = null;
            foreach (
                string candidate in Directory.EnumerateFiles(
                    home,
                    kind + "_*.sqlite",
                    SearchOption.TopDirectoryOnly
                )
            )
            {
                string stem = Path.GetFileNameWithoutExtension(candidate);
                int rev;
                if (
                    stem.Length <= kind.Length + 1
                    || !Int32.TryParse(
                        stem.Substring(kind.Length + 1),
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out rev
                    )
                )
                    continue;
                if (rev > best)
                {
                    best = rev;
                    path = candidate;
                }
            }
            if (path == null)
                throw new FileNotFoundException("Local history unavailable");
            return Cache[kind] = path;
        }
    }

    internal static bool IsDesktopClient(string process, string path)
    {
        if (String.IsNullOrEmpty(process) || String.IsNullOrEmpty(path))
            return false;
        if (
            !process.Equals("ChatGPT", StringComparison.OrdinalIgnoreCase)
            && !process.Equals("Codex", StringComparison.OrdinalIgnoreCase)
        )
            return false;
        return Regex.IsMatch(
                path,
                @"^[a-z]:\\[^:]*?WindowsApps\\OpenAI\.Codex_[^\\]+\\app\\"
                    + Regex.Escape(process)
                    + @"\.exe\z",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant
            )
            && path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}

static class Ui
{
    public static string Language
    {
        get
        {
#if RELAY_TESTS
            return TestLanguage;
#else
            try
            {
                return (string)Registry.GetValue(ClientFiles.Settings, "Language", "auto") ?? "auto";
            }
            catch
            {
                return "auto";
            }
#endif
        }
    }
#if RELAY_TESTS
    public static string TestLanguage = "en";
#endif
    public static bool English = IsEnglish(Language);

    public static bool IsEnglish(string code)
    {
        return code == "en" || code != "zh" && CultureInfo.CurrentUICulture.TwoLetterISOLanguageName != "zh";
    }

    public static string T(string zh, string en)
    {
        return English ? en : zh;
    }

    public static string Font
    {
        get
        {
            using (var font = new System.Drawing.Font("Microsoft YaHei UI", 10))
            {
                return font.Name.Equals("Microsoft YaHei UI", StringComparison.OrdinalIgnoreCase)
                    ? font.Name
                    : "Segoe UI";
            }
        }
    }
    public static readonly string FontFamily = Font;

    // Shareable, user-invoked diagnostics. No chat titles, identifiers, paths or content.
    static string Check(string kind, string sql)
    {
        try
        {
            using (var db = new TipStore(kind))
            {
                db.Query(sql);
                return T("可读", "Readable");
            }
        }
        catch (FileNotFoundException)
        {
            return T("未找到", "Missing");
        }
        catch (DirectoryNotFoundException)
        {
            return T("目录不可用", "Folder unavailable");
        }
        catch
        {
            return T("未就绪或格式不兼容", "Unavailable or incompatible");
        }
    }

    public static string Health()
    {
        ClientFiles.Refresh();
        var lines = new List<string>();
        lines.Add(
            "ChatRelay "
                + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3)
                + "  ·  Windows x64"
        );
        lines.Add("");
        lines.Add(
            T("聊天目录", "Thread index")
                + "   "
                + Check(
                    ClientFiles.State,
                    "SELECT id,name,title,preview,first_user_message,creator_user_id,creator_account_id,updated_at,thread_source,agent_nickname,agent_role FROM threads WHERE "
                        + ChatData.VisibleChats
                        + " LIMIT 0"
                )
        );
        lines.Add(
            T("会话记录", "History")
                + "   "
                + Check(
                    ClientFiles.History,
                    @"SELECT i.item_id,i.item_type,i.created_at_ms,i.started_at_ms,i.completed_at_ms,i.item_json,i.updated_at_ordinal,i.rollout_ordinal,t.started_at,t.status,t.rollout_ordinal
      FROM thread_items i JOIN thread_turns t ON i.thread_id=t.thread_id AND i.turn_id=t.turn_id LIMIT 0"
                )
        );
        string owner;
        try
        {
            owner = ChatData.Owner().Length == 64 ? T("可用", "Available") : T("请先登录", "Sign in first");
        }
        catch
        {
            owner = T("不可用", "Unavailable");
        }
        lines.Add(T("当前账号", "Account scope") + "   " + owner);
        string ocr;
        try
        {
            ocr =
                Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages() != null
                    ? T("可用", "Available")
                    : T("需要语言包", "Language pack required");
        }
        catch
        {
            ocr = T("不可用", "Unavailable");
        }
        lines.Add("Windows OCR   " + ocr);
        lines.Add("");
        lines.Add(
            T(
                "此检查不会显示账号、路径、聊天标题或正文。",
                "No account IDs, paths, chat titles or messages are included."
            )
        );
        return String.Join(Environment.NewLine, lines);
    }
}
