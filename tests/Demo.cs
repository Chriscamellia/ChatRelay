using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Public preview images use the production bubble renderer and only invented data.
static class Demo
{
    static string T(string zh, string en)
    {
        return Ui.T(zh, en);
    }

    public static BubbleInfo Info()
    {
        var m = new BubbleInfo
        {
            Title = T("优化搜索页面", "Search results"),
            History = new MiniHistory { Total = 8, Feed = new ActivityFeed() },
        };
        var t = new MiniHistory.Round
        {
            Number = 8,
            State = "inProgress",
            Stamp = "04/09  10:21",
            Id = "demo",
        };
        t.Items.Add(
            new MiniHistory.Message(
                "user",
                T(
                    "能让搜索结果支持键盘导航吗？记得补上测试。",
                    "Can I navigate the search results with arrow keys? Add a test for that, too."
                )
            )
        );
        t.Items.Add(
            new MiniHistory.Message(
                "progress",
                T(
                    "我找到了键盘事件的处理位置。现在按下方向键会移动选中项，按 Enter 打开结果。",
                    "I found the keyboard handler. Arrow keys now move the selection, and Enter opens the highlighted result."
                )
            )
        );
        t.Items.Add(
            new MiniHistory.Message(
                "progress",
                T(
                    "搜索结果为空时，焦点会留在搜索框里。我正在给这个情况补一条回归测试。",
                    "Focus stays in the search field when there are no results. I’m adding a regression test for that case."
                )
            )
        );
        m.History.Turns.Add(t);
        var f = m.History.Feed;
        long time = new DateTimeOffset(
            new DateTime(2026, 4, 9, 10, 24, 51, DateTimeKind.Local)
        ).ToUnixTimeMilliseconds();
        f.Live = new ActivityFeed.Step
        {
            Label = T("修改 Search.test.ts", "Edit Search.test.ts"),
            State = "live",
            At = time,
        };
        f.Recent.Add(
            new ActivityFeed.Step
            {
                Label = T("运行测试", "Run tests"),
                State = "done",
                At = time - 6000,
            }
        );
        f.Recent.Add(
            new ActivityFeed.Step
            {
                Label = T("修改 Search.tsx", "Edit Search.tsx"),
                State = "done",
                At = time - 22000,
            }
        );
        f.Recent.Add(
            new ActivityFeed.Step
            {
                Label = T("读取 Keyboard.ts", "Read Keyboard.ts"),
                State = "done",
                At = time - 49000,
            }
        );
        return m;
    }

    static void Text(Graphics g, string s, float size, int x, int y, bool strong, Color color)
    {
        using (
            var font = new Font(
                Ui.FontFamily,
                size,
                strong ? FontStyle.Bold : FontStyle.Regular,
                GraphicsUnit.Pixel
            )
        )
        using (var brush = new SolidBrush(color))
            g.DrawString(s, font, brush, x, y);
    }

    static GraphicsPath Round(float x, float y, float w, float h, float r)
    {
        var p = new GraphicsPath();
        p.AddArc(x, y, 2 * r, 2 * r, 180, 90);
        p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
        p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90);
        p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
        p.CloseFigure();
        return p;
    }

    internal static void Save(string directory)
    {
        string name = Ui.English ? "en" : "zh";
        using (var panel = Relay.DemoPanel())
            panel.Save(Path.Combine(directory, "handoff-" + name + ".png"), ImageFormat.Png);
        DeskExamples.Save(directory,name);
        using (var wait = Relay.DemoPanel(true))
            wait.Save(Path.Combine(directory, "auto-share-" + name + ".png"),ImageFormat.Png);
        using (var card = new TipCard())
        {
            card.Prepare(Info(), 1.5f, false, 1200);
            card.PointAt(347);
            using (var preview = card.Render())
            using (var image = new Bitmap(1230, 930, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (
                    var fill = new LinearGradientBrush(
                        new Rectangle(0, 0, image.Width, image.Height),
                        Color.FromArgb(241, 248, 248),
                        Color.FromArgb(198, 232, 222),
                        37f
                    )
                )
                    g.FillRectangle(fill, 0, 0, image.Width, image.Height);
                Color ink = Color.FromArgb(27, 43, 45),
                    dim = Color.FromArgb(76, 96, 97),
                    accent = Color.FromArgb(0, 105, 89);
                using (var shadow = Round(62, 94, 450, 755, 30))
                using (var b = new SolidBrush(Color.FromArgb(13, 0, 63, 49)))
                    g.FillPath(b, shadow);
                using (var pane = Round(60, 88, 450, 755, 30))
                using (var b = new SolidBrush(Color.FromArgb(253, 254, 254)))
                    g.FillPath(b, pane);
                Brand.Draw(g, 99, 131, 48);
                Text(g, "ChatRelay", 30, 163, 133, true, ink);
                using (var pen = new Pen(Color.FromArgb(228, 235, 234), 2))
                    g.DrawLine(pen, 99, 215, 462, 215);
                Text(g, T("置顶", "Pinned"), 21, 103, 243, true, dim);
                Text(g, T("每周计划", "Weekly planning"), 24, 105, 300, false, ink);
                using (var row = Round(82, 358, 400, 68, 17))
                using (var b = new SolidBrush(Color.FromArgb(218, 242, 235)))
                    g.FillPath(b, row);
                Text(g, T("优化搜索页面", "Search results"), 24, 103, 374, true, accent);
                using (var pen = new Pen(accent, 3.5f))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawArc(pen, 432, 381, 20, 20, 310, 260);
                }
                Text(g, T("项目", "Projects"), 21, 103, 477, true, dim);
                Text(g, T("设计评审", "Design review"), 24, 105, 533, false, ink);
                Text(g, T("发布清单", "Release checklist"), 24, 105, 600, false, ink);
                Text(g, T("最近", "Recent"), 21, 103, 685, true, dim);
                Text(g, T("写作笔记", "Writing notes"), 24, 105, 741, false, ink);
                g.DrawImageUnscaled(preview, 487, 45);
                image.Save(Path.Combine(directory, "preview-" + name + ".png"), ImageFormat.Png);
            }
            card.Prepare(Info(), 1.5f, true, 1200);
            card.PointAt(255);
            using (var dark = card.Render())
                dark.Save(Path.Combine(directory, "dark-" + name + ".png"), ImageFormat.Png);
        }
    }
}
