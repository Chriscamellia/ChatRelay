using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

sealed partial class ControlCenter
{
    void Body()
    {
        message="";
        y=0;
        if(Searching)
        {
            var hits=model.Search(query.Text).ToArray();
            string term=Feature.Fold(query.Text);
            bool trayMatch=new[]{"托盘快捷项","任务栏","快捷方式","快捷菜单","trayshortcuts","taskbar","quickcontrols",
                Feature.Fold(SectionName(Section.Shortcuts))}.Any(x=>x.Contains(term));
            message=(hits.Length+(trayMatch?1:0))+T(" 项功能"," features");
            if(trayMatch)
            {
                var link=Button(pane,"find-tray",SectionName(Section.Shortcuts),new Rectangle(0,y,contentWidth,D(56)),(b,g)=>
                {
                    ControlArt.Round(g,b.ClientRectangle,D(12),SurfaceColor(b,card,hover,tint),line);
                    IconAt(g,"Shortcuts",D(18),b.Height/2,19,accent);
                    Write(g,SectionName(Section.Shortcuts),Face(14,true),ink,new Rectangle(D(52),0,b.Width-D(72),b.Height));
                    IconAt(g,"arrow",b.Width-D(28),b.Height/2,14,muted);
                },_=>Navigate(Section.Shortcuts));
                y+=link.Height+D(7);
            }
            if(!trayMatch && hits.Length==0)
            {
                Heading(T("没找到这个功能。试试这些常用说法。","No matching settings. Try a common term."));
                foreach(string text in new[]{T("换号","Switch accounts"),T("小猫","Kitten"),T("免打扰","Quiet hours")})
                {
                    string key=text;
                    var item=Button(pane,"example-"+key,key,new Rectangle(0,y,contentWidth,D(48)),(b,g)=>
                    {
                        ControlArt.Round(g,b.ClientRectangle,D(11),SurfaceColor(b,card,hover,tint),line);
                        IconAt(g,"search",D(15),b.Height/2,17,muted);
                        Write(g,key,Face(14),ink,new Rectangle(D(44),0,b.Width-D(58),b.Height));
                    },b=>{query.Text=key;query.SelectAll();query.Focus();});
                    y+=item.Height+D(5);
                }
            }
            foreach(var hit in hits) Row(hit);
            return;
        }
        if(page==Section.Shortcuts) {EditShortcuts();return;}
        if(page==Section.Home)
        {
            HeaderAction(T("编辑托盘快捷项","Edit tray shortcuts"),"Shortcuts",()=>Navigate(Section.Shortcuts));
            if(Preferences.Privacy)
                Heading(T("隐私模式已开启，关闭后可继续预览和中转。","Privacy mode is on. Turn it off to preview or transfer chats."));
            Tiles();
            Row(model["linked"]);
            Heading(T("常用开关","Frequent settings"));
            foreach(string key in new[]{"hover","desktop","alerts","local"}) Row(model[key]);
            if(app.HasTransfer && !Preferences.Privacy) Row(model["reveal"]);
            return;
        }
        if(page==Section.General)
            HeaderAction(T("托盘快捷项","Tray shortcuts"),"Shortcuts",()=>Navigate(Section.Shortcuts));
        foreach(var f in model.All.Where(x=>x.Page==page))
        {
            switch(f.Id)
            {
                case "primary":Heading(T("拖动一条聊天","Dragging a chat"));break;
                case "text":Heading(T("云端与分享","Cloud and sharing"));break;
                case "legacy":Heading(T("拖放失败时再尝试","If normal drag and drop fails"));break;
                case "desktop":Heading(T("客户端在后台时","While the client is in the background"));break;
                case "alerts":Heading(T("通知与免打扰","Notifications and quiet hours"));break;
                case "clear":Heading(T("管理本机记录","Local data"));break;
                case "guide":Heading(T("帮助与检查","Help and diagnostics"));break;
            }
            if(f.Id=="style" && f.Disabled=="") SkinChoices(f);
            else Row(f);
        }
    }

