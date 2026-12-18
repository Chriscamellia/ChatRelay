using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;

// Rendered at the monitor DPI. The kitten stays anchored when the information
// card expands above or below it, including on a secondary monitor.
struct DeskLayout
{
    internal Rectangle Panel, Icon, Window;
    internal float Scale;
    internal int Slots;
    internal int BoardHeight { get {return HeightFor(Slots);} }
    static int HeightFor(int slots) {return Math.Max(171,94+DeskBoard.RowHeight*slots);}
    internal static Rectangle Fit(Point location,Size size,Rectangle area)
    {
        return new Rectangle(Math.Max(area.Left,Math.Min(area.Right-size.Width,location.X)),
            Math.Max(area.Top,Math.Min(area.Bottom-size.Height,location.Y)),size.Width,size.Height);
    }

    internal static DeskLayout Place(DeskMode mode,float scale,Point corner,Rectangle area,bool expand,bool details,int jobs=0)
    {
        bool strip=mode==DeskMode.Strip;
        Func<int,int> d=n=>(int)Math.Round(n*scale);
        var size=new Size(d(strip?164:128),d(strip?54:138));
        if(corner.X==Int32.MinValue || corner.Y==Int32.MinValue)
            corner=new Point(area.Right-size.Width-d(16),area.Bottom-size.Height-d(16));
        var icon=Fit(corner,size,area);
        var result=new DeskLayout {Icon=icon,Window=icon,Scale=scale};
        if(!expand) return result;
        var big=new Size(d(292),d(details?161:119));
        int room=Math.Max(icon.Top-area.Top,area.Bottom-icon.Bottom);
        if(jobs>0 && d(316)<=area.Width)
        {
            int n=Math.Min(4,jobs);
            while(n>0 && d(HeightFor(n))>room) n--;
            if(n>0)
            {
                result.Slots=n;
                big=new Size(d(316),d(result.BoardHeight));
            }
        }
        if(big.Width>area.Width || big.Height+icon.Height>area.Height) return result;
        int x=icon.Left+icon.Width/2-big.Width/2;
        int y=icon.Top-big.Height;
        if(y<area.Top) y=icon.Bottom;
        if(y+big.Height>area.Bottom) return result;
        result.Panel=Fit(new Point(x,y),big,area);
        result.Window=Rectangle.Union(result.Panel,result.Icon);
        return result;
    }
}

sealed partial class DeskArt : IDisposable
{
    readonly Dictionary<string,Bitmap> cache=new Dictionary<string,Bitmap>();

    internal Bitmap Sprite(DeskMode mode,string pose)
    {
        string name="MewRelay.Kitten."+(mode==DeskMode.Pastry?"pastry":"bonnet")+"."+pose+".png";
        Bitmap bmp;
        if(cache.TryGetValue(name,out bmp)) return bmp;
        using(var stream=typeof(DeskArt).Assembly.GetManifestResourceStream(name))
        {
            if(stream==null) throw new InvalidDataException("Missing embedded kitten.");
            using(var png=new Bitmap(stream))
            {
                bmp=new Bitmap(png.Width,png.Height,PixelFormat.Format32bppPArgb);
                // Ignore image density metadata. DrawImageUnscaled applies
                // the PNG's physical size and can crop part of the face.
                using(var g=Graphics.FromImage(bmp))
                    g.DrawImage(png,new Rectangle(0,0,png.Width,png.Height),0,0,png.Width,png.Height,GraphicsUnit.Pixel);
            }
        }
        cache.Add(name,bmp);
        return bmp;
    }

    static GraphicsPath Shape(float x,float y,float width,float height,float radius)
    {
        float d=Math.Min(Math.Min(width,height),2*radius);
        var p=new GraphicsPath();
        p.AddArc(x,y,d,d,180,90);
        p.AddArc(x+width-d,y,d,d,270,90);
        p.AddArc(x+width-d,y+height-d,d,d,0,90);
        p.AddArc(x,y+height-d,d,d,90,90);
        p.CloseFigure();
        return p;
    }

    static void Pill(Graphics g,Color fill,float x,float y,float w,float h,float r)
    {
        using(var p=Shape(x,y,w,h,r))
        using(var b=new SolidBrush(fill)) g.FillPath(b,p);
    }

