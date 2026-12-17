using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

static partial class Suite
{
    internal const string ExampleShare="https://chatgpt.com/share/00000000-0000-4000-8000-000000000001";
    internal const string ExampleWorkspace="https://chatgpt.com/share/e/00000000-0000-4000-8000-000000000002";

    static void SharedLinks()
    {
        var p=SharedLink.Parse(ExampleShare);
        var w=SharedLink.Parse(ExampleWorkspace+"/");
        Expect(p!=null && !p.Workspace && p.Address==ExampleShare,"personal link");
        Expect(w!=null && w.Workspace && w.Address==ExampleWorkspace,"workspace link");
        foreach(var bad in new[]{null,"",ExampleShare.Replace("https://","http://"),ExampleShare.Replace("/share/","/c/"),
            ExampleShare.Replace("chatgpt.com","chatgpt.com.invalid"),ExampleShare.Replace("chatgpt.com","x@chatgpt.com"),
            ExampleShare.Replace("chatgpt.com","chatgpt.com:444"),ExampleShare.Replace("/share/","/test/../share/"),
            ExampleShare.Replace("/share/","/share%2f"),ExampleShare+"?target=test",ExampleShare+"#payload",
            ExampleShare+"\n"+ExampleShare,ExampleShare+"/other","https://chatgpt.com/share/"+Guid.Empty,
            "codex://threads/"+Guid.NewGuid(),ExampleShare+new string('x',500)})
            Expect(SharedLink.Parse(bad)==null,"reject non-share URL");
        var gate=new ShareCapture();
        int reads=0;
        Func<string> fetch=()=>{reads++;return ExampleShare;};
        Expect(gate.Changed(2,1,()=>true,fetch)==null && reads==0,"off by default");
        gate.Arm(5,100);
        Expect(gate.Remaining(100)==60 && gate.Remaining(59101)==1,"monotonic expiry");
        Expect(gate.Changed(5,180,()=>true,fetch)==null && reads==0,"ignore prior sequence");
        Expect(gate.Changed(6,200,()=>false,fetch)==null && reads==0,"do not read foreign owner");
        Expect(gate.Changed(6,210,()=>true,fetch)==null && reads==0,"old foreign copy stays ignored");
        Expect(gate.Changed(7,220,()=>true,()=>"https://chatgpt.com/c/test")==null && gate.Armed,"reject private URL");
        Expect(gate.Changed(8,230,()=>true,fetch).Address==ExampleShare && !gate.Armed,"stop on a valid link");
        Expect(gate.Changed(9,240,()=>true,fetch)==null && reads==1,"one item only");
        gate.Arm(9,300);
        Expect(gate.Changed(10,60300,()=>true,fetch)==null && reads==1 && !gate.Armed,"60 second cutoff");
        gate.Arm(11,61000);
        gate.Cancel();
        Expect(gate.Changed(12,61100,()=>true,fetch)==null && reads==1 && !gate.Armed,"manual cancellation");
    }
}

sealed partial class ShareReceiver
{
    // WinForms events go only to the isolated receiver. This executable
    // compiles without the implementation that opens the system clipboard.
    internal void ToggleForTest(){toggle.PerformClick();}
    internal DragDropEffects Feed(string text,DragDropEffects allowed)
    {
        var data=new DataObject();
        data.SetData(DataFormats.UnicodeText,false,text);
        var drag=new DragEventArgs(data,0,Left+10,Top+10,allowed,DragDropEffects.None);
        OnDragEnter(drag);
        OnDragOver(drag);
        OnDragDrop(drag);
        return drag.Effect;
    }
}

partial class Relay
{
    static void CheckSharedWindow(Relay panel,bool dark)
    {
        using(var receiver=new ShareReceiver(panel.StageShared,dark,false))
        {
            receiver.Show();
            using(var bmp=new Bitmap(receiver.Width,receiver.Height))
            {
                receiver.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));
                bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"lab-share-"+(dark?"dark":"light")+".png"));
            }
            Require(!receiver.Listening,"receiver silently started");
            receiver.ToggleForTest();
            Require(receiver.Listening,"receiver did not arm");
            receiver.ToggleForTest();
            Require(!receiver.Listening,"receiver did not cancel");
            Require(receiver.Feed(Suite.ExampleShare,DragDropEffects.Move)==DragDropEffects.None,"destructive move denied");
            Require(receiver.Feed("https://chatgpt.com/c/demo",DragDropEffects.Copy)==DragDropEffects.None,"private URL ignored");
            Require(receiver.Feed(Suite.ExampleShare,DragDropEffects.Copy)==DragDropEffects.Copy,"cloud grip");
            Require(panel.payload==Suite.ExampleShare && panel.shared!=null && !panel.shared.Workspace,"public share");
            panel.SelectMode(false);
            Require(panel.payload==Suite.ExampleShare,"no body conversion for public URL");
            panel.CompleteDrop(DragDropEffects.None,false);
            Require(panel.payload==Suite.ExampleShare,"failed cloud drop kept");
        }
        using(var second=new ShareReceiver(panel.StageShared,dark,true))
        {
            second.Show();
            Require(second.Feed(Suite.ExampleWorkspace,DragDropEffects.Link)==DragDropEffects.Link,"workspace drop");
            Require(panel.payload==Suite.ExampleWorkspace && panel.shared.Workspace,"new link replaced A");
            panel.CompleteDrop(DragDropEffects.Copy,true);
            Require(panel.payload=="" && panel.shared==null,"confirmed share cleared");
        }
    }
}