    void HeaderAction(string name,string glyph,Action action)
    {
        int width=Span(name,Face(13,true))+D(37);
        Button(this,"header-action",name,new Rectangle(column+contentWidth-width,D(84),width,D(34)),(b,g)=>
        {
            ControlArt.Round(g,b.ClientRectangle,D(10),SurfaceColor(b,paper,hover,tint),Color.Transparent);
            IconAt(g,glyph,D(6),b.Height/2,17,accent);
            Write(g,name,Face(13,true),accent,new Rectangle(D(30),0,b.Width-D(31),b.Height));
        },b=>action());
    }
    void Heading(string text)
    {
        int pad=y==0?0:D(9);
        y+=pad;
        var l=new Label{AutoSize=false,BackColor=paper,Text=text,UseMnemonic=false,TextAlign=ContentAlignment.MiddleLeft,
            Font=Face(13,true,true),ForeColor=muted,Bounds=new Rectangle(0,y,contentWidth,D(33)),TabStop=false};
        pane.Controls.Add(l);
        y+=l.Height+D(3);
    }
    void Tiles()
    {
        string[] ids={"find","shelf","tasks","inbox"};
        int cols=contentWidth<D(525)?2:4,gap=D(10);
        int width=(contentWidth-gap*(cols-1))/cols;
        int height=cols==2?D(72):D(116);
        for(int i=0;i<ids.Length;i++)
        {
            var f=model[ids[i]];
            int left=i%cols*(width+gap);
            var b=Button(pane,"tile-"+f.Id,f.Name,
                new Rectangle(left,y+i/cols*(height+gap),i%cols==cols-1?contentWidth-left:width,height),
                (btn,g)=>DrawTile(btn,g,f,cols==2),btn=>Execute(f));
            b.Enabled=!app.Locked && f.Disabled=="";
            b.AccessibleDescription=f.Disabled!=""?f.Disabled:f.Caption;
            helper.SetToolTip(b,b.AccessibleDescription);
        }
        y+=(height+gap)*(ids.Length/cols)-gap+D(4);
    }
    void DrawTile(BoardButton b,Graphics g,Feature f,bool compact)
    {
        ControlArt.Round(g,b.ClientRectangle,D(15),SurfaceColor(b,card,hover,tint),b.Hot?accent:line);
        Color color=GlyphColor(f.Id);
        if(!b.Enabled) color=muted;
        int x=D(15),cy=compact?b.Height/2:D(32);
        ControlArt.Round(g,new Rectangle(x,cy-D(17),D(35),D(35)),D(11),Color.FromArgb(night?43:23,color),Color.Transparent);
        IconAt(g,f.Id,x+D(6),cy,23,color);
        if(!compact) IconAt(g,"next",b.Width-D(28),D(26),15,b.Hot?accent:muted);
        int left=compact?D(61):x;
        int w=b.Width-left-D(8);
        var nameFont=Face(Span(f.Name,Face(15,true))>w?13:15,true);
        Write(g,f.Name,nameFont,b.Enabled?ink:muted,new Rectangle(left,compact?D(12):D(59),w,D(24)));
        string detail=f.Id=="find"?(model["key"].Value==1?"Ctrl + Alt + Space":T("聊天与代码","Chats and code")):
            f.Id=="shelf"?(f.Badge=="0"?T("合并拖出","Combine & drag"):f.Badge+T(" 条暂存"," staged")):
            f.Id=="inbox"?(f.Badge=="0"?T("查看提醒","View alerts"):f.Badge+T(" 条消息"," messages")):T("查看运行状态","View progress");
        if(!b.Enabled) detail=Preferences.Privacy?T("隐私模式","Privacy mode"):T("处理中","Busy");
        Write(g,detail,Face(12),muted,new Rectangle(left,compact?D(37):D(84),w,D(19)));
    }
    Color GlyphColor(string key)
    {
        if(high) return ink;
        switch(key)
        {
            case "find":case "hover":case "scene":case "filter":return night?C(126,194,255):C(40,107,186);
            case "shelf":case "saved":case "pins":case "inbox":return key=="inbox"?
                (night?C(246,181,111):C(168,90,18)):(night?C(179,162,255):C(109,82,173));
            case "alerts":case "finish":case "follow":return night?C(241,179,104):C(177,93,22);
            default:return accent;
        }
    }
    void Switch(Graphics g,int left,int cy,bool on,bool enabled,bool small=false)
    {
        int w=D(small?31:39),h=D(small?18:23),pad=Math.Max(2,D(2.5f));
        int t=cy-h/2;
        var color=on?(night?C(31,162,137):C(0,138,113)):(night?C(86,98,109):C(165,178,187));
        if(high) color=on?SystemColors.Highlight:SystemColors.Window;
        ControlArt.Round(g,new Rectangle(left,t,w,h),h/2f,enabled?color:Color.FromArgb(125,color),high?ink:Color.Transparent);
        using(var fill=new SolidBrush(high?(on?SystemColors.HighlightText:SystemColors.WindowText):Color.White))
            g.FillEllipse(fill,left+(on?w-h+pad:pad),t+pad,h-pad*2,h-pad*2);
    }

