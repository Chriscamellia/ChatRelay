using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

static partial class Suite
{
    static int checks;

    static void Expect(bool actual, string name)
    {
        if (!actual)
            throw new Exception("Failed: " + name);
        checks++;
    }

    static void Equal(string got, string want)
    {
        Expect(got == want, got + " (expected " + want + ")");
    }

    static void Icons()
    {
        foreach (int size in new[] { 16, 20, 24, 32, 40, 48, 64, 128, 256 })
        {
            using (var icon = Brand.Load(size))
            using (var image = icon.ToBitmap())
            {
                Expect(image.Size == new Size(size, size), "executable icon at " + size);
                Expect(image.GetPixel(0, 0).A < 32, "transparent corner at " + size);
                var green = image.GetPixel(size / 4, size / 5);
                var blue = image.GetPixel(3 * size / 4, 4 * size / 5);
                Expect(green.G > green.B && blue.B > blue.G, "icon color order at " + size);
            }
        }
    }

    static void Transfers()
    {
        var receipt = new Relay.RecentReceipt();
        Expect(receipt.Accept("body A", "Alpha", "a"), "first transfer");
        Expect(!receipt.Accept("body A", "Beta", "b"), "A cannot leak into B");
        Expect(receipt.Accept("body B", "Beta", "b"), "new transfer B");
        Expect(receipt.Accept("body B", "Beta", "b"), "same deliberate import");
        Expect(!receipt.Accept("body B", "", ""), "no evidence for repeated clipboard data");
        Expect(Relay.IsDeepLink("codex://threads/" + Guid.NewGuid()), "native scheme");
        Expect(Relay.IsDeepLink("https://chatgpt.com/c/example"), "web link");
        foreach (
            var text in new[]
            {
                "https://chatgpt.com.invalid/c/bad",
                "file:///demo",
                "chatgpt://test\ntext",
                "https://user@chatgpt.com/c/x",
                "text",
            }
        )
            Expect(!Relay.IsDeepLink(text), "reject unrelated payload");
    }

    static void Commands()
    {
        Ui.English = true;
        Equal(
            ActivityFeed.Command("Get-Content -LiteralPath 'docs/Example file.md'"),
            "Read Example file.md"
        );
        Equal(ActivityFeed.Command("pwsh.exe -Command 'Get-Content src/Panel.cs'"), "Read Panel.cs");
        Equal(ActivityFeed.Command("git status --untracked-files=all"), "Run git status");
        Equal(ActivityFeed.Command("Get-Content .env"), "Read file");
        Equal(ActivityFeed.Command("Get-Content access-token.txt"), "Read file");
        Equal(ActivityFeed.Command("Set-Content -Path src/Widget.cs -Value hidden"), "Write Widget.cs");
        Equal(ActivityFeed.Command("Write-Output 'Remove-Item demo.txt'"), "Run command");
        Equal(ActivityFeed.Command("npm run build"), "Build");
        Equal(ActivityFeed.Command("dotnet test"), "Run tests");
        Equal(ActivityFeed.Command("python check.py --private data"), "Run check.py");
        Equal(ActivityFeed.Command("cat https://invalid.example/file.txt"), "Read file");
        Equal(
            ActivityFeed.Request(
                "apply_patch",
                "*** Begin Patch\n*** Update File: src/A.cs\n@@\n+new\n*** Delete File: src/B.cs\n*** End Patch"
            ),
            "Edit A.cs, B.cs"
        );
        Equal(
            ActivityFeed.Request("exec", "await tools.exec_command({cmd:'Get-Content src/Boot.cs'})"),
            "Read Boot.cs"
        );
        Equal(ActivityFeed.State("completed", 42, "0"), "done");
        Equal(ActivityFeed.State("completed", 42, "1"), "failed");
        Equal(ActivityFeed.State("inProgress", 0, ""), "live");
        Equal(ActivityFeed.State("declined", 0, ""), "cancelled");
        Ui.English = false;
        Equal(ActivityFeed.Command("Get-Content 'src/界面.cs'"), "读取 界面.cs");
        Equal(ActivityFeed.Request("apply_patch", "*** Add File: src/Task.cs\n+demo"), "新增 Task.cs");
        Ui.English = true;
    }