    static void Shell(Graphics g,float x,float y,float w,float h,float r,bool dark)
    {
        for(int i=6;i>=1;i--)
            Pill(g,Color.FromArgb(5+(6-i)*2,25,18,13),x-i,y-i*.6f+2,w+2*i,h+1.5f*i,r+i);
        using(var path=Shape(x,y,w,h,r))
        using(var fill=new LinearGradientBrush(new PointF(x,y),new PointF(x,y+h),
            dark?Color.FromArgb(253,52,50,51):Color.FromArgb(254,255,254,250),
            dark?Color.FromArgb(253,34,34,37):Color.FromArgb(253,252,248,242)))
        using(var border=new Pen(dark?Color.FromArgb(68,255,255,255):Color.FromArgb(52,100,76,51),.9f))
        {
            g.FillPath(fill,path);
            g.DrawPath(border,path);
        }
    }

    static Color Accent(DeskPhase kind,bool dark)
    {
        switch(kind)
        {
            case DeskPhase.Waiting: return dark?Color.FromArgb(255,199,120):Color.FromArgb(160,81,15);
            case DeskPhase.Failed: return dark?Color.FromArgb(255,146,142):Color.FromArgb(173,52,44);
            case DeskPhase.Paused:
            case DeskPhase.Idle: return dark?Color.FromArgb(213,192,227):Color.FromArgb(104,82,139);
            default: return dark?Color.FromArgb(124,227,192):Color.FromArgb(12,114,92);
        }
    }

