using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Only synthetic content is shown in the guide. All cards, status chips
// and poses use the same renderer as the installed companion.
static class DeskExamples
{
    internal static DeskStatus Task(bool waiting)
    {
        return new DeskStatus
        {
            Phase=waiting?DeskPhase.Waiting:DeskPhase.Running,Running=waiting?1:3,Waiting=waiting?1:0,
            Title=waiting?Ui.T("移动端结算页","Mobile checkout"):Ui.T("整理产品手册","Product handbook"),
            Detail=waiting?Ui.T("手机上要把订单摘要固定在底部吗？","Keep the order summary pinned on mobile?"):
                Ui.T("正在编辑  ·  Quickstart.md","Editing  ·  Quickstart.md"),
            Reason=waiting?Ui.T("等你回复","Your turn"):"",
            Elapsed="00:03:24"
        };
    }

    internal static DeskStatus Running()
    {
        var state=new DeskStatus {Phase=DeskPhase.Running,Running=2};
        state.Jobs.Add(new DeskJob{Title=Ui.T("整理产品手册","Product handbook"),Key="handbook#1",
            Elapsed="00:03:24",Spinner=true,State=Ui.T("进行中","Running"),
            Activity=Ui.T("正在编辑  ·  Quickstart.md","Editing  ·  Quickstart.md")});
        state.Jobs.Add(new DeskJob{Title=Ui.T("移动端结算页","Mobile checkout"),Key="checkout#2",
            Elapsed="00:01:08",Spinner=true,State=Ui.T("进行中","Running"),
            Activity=Ui.T("正在运行测试","Running tests")});
        return state;
    }

    internal static void Save(string directory,string name)
    {
        const int panel=690,height=908;
        using(var art=new DeskArt())
        using(var image=new Bitmap(panel*2,height,PixelFormat.Format32bppPArgb))
        using(var g=Graphics.FromImage(image))
        {
            for(int i=0;i<2;i++)
            {
                bool dark=i==1;
                var box=new Rectangle(i*panel,0,panel,height);
                var top=dark?Color.FromArgb(38,47,54):Color.FromArgb(251,237,215);
                var bottom=dark?Color.FromArgb(84,87,100):Color.FromArgb(222,238,225);
                using(var gradient=new LinearGradientBrush(box,top,bottom,64)) g.FillRectangle(gradient,box);
                var style=dark?DeskMode.Bonnet:DeskMode.Pastry;
                var state=Running();
                var board=new DeskBoard();
                var conversation=Demo.Info();
                state.Jobs[0].Title=conversation.Title;
                if(!dark)
                {
                    var preview=DeskLayout.Place(style,2,new Point(box.Left+(panel-256)/2,506),box,true,false,state.Jobs.Count);
                    board.Bind(state.Jobs,preview.Slots);
                    board.Hot=state.Jobs[0].Key;
                    using(var surface=art.Draw(style,state,preview,2,false,"work",board))
                        g.DrawImageUnscaled(surface,preview.Window.Location);
                }
                else
                {
                    const float scale=1.31f;
                    conversation.History.Feed.Running.Add(conversation.History.Feed.Live);
                    var icon=DeskLayout.Place(style,scale,new Point(box.Left+(panel-168)/2,710),box,false,false);
                    using(var surface=art.Draw(style,state,icon,scale,true,"tap"))
                        g.DrawImageUnscaled(surface,icon.Window.Location);
                    using(var card=new TipCard{Pinned=true,ListAction=()=>{}})
                    {
                        card.Prepare(conversation,scale,true,696);
                        using(var surface=card.Render())
                            g.DrawImageUnscaled(surface,box.Left+(panel-surface.Width)/2,icon.Icon.Top-surface.Height);
                    }
                }
            }
            image.Save(Path.Combine(directory,"desktop-"+name+".png"),ImageFormat.Png);
        }
    }
}