    static void Compatibility()
    {
        Expect(Ui.IsEnglish("en") && !Ui.IsEnglish("zh"), "language selection");
        string package = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "WindowsApps",
            "OpenAI.Codex_example",
            "app"
        );
        Expect(ClientFiles.IsDesktopClient("ChatGPT", Path.Combine(package, "ChatGPT.exe")), "supported app");
        Expect(
            ClientFiles.IsDesktopClient("Codex", Path.Combine(package, "Codex.exe")),
            "alternate client name"
        );
        Expect(
            !ClientFiles.IsDesktopClient("ChatGPT", Path.Combine(Path.GetTempPath(), "ChatGPT.exe")),
            "unrelated same-name process"
        );
        Expect(!ClientFiles.IsDesktopClient("Other", Path.Combine(package, "Other.exe")), "unrelated app");
        Expect(Relay.ClientAppId("OpenAI.Codex_example1!App"), "packaged launcher");
        Expect(
            !Relay.ClientAppId("Other.Codex_example!App")
                && !Relay.ClientAppId("OpenAI.Codex_example!App /arguments"),
            "unrelated launcher"
        );
        var row = new SidebarRow
        {
            Top = 60,
            Bottom = 90,
            Name = "Sample",
        };
        Expect(
            row.Center == 75 && row.Contains(60) && row.Contains(89) && !row.Contains(90),
            "row boundaries"
        );
        var list = new[]
        {
            "Weekly release checklist",
            "Weekly release overview",
            "跨设备同步功能测试",
            "Search results keyboard shortcuts",
        };
        Equal(TitleReader.UniquePrefix(new[] { "跨设备同步功能示" }, list), list[2]);
        Equal(TitleReader.UniquePrefix(new[] { "Search results keyboar!" }, list), list[3]);
        Expect(
            TitleReader.UniquePrefix(new[] { "Weekly release" }, list) == null,
            "never guess a shared prefix"
        );
        Expect(TitleReader.UniquePrefix(new[] { "Week" }, list) == null, "short prefixes ignored");
        Expect(
            TitleReader.UniquePrefix(new[] { "跨设备同步功能", "Search results key" }, list) == null,
            "conflicting text rejected"
        );
        string state;
        string request = TipVision.FindRequest(
            new[] { "Allow once", "Decline", "May I control your mouse and keyboard?" },
            out state
        );
        Equal(state, "Input control");
        Expect(request.EndsWith("?"), "show question");
        Equal(TipVision.FindRequest(new[] { "General information" }, out state), "");
        Equal(BubbleInfo.Clean("password=example", 50), "[hidden]");
    }

    static void History(Profile profile)
    {
        Equal(Path.GetFileName(ClientFiles.Database(ClientFiles.State)), Profile.Index);
        Equal(Path.GetFileName(ClientFiles.Database(ClientFiles.History)), Profile.History);
        Expect(ChatData.Hover("Other workspace", false, false, true) == null, "other workspace excluded");
        Expect(
            ChatData.Hover("Other workspace", true, false, true).ChatId == profile.OtherId,
            "opt-in local hover"
        );
        Expect(ChatData.Hover("Other workspace") == null, "no cross-account background alert");
        Expect(ChatData.Hover("Equal names") == null, "no ambiguous background alert");
        Equal(ChatData.Hover("Equal names", false, false, true).ChatId, "fresh");
        Equal(ChatData.Hover("C++", false, false, true).ChatId, "cpp");
        Equal(ChatData.Hover("C#", false, false, true).ChatId, "cs");
        Equal(
            ChatData.Hover(Profile.Text.Substring(0, 79).TrimEnd() + "…", false, false, true).ChatId,
            "temporary"
        );
        Expect(ChatData.Hover("Review dashboard", false, true, true).History == null, "ambiguous prefix");
        var chat = ChatData.Hover(Profile.Example, false, false, true);
        var history = chat.History;
        Expect(
            history.Turns.Count == 8 && history.Total == 11 && history.Running && history.More,
            "newest page"
        );
        Expect(history.Turns.Last().Items.Any(m => m.Text == "Background update"), "async update survives");
        Equal(history.Feed.Recent[0].Label, "Run tests");
        Equal(history.Feed.Recent[0].State, "failed");
        Equal(history.Feed.Recent[1].Label, "Edit Panel.cs");
        Expect(!history.Feed.Summary.Contains("NO_DISPLAY"), "no output or arguments");
        Expect(MiniHistory.Read(chat, history, false) == history, "cache hit");
        var older = MiniHistory.Read(chat, history, true);
        Expect(older.Turns.Count == 11 && !older.More && older.Feed == history.Feed, "previous page");
        profile.Append(
            "custom_tool_call",
            "\"name\":\"apply_patch\",\"input\":\"*** Begin Patch\\n*** Update File: src/View.cs\\n+content\\n*** End Patch\""
        );
        var live = MiniHistory.Read(chat, older, false);
        Equal(live.Feed.Live.Label, "Edit View.cs");
        Expect(live.Turns == older.Turns, "live header preserves reading position");
        profile.Append("custom_tool_call_output", "\"output\":\"result\"");
        var returned = MiniHistory.Read(chat, live, false);
        Expect(returned.Feed.Live == null, "closed activity no longer shown as live");
        profile.Item(
            "fileChange",
            25,
            @"{""status"":""completed"",""changes"":[{""path"":""src/View.cs"",""kind"":{""type"":""update""}}]}",
            DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        );
        var completed = MiniHistory.Read(chat, returned, false);
        Equal(completed.Feed.Summary, "Done  ·  Edit View.cs");
        Expect(completed.Feed.Recent.Count == 3, "bounded activity");
        profile.Item(
            "agentMessage",
            26,
            @"{""delivery"":""async"",""questions"":[{""title"":""Which layout?""}]}",
            profile.Now
        );
        var asking = MiniHistory.Read(chat, completed, false);
        Expect(asking.Turns.Last().Items.Any(m => m.Type == "question"), "pending question");
        profile.Execute(Profile.History, "UPDATE thread_turns SET status='completed' WHERE turn_id='r11'");
        var finished = MiniHistory.Read(chat, asking, false);
        Expect(!finished.Running && finished.Feed == null, "no phantom live state after completion");
        string diagnostics = Ui.Health();
        Expect(
            !diagnostics.Contains(profile.Id)
                && !diagnostics.Contains(profile.Root)
                && !diagnostics.Contains(Profile.Example),
            "anonymous diagnostics"
        );
        Expect(diagnostics.Contains("Readable"), "compatible schema");
        profile.SetWorkspace("other");
        Expect(MiniHistory.Read(chat, finished, false) == null, "account changed");
        profile.SetWorkspace("local");
        profile.Execute(Profile.Index, "UPDATE threads SET archived=1 WHERE id='fresh'");
        Equal(ChatData.Hover("Equal names", false, false, true).ChatId, "old");
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            if(args.Length==2 && args[0]=="--desktop-lab" && args[1]=="launch") return Relay.LaunchLab();
            if(args.Length==2 && args[0]=="--desktop-lab") return DesktopLab(args[1]=="dark");
            if(args.Length==2 && args[0]=="--loopback") return ServerCheck(args[1]);
            if(args.Length==1 && args[0]=="--reply-lab") return ReplyLab();
            if(args.Length==1 && args[0]=="--menus") return Menus();
            if(args.Length==1 && args[0]=="--check-update") return LiveReleaseCheck();
            Icons();
            Transfers();
            ThreadDrops();
            DeviceCases();
            DeliveryCases();
            Commands();
            const string submenu="复制工作目录复制为markdown";
            Expect(MenuScan.LinkLabel("复制深度钅连接",submenu),"OCR split glyph inside Copy");
            Expect(!MenuScan.LinkLabel("复制深度钅妾","复制为markdown"),"never guess a partial label");
            Expect(!MenuScan.LinkLabel("复制工作目录",submenu),"reject directory action");
            Expect(!MenuScan.LinkLabel("复制深度",submenu),"reject cropped action");
            UpgradeChecks();
            ShelfCases();
            Compatibility();
            Relay.CheckControls(Expect);
            string directory;
            using (var profile = new Profile())
            {
                directory = profile.Root;
                History(profile);
                foreach (bool english in new[] { true, false })
                {
                    Ui.English = english;
                    foreach (bool dark in new[] { false, true })
                    {
                        using (var c = new TipCard())
                        {
                            // WinForms caps top-level bounds to the desktop's maximum
                            // tracking size. Measure that cap independently on small VMs.
                            using (var reference = new Form { FormBorderStyle=FormBorderStyle.None,
                                AutoScaleMode=AutoScaleMode.None, ShowInTaskbar=false })
                            {
                                if(reference.Handle==IntPtr.Zero) throw new InvalidOperationException("No test window");
                                reference.Size=new Size(708,840);
                                if(english && dark) Console.WriteLine("Window bounds for 708x840: "+reference.Size);
                                c.Prepare(Demo.Info(),1.5f,dark,1200);
                                c.PointAt(300);
                                using(var bitmap=c.Render())
                                    Expect(bitmap.Width==708 && bitmap.Height==reference.Height && reference.Height>=630,
                                        "bubble render "+bitmap.Size+" expected "+reference.Size+
                                        " desktop limit "+SystemInformation.MaxWindowTrackSize);
                            }
                            c.Prepare(Demo.Info(),1.5f,dark,630);
                            using(var bitmap=c.Render())
                                Expect(bitmap.Width==708 && bitmap.Height==630,"short desktop at 150% "+bitmap.Size);
                            c.Prepare(Demo.Info(),1f,dark,900);
                            using(var bitmap=c.Render())
                                Expect(bitmap.Width==472 && bitmap.Height==560,"standard desktop at 100% "+bitmap.Size);
                        }
                    }
                    if (args.Length == 1)
                        Demo.Save(args[0]);
                }
            }
            Expect(!Directory.Exists(directory), "isolated fixture removed");
            System.Threading.Tasks.Task.Run((Action)LinkedCases).GetAwaiter().GetResult();
            Console.WriteLine("PASS  " + checks + " checks, synthetic profile only");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