    static void Mark(Graphics g,DeskPhase kind,Color color,float x,float y)
    {
        using(var b=new SolidBrush(Color.FromArgb(28,color)))
            g.FillEllipse(b,x-9,y-9,18,18);
        using(var p=new Pen(color,1.8f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
        {
            if(kind==DeskPhase.Done)
                g.DrawLines(p,new[]{new PointF(x-4,y),new PointF(x-1,y+3),new PointF(x+4,y-3)});
            else if(kind==DeskPhase.Running)
            {
                for(int n=-1;n<=1;n++)
                {
                    int h=n==0?4:2;
                    g.DrawLine(p,x+n*3,y-h,x+n*3,y+h);
                }
            }
            else if(kind==DeskPhase.Paused)
            {
                g.DrawLine(p,x-2.5f,y-3,x-2.5f,y+3);
                g.DrawLine(p,x+2.5f,y-3,x+2.5f,y+3);
            }
            else if(kind==DeskPhase.Checking) g.DrawArc(p,x-4,y-4,8,8,5,270);
            else if(kind==DeskPhase.Idle) g.DrawArc(p,x-4,y-5,8,8,10,160);
            else
            {
                g.DrawLine(p,x,y-4,x,y+.5f);
                g.DrawLine(p,x,y+3.6f,x,y+3.7f);
            }
        }
    }

    static void TextLine(Graphics g,string value,Color c,float size,bool bold,float x,float y,float w,float h,
        bool wrap=false,bool center=false,bool right=false)
    {
        using(var font=new Font(Ui.FontFamily,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(c))
        using(var fmt=new StringFormat{LineAlignment=StringAlignment.Center,
            Alignment=center?StringAlignment.Center:right?StringAlignment.Far:StringAlignment.Near,
            Trimming=StringTrimming.EllipsisCharacter,
            FormatFlags=wrap?StringFormatFlags.LineLimit:StringFormatFlags.NoWrap})
            g.DrawString(value,font,brush,new RectangleF(x,y,w,h),fmt);
    }

    static void Tail(Graphics g,float center,float edge,bool below,bool dark,float right=256)
    {
        float s=below?1:-1;
        float x=Math.Max(36,Math.Min(right,center));
        var fill=dark?(below?Color.FromArgb(34,34,37):Color.FromArgb(52,50,51)):
            below?Color.FromArgb(252,248,242):Color.FromArgb(255,254,250);
        using(var path=new GraphicsPath())
        using(var pen=new Pen(dark?Color.FromArgb(68,255,255,255):Color.FromArgb(52,100,76,51),.8f))
        using(var b=new SolidBrush(fill))
        {
            path.AddBezier(x-12,edge-s*.5f,x-5,edge-s*.5f,x-3,edge+s*8,x,edge+s*8);
            path.AddBezier(x,edge+s*8,x+3,edge+s*8,x+5,edge-s*.5f,x+12,edge-s*.5f);
            g.FillPath(b,path);
            g.DrawPath(pen,path);
        }
    }

    static void DrawCard(Graphics g,DeskStatus state,bool dark,float center,bool below)
    {
        Color ink=dark?Color.WhiteSmoke:Color.FromArgb(44,39,34);
        Color muted=dark?Color.FromArgb(208,201,191):Color.FromArgb(104,95,87);
        Color accent=Accent(state.Phase,dark);
        bool detail=state.Title!="" || state.Detail!="";
        int height=detail?145:103;
        Shell(g,8,6,276,height,20,dark);
        Tail(g,center,below?height+6:6,below,dark);
        Mark(g,state.Phase,accent,32,29);
        TextLine(g,state.Label,accent,12.5f,true,47,16,121,26);
        var side=state.Phase==DeskPhase.Waiting?state.Reason:
            state.Phase==DeskPhase.Running && state.Elapsed!=""?state.Elapsed:"MewRelay";
        TextLine(g,side,muted,11.4f,true,169,16,98,26,false,false,true);
        if(detail)
        {
            TextLine(g,state.Title==""?state.Summary:state.Title,ink,14.4f,true,24,42,244,24);
            TextLine(g,state.Detail==""?state.Summary:state.Detail,muted,12.7f,false,24,67,244,44,true);
        }
        else TextLine(g,state.Summary,ink,14,true,24,41,244,27);
        using(var line=new Pen(Color.FromArgb(37,muted),.9f))
            g.DrawLine(line,24,height-31,268,height-31);
        TextLine(g,Ui.T("单击看任务   ·   右键关闭提醒","Click for Activity   ·   Right-click to hide"),
            muted,10.9f,false,20,height-29,252,32,false,true);
    }

    internal Bitmap Draw(DeskMode mode,DeskStatus state,DeskLayout layout,float scale,bool dark,string pose,DeskBoard board=null)
    {
        var bmp=new Bitmap(layout.Window.Width,layout.Window.Height,PixelFormat.Format32bppPArgb);
        try
        {
            using(var g=Graphics.FromImage(bmp))
            {
                g.SmoothingMode=SmoothingMode.AntiAlias;
                g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=PixelOffsetMode.HighQuality;
                g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                Color accent=Accent(state.Phase,dark);
                g.TranslateTransform(layout.Icon.Left-layout.Window.Left,layout.Icon.Top-layout.Window.Top);
                g.ScaleTransform(scale,scale);
                if(mode!=DeskMode.Strip)
                {
                    for(int i=5;i>0;i--)
                        using(var shadow=new SolidBrush(Color.FromArgb(8,77,51,28)))
                            g.FillEllipse(shadow,29-i*2,99-i,70+4*i,9+2*i);
                    var sprite=Sprite(mode,pose);
                    g.DrawImage(sprite,new RectangleF(10,0,108,108),new RectangleF(0,0,sprite.Width,sprite.Height),GraphicsUnit.Pixel);
                    Shell(g,9,100,110,29,14.5f,dark);
                    Mark(g,state.Phase,accent,25,114.5f);
                    TextLine(g,state.Label,accent,12,true,36,101,79,27,false,true);
                }
                else
                {
                    Shell(g,7,6,150,38,19,dark);
                    Mark(g,state.Phase,accent,27,25);
                    TextLine(g,state.Label,accent,12.5f,true,41,10,96,30,false,true);
                    using(var pen=new Pen(Color.FromArgb(150,accent),1.5f))
                        g.DrawLines(pen,new[]{new PointF(137,22),new PointF(140,25),new PointF(137,28)});
                }
                if(!layout.Panel.IsEmpty)
                {
                    g.ResetTransform();
                    g.TranslateTransform(layout.Panel.Left-layout.Window.Left,layout.Panel.Top-layout.Window.Top);
                    g.ScaleTransform(scale,scale);
                    float center=(layout.Icon.Left+layout.Icon.Width/2-layout.Panel.Left)/scale;
                    bool above=layout.Panel.Bottom<=layout.Icon.Top;
                    if(board!=null && layout.Slots>0 && state.Jobs.Count>0)
                        DrawBoard(g,state,layout,board,dark,center,above);
                    else DrawCard(g,state,dark,center,above);
                }
            }
            return bmp;
        }
        catch {bmp.Dispose();throw;}
    }

    public void Dispose()
    {
        foreach(var b in cache.Values) b.Dispose();
        cache.Clear();
    }
}
