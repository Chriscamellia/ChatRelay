using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// The EXE, installer and UI share one set of Windows icon resources.
static class Brand
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHDefExtractIcon(
        string path,
        int index,
        uint flags,
        out IntPtr large,
        IntPtr small,
        uint size
    );

    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr icon);

    internal static Icon Load(int size)
    {
        IntPtr handle;
        int result = SHDefExtractIcon(Application.ExecutablePath, 0, 0, out handle, IntPtr.Zero, (uint)size);
        try
        {
            if (result == 0 && handle != IntPtr.Zero)
                using (var borrowed = Icon.FromHandle(handle))
                    return (Icon)borrowed.Clone();
            return Icon.ExtractAssociatedIcon(Application.ExecutablePath)
                ?? (Icon)SystemIcons.Application.Clone();
        }
        finally
        {
            if (handle != IntPtr.Zero)
                DestroyIcon(handle);
        }
    }

    static Bitmap Read(int size)
    {
        using (var icon = Load(size))
            return icon.ToBitmap();
    }

    // Cache these small bitmaps so live activity updates never reopen the executable.
    static readonly Bitmap Compact = Read(24);
    static readonly Bitmap Full = Read(128);

    internal static void Draw(Graphics g, int x, int y, int size, float scale = 1)
    {
        var state = g.Save();
        try
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            g.DrawImage(size * scale <= 24 ? Compact : Full, x, y, size, size);
        }
        finally
        {
            g.Restore(state);
        }
    }
}
