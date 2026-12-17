using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

static class MenuScan
{
    static OcrEngine engine;

    public static void Warm()
    {
        try
        {
            if (engine == null)
                engine = OcrEngine.TryCreateFromUserProfileLanguages();
        }
        catch { }
    }

    // Reads a temporary crop of the open context menu, never the clipboard or the sidebar database.
    public static async Task<Point> Find(Bitmap p, bool submenu, bool link = true)
    {
        var initial=await Recognize(p,submenu,link);
        if(!initial.IsEmpty || p.Width>1450 || p.Height>2320) return initial;
        // Scale the same frame, never move the cursor for an OCR retry.
        // Small GDI glyphs can merge at high DPI. Try a reduced negative
        // frame for those cases. All retries still require the actual label.
        var scales=new[]{1.5f,2f,.72f,.75f,2.25f,3f};
        for(int pass=0;pass<scales.Length;pass++)
        {
            float factor=scales[pass];
            if(p.Width*factor>3800 || p.Height*factor>3800) continue;
            using(var resized=new Bitmap((int)(p.Width*factor),(int)(p.Height*factor),PixelFormat.Format32bppRgb))
            {
                using(var g=Graphics.FromImage(resized))
                {
                    g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                    g.DrawImage(p,new Rectangle(0,0,resized.Width,resized.Height));
                }
                var result=await Recognize(resized,submenu,link,pass==2 || pass==3);
                if(!result.IsEmpty) return new Point((int)(result.X/factor),(int)(result.Y/factor));
            }
        }
        return Point.Empty;
    }

    internal static bool LinkLabel(string line, string menu)
    {
        if (Regex.IsMatch(line, "深度链接|深度連結|深層連結|deeplink|ディープリンク|딥링크|^复制[深度]?链接$|^複製[深層]?連結$"))
            return true;
        // With small Chinese glyphs Windows OCR sometimes splits 链 into
        // 钅 and 连 and loses the left radical of 接. Only use that specific
        // reading inside a corroborated Copy submenu. Never infer by position.
        return menu.Contains("复制工作目录") && menu.Contains("复制为markdown") &&
               Regex.IsMatch(line, "^复制深度钅(?:连|凿)?[接妾]$");
    }

    static async Task<Point> Recognize(Bitmap p,bool submenu,bool link,bool invert=false)
    {
        Warm();
        if (engine == null)
            throw new InvalidOperationException(
                Ui.T("缺少 Windows OCR 语言包", "Windows OCR is unavailable")
            );
        var rect = new Rectangle(0, 0, p.Width, p.Height);
        var bmp = p.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] data = new byte[bmp.Stride * bmp.Height];
        try { Marshal.Copy(bmp.Scan0, data, 0, data.Length); }
        finally { p.UnlockBits(bmp); }
        if(invert)
        {
            for(int i=0;i<data.Length;i+=4)
            {
                data[i]^=255;
                data[i+1]^=255;
                data[i+2]^=255;
            }
        }
        using (var wr = new Windows.Storage.Streams.DataWriter())
        {
            wr.WriteBytes(data);
            using (
                var im = SoftwareBitmap.CreateCopyFromBuffer(
                    wr.DetachBuffer(),
                    BitmapPixelFormat.Bgra8,
                    p.Width,
                    p.Height,
                    BitmapAlphaMode.Ignore
                )
            )
            {
                var op = engine.RecognizeAsync(im);
                int n = 0;
                while (op.Status == Windows.Foundation.AsyncStatus.Started)
                {
                    if (++n > 260)
                    {
                        op.Cancel();
                        return Point.Empty;
                    }
                    await Task.Delay(5);
                }
                var res = op.GetResults();
                var text = res.Text.Replace(" ", "").ToLowerInvariant();
                if (
                    !submenu
                    && !Regex.IsMatch(text, "重命名|置顶|新窗口|归档|rename|archive|newwindow|分支|置頂|重新命名|封存|名前の変更|アーカイブ|ピン留め|이름바꾸기|보관|고정")
                )
                    return Point.Empty;
                if (
                    submenu
                    && !Regex.IsMatch(
                        text,
                        "深度链接|深度連結|深層連結|工作目录|工作目錄|workingdirectory|deeplink|复制为|copyas|複製為|markdown|ディープリンク|작업디렉터리|딥링크|リンクをコピー"
                    )
                )
                    return Point.Empty;
                foreach (var line in res.Lines)
                {
                    string t = Regex.Replace(line.Text.ToLowerInvariant(), @"\s+", "");
                    if (submenu)
                    {
                        if (
                            link
                                ? !LinkLabel(t,text)
                                : !t.Contains("markdown")
                        )
                            continue;
                        // Windows OCR may split one English label into several tokens.
                        var words = line.Words.Where(x => x.BoundingRect.Width > 0).ToList();
                        if (words.Count == 0)
                            continue;
                        var label = words.First().BoundingRect;
                        var last = words.Last().BoundingRect;
                        if (Math.Abs(last.Y - label.Y) > label.Height)
                            continue;
                        return new Point(
                            (int)(label.X + Math.Min(68, (last.X + last.Width - label.X) / 2)),
                            (int)(label.Y + label.Height / 2)
                        );
                    }
                    else if (!Regex.IsMatch(t, @"(?:复制|複製|copy|コピー|복사)[>〉》›」\|]*$"))
                        continue;
                    foreach (var word in line.Words)
                    {
                        var w = word.Text.ToLowerInvariant();
                        if (!Regex.IsMatch(w, "复|複|制|製|copy|コピー|복사"))
                            continue;
                        var box = word.BoundingRect;
                        return new Point((int)(box.X + box.Width / 2), (int)(box.Y + box.Height / 2));
                    }
                }
            }
        }
        return Point.Empty;
    }
}
