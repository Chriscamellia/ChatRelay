using System;
using System.Linq;
using System.Web.Script.Serialization;

// App-server submissions have a client ID. The desktop creates its own ID,
// so for a native click require a new, exact user item after our checkpoint.
sealed class DispatchReceipt
{
    string chat="",owner="",client="",after="",expected="";
    DateTime started;
    bool question;
    internal bool Desktop {get{return after!="";}}
    internal bool Delayed {get{return DateTime.UtcNow-started>TimeSpan.FromSeconds(8);}}
#if RELAY_TESTS
    internal void SimulateDelay() {started=DateTime.UtcNow.AddSeconds(-11);}
#endif
    internal void Begin(ChatRef row,string clientId)
    {
        chat=row.Id;owner=row.Owner;client=clientId;
        started=DateTime.UtcNow;
        after=expected="";
        question=false;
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
    {
        if(Preferences.Privacy || (client=="" && !Desktop) || chat=="") return false;
        try
        {
            if(ChatData.Owner()!=owner) return false;
            using(var db=new TipStore(ClientFiles.History))
            {
                if(Desktop)
                    return db.Query(@"SELECT json_extract(item_json,'$.content[0].text') FROM thread_items
                        WHERE thread_id=? AND rollout_ordinal>CAST(? AS INTEGER) AND item_type='userMessage'
                        AND json_valid(item_json) AND json_array_length(item_json,'$.content')=1
                        AND json_extract(item_json,'$.content[0].type')='text'
                        ORDER BY rollout_ordinal LIMIT 12",chat,after).Any(r=>Matches(expected,r[0],question));
                return db.Query(@"SELECT 1 FROM thread_items WHERE thread_id=? AND item_type='userMessage'
                    AND json_valid(item_json) AND coalesce(json_extract(item_json,'$.clientId'),
                    json_extract(item_json,'$.clientUserMessageId'))=? LIMIT 1",chat,client).Count!=0;
            }
        }
        catch {return false;}
    }
}
