using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

// The tray, search results and the main window all invoke these same commands.
// Labels may be translated. Only stable, allow-listed keys go into the profile.
enum Section { Home, Transfer, Preview, Alerts, Privacy, General, Shortcuts }

sealed class Feature
{
    internal string Id, Name, Note, Terms;
    internal Section Page;
    internal Action<int> Apply;
    internal Func<int> Read;
    internal Func<string> Reason, Count, Detail;
    internal string[] Choices;
    internal string Needs = "";
    internal bool Shortcut, Warn;
    internal bool Switch { get { return Read!=null && Choices==null; } }
    internal int Value { get { return Read==null ? -1 : Read(); } }
    internal string Disabled { get { return Reason==null ? "" : Reason()??""; } }
    internal string Caption { get { return Detail==null ? Note : Detail(); } }
    internal string Badge { get { return Count==null ? "" : Count(); } }
    internal bool Run(int index=-1)
    {
        if(Disabled.Length>0) return false;
        if(Choices!=null && (index<0 || index>=Choices.Length)) return false;
        if(Switch) index=Value==1 ? 0 : 1;
        Apply(index);
        return true;
    }

    internal static string Fold(string s)
    {
        try {s=(s??"").Normalize(NormalizationForm.FormKC);}
        catch(ArgumentException) {return "";}
        return new string(s.Where(c=>!Char.IsWhiteSpace(c)).Select(Char.ToLowerInvariant).ToArray());
    }
    internal int Rank(string[] words)
    {
        string title=Fold(Name);
        string terms=Fold(Terms);
        string body=Fold(Note+" "+(Choices==null?"":String.Join(" ",Choices)));
        int rank=0;
        foreach(string word in words)
        {
            if(title==word) continue;
            if(title.StartsWith(word,StringComparison.Ordinal)) rank++;
            else if(title.Contains(word)) rank+=2;
            else if(terms.Contains(word)) rank+=3;
            else if(body.Contains(word)) rank+=4;
            else return -1;
        }
        return rank;
    }
}

sealed class FeatureSet
{
    internal const int Maximum=6;
    internal const string Defaults="find,shelf,tasks,inbox,hover,desktop";
    readonly List<Feature> all=new List<Feature>();
    readonly List<string> pinned=new List<string>();
    internal IEnumerable<Feature> All { get {return all;} }
    internal IEnumerable<Feature> Pinned { get {return pinned.Select(id=>this[id]);} }
    internal int Size {get{return pinned.Count;}}
    internal string Order {get{return String.Join(",",pinned);}}
    internal Feature this[string id] {get{return all.First(x=>x.Id==id);}}
    internal bool Has(string id) {return pinned.Contains(id);}
    internal Action Changed;

    internal Feature Add(Section page,string id,string name,string note,string terms,Action act)
    {
        if(all.Any(x=>x.Id==id)) throw new ArgumentException("Duplicate command "+id);
        var f=new Feature{Page=page,Id=id,Name=name,Note=note,Terms=terms,Apply=i=>act()};
        all.Add(f);
        return f;
    }
    internal Feature Toggle(Section page,string id,string name,string note,string terms,Func<bool> state,Action<bool> apply)
    {
        var f=Add(page,id,name,note,terms,null);
        f.Read=()=>state()?1:0;
        f.Apply=n=>apply(n==1);
        return f;
    }
    internal Feature Select(Section page,string id,string name,string note,string terms,string[] labels,Func<int> state,Action<int> apply)
    {
        var f=Add(page,id,name,note,terms,null);
        f.Read=state;
        f.Choices=labels;
        f.Apply=apply;
        return f;
    }
    internal IEnumerable<Feature> Search(string query)
    {
        var parts=(query??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries)
            .Select(Feature.Fold).Where(w=>w!="").Distinct().Take(12).ToArray();
        if(parts.Length==0) return Enumerable.Empty<Feature>();
        return all.Select(f=>new {Feature=f,Score=f.Rank(parts)})
            .Where(hit=>hit.Score>=0).OrderBy(hit=>hit.Score).Select(hit=>hit.Feature);
    }
    internal void Load(string value)
    {
        pinned.Clear();
        foreach(string key in (value??Defaults).Split(','))
        {
            if(pinned.Count==Maximum) break;
            if(!Has(key) && all.Any(f=>f.Id==key && f.Shortcut)) pinned.Add(key);
        }
        if(pinned.Count==0 && !String.IsNullOrEmpty(value) && value!=Defaults) Load(Defaults);
    }
    internal bool Edit(string id,int slot)
    {
        // -1 removes an entry. Existing entries can move within the list.
        // At the limit, an explicit slot is required for a replacement.
        if(!all.Any(f=>f.Id==id && f.Shortcut) || slot< -1 || slot>pinned.Count) return false;
        int old=pinned.IndexOf(id);
        if(slot==old || old<0 && slot==Maximum) return false;
        if(old>=0) pinned.RemoveAt(old);
        if(slot>=0)
        {
            if(pinned.Count==Maximum) pinned.RemoveAt(slot);
            pinned.Insert(Math.Min(slot,pinned.Count),id);
        }
        Save();
        return true;
    }
    internal void Restore() {Load(Defaults);Save();}
    void Save()
    {
        Preferences.SetText("TrayShortcuts",Order);
        if(Changed!=null) Changed();
    }
}
