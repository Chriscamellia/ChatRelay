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
        Warm();
        if (engine == null)
            throw new InvalidOperationException(
                Ui.T("缺少 Windows OCR 语言包", "Windows OCR is unavailable")
            );
        var rect = new Rectangle(0, 0, p.Width, p.Height);
        var bmp = p.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        byte[] data = new byte[bmp.Stride * bmp.Height];
        Marshal.Copy(bmp.Scan0, data, 0, data.Length);
        p.UnlockBits(bmp);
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
                    && !Regex.IsMatch(text, "重命名|置顶|新窗口|归档|rename|archive|newwindow|分支|置頂")
                )
                    return Point.Empty;
                if (
                    submenu
                    && !Regex.IsMatch(
                        text,
                        "深度链接|深度連結|深層連結|工作目录|工作目錄|workingdirectory|deeplink|复制为|copyas|複製為"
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
                                ? !Regex.IsMatch(t, "深度链接|深度連結|深層連結|deeplink")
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
                    else if (!Regex.IsMatch(t, @"(?:复制|複製|copy)[>〉》›」\|]*$"))
                        continue;
                    foreach (var word in line.Words)
                    {
                        var w = word.Text.ToLowerInvariant();
                        if (!Regex.IsMatch(w, "复|複|制|製|copy"))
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
