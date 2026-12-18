using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// A local heuristic. Keep secrets masked even after an edit and let the
// person sending a draft explicitly review other possible identifiers.
sealed class Review
{
    static Regex Rule(string pattern)
    {
        return new Regex(pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(280));
    }
    static readonly Regex Email=Rule(@"[\w.+%-]{1,80}@[\w.-]{1,180}\.[a-z]{2,24}\b");
    static readonly Regex Phone=Rule(@"(?<![\w/-])(?:\+\d{1,3}[- .]?)?(?:1[3-9]\d[- ]?\d{4}[- ]?\d{4}|\(?\d{3}\)?[- .]\d{3}[- .]\d{4})(?!\d)");
    static readonly Regex Home=Rule(@"(?:(?:[a-z]:[\\/](?:users|documents and settings)[\\/]|/(?:users|home)/)[^\\/\r\n\t:|<>""*?]{1,96}|\\\\[^\\\s]+\\[^\\\s]+)");
    static readonly Regex Token=Rule(@"\b(?:eyJ[a-zA-Z0-9_-]{12,}\.[a-zA-Z0-9_-]+\.[a-zA-Z0-9_-]+|xox[baprs]-[a-zA-Z0-9-]{12,}|AIza[\w-]{30,}|(?:glpat-|hf_|rk-live-|sk_live_)[a-zA-Z0-9_-]{12,})\b");
    internal string Safe,Masked,Warning;
    internal int Tokens;
    internal bool Sensitive {get{return Warning.Length!=0;}}
    internal static Review Inspect(string text)
    {
        var value=new Review();
        var issues=new List<string>();
        string hidden=Ui.T("[已隐藏]","[hidden]");
        try
        {
            value.Safe=Token.Replace(Transcript.Redact(text),hidden);
            value.Masked=value.Safe;
            if(value.Safe!=text || value.Safe.Contains(hidden) || value.Safe.Contains("[hidden]") || value.Safe.Contains("[已隐藏]"))
                issues.Add(Ui.T("密钥等已隐藏","Secrets masked"));
            var rules=new[]{Email,Phone,Home};
            var labels=new[]{Ui.T("邮箱","Email"),Ui.T("电话","Phone"),Ui.T("私人路径","Personal path")};
            for(int i=0;i<rules.Length;i++)
            {
                bool matched=false;
                value.Masked=rules[i].Replace(value.Masked,m=>{matched=true;return "["+labels[i]+"]";});
                if(matched) issues.Add(labels[i]);
            }
        }
        catch(RegexMatchTimeoutException)
        {
            throw new InvalidOperationException(Ui.T("检查超时，请缩短正文","Check timed out. Select less text."));
        }
        value.Warning=String.Join(" · ",issues);
        value.Tokens=Budget.Estimate(value.Safe);
        return value;
    }
}

static class Budget
{
    // Quarter-token weights are an estimate, not a model-specific tokenizer.
    internal static int Estimate(string text)
    {
        int units=0;
        for(int i=0;i<text.Length;i++)
        {
            char c=text[i];
            if(Char.IsSurrogatePair(text,i)) {units+=8;i++;}
            else if(c>127) units+=c>=0x2E80?5:3;
            else units+=Char.IsLetterOrDigit(c) || c==' '?1:c=='\n'?3:2;
        }
        return (units+3)/4;
    }

    static string End(string s,int count)
    {
        int at=Math.Max(0,s.Length-count);
        if(at<s.Length && Char.IsLowSurrogate(s[at])) at++;
        return s.Substring(at);
    }

    // Explicitly chosen, labelled excerpt. Do not convert a short preview
    // into a delivery receipt for a full transcript.
    internal static string Fit(string text,int target)
    {
        if(target<=0 || Estimate(text)<=target) return text;
        string divider="\r\n\r\n"+Ui.T("[节选 · 已省略中间内容]","[Excerpt · middle omitted]")+"\r\n\r\n";
        if(Estimate(divider)>target) return "";
        int lo=0,hi=Math.Min(text.Length,target*4),best=0;
        while(lo<=hi)
        {
            int k=(lo+hi)/2;
            int left=k/3;
            var sample=Transcript.Abbreviate(text,left)+divider+End(text,k-left);
            if(Estimate(sample)<=target) {best=k;lo=k+1;} else hi=k-1;
        }
        return Transcript.Abbreviate(text,best/3)+divider+End(text,best-best/3);
    }
}
