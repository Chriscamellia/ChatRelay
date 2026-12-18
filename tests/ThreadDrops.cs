using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Windows.Forms;

static partial class Suite
{
    [DllImport("ole32.dll")] static extern void ReleaseStgMedium(ref STGMEDIUM medium);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr handle);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr handle);
    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr handle);

    // Read the exact bytes offered to a Windows OLE drop target. Nothing
    // is put onto the user's clipboard and no input events are synthesized.
    static byte[] Offered(DataObject data,string name)
    {
        var format=new FORMATETC{cfFormat=unchecked((short)DataFormats.GetFormat(name).Id),
            dwAspect=DVASPECT.DVASPECT_CONTENT,lindex=-1,tymed=TYMED.TYMED_HGLOBAL};
        STGMEDIUM block;
        ((System.Runtime.InteropServices.ComTypes.IDataObject)data).GetData(ref format,out block);
        try
        {
            var h=block.unionmember;
            IntPtr p=GlobalLock(h);
            if(p==IntPtr.Zero) throw new InvalidOperationException("Invalid OLE transfer");
            try { var bytes=new byte[(int)GlobalSize(h)];Marshal.Copy(p,bytes,0,bytes.Length);return bytes; }
            finally {GlobalUnlock(h);}
        }
        finally { ReleaseStgMedium(ref block); }
    }
    static string Fragment(DataObject data)
    {
        byte[] bytes=Offered(data,DataFormats.Html);
        var utf8=new UTF8Encoding(false,true);
        string s=utf8.GetString(bytes).TrimEnd('\0');
        Func<string,int> offset=field=>Int32.Parse(s.Substring(s.IndexOf(field,StringComparison.Ordinal)+field.Length,10));
        int first=offset("StartHTML:"),end=offset("EndHTML:"),begin=offset("StartFragment:"),last=offset("EndFragment:");
        Expect(end==utf8.GetByteCount(s) && utf8.GetString(bytes,first,6)=="<html>","CF_HTML offsets");
        Expect(utf8.GetString(bytes,last,18)=="<!--EndFragment-->","UTF-8 end of fragment");
        return utf8.GetString(bytes,begin,last-begin);
    }
    static void ThreadDrops()
    {
        var original=Preferences.TestSettings;
        bool privacy=Preferences.Privacy;
        Preferences.TestSettings=new Dictionary<string,object>();
        Preferences.Privacy=false;
        try
        {
            var a=new ChatRef{Id=Guid.NewGuid().ToString(),Title="网页排版 A"};
            var b=new ChatRef{Id=Guid.NewGuid().ToString(),Title="B 🐾"};
            Func<ChatRef,RelayDraft> item=x=>new RelayDraft{Source=x,Kind=ShareKind.Link,Text=x.Link,Title=x.Title};
            foreach(var row in new[]{a,a,b,a})
            {
                var draft=item(row);
                var data=ThreadDrop.Create(row.Link,draft);
                var html=Fragment(data);
                Expect(html.Contains("rich-link-display-text=\""+System.Net.WebUtility.HtmlEncode(row.Title)+"\"") &&
                    html.Contains("rich-link-href=\""+row.Link+"\"") && html.Contains("rich-link-source-app-id=\"\"") &&
                    html.Contains("<a href=\""+row.Link+"\">"),"matching title and target on every drag");
                Equal(Encoding.Unicode.GetString(Offered(data,DataFormats.UnicodeText)).TrimEnd('\0'),"["+row.Title+"]("+row.Link+")");
                Equal(draft.Text,row.Link);
            }
            var xss=item(a);
            xss.Title="X]\r\n[<img src=\"x\"> & \u202eZ";
            var hostile=ThreadDrop.Create(a.Link,xss);
            string rendered=Fragment(hostile);
            Expect(!rendered.Contains("<img") && !rendered.Contains("\u202e") && rendered.Contains("&amp;") &&
                hostile.GetText().StartsWith("[X\\] \\["),"encode special characters and remove direction overrides");
            Action<string,RelayDraft> raw=(s,d)=>{
                var output=ThreadDrop.Create(s,d);
                Expect(!output.GetDataPresent(DataFormats.Html) && output.GetText()==s,"do not add an unrelated title");
            };
            raw(a.Link,null);
            raw(a.Link,item(b));
            raw(a.Link,new RelayDraft{Kind=ShareKind.Link,Source=b,Text=a.Link,Title=b.Title});
            raw(a.Link,new RelayDraft{Kind=ShareKind.Markdown,Text=a.Link,Title=a.Title});
            foreach(string s in new[]{"https://chatgpt.com/share/example",a.Link+"?q=test",a.Link+" ",a.Link+"\n"+b.Link})
                raw(s,new RelayDraft{Kind=ShareKind.Link,Text=s,Title="Do not attach"});
            Preferences.Privacy=true;
            raw(a.Link,item(a));
            Preferences.Privacy=false;
            Preferences.Set("RawLink",true);
            raw(a.Link,item(a));
        }
        finally { Preferences.TestSettings=original;Preferences.Privacy=privacy; }
    }
}
