using System;
using System.Text.RegularExpressions;

// A spinner describes the sidebar now. It does not identify the turn whose
// final answer is on disk. In particular an async question may have phase
// "final_answer" while a turn is still running or being interrupted.
static class TurnEvidence
{
    internal static bool LimitReached(TipStore db,string chat,string turn)
    {
        try
        {
            return db.Query(@"SELECT 1 FROM thread_turns WHERE thread_id=? AND turn_id=?
                AND status='failed' AND json_valid(error_json) AND
                json_extract(error_json,'$.codexErrorInfo')='usageLimitExceeded' LIMIT 1",
                chat,turn).Count==1;
        }
        catch(System.IO.IOException) {return false;} // Older history stores have no error_json.
    }
    internal static bool Paused(string status)
    {
        return status=="interrupted" || status=="paused" || status=="cancelled" || status=="canceled"
            || status=="aborted" || status=="stopped";
    }

    internal static bool AsksForInput(string text)
    {
        string line=(text??"").TrimEnd().TrimEnd('*','_',' ','。','.','！','!');
        line=line.Substring(line.LastIndexOf('\n')+1).Trim();
        if(line.Length==0 || line.Length>360 || line.StartsWith("    ") || line.StartsWith(">")) return false;
        return Regex.IsMatch(line,
            @"(?:请你?(?:先)?(?:选择|回复|确认|输入|提供|告诉我|授权)|需要你(?:先)?(?:回复|确认|选择|提供|授权)|等你(?:回复|确认|选择|提供)|(?:please|could you|can you)\s+(?:confirm|choose|select|reply|provide|approve|enter)\b)",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant) ||
            (line.EndsWith("?") || line.EndsWith("？")) &&
            Regex.IsMatch(line,@"你(?:想|希望|选择|选|要|觉得|能|可以)|是否(?:继续|允许|同意|确认)|可以吗|哪(?:个|种|项)|\b(?:would you|do you|shall I|should I|which|can I|may I)\b",
                RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
    }

    internal static void Finish(TipStore db,TaskEntry entry)
    {
        var row=entry.Row;
        if(row.State!="completed") return;
        // One bounded tail per permitted turn. A late user reply or an
        // unanswered async notification cannot count as the final result.
        var tail=db.Query(@"SELECT item_type,item_id,json_extract(item_json,'$.delivery'),
            json_extract(item_json,'$.phase'),json_array_length(item_json,'$.questions'),
            substr(trim(json_extract(item_json,'$.text')),-420),created_at_ms
            FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type IN ('userMessage','agentMessage')
            AND json_valid(item_json) ORDER BY rollout_ordinal DESC LIMIT 1",row.Id,row.Turn);
        if(tail.Count==0 || tail[0][0]!="agentMessage") return;
        var last=tail[0];
        long stamp;
        bool recent=Int64.TryParse(last[6],out stamp) && stamp> DateTimeOffset.UtcNow.AddHours(-24).ToUnixTimeMilliseconds();
        if(last[4]!="" && last[4]!="0")
        {
            if(!recent) return;
            entry.Pending=ChatData.Pending(db,new[]{row.Id,row.Title},row.Turn);
            if(entry.Pending!=null) entry.Pending.OwnerKey=row.Owner;
            return;
        }
        if(last[2]=="async" || last[3]!="" && last[3]!="final_answer" || String.IsNullOrWhiteSpace(last[5])) return;
        if(AsksForInput(last[5]))
        {
            if(!recent) return;
            entry.Pending=new BubbleInfo{ChatId=row.Id,OwnerKey=row.Owner,Title=BubbleInfo.Clean(row.Title,80),
                State=Ui.T("等你回复","Your turn"),Text=BubbleInfo.Clean(last[5],360),
                Key=entry.Key+"#reply-"+last[1],Alert=true,Source=Ui.T("待回复","Reply requested")};
            return;
        }
        entry.FinalReply=true;
    }
}
