using System;
using System.Drawing;
using System.Linq;

sealed partial class DeskArt
{
    static void DrawBoard(Graphics g,DeskStatus state,DeskLayout layout,DeskBoard board,
        bool dark,float center,bool above)
    {
        Color ink=dark?Color.WhiteSmoke:Color.FromArgb(44,39,34);
        Color muted=dark?Color.FromArgb(208,201,191):Color.FromArgb(107,97,89);
        Color accent=Accent(state.Phase,dark);
        int height=layout.BoardHeight;
        int footer=height-48;
        Shell(g,8,6,300,height-16,20,dark);
        Tail(g,center,above?height-10:6,above,dark,278);
        using(var line=new Pen(Color.FromArgb(42,muted),.85f))
            g.DrawLine(line,25,footer,291,footer);
        TextLine(g,Ui.T("任务中心  ›","Activity  ›"),board.Hot==DeskBoard.Hub?accent:muted,
            12,true,192,13,97,30,false,false,true);
        var selected=state.Jobs.FirstOrDefault(t=>t.Key==board.Selected);
        if(selected!=null)
        {
            TextLine(g,Ui.T("‹  返回列表","‹  All tasks"),accent,12.5f,true,26,13,148,30);
            TextLine(g,selected.Title,ink,14.5f,true,25,41,266,26);
            var shade=Accent(selected.Phase,dark);
            Mark(g,selected.Phase,shade,35,81);
            TextLine(g,selected.State,shade,12.5f,true,52,68,140,26);
            TextLine(g,selected.Elapsed,muted,12.2f,false,190,68,100,26,false,false,true);
            string info=board.Loading?Ui.T("正在读取本机记录…","Reading local records…"):selected.Activity;
            if(info=="") info=selected.Phase==DeskPhase.Done?Ui.T("本轮已完成，查看最终回复","Turn complete. Review the reply"):
                selected.Phase==DeskPhase.Paused?Ui.T("已暂停，尚未完成","Paused before completion"):
                selected.Phase==DeskPhase.Failed?Ui.T("本轮失败","Turn failed"):selected.Waiting?Ui.T("请在原聊天中处理","Review in the original chat"):
                Ui.T("等待操作记录","Waiting for activity");
            TextLine(g,info,ink,12.7f,false,25,94,266,footer-96,true);
            string source=selected.Spinner?Ui.T("侧栏正在转圈","Sidebar is spinning"):
                Ui.T("本机记录","Local history");
            if(selected.Tag!="") source+="  ·  "+selected.Tag;
            TextLine(g,source,muted,11.2f,false,25,footer,262,36,false,true);
            return;
        }
        Mark(g,state.Phase,accent,33,29);
        string label=state.Running>0 && state.Waiting>0?state.Summary:state.Label;
        TextLine(g,label,accent,state.Running>0 && state.Waiting>0?11.5f:13.1f,true,49,14,149,29);
        for(int i=0;i<layout.Slots;i++)
        {
            var job=board.Row(state.Jobs,layout.Slots,i);
            if(job==null) break;
            int y=DeskBoard.RowTop+i*DeskBoard.RowHeight;
            int rowSize=layout.Slots==1?footer-y:DeskBoard.RowHeight;
            Color tone=Accent(job.Warning!=""?DeskPhase.Waiting:job.Phase,dark);
            bool over=board.Hot==job.Key;
            if(over) Pill(g,Color.FromArgb(dark?39:23,tone),16,y+1,284,rowSize-2,12);
            y+=(rowSize-DeskBoard.RowHeight)/2;
            using(var dot=new SolidBrush(tone)) g.FillEllipse(dot,27,y+12,6,6);
            TextLine(g,job.Title,ink,13.4f,true,40,y+2,226,23);
            var meta=job.Warning!=""?job.Warning:job.Spinner?Ui.T("处理中","Processing"):job.State;
            if(job.Elapsed!="") meta+="  ·  "+job.Elapsed;
            if(job.Tag!="") meta+="  ·  "+job.Tag;
            TextLine(g,meta,muted,11.35f,false,40,y+23,233,20);
            using(var arrow=new Pen(over?tone:muted,1.4f))
                g.DrawLines(arrow,new[]{new PointF(280,y+19),new PointF(284,y+23),new PointF(280,y+27)});
        }
        int pages=board.Pages(layout.Slots);
        if(pages>1)
        {
            if(board.Page>0) TextLine(g,Ui.T("‹  上一页","‹  Previous"),accent,11.6f,true,25,footer,94,36);
            TextLine(g,(board.Page+1)+" / "+pages,muted,11.5f,false,109,footer,98,36,false,true);
            if(board.Page+1<pages) TextLine(g,Ui.T("下一页  ›","Next  ›"),accent,11.6f,true,198,footer,92,36,false,false,true);
        }
        else TextLine(g,Ui.T("点任务预览聊天   ·   右键关闭提醒","Click to preview chat   ·   Right-click to hide"),
            muted,11.1f,false,20,footer,276,36,false,true);
    }
}
