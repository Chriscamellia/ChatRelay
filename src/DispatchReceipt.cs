using System;

// A queued or uncertain write does not count as delivered. Match the exact
// local client id in the intended conversation, never a title or text prefix.
sealed class DispatchReceipt
{
    string chat="",owner="",client="";
    DateTime until;
    internal void Begin(ChatRef row,string clientId)
    {
        chat=row.Id;owner=row.Owner;client=clientId;
        until=DateTime.UtcNow.AddMinutes(10);
    }
    internal bool Observed()
    {
        if(Preferences.Privacy || client=="" || chat=="" || DateTime.UtcNow>until) return false;
        try
        {
            if(ChatData.Owner()!=owner) return false;
            using(var db=new TipStore(ClientFiles.History))
                return db.Query(@"SELECT 1 FROM thread_items WHERE thread_id=? AND item_type='userMessage'
                    AND json_valid(item_json) AND coalesce(json_extract(item_json,'$.clientId'),
                    json_extract(item_json,'$.clientUserMessageId'))=? LIMIT 1",chat,client).Count!=0;
        }
        catch {return false;}
    }
}
