using System;
using System.Globalization;
using System.Net;
using System.Text;
using System.Windows.Forms;

// Keep the shelf value canonical. The label belongs to this one drag, even
// on a retry or after switching the selected conversation.
static class ThreadDrop
{
    const string Prefix="codex://threads/";
    static string Label(string title)
    {
        var label=new StringBuilder();
        bool space=false;
        foreach(char c in Review.Inspect(title??"").Masked)
        {
            if(Char.IsWhiteSpace(c)) {space=label.Length>0;continue;}
            if(Char.IsControl(c) || Char.GetUnicodeCategory(c)==UnicodeCategory.Format && c!='\u200d') continue;
            if(space) {label.Append(" ");space=false;}
            label.Append(c);
            if(label.Length>=160 && !Char.IsHighSurrogate(c)) break;
        }
        return label.ToString();
    }

    static string Markdown(string title)
    {
        var text=new StringBuilder();
        foreach(char c in title)
        {
            if("\\[]<>_*&~|".IndexOf(c)>=0 || c==(char)96) text.Append('\\');
            text.Append(c);
        }
        return text.ToString();
    }

    // CF_HTML offsets count UTF-8 bytes, including the fixed-width header.
    static string Html(string href,string title)
    {
        const string header="Version:1.0\r\nStartHTML:{0:D10}\r\nEndHTML:{1:D10}\r\nStartFragment:{2:D10}\r\nEndFragment:{3:D10}\r\n";
        const string start="<html><body><!--StartFragment-->",end="<!--EndFragment--></body></html>";
        string name=WebUtility.HtmlEncode(title);
        string link=WebUtility.HtmlEncode(href);
        string fragment="<span rich-link-display-text=\""+name+"\" rich-link-href=\""+link+
            "\" rich-link-source-app-id=\"\"><a href=\""+link+"\">"+name+"</a></span>";
        int first=String.Format(CultureInfo.InvariantCulture,header,0,0,0,0).Length;
        int begin=first+start.Length,last=begin+Encoding.UTF8.GetByteCount(fragment);
        return String.Format(CultureInfo.InvariantCulture,header,first,last+end.Length,begin,last)+start+fragment+end;
    }

    internal static DataObject Create(string value,RelayDraft draft)
    {
        var data=new DataObject();
        var plain=value;
        Guid id;
        if(!Preferences.Privacy && !Preferences.Flag("RawLink") && draft!=null && draft.IsLink &&
            draft.Shared==null && draft.Text==value && value.StartsWith(Prefix,StringComparison.Ordinal) &&
            Guid.TryParseExact(value.Substring(Prefix.Length),"D",out id) && id!=Guid.Empty &&
            value.Equals(Prefix+id.ToString("D"),StringComparison.OrdinalIgnoreCase) &&
            (draft.Source==null || String.Equals(draft.Source.Id,id.ToString("D"),StringComparison.OrdinalIgnoreCase)))
        {
            string title=Label(draft.Title);
            if(title.Length>0 && title!=value)
            {
                data.SetData(DataFormats.Html,false,Html(value,title));
                plain="["+Markdown(title)+"]("+value+")";
            }
        }
        data.SetText(plain,TextDataFormat.UnicodeText);
        return data;
    }
}
