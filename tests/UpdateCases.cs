using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

static partial class Suite
{
    static void UpdateChecks()
    {
        var version=new Version("2.0.1");
        byte[] installer=Encoding.ASCII.GetBytes("fixture only");
        string digest;
        using(var input=new MemoryStream(installer,false)) digest=Upgrade.Digest(input);
        var list=Encoding.ASCII.GetBytes(digest+"  "+Upgrade.Installer+"\r\n");
        string checksum;
        using(var input=new MemoryStream(list,false)) checksum=Upgrade.Digest(input);
        var files=new[]{new Upgrade.Asset{name=Upgrade.Installer,state="uploaded",size=installer.Length,
            digest="sha256:"+digest,browser_download_url=Upgrade.Url(version,Upgrade.Installer)},
            new Upgrade.Asset{name=Upgrade.ListName,state="uploaded",size=list.Length,
            digest="sha256:"+checksum,browser_download_url=Upgrade.Url(version,Upgrade.ListName)}};
        var json=new JavaScriptSerializer().Serialize(new{tag_name="v"+version,
            html_url="https://github.com/Chriscamellia/MewRelay-for-Codex/releases/tag/v"+version,
            draft=false,prerelease=false,assets=files});
        var assets=Upgrade.Assets(Encoding.UTF8.GetBytes(json),version);
        Expect(Upgrade.Matches(list,assets[0]) && Upgrade.CheckList(list,assets[1]) && Upgrade.Matches(installer,assets[1]),
            "same release metadata, checksum and installer");
        var fragment=String.Join("",files.Select(x=>"<li class=\"item\"><a href=\""+new Uri(x.browser_download_url).AbsolutePath+
            "\">"+x.name+"</a><span>"+x.digest+"</span></li>"));
        var alternate=Upgrade.Published(Encoding.UTF8.GetBytes(fragment),version);
        Expect(alternate[0].digest==assets[0].digest && alternate[1].digest==assets[1].digest,"digest fallback when GitHub API is busy");
        foreach(var bad in new[]{fragment+fragment,fragment.Replace("sha256:","sha1:"),fragment.Replace("2.0.1","2.0.2"),
            fragment.Replace(Upgrade.Installer,"other.exe")})
        {
            bool blocked=false;
            try { Upgrade.Published(Encoding.UTF8.GetBytes(bad),version); } catch(InvalidDataException) {blocked=true;}
            Expect(blocked,"unverified widget is unusable");
        }
        foreach(var bad in new[]{json.Replace("github.com/","github.com.evil.example/"),json.Replace("uploaded","new"),
            json.Replace("sha256:","unknown:"),json.Replace("false","true"),json.Replace(Upgrade.Installer,"other.exe"),
            json.Replace("releases/download","releases/download/..")})
        {
            bool blocked=false;
            try {Upgrade.Assets(Encoding.UTF8.GetBytes(bad),version);} catch(InvalidDataException){blocked=true;}
            Expect(blocked,"reject altered release");
        }
        installer[0]^=1;list[1]^=1;
        Expect(!Upgrade.Matches(installer,assets[1]) && !Upgrade.CheckList(list,assets[1]) &&
            !Upgrade.Matches(list,assets[0]),"reject corrupted download");
        const string asset="https://release-assets.githubusercontent.com/github-production-release-asset/1/example";
        Expect(Upgrade.Redirect(asset) && !Upgrade.Redirect(asset.Replace("https:","http:")) &&
            !Upgrade.Redirect(asset.Replace(".com/",".com.example/")) && !Upgrade.Redirect(asset.Replace("https://","https://demo@")) &&
            !Upgrade.Redirect(asset.Replace(".com/",".com:80/")) && !Upgrade.Redirect("file:///example.exe"),
            "fixed GitHub asset delivery only");
    }
}
