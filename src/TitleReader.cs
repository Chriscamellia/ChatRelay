using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Forms;

// Read an accessible row name without invoking, focusing, selecting or
// scrolling any element. Keep provider calls off the tray window thread.
sealed class SidebarRow
{
    public string Name;
    public string ChatId = "";

    internal SidebarHint Hint;

    internal static string Identity(string value)
    {
        var hint=SidebarHint.Parse(value);
        return hint.Kind==SidebarKind.Cloud?"":hint.Id;
    }

    static SidebarHint RowHint(AutomationElement element)
    {
        var current=element.Current;
        var hint=SidebarHint.Parse(current.AutomationId);
        if(current.ControlType==ControlType.Hyperlink && !current.IsPassword)
        {
            try
            {
                object value;
                if(element.TryGetCurrentPattern(ValuePattern.Pattern,out value))
                    hint=SidebarHint.Combine(hint,SidebarHint.Parse(((ValuePattern)value).Current.Value));
            }
            catch { /* Some providers expose a name only. */ }
        }
        return hint;
    }

    internal bool CloudOnly
    {
        get { return Hint!=null && (Hint.Kind==SidebarKind.Cloud || Hint.Kind==SidebarKind.Shared ||
            Hint.Kind==SidebarKind.Conflict); }
    }

    public int Top,
        Bottom;
    public int Center
    {
        get { return (Top + Bottom) / 2; }
    }

    public bool Contains(int y)
    {
        return y >= Top && y < Bottom;
    }

    static int busy;

    static bool OwnsPoint(IntPtr host, Point p)
    {
        return host != IntPtr.Zero
            && host == Native.GetForegroundWindow()
            && Native.GetAncestor(Native.WindowFromPoint(p), 2) == host;
    }

    static bool ValidTitle(string text)
    {
        return text != null && text.Length > 0 && text.Length <= 512 && !text.Contains("\n");
    }

