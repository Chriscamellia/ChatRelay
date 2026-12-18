using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;

// Only explicit saves keep text. Follow rules and delivery receipts use
// fingerprints, never raw titles, thread identifiers, file paths or text.
[DataContract]
sealed class Clip
{
    [DataMember] internal string Id,Title,Text;
    [DataMember] internal long Saved;
}

[DataContract]
sealed class Receipt
{
    [DataMember] internal string Key;
    [DataMember] internal string[] Seen;
}

[DataContract]
sealed class LibraryData
{
    [DataMember] internal List<Clip> Clips=new List<Clip>();
    [DataMember] internal List<Receipt> Delivered=new List<Receipt>();
    [DataMember] internal List<string> Follows=new List<string>();
}

static class Library
{
    static readonly object Gate=new object();
    static readonly byte[] Purpose=Encoding.UTF8.GetBytes("ChatRelay.Library.1");
    static string loaded;
    static LibraryData data;
    internal static string Location
    {
        get
        {
#if RELAY_TESTS
            string root=ClientFiles.Home;
#else
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#endif
            return Path.Combine(root,"ChatRelay","library.v1");
        }
    }

    internal static string Hash(string value)
    {
        using(var sha=SHA256.Create())
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(value)));
    }

    internal static string Source(ChatRef row)
    {
        // The logged-in reader can change. Bind the mark to the original
        // workspace + stable thread ID, including on a subsequent login.
        return Hash(row.Workspace+"\u001f"+row.Id);
    }

    static LibraryData Read()
    {
        var path=Location;
        if(loaded==path && data!=null) return data;
        var next=new LibraryData();
        if(File.Exists(path))
        {
            if(new FileInfo(path).Length>32*1024*1024) throw new InvalidDataException();
            var clear=ProtectedData.Unprotect(File.ReadAllBytes(path),Purpose,DataProtectionScope.CurrentUser);
            using(var ms=new MemoryStream(clear,false))
                next=(LibraryData)new DataContractJsonSerializer(typeof(LibraryData)).ReadObject(ms);
            if(next==null || next.Clips==null || next.Delivered==null || next.Follows==null)
                throw new InvalidDataException();
        }
        loaded=path;
        return data=next;
    }

    // Replace atomically. A failed save must not make a transfer appear to
    // have advanced, overwrite an unreadable library or lose older favorites.
    static bool Change(Func<LibraryData,bool> edit)
    {
        lock(Gate)
        {
            string pending=null;
            try
            {
                var old=Read();
                var next=new LibraryData{Clips=old.Clips.ToList(),Delivered=old.Delivered.ToList(),Follows=old.Follows.ToList()};
                if(!edit(next)) return false;
                var path=Location;
                var folder=Path.GetDirectoryName(path);
                if((Directory.CreateDirectory(folder).Attributes & FileAttributes.ReparsePoint)!=0) return false;
                pending=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
                using(var ms=new MemoryStream())
                {
                    new DataContractJsonSerializer(typeof(LibraryData)).WriteObject(ms,next);
                    if(ms.Length>30*1024*1024) return false;
                    var bytes=ProtectedData.Protect(ms.ToArray(),Purpose,DataProtectionScope.CurrentUser);
                    using(var stream=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    {
                        stream.Write(bytes,0,bytes.Length);
                        stream.Flush(true);
                    }
                }
                if(File.Exists(path)) File.Replace(pending,path,null);
                else File.Move(pending,path);
                pending=null;
                data=next;
                return true;
            }
            catch {return false;}
            finally {if(pending!=null) try {File.Delete(pending);}catch{}}
        }
    }

    internal static List<Clip> Saved()
    {
        lock(Gate) {return Read().Clips.ToList();}
    }

    internal static bool Save(string name,string value)
    {
        if(String.IsNullOrWhiteSpace(value) || value.Length>512*1024 || Preferences.Privacy) return false;
        var clip=new Clip{Id=Guid.NewGuid().ToString("N"),Title=Transcript.Abbreviate(Transcript.Redact(name),120),
            Text=Review.Inspect(value).Safe,Saved=DateTime.UtcNow.Ticks};
        return Change(d=>{
            d.Clips.RemoveAll(c=>c.Text==clip.Text && c.Title==clip.Title);
            if(d.Clips.Count>=200 || d.Clips.Sum(c=>c.Text.Length)+value.Length>4*1024*1024) return false;
            d.Clips.Insert(0,clip);
            return true;
        });
    }

    internal static bool Forget(string id) {return Change(d=>d.Clips.RemoveAll(c=>c.Id==id)>0);}
    internal static bool ClearMarks() {return Change(d=>{d.Delivered.Clear();return true;});}
    internal static bool ClearFollows() {return Change(d=>{d.Follows.Clear();return true;});}
    internal static HashSet<string> Followed()
    {
        lock(Gate)
        {
            try {return new HashSet<string>(Read().Follows);}
            catch {return new HashSet<string>();}
        }
    }

    internal static bool Follow(ChatRef r,bool enabled)
    {
        string key=Source(r);
        return Change(d=>{
            d.Follows.Remove(key);
            if(enabled) d.Follows.Add(key);
            return true;
        });
    }

    internal static HashSet<string> Seen(string key)
    {
        lock(Gate)
        {
            var receipt=Read().Delivered.FirstOrDefault(r=>r.Key==key);
            return new HashSet<string>(receipt==null?new string[0]:receipt.Seen);
        }
    }

    internal static bool Confirm(IEnumerable<Receipt> marks)
    {
        var records=marks.Where(r=>r!=null && r.Seen!=null && r.Seen.Length>0).ToList();
        if(records.Count==0) return true;
        return Change(d=>{
            foreach(var r in records)
            {
                var old=d.Delivered.FirstOrDefault(a=>a.Key==r.Key);
                var seen=new HashSet<string>(r.Seen);
                if(old!=null) {seen.UnionWith(old.Seen);d.Delivered.Remove(old);}
                d.Delivered.Insert(0,new Receipt{Key=r.Key,Seen=seen.ToArray()});
            }
            return true;
        });
    }

#if RELAY_TESTS
    internal static void Reload() {lock(Gate){data=null;loaded=null;}}
#endif
}
