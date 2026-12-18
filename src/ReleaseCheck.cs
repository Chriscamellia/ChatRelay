using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

// Only an explicit user action can start a lookup. Neither endpoint needs
// credentials. A response may identify a version, never a download target.
sealed class ReleaseCheck
{
    internal const string Page="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest";
    const string Api="https://api.github.com/repos/Chriscamellia/MewRelay-for-Codex/releases/latest";
    const int MaxBytes=128*1024;
    internal readonly Version Latest;
    internal readonly string Failure;

    ReleaseCheck(Version version,string reason) { Latest=version; Failure=reason; }

    internal static Version ReleaseTag(string address)
    {
        if(String.IsNullOrEmpty(address) || address.Length>180) return null;
        if(address.StartsWith("/",StringComparison.Ordinal)) address="https://github.com"+address;
        var match=Regex.Match(address,@"\Ahttps://github\.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v([0-9]+\.[0-9]+\.[0-9]+)\z",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        Version v;
        return match.Success && Version.TryParse(match.Groups[1].Value,out v)?v:null;
    }

    [DataContract]
    sealed class Release
    {
        [DataMember(IsRequired=true)] public string tag_name {get;set;}
        [DataMember(IsRequired=true)] public string html_url {get;set;}
        [DataMember(IsRequired=true)] public bool draft {get;set;}
        [DataMember(IsRequired=true)] public bool prerelease {get;set;}
    }

    internal static Version ReadApi(Stream stream)
    {
        if(stream==null) return null;
        using(var payload=new MemoryStream())
        {
            var block=new byte[4096];
            int count;
            while((count=stream.Read(block,0,block.Length))>0)
            {
                if(payload.Length+count>MaxBytes) return null;
                payload.Write(block,0,count);
            }
            payload.Position=0;
            try
            {
                var release=(Release)new DataContractJsonSerializer(typeof(Release)).ReadObject(payload);
                if(release==null || release.draft || release.prerelease) return null;
                var v=ReleaseTag(release.html_url);
                return v!=null && release.tag_name=="v"+v?v:null;
            }
            catch(SerializationException) { return null; }
            catch(System.Xml.XmlException) { return null; }
        }
    }

    internal static HttpWebRequest Request(bool api)
    {
        var request=(HttpWebRequest)WebRequest.Create(api?Api:Page);
        // A tray process can outlive a change of the Windows proxy settings.
        request.Proxy=WebRequest.GetSystemWebProxy();
        request.Method="GET";
        request.UserAgent="MewRelay/"+Diagnostics.Version.ToString(3);
        request.Accept=api?"application/vnd.github+json":"text/html";
        request.Timeout=6000;
        request.ReadWriteTimeout=5000;
        request.AllowAutoRedirect=false;
        request.UseDefaultCredentials=false;
        request.KeepAlive=false;
        request.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        return request;
    }

    static Version Fetch(bool api)
    {
        using(var response=(HttpWebResponse)Request(api).GetResponse())
        {
            int code=(int)response.StatusCode;
            if(!api) return code==301 || code==302 || code==303 || code==307 || code==308
                ?ReleaseTag(response.Headers["Location"]):null;
            if(code!=200 || response.ContentLength>MaxBytes) return null;
            using(var stream=response.GetResponseStream()) return ReadApi(stream);
        }
    }

    static string Reason(WebException error)
    {
        using(var response=error.Response as HttpWebResponse)
        {
            if(response!=null && ((int)response.StatusCode==429 ||
                (int)response.StatusCode==403 && response.Headers["X-RateLimit-Remaining"]=="0"))
                return Ui.T("GitHub 暂时限制了检查次数，请稍后重试。","GitHub rate limit reached. Try again later.");
        }
        switch(error.Status)
        {
            case WebExceptionStatus.Timeout:
                return Ui.T("连接 GitHub 超时，请检查网络或系统代理后重试。","GitHub timed out. Check your network or system proxy.");
            case WebExceptionStatus.TrustFailure:
            case WebExceptionStatus.SecureChannelFailure:
                return Ui.T("无法与 GitHub 建立安全连接，请检查系统时间和网络设置。","Secure connection to GitHub failed. Check the system clock and network settings.");
            default:
                return Ui.T("暂时无法连接 GitHub，请稍后重试。","Cannot check GitHub right now. Try again later.");
        }
    }

    internal static ReleaseCheck LatestRelease() { return Lookup(Fetch); }

    internal static ReleaseCheck Lookup(Func<bool,Version> read)
    {
        string failure=null;
        foreach(bool api in new[]{false,true})
        {
            try
            {
                var version=read(api);
                if(version!=null) return new ReleaseCheck(version,null);
            }
            catch(WebException error)
            {
                string reason=Reason(error);
                if(failure==null) failure=reason;
            }
            catch(IOException) { }
            catch(System.Security.SecurityException) { }
        }
        return new ReleaseCheck(null,failure??Ui.T("无法核实 GitHub 返回的版本，请稍后重试。","Could not verify the release on GitHub. Try again later."));
    }
}