    void Kitten(Graphics g,int x,int y0,int sideLength,int index)
    {
        if(index==2)
        {
            IconAt(g,"desktop",x+(sideLength-D(27))/2,y0+sideLength/2,27,accent);
            return;
        }
        var sprite=kittens.Sprite(index==0?DeskMode.Bonnet:DeskMode.Pastry,"awake");
        var state=g.Save();
        g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode=PixelOffsetMode.HighQuality;
        g.DrawImage(sprite,new Rectangle(x,y0,sideLength,sideLength),0,0,sprite.Width,sprite.Height,GraphicsUnit.Pixel);
        g.Restore(state);
    }
    void SkinChoices(Feature f)
    {
        int gap=D(8),width=(contentWidth-gap*2)/3;
        for(int i=0;i<3;i++)
        {
            int n=i;
            string name=f.Choices[i];
            var b=Button(pane,"skin-"+n,name,new Rectangle(i*(width+gap),y,width,D(98)),(btn,g)=>
            {
                ControlArt.Round(g,btn.ClientRectangle,D(13),SurfaceColor(btn,btn.Marked?tint:card,hover,tint),btn.Marked?accent:line);
                Kitten(g,(btn.Width-D(57))/2,D(5),D(57),n);
                if(btn.Marked) IconAt(g,"check",btn.Width-D(27),D(19),17,accent);
                Write(g,name,Face(13,true),btn.Marked?accent:ink,new Rectangle(0,D(64),btn.Width,D(25)),TextFormatFlags.HorizontalCenter);
            },btn=>Execute(f,n));
            b.AccessibleRole=AccessibleRole.RadioButton;
            b.AccessibleDescription=f.Name;
            b.Marked=f.Value==n;
            b.Enabled=!app.Locked;
        }
        y+=D(106);
    }

