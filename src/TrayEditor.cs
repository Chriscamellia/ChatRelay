using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

sealed partial class ControlCenter
{
    void EditShortcuts()
    {
        HeaderAction(T("恢复默认","Restore defaults"),"reset",model.Restore);
        Heading(T("右键托盘图标，按下面的顺序显示","Right-click the tray icon to use these shortcuts")+
            "    "+model.Size+" / "+FeatureSet.Maximum);
        int i=0;
        foreach(var pinned in model.Pinned) ShortcutRow(pinned,i++);
        Heading(model.Size==FeatureSet.Maximum?T("已选满。点下面的功能，选择替换哪一项。","All slots are full. Pick a feature below to replace one."):
            T("点一下添加到托盘","Add to the tray"));
        foreach(var f in model.All.Where(x=>x.Shortcut && !model.Has(x.Id))) ShortcutRow(f,-1);
    }
    void ShortcutRow(Feature f,int index)
    {
        int h=D(47);
        if(index>=0)
        {
            var side=new Label {AutoSize=false,BackColor=card,ForeColor=ink,Font=Face(13,true),UseMnemonic=false,
                Text="   "+(index+1)+"     "+f.Name,TextAlign=ContentAlignment.MiddleLeft,
                Bounds=new Rectangle(0,y,contentWidth-D(144),h),AccessibleName=f.Name};
            pane.Controls.Add(side);
            for(int j=0;j<3;j++)
            {
                int direction=j-1;
                string glyph=j==0?"up":j==1?"down":"minus";
                string label=j==0?T("上移","Move up"):j==1?T("下移","Move down"):T("移除","Remove");
                var b=Button(pane,glyph+"-"+f.Id,label+" "+f.Name,new Rectangle(contentWidth-D(144-j*48),y,D(48),h),
                    (btn,g)=>
                    {
                        ControlArt.Round(g,Rectangle.Inflate(btn.ClientRectangle,-D(4),-D(4)),D(9),SurfaceColor(btn,card,hover,tint),Color.Transparent);
                        IconAt(g,glyph,(btn.Width-D(18))/2,btn.Height/2,18,!btn.Enabled?line:glyph=="minus"?warn:accent);
                    },btn=>model.Edit(f.Id,direction==-1?index-1:direction==0?index+1:-1));
                b.BackColor=card;
                b.Enabled=j==2 || (j==0?index>0:index<model.Size-1);
                helper.SetToolTip(b,label);
            }
        }
        else
        {
            bool full=model.Size==FeatureSet.Maximum;
            var b=Button(pane,"add-"+f.Id,T("添加","Add")+" "+f.Name,
                new Rectangle(0,y,contentWidth,h),(btn,g)=>
            {
                ControlArt.Round(g,btn.ClientRectangle,D(10),SurfaceColor(btn,card,hover,tint),line);
                IconAt(g,f.Id,D(15),btn.Height/2,18,GlyphColor(f.Id));
                Write(g,f.Name,Face(13,true),ink,new Rectangle(D(46),0,btn.Width-D(156),btn.Height));
                Write(g,full?T("替换","Replace"):T("添加","Add"),Face(13,true),accent,new Rectangle(btn.Width-D(109),0,D(73),btn.Height),TextFormatFlags.Right);
                IconAt(g,full?"Transfer":"plus",btn.Width-D(31),btn.Height/2,17,accent);
            },btn=>
            {
                if(model.Size<FeatureSet.Maximum) model.Edit(f.Id,model.Size);
                else Choices(btn,model.Pinned.Select(x=>T("替换  ","Replace  ")+x.Name).ToArray(),-1,
                    n=>model.Edit(f.Id,n));
            });
            b.AccessibleDescription=f.Note;
            helper.SetToolTip(b,f.Note);
        }
        y+=h+D(5);
    }
}
