using System;
using System.IO;
using System.Net;
using System.Text;

static partial class Suite
{
    static Version ApiResult(string json)
    {
        using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))
            return ReleaseCheck.ReadApi(stream);
    }

    static void ReleaseCases()
    {
        UpdateChecks();
        Equal(AppDomain.CurrentDomain.SetupInformation.TargetFrameworkName,".NETFramework,Version=v4.8");
        Expect((int)ServicePointManager.SecurityProtocol==0 ||
            (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12)!=0,"runtime supports modern TLS");
        var main=ReleaseCheck.Request(false);
        var fallback=ReleaseCheck.Request(true);
        Equal(main.Address.AbsoluteUri,"https://github.com/Chriscamellia/MewRelay-for-Codex/releases/latest");
        Equal(fallback.Address.AbsoluteUri,"https://api.github.com/repos/Chriscamellia/MewRelay-for-Codex/releases/latest");
        foreach(var request in new[]{main,fallback})
        {
            Expect(!request.AllowAutoRedirect && !request.UseDefaultCredentials &&
                request.Credentials==null && request.CookieContainer==null,"no redirects or credentials");
            Expect(request.Timeout>0 && request.Timeout<=6000 && request.ReadWriteTimeout<=5000,"bounded timeout");
            Equal(request.UserAgent,"MewRelay/"+Diagnostics.Version.ToString(3));
        }
        const string path="/Chriscamellia/MewRelay-for-Codex/releases/tag/v0.5.1";
        const string address="https://github.com"+path;
        var target=new Version(0,5,1);
        Expect(ReleaseCheck.ReleaseTag(path)==target,"relative release redirect");
        foreach(var invalid in new[]{"//attacker.invalid"+path,address+"?source=test",address+"-rc",address+"#page",
            address+"/",address.Replace("https:","http:"),address.Replace("MewRelay","Other"),
            address.Replace("github.com","github.com.invalid"),address.Replace("v0.5.1","v2147483648.0.0"),null})
            Expect(ReleaseCheck.ReleaseTag(invalid)==null,"non-project release");
        const string json="{\"tag_name\":\"v0.5.1\",\"draft\":false,\"prerelease\":false,\"html_url\":\""+address+"\"}";
        Expect(ApiResult(json)==target,"verified API release");
        foreach(var bad in new[]{"","null","{}","<html>",json.Replace("false","true"),json.Replace("tag_name","tag"),
            json.Replace("github.com","evil.test"),json.Replace("prerelease","unreleased"),
            json.Replace("v0.5.1\"","v1.2.3\"").Replace("tag/v1.2.3","tag/v0.5.1"),new string(' ',131073)+json})
            Expect(ApiResult(bad)==null,"invalid API document");
        int requests=0;
        var answer=ReleaseCheck.Lookup(api=>{requests++;return target;});
        Expect(requests==1 && answer.Latest==target && answer.Failure==null,"no unnecessary second lookup");
        answer=ReleaseCheck.Lookup(api=>{if(!api) throw new WebException("test",WebExceptionStatus.Timeout);return target;});
        Expect(answer.Latest==target && answer.Failure==null,"API fallback after timeout");
        answer=ReleaseCheck.Lookup(api=>api?ApiResult(json):null);
        Expect(answer.Latest==target,"API fallback after missing redirect");
        answer=ReleaseCheck.Lookup(api=>{throw new WebException("private",WebExceptionStatus.SecureChannelFailure);});
        Expect(answer.Latest==null && answer.Failure.Contains("Secure") && !answer.Failure.Contains("private"),"TLS failure without raw error");
        answer=ReleaseCheck.Lookup(api=>{throw new WebException("private",WebExceptionStatus.Timeout);});
        Expect(answer.Latest==null && answer.Failure.Contains("timed out"),"report timeout");
        answer=ReleaseCheck.Lookup(api=>null);
        Expect(answer.Latest==null && answer.Failure.Contains("verify"),"don't report up to date on bad response");
    }

    // Optional manual smoke test. Normal builds and CI never call the network.
    static int LiveReleaseCheck()
    {
        var check=ReleaseCheck.LatestRelease();
        Console.WriteLine("TLS default {0} / local {1} / GitHub {2}",ServicePointManager.SecurityProtocol,
            Diagnostics.Version.ToString(3),check.Latest==null?check.Failure:check.Latest.ToString());
        return check.Latest==null?1:0;
    }
}
