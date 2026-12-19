using System;
using System.Linq;
using System.Web.Script.Serialization;

// App-server submissions have a client ID. The desktop creates its own ID,
// so for a native click require a new, exact user item after our checkpoint.
sealed class DispatchReceipt
{
    string chat="",owner="",client="",after="",expected="",turn="";
    internal enum State { Waiting,Recorded,Failed,Paused,Limit }
    // A transport ack is not a delivery receipt. Keep the original draft
    // until history for this login and this chat contains its own client ID.
    internal void ExpectTurn(string id) {turn=id??"";}
    internal void StartWaiting() {started=DateTime.UtcNow;}
    DateTime started;
    bool question;
    internal bool Desktop {get{return after!="";}}
    internal bool Delayed {get{return DateTime.UtcNow-started>TimeSpan.FromSeconds(8);}}
#if RELAY_TESTS
    internal void SimulateDelay() {started=DateTime.UtcNow.AddSeconds(-11);}
#endif
    internal void Begin(ChatRef row,string clientId,string body="",bool answer=false)
    {
        chat=row.Id;owner=row.Owner;client=clientId;
        started=DateTime.UtcNow;
        after=turn="";
        expected=body;
        question=answer;
    }
    internal void BeginDesktop(ChatRef row,string text,bool answer)
    {
        Begin(row,"");
        if(Preferences.Privacy || ChatData.Owner()!=owner || String.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException(Ui.T("无法核对聊天","Cannot verify chat"));
        using(var db=new TipStore(ClientFiles.History))
            after=db.Query("SELECT coalesce(max(rollout_ordinal),-1) FROM thread_items WHERE thread_id=?",chat).Single()[0];
        expected=text;
        question=answer;
    }
    static string Normalize(string s)
    {
        return (s??"").Replace("\r\n","\n").Replace("\r","\n").Trim();
    }
    static object[] Answers(string text)
    {
        const string start="<send_user_message_question_reply>",end="</send_user_message_question_reply>";
        text=Normalize(text);
        if(!text.StartsWith(start,StringComparison.Ordinal) || !text.EndsWith(end,StringComparison.Ordinal)) return null;
        string data=text.Substring(start.Length,text.Length-start.Length-end.Length);
        return new JavaScriptSerializer{MaxJsonLength=160000,RecursionLimit=6}.DeserializeObject(data) as object[];
    }
    internal static bool Matches(string expected,string actual,bool answer)
    {
        if(String.IsNullOrWhiteSpace(expected)) return false;
        if(Normalize(expected)==Normalize(actual)) return true;
        if(!answer) return false;
        try
        {
            var left=Answers(expected);
            var right=Answers(actual);
            if(left==null || right==null || left.Length<1 || left.Length!=right.Length) return false;
            for(int i=0;i<left.Length;i++)
            {
                string id=Wire.Get(left[i],"questionItemId");
                if(id=="" || id!=Wire.Get(right[i],"questionItemId") ||
                    Wire.Get(left[i],"question")!=Wire.Get(right[i],"question") ||
                    Wire.Get(left[i],"answer")!=Wire.Get(right[i],"answer")) return false;
            }
            return true;
        }
        catch {return false;}
    }
    internal bool Observed()
    {return Inspect()!=State.Waiting;}

    internal State Inspect()
    {
        if(Preferences.Privacy || (client=="" && !Desktop) || chat=="") return State.Waiting;
        try
        {
            if(ChatData.Owner()!=owner) return State.Waiting;
            using(var db=new TipStore(ClientFiles.History))
            {
                string found;
                if(Desktop)
                {
                    var row=db.Query(@"SELECT turn_id,json_extract(item_json,'$.content[0].text') FROM thread_items
                        WHERE thread_id=? AND rollout_ordinal>CAST(? AS INTEGER) AND item_type='userMessage'
                        AND json_valid(item_json) AND json_array_length(item_json,'$.content')=1
                        AND json_extract(item_json,'$.content[0].type')='text'
                        ORDER BY rollout_ordinal LIMIT 12",chat,after).FirstOrDefault(r=>Matches(expected,r[1],question));
                    if(row==null) return State.Waiting;
                    found=row[0];
                }
                else
                {
                    var rows=db.Query(@"SELECT turn_id, json_extract(item_json,'$.content[0].text')
                        FROM thread_items WHERE thread_id=?1 AND item_type='userMessage'
                        AND json_valid(item_json)
                        AND (json_extract(item_json,'$.clientId')=?2 OR json_extract(item_json,'$.clientUserMessageId')=?2)
                        ORDER BY rollout_ordinal DESC LIMIT 2",chat,client);
                    if(rows.Count!=1 || (turn!="" && rows[0][0]!=turn) ||
                        (expected!="" && !Matches(expected,rows[0][1],question))) return State.Waiting;
                    found=rows[0][0];
                }
                var status=db.Query("SELECT status FROM thread_turns WHERE thread_id=? AND turn_id=? LIMIT 1",chat,found);
                if(status.Count==0 || Preferences.Privacy || ChatData.Owner()!=owner) return State.Waiting;
                if(TurnEvidence.Paused(status[0][0])) return State.Paused;
                if(status[0][0]=="failed")
                    return TurnEvidence.LimitReached(db,chat,found)?State.Limit:State.Failed;
                return State.Recorded;
            }
        }
        catch {return State.Waiting;}
    }
}
