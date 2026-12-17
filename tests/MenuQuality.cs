using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

// Optional, since Windows OCR language packs are not present on every runner.
// This only reads generated bitmaps; it never opens a menu or captures a screen.
static partial class Suite
{
    static Bitmap MenuSample(string[] labels,float dpi,bool dark,bool renderer)
    {
        int w=(int)(282*dpi),h=(int)((labels.Length*36+18)*dpi);
        Bitmap b=new Bitmap(w,h,PixelFormat.Format32bppRgb);
        using(var g=Graphics.FromImage(b))
        using(var f=new Font("Microsoft YaHei UI",14*dpi,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(dark?Color.White:Color.FromArgb(36,37,40)))
        {
            g.Clear(dark?Color.FromArgb(33,35,38):Color.White);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            for(int i=0;i<labels.Length;i++)
                if(renderer)
                    TextRenderer.DrawText(g,labels[i],f,new Rectangle((int)(18*dpi),(int)((9+i*36)*dpi),w-24,
                        (int)(36*dpi)),brush.Color,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|
                        TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine);
                else
                    g.DrawString(labels[i],f,brush,18*dpi,(16+i*36)*dpi);
        }
        return b;
    }
    static int Menus()
    {
        int hits=0,misses=0,wrong=0;
        foreach(bool renderer in new[]{false,true})
        foreach(bool zh in new[]{false,true})
        foreach(bool dark in new[]{false,true})
        foreach(float dpi in new[]{1f,1.25f,1.5f,2f})
        {
            var rows=zh?new[]{"置顶","重命名","复制","在新窗口打开","归档"}:new[]{"Pin","Rename","Copy","Open in new window","Archive"};
            var actions=zh?new[]{"复制深度链接","复制工作目录","复制为 Markdown"}:new[]{"Copy deep link","Copy working directory","Copy as Markdown"};
            using(var a=MenuSample(rows,dpi,dark,renderer))
            using(var b=MenuSample(actions,dpi,dark,renderer))
            {
                var points=new[]{MenuScan.Find(a,false).GetAwaiter().GetResult(),
                    MenuScan.Find(b,true,true).GetAwaiter().GetResult(), MenuScan.Find(b,true,false).GetAwaiter().GetResult()};
                for(int i=0;i<3;i++)
                {
                    int row=i==1?0:2;
                    if(points[i].IsEmpty)
                    {
                        misses++;
                        Console.WriteLine("Miss {0}/{1}/{2}/{3}x/action {4}",renderer?"GDI":"GDI+",zh?"zh":"en",dark?"dark":"light",dpi,i);
                    }
                    else if(points[i].Y/dpi>=9+row*36 && points[i].Y/dpi<9+(row+1)*36) hits++;
                    else wrong++;
                }
            }
        }
        Console.WriteLine("Windows OCR on synthetic menus: {0} correct, {1} no match, {2} wrong row",hits,misses,wrong);
        return wrong==0?0:1;
    }
}