    static SidebarRow Item(AutomationElement item, int pid, Rectangle sidebar, Point p, float scale)
    {
        var c = item.Current;
        var rect = c.BoundingRectangle;
        if (
            rect.IsEmpty
            || rect.Height < scale * 14
            || rect.Height > scale * 52
            || rect.Width < scale * 80
            || rect.Left < sidebar.Left - 2 * scale
            || rect.Right > sidebar.Right + 12 * scale
            || !rect.Contains(p.X, p.Y)
            || c.ProcessId != pid
            || c.IsOffscreen
        )
            return null;
        string title = (c.Name ?? "").Trim();
        var identity = RowHint(item);
        // The list item's accessible name can also include project, status and
        // shortcut text. The wide button inside it has the actual uncut title.
        var buttons = item.FindAll(
            TreeScope.Descendants,
            new OrCondition(
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Hyperlink)
            )
        );
        double width = 48 * scale;
        foreach (AutomationElement button in buttons)
        {
            var b = button.Current;
            var r = b.BoundingRectangle;
            if (
                r.IsEmpty
                || r.Width <= width
                || r.Left < rect.Left - scale * 2
                || r.Right > rect.Right + scale * 2
                || Math.Abs(r.Top + r.Height / 2 - rect.Top - rect.Height / 2) > scale * 6
                || b.IsOffscreen
                || b.ProcessId != pid
            )
                continue;
            string text = (b.Name ?? "").Trim();
            if (ValidTitle(text))
            {
                title = text;
                identity=SidebarHint.Combine(identity,RowHint(button));
                width = r.Width;
            }
        }
        if (!ValidTitle(title))
            return null;
        return new SidebarRow
        {
            Name = title,
            Hint=identity,
            ChatId = identity.Kind==SidebarKind.Cloud?"":identity.Id,
            Top = (int)Math.Floor(rect.Top),
            Bottom = (int)Math.Ceiling(rect.Bottom),
        };
    }

    static SidebarRow FromGroup(AutomationElement group, int pid, Rectangle sidebar, Point p, float scale)
    {
        var members = group.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem)
        );
        SidebarRow best = null;
        foreach (AutomationElement member in members)
        {
            if (!member.Current.BoundingRectangle.Contains(p.X, p.Y))
                continue;
            var row = Item(member, pid, sidebar, p, scale);
            if (row != null && (best == null || Math.Abs(row.Center - p.Y) < Math.Abs(best.Center - p.Y)))
                best = row;
        }
        return best;
    }

    static SidebarRow Read(IntPtr host, Rectangle sidebar, Point p, float scale)
    {
        try
        {
            if (!sidebar.Contains(p) || !OwnsPoint(host, p))
                return null;
            // Stay within the same row but away from its animated status / menu.
            var hit = new Point(sidebar.Left + Math.Min(sidebar.Width / 2, (int)(96 * scale)), p.Y);
            if (!OwnsPoint(host, hit))
                return null;
            int pid = Native.Pid(host);
            var e = AutomationElement.FromPoint(new System.Windows.Point(hit.X, hit.Y));
            SidebarRow candidate = null;
            for (int depth = 0; depth < 7 && e != null; depth++, e = TreeWalker.RawViewWalker.GetParent(e))
            {
                var c = e.Current;
                if (c.ProcessId != pid)
                    return null;
                var bounds = c.BoundingRectangle;
                if (bounds.IsEmpty)
                    break;
                if (bounds.Height > scale * 55)
                {
                    if (
                        candidate == null
                        && bounds.Left >= sidebar.Left - scale * 2
                        && bounds.Right <= sidebar.Right + scale * 12
                        && bounds.Width > scale * 80
                    )
                        candidate = FromGroup(e, pid, sidebar, hit, scale);
                    break;
                }
                if (
                    bounds.Width < 80 * scale
                    || bounds.Height < 12 * scale
                    || bounds.Left < sidebar.Left - scale * 2
                    || bounds.Right > sidebar.Right + scale * 12
                    || !bounds.Contains(hit.X, hit.Y)
                    || c.IsOffscreen
                )
                    continue;
                var type = c.ControlType;
                if (type == ControlType.ListItem)
                {
                    var rowItem=Item(e,pid,sidebar,hit,scale);
                    if(rowItem!=null && candidate!=null)
                    {
                        rowItem.Hint=SidebarHint.Combine(rowItem.Hint,candidate.Hint);
                        rowItem.ChatId=rowItem.CloudOnly?"":rowItem.Hint.Id;
                    }
                    candidate=rowItem??candidate;
                    break;
                }
                if (type != ControlType.Group && type != ControlType.Button && type != ControlType.Hyperlink)
                    continue;
                string title = (c.Name ?? "").Trim();
                if (!ValidTitle(title))
                    continue;
                var hint=RowHint(e);
                var row = new SidebarRow
                {
                    Name = title,
                    Hint=hint,
                    ChatId=hint.Kind==SidebarKind.Cloud?"":hint.Id,
                    Top = (int)Math.Floor(bounds.Top),
                    Bottom = (int)Math.Ceiling(bounds.Bottom),
                };
                if (!row.Contains(p.Y) || Math.Abs(p.Y - row.Center) > 19 * scale)
                    continue;
                if (candidate == null || type == ControlType.Group && bounds.Height >= 24 * scale)
                {
                    if(candidate!=null)
                    {
                        row.Hint=SidebarHint.Combine(row.Hint,candidate.Hint);
                        row.ChatId=row.CloudOnly?"":row.Hint.Id;
                    }
                    candidate=row;
                }
            }
            return OwnsPoint(host, p) ? candidate : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static async Task<SidebarRow> Lookup(IntPtr host, Rectangle sidebar, Point p, float scale)
    {
        if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
            return null;
        var query = Task.Run(() =>
        {
            try
            {
                return Read(host, sidebar, p, scale);
            }
            finally
            {
                Interlocked.Exchange(ref busy, 0);
            }
        });
        if (await Task.WhenAny(query, Task.Delay(240)) != query)
            return null;
        return await query;
    }
}

// A local second check when Windows OCR misses short names or font ligatures.
// The cache contains rendered title masks, never captured rows or message bodies.
sealed class TitleReader
{
    sealed class Mask
    {
        public int W,
            H;
        public byte[] Ink;

        public static Mask Get(Bitmap src, Rectangle area)
        {
            var data = src.LockBits(area, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            int w = area.Width,
                h = area.Height;
            var pixels = new byte[data.Stride * h];
            try
            {
                Marshal.Copy(data.Scan0, pixels, 0, pixels.Length);
            }
            finally
            {
                src.UnlockBits(data);
            }
            int minX = w,
                minY = h,
                maxX = 0,
                maxY = 0;
            int bg = pixels[(h / 2) * data.Stride + 1];
            var map = new byte[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int intensity = Math.Abs(pixels[y * data.Stride + 4 * x + 1] - bg);
                if (intensity < 40)
                    continue;
                map[y * w + x] = (byte)Math.Min(255, (intensity - 32) * 2);
                if (intensity < 63)
                    continue;
                minX = Math.Min(minX, x);
                maxX = Math.Max(maxX, x);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
            if (maxX - minX < 3 || maxY - minY < 4)
                return null;
            int width = maxX - minX + 1,
                height = maxY - minY + 1;
            var mask = new Mask
            {
                W = width,
                H = height,
                Ink = new byte[width * height],
            };
            for (int y = 0; y < height; y++)
                Buffer.BlockCopy(map, (y + minY) * w + minX, mask.Ink, y * width, width);
            return mask;
        }

        public double Score(Mask candidate, float scale)
        {
            if (candidate == null || Math.Abs(H - candidate.H) > scale * 3)
                return 0;
            int diff = candidate.W - W;
            bool cut = diff > scale * 6 && W >= scale * 174;
            if (!cut && Math.Abs(diff) > Math.Max(scale * 3, W * .05))
                return 0;
            int length = cut ? W - (int)(scale * 18) : Math.Min(W, candidate.W);
            double best = 0;
            for (int shift = -1; shift <= 1; shift++)
            for (int dy = -1; dy <= 1; dy++)
            {
                long sum = 0,
                    a = 0,
                    b = 0;
                for (int y = 0; y < H; y++)
                {
                    int other = y + dy;
                    if (other < 0 || other >= candidate.H)
                        continue;
                    int left = y * W,
                        right = other * candidate.W + shift;
                    for (int x = 1; x < length - 1; x += 2)
                    {
                        int f = Ink[left + x],
                            t = candidate.Ink[right + x];
                        sum += f * t;
                        a += f * f;
                        b += t * t;
                    }
                }
                if (a > 0 && b > 0)
                    best = Math.Max(best, sum / Math.Sqrt((double)a * b));
            }
            return best;
        }

        // Corroborate an OCR prefix using the visible glyphs, excluding the
        // trailing fade and menu. A small independent offset per band tolerates
        // fractional character spacing between Chromium and Windows GDI.
        public double PrefixScore(Mask other, float dpi)
        {
            if (other == null || Math.Abs(H - other.H) > dpi * 3 || W < dpi * 82 || W > other.W + dpi * 13)
                return 0;
            int span = Math.Min((int)(119 * dpi), Math.Min(W, other.W) - (int)(16 * dpi));
            int step = (int)(27 * dpi),
                parts = 0;
            double similarity = 0;
            for (int left = 2; left + step / 2 < span; left += step)
            {
                double best = 0;
                for (int dy = -2; dy <= 2; dy++)
                for (int dx = -3; dx <= 3; dx++)
                {
                    long sum = 0,
                        a = 0,
                        b = 0;
                    for (int y = 0; y < H; y++)
                    {
                        if (y + dy < 0 || y + dy >= other.H)
                            continue;
                        int src = y * W,
                            dst = (y + dy) * other.W;
                        for (int x = left; x < Math.Min(left + step, span); x++)
                        {
                            if (x + dx < 0 || x + dx >= other.W)
                                continue;
                            int p = Ink[src + x],
                                q = other.Ink[dst + x + dx];
                            sum += p * q;
                            a += p * p;
                            b += q * q;
                        }
                    }
                    if (a > 0 && b > 0)
                        best = Math.Max(best, sum / Math.Sqrt((double)a * b));
                }
                parts++;
                similarity += best;
            }
            return parts < 2 ? 0 : similarity / parts;
        }
    }

    Dictionary<string, Mask> titles = new Dictionary<string, Mask>();
    float cachedScale;
    string scope;
    bool allow;
    DateTime expire;

    void Prepare(float scale, bool permit, string owner)
    {
        if (scope == owner && allow == permit && scale == cachedScale && DateTime.UtcNow < expire)
            return;
        var names = ChatData.PreviewTitles(permit, owner);
        var next = new Dictionary<string, Mask>();
        using (var bitmap = new Bitmap((int)(354 * scale), (int)(36 * scale)))
        using (var g = Graphics.FromImage(bitmap))
        using (var font = new Font(Ui.FontFamily, 14 * scale, GraphicsUnit.Pixel))
        {
            var rect = new Rectangle(Point.Empty, bitmap.Size);
            foreach (string name in names)
            {
                g.Clear(Color.White);
                TextRenderer.DrawText(
                    g,
                    name,
                    font,
                    new Rectangle(8, 0, rect.Width - 12, rect.Height),
                    Color.FromArgb(48, 49, 51),
                    TextFormatFlags.NoPadding
                        | TextFormatFlags.VerticalCenter
                        | TextFormatFlags.SingleLine
                        | TextFormatFlags.NoPrefix
                );
                next[name] = Mask.Get(bitmap, rect);
            }
        }
        titles = next;
        scope = owner;
        allow = permit;
        cachedScale = scale;
        expire = DateTime.UtcNow.AddSeconds(30);
    }

    static bool Enough(string s)
    {
        return s.Length >= 9 || s.Length >= 6 && s.Count(c => c >= '\u3400' && c <= '\u9fff') >= 5;
    }

    internal static string UniquePrefix(IEnumerable<string> observed, IEnumerable<string> labels)
    {
        string result = null;
        foreach (string line in observed.Distinct())
        {
            string text = ChatData.Normalize(line.Replace('×', 'x'));
            for (int n = text.Length; n >= text.Length - 2 && n >= 6; n--)
            {
                string stem = text.Substring(0, n);
                if (!Enough(stem))
                    break;
                var hits = labels
                    .Where(name => ChatData.Normalize(name).StartsWith(stem, StringComparison.Ordinal))
                    .Take(2)
                    .ToList();
                if (hits.Count > 1)
                    break;
                if (hits.Count == 0)
                    continue;
                if (result != null && result != hits[0])
                    return null;
                result = hits[0];
                break;
            }
        }
        return result;
    }

    public BubbleInfo Match(
        Bitmap frame,
        Rectangle box,
        int center,
        float dpi,
        bool permit,
        IEnumerable<string> observed = null
    )
    {
        var owner = ChatData.Owner();
        if (owner.Length != 64)
            return null;
        var area = Rectangle.FromLTRB(
            box.Left,
            Math.Max(0, center - (int)(12 * dpi)),
            box.Right,
            Math.Min(frame.Height, center + (int)(12 * dpi))
        );
        var ink = Mask.Get(frame, area);
        if (ink == null || ink.H < dpi * 6 || ink.H > dpi * 21)
            return null;
        Prepare(dpi, permit, owner);
        string name = null;
        double best = 0,
            runner = 0;
        foreach (var candidate in titles)
        {
            double score = ink.Score(candidate.Value, dpi);
            if (score > best)
            {
                runner = best;
                best = score;
                name = candidate.Key;
            }
            else if (score > runner)
                runner = score;
        }
        if (name == null || best < .81 || best - runner < .09)
        {
            if (observed == null)
                return null;
            name = UniquePrefix(observed, titles.Keys);
            if (name == null)
                return null;
            double score = ink.PrefixScore(titles[name], dpi);
            if (score < .63)
                return null;
            if (
                score < .76
                && titles.Any(pair => pair.Key != name && ink.PrefixScore(pair.Value, dpi) >= score - .065)
            )
                return null;
        }
        if (ChatData.Owner() != owner)
            return null;
        return ChatData.Hover(name, permit, false, true);
    }
}