    const TextFormatFlags wrap=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl;
    void Row(Feature f)
    {
        string why=f.Disabled;
        bool explain=why!="" && f.Needs!="";
        bool active=why=="" && !app.Locked;
        bool quiet=f.Id=="quiet" && QuietSchedule.On;
        string note=why==""?f.Caption:why;
        string name=f.Name;
        string status=f.Choices!=null && f.Value>=0?f.Choices[f.Value]:f.Badge;
        if(explain) status=T("去设置","View");
        else if(why!="") status="";
        int right=active && f.Switch?D(72):status.Length==0?D(45):Math.Min(contentWidth/3,D(60)+Span(status,Face(13)));
        int start=D(64),available=contentWidth-start-right;
        int height=MeasureLine(note,Face(12.5f),available).Height;
        int textTop=Math.Max(D(23),MeasureLine(name,Face(14.5f,true),available).Height);
        int h=Math.Max(D(74),textTop+D(28)+height),rowY=y;
        Feature target=null;
        if(explain)
        {
            string next=Preferences.Privacy?"privacy":f.Id=="other" && app.MayReadLocal?"alerts":f.Needs;
            target=model[next];
        }
        var b=Button(pane,f.Id,name,new Rectangle(0,rowY,contentWidth,h),(btn,g)=>
        {
            ControlArt.Round(g,btn.ClientRectangle,D(13),SurfaceColor(btn,card,hover,tint),line);
            var color=!active?muted:f.Warn?warn:GlyphColor(f.Id);
            int cy=btn.Height/2;
            if(f.Id=="desktop") Kitten(g,D(9),cy-D(23),D(46),model["style"].Value);
            else
            {
                ControlArt.Round(g,new Rectangle(D(15),cy-D(17),D(34),D(34)),D(11),
                    Color.FromArgb(night?36:21,color),Color.Transparent);
                IconAt(g,f.Id,D(22),cy,20,color);
            }
            int baseY=(h-(height+textTop+D(3)))/2;
            Write(g,name,Face(14.5f,true),active?ink:muted,new Rectangle(start,baseY,available,textTop),wrap|TextFormatFlags.VerticalCenter);
            Write(g,note,Face(12.5f),muted,new Rectangle(start,baseY+textTop+D(3),available,height+D(2)),wrap);
            if(f.Switch && (active || !explain)) Switch(g,btn.Width-D(57),cy,btn.Marked,active);
            else
            {
                if(status!="") Write(g,status,Face(13),active || explain?accent:muted,
                    new Rectangle(btn.Width-right+D(6),0,right-D(40),btn.Height),TextFormatFlags.Right);
                if(active || explain) IconAt(g,f.Choices!=null && !explain?"down":"next",btn.Width-D(32),cy,16,color);
            }
        },btn=>
        {
            if(target!=null) {Navigate(target.Page,target.Id);return;}
            if(f.Choices!=null) Choose(btn,f);
            else Execute(f);
        });
        b.Enabled=!app.Locked && (active || explain);
        b.AccessibleDescription=note;
        b.AccessibleName=(status!=""?name+" · "+status:name);
        if(f.Switch && !explain)
        {
            b.AccessibleRole=AccessibleRole.CheckButton;
            b.Marked=f.Value==1;
        }
        if(explain) helper.SetToolTip(b,note);
        y+=h+D(7);
        if(quiet) Times();
    }
    void Times()
    {
        int gap=D(8),half=(contentWidth-gap)/2;
        for(int j=0;j<2;j++)
        {
            bool first=j==0;
            string name=first?T("开始静音","Mute at"):T("恢复提醒","Resume at");
            string val=(first?QuietSchedule.Start:QuietSchedule.End).ToString("00")+":00";
            var b=Button(pane,first?"quiet-start":"quiet-end",name+" "+val,new Rectangle(j*(half+gap),y,half,D(44)),(btn,g)=>
            {
                ControlArt.Round(g,btn.ClientRectangle,D(11),SurfaceColor(btn,card,hover,tint),line);
                Write(g,name,Face(13),ink,new Rectangle(D(15),0,btn.Width-D(112),btn.Height));
                Write(g,val,Face(14,true),accent,new Rectangle(btn.Width-D(98),0,D(62),btn.Height),TextFormatFlags.Right);
                IconAt(g,"down",btn.Width-D(31),btn.Height/2,16,accent);
            },btn=>ChooseHour(btn,first));
            b.Enabled=!app.Locked;
        }
        y+=D(53);
    }
    void Execute(Feature f,int index=-1)
    {
        // Going back to the client should leave the drop target unobscured.
        if((f.Id=="text" || f.Id=="reveal") && f.Disabled=="" && !app.Locked && Visible)
            WindowState=FormWindowState.Minimized;
        if(!app.InvokeFeature(f,index) || IsDisposed) return;
        RefreshState();
    }
    void Choices(BoardButton source,IList<string> labels,int current,Action<int> apply,int exclude=-1)
    {
        if(popup!=null) return;
        var chooser=new ContextMenuStrip{Renderer=new TrayPalette(night),Font=Face(13,false,true)};
        popup=chooser;
        for(int i=0;i<labels.Count;i++)
        {
            int n=i;
            var choice=new ToolStripMenuItem(labels[i].Replace("&","&&"))
                {Checked=current==n,Enabled=n!=exclude,Padding=new Padding(D(5),D(5),D(5),D(5)),ForeColor=ink};
            choice.Click+=(s,e)=>apply(n);
            chooser.Items.Add(choice);
        }
        chooser.Closed+=(s,e)=>
        {
            popup=null;
            if(!IsDisposed && IsHandleCreated) BeginInvoke((MethodInvoker)(()=>chooser.Dispose()));
            else chooser.Dispose();
        };
        chooser.Show(source,new Point(source.Width-D(13),source.Height-D(5)),ToolStripDropDownDirection.BelowLeft);
    }
    void Choose(BoardButton source,Feature f)
    {
        Choices(source,f.Choices,f.Value,n=>Execute(f,n));
    }
    void ChooseHour(BoardButton source,bool first)
    {
        Choices(source,Enumerable.Range(0,24).Select(n=>n.ToString("00")+":00").ToArray(),
            first?QuietSchedule.Start:QuietSchedule.End,n=>{app.SetQuietHour(first,n);RefreshState();},
            first?QuietSchedule.End:QuietSchedule.Start);
    }
}
