using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

// A local thread ID and a cloud conversation ID are different namespaces.
// A private conversation URL is a hint, never a public link to forward.
enum SidebarKind { Unknown, Local, Cloud, Shared, Conflict }
sealed class SidebarHint
{
    internal SidebarKind Kind;
    internal string Id="";
    internal SharedLink Link;

    static readonly Regex Identifier=new Regex(
        @"\A(?<prefix>codex://threads?/|thread://|chatgpt-conversation://|chatgpt-conversation:|chatgpt://c/|https://chatgpt\.com/c/|https://chat\.openai\.com/c/|(?:chatgpt-conversation|sidebar-chatgpt-conversation|chat|conversation|thread|sidebar-thread|thread-item)[-:/_])?(?<id>[a-f0-9-]{36})/?\z",
        RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(60));

    internal static SidebarHint Parse(string raw)
    {
        var hint=new SidebarHint();
        if(String.IsNullOrWhiteSpace(raw) || raw.Length>256) return hint;
        var share=SharedLink.Parse(raw);
        if(share!=null) return new SidebarHint{Kind=SidebarKind.Shared,Link=share};
        var hit=Identifier.Match(raw.Trim());
        Guid id;
        if(!hit.Success || !Guid.TryParseExact(hit.Groups["id"].Value,"D",out id) || id==Guid.Empty) return hint;
        string prefix=hit.Groups["prefix"].Value.ToLowerInvariant();
        hint.Id=id.ToString("D");
        if(prefix.StartsWith("codex://") || prefix=="thread://") hint.Kind=SidebarKind.Local;
        else if(prefix.StartsWith("https://") || prefix.StartsWith("chatgpt") || prefix.StartsWith("sidebar-chatgpt"))
            hint.Kind=SidebarKind.Cloud;
        return hint;
    }

    // Never use the drag object's title or arbitrary serialized data. Only
    // native Unicode text with an exact, recognized URL shape is relevant.
    internal static SidebarHint FromDrop(IDataObject data)
    {
        try
        {
            if(data!=null && data.GetDataPresent(DataFormats.UnicodeText,false))
            {
                string raw=data.GetData(DataFormats.UnicodeText,false) as string;
                if(raw!=null && raw.Length<=256 && raw.Contains("://"))
                    return Parse(raw);
            }
        }
        catch { }
        return new SidebarHint();
    }

    internal static SidebarHint Combine(SidebarHint first,SidebarHint second)
    {
        if(first==null) return second??new SidebarHint();
        if(second==null) return first;
        if(first.Kind==SidebarKind.Conflict || second.Kind==SidebarKind.Conflict)
            return new SidebarHint{Kind=SidebarKind.Conflict};
        if(first.Link!=null || second.Link!=null)
        {
            if(first.Kind==SidebarKind.Local || second.Kind==SidebarKind.Local ||
                first.Link!=null && second.Link!=null && first.Link.Address!=second.Link.Address)
                return new SidebarHint{Kind=SidebarKind.Conflict};
            return first.Link!=null?first:second;
        }
        if(first.Id!="" && second.Id!="" && !String.Equals(first.Id,second.Id,StringComparison.OrdinalIgnoreCase)
            || first.Kind!=SidebarKind.Unknown && second.Kind!=SidebarKind.Unknown && first.Kind!=second.Kind)
            return new SidebarHint{Kind=SidebarKind.Conflict};
        return second.Kind!=SidebarKind.Unknown || first.Id=="" ? second:first;
    }
}

// This cache is incomplete. A hit can prevent a cloud title from selecting
// an identically named local chat, but a miss never proves a chat is local.
static class CloudTitles
{
    internal static bool Contains(string owner,string title)
    {
        if(String.IsNullOrWhiteSpace(title) || title.Length>512 || owner==null || owner.Length!=64) return false;
        try
        {
            using(var store=new TipStore(ClientFiles.Owner))
            {
                // Only ask for a yes/no title match in the active account.
                // The query never returns snippets, content, account IDs or URLs.
                var rows=store.Query(@"SELECT 1 FROM settings s, json_each(s.value) e
                    WHERE s.scope=?1 AND s.key='chatgpt-search-results-v2' AND json_valid(s.value)
                    AND e.type='object' AND json_extract(e.value,'$.item.source_type')='conversation'
                    AND json_extract(e.value,'$.item.payload.kind')='conversation'
                    AND coalesce(json_extract(e.value,'$.item.payload.is_archived'),0)=0
                    AND trim(json_extract(e.value,'$.item.title'))=?2
                    AND s.scope='electron-owner-atoms:'||(SELECT json_extract(value,'$') FROM settings
                        WHERE scope='global' AND key='electron-renderer-content-owner' LIMIT 1)
                    LIMIT 1","electron-owner-atoms:"+owner,title.Trim());
                return rows.Count!=0;
            }
        }
        catch { return false; }
    }
}

enum LinkRoute { Local, ExistingShare, Cloud, Unverified, Pick, Denied, Stale, Conflict }

sealed class SidebarDecision
{
    internal LinkRoute Route;
    internal ChatRef Row;
    internal SharedLink Link;
    internal List<ChatRef> Candidates=new List<ChatRef>();

    internal static SidebarDecision Decide(SidebarHint hint,string title,bool reliable,
        List<ChatRef> index,bool permitOther,bool knownCloud)
    {
        var result=new SidebarDecision();
        if(hint.Kind==SidebarKind.Conflict)
        {
            result.Route=LinkRoute.Conflict;
            return result;
        }
        if(hint.Link!=null)
        {
            result.Route=LinkRoute.ExistingShare;
            result.Link=hint.Link;
            return result;
        }
        if(hint.Kind==SidebarKind.Cloud)
        {
            result.Route=LinkRoute.Cloud;
            return result;
        }
        var all=Catalog.Match(index,title,hint.Id);
        result.Candidates=all.Where(r=>permitOther || !r.Local).ToList();
        if(all.Count==0)
        {
            // Keep the wait visible even when the provider omits row metadata.
            // A failure to find a local title must never choose the last chat.
            result.Route=hint.Kind==SidebarKind.Local?LinkRoute.Denied:
                knownCloud ? LinkRoute.Cloud:LinkRoute.Unverified;
            return result;
        }
        if(result.Candidates.Count==0)
        {
            result.Route=hint.Id=="" && knownCloud ? LinkRoute.Cloud:LinkRoute.Denied;
            return result;
        }
        if(hint.Id=="" && knownCloud)
        {
            // Both catalogs have this name. Offer the local matches in place
            // while allowing the user to complete native cloud sharing.
            result.Route=LinkRoute.Unverified;
            return result;
        }
        if(all.Count!=1 || (hint.Id=="" && (!reliable ||
            !String.Equals(all[0].Title.Trim(),(title??"").Trim(),StringComparison.Ordinal))))
        {
            result.Route=LinkRoute.Pick;
            return result;
        }
        result.Route=LinkRoute.Local;
        result.Row=all[0];
        return result;
    }
}
