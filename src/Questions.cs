using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

sealed class Choice
{
    internal string Title="",Id="";
    internal readonly List<string> Options=new List<string>();
    internal string Value="";
}

sealed class ChatQuestion
{
    internal string Item="",Turn="",Chat="";
    internal object RequestId {get;set;}
    internal static ChatQuestion FromRequest(object values,object requestId)
    {
        var q=new ChatQuestion{Chat=Wire.Get(values,"threadId"),Turn=Wire.Get(values,"turnId"),
            Item=Wire.Get(values,"itemId"),RequestId=requestId};
        if(q.Chat=="" || q.Turn=="" || q.Item=="" || requestId==null) return null;
        foreach(var v in Wire.List(values,"questions"))
        {
            var part=new Choice {Id=Wire.Get(v,"id"),Title=Wire.Get(v,"question")};
            if(part.Id=="" || String.IsNullOrWhiteSpace(part.Title) || q.Rows.Any(r=>r.Id==part.Id) ||
                Object.Equals(Wire.Field(v,"isSecret"),true) || q.Rows.Count>=32) return null;
            foreach(var option in Wire.List(v,"options"))
            {
                string name=Wire.Get(option,"label");
                if(name!="") part.Options.Add(name);
            }
            q.Rows.Add(part);
        }
        return q.Rows.Count==0?null:q;
    }
    internal object NativeAnswer()
    {
        if(RequestId==null || Rows.Count==0 || Rows.Any(c=>c.Id=="" || String.IsNullOrWhiteSpace(c.Value)))
            throw new InvalidOperationException(Ui.T("请完整回答","Complete the answers"));
        return new {answers=Rows.ToDictionary(c=>c.Id,c=>new {answers=new[]{c.Value.Trim()}})};
    }
    internal readonly List<Choice> Rows=new List<Choice>();
    internal string Key {get{return Library.Hash(Chat+"\n"+Turn+"\n"+Item);}}

    internal static bool LastIsQuestion(TipStore db,string chat,string turn)
    {
        var last=db.Query(@"SELECT coalesce(json_array_length(item_json,'$.questions'),0)
            FROM thread_items WHERE thread_id=? AND turn_id=? AND item_type IN ('userMessage','agentMessage')
            AND json_valid(item_json) ORDER BY rollout_ordinal DESC LIMIT 1",chat,turn);
        return last.Count==1 && last[0][0]!="0";
    }
    internal static ChatQuestion Current(TipStore db,string chat,string turn)
    {
        var result=db.Query(ChatData.QuestionSQL,chat,turn);
        if(result.Count!=1 || result[0][0]=="") return null;
        var q=new ChatQuestion{Item=result[0][0],Turn=turn,Chat=chat};
        if(db.Query(@"SELECT 1 FROM thread_items i,json_each(i.item_json,'$.questions') j
            WHERE i.thread_id=? AND i.turn_id=? AND i.item_id=? AND json_valid(i.item_json)
            AND coalesce(json_extract(j.value,'$.isSecret'),json_extract(j.value,'$.is_secret'),0)<>0 LIMIT 1",
            chat,turn,q.Item).Count!=0) return null;
        var fields=db.Query(@"SELECT json_extract(q.value,'$.title'),q.key,coalesce(o.type,''),
            CASE WHEN o.type='text' THEN o.value ELSE '' END
            FROM thread_items i, json_each(i.item_json,'$.questions') q
            LEFT JOIN json_each(q.value,'$.options') o
            WHERE i.thread_id=? AND i.turn_id=? AND i.item_id=? AND i.item_type='agentMessage'
            AND json_valid(i.item_json) AND q.type='object' ORDER BY q.key,o.key",chat,turn,q.Item);
        foreach(var field in fields)
        {
            int n;
            if(!Int32.TryParse(field[1],out n) || n<0 || n>31 || n>q.Rows.Count || field[0].Length>12000 ||
                String.IsNullOrWhiteSpace(field[0])) return null;
            if(n==q.Rows.Count) q.Rows.Add(new Choice{Title=field[0]});
            if(field[2]=="text" && !String.IsNullOrWhiteSpace(field[3]) && field[3].Length<=16000)
                q.Rows[n].Options.Add(field[3]);
        }
        return q.Rows.Count>0 && q.Rows.Count.ToString()==result[0][2]?q:null;
    }
    internal ChatQuestion Copy()
    {
        var clone=new ChatQuestion{Chat=Chat,Turn=Turn,Item=Item,RequestId=RequestId};
        foreach(var c in Rows)
        {
            var copy=new Choice{Title=c.Title,Id=c.Id};
            copy.Options.AddRange(c.Options);
            clone.Rows.Add(copy);
        }
        return clone;
    }
    internal bool Same(ChatQuestion other)
    {
        return other!=null && Key==other.Key && Object.Equals(RequestId,other.RequestId) && Rows.Count==other.Rows.Count &&
            Rows.Select((r,i)=>other.Rows[i].Id==r.Id && other.Rows[i].Title==r.Title && r.Options.SequenceEqual(other.Rows[i].Options)).All(ok=>ok);
    }
    internal string Answer()
    {
        if(Rows.Count==0 || Rows.Any(c=>String.IsNullOrWhiteSpace(c.Value)))
            throw new InvalidOperationException(Ui.T("请回答每个问题","Answer each question"));
        // Only explicitly chosen answers to the still-pending visible
        // question. This is a user message. Never emit an approval RPC.
        if(!Regex.IsMatch(Item,@"^call_[A-Za-z0-9_-]{1,256}$"))
            return String.Join("\n\n",Rows.Select(c=>c.Title+"\n"+c.Value.Trim()));
        var json=new JavaScriptSerializer();
        var replies=Rows.Select((c,i)=>new{
            questionItemId=json.Serialize(new object[]{"request_user_input_async",Item,i}),
            question=c.Title,answer=c.Value.Trim()}).ToArray();
        return "<send_user_message_question_reply>\n"+json.Serialize(replies)+"\n</send_user_message_question_reply>";
    }
}

sealed class PromptTarget
{
    internal ChatRef Row;
    internal ChatQuestion Question;
    internal static bool LocalSend(bool permitted)
    {return permitted && !Preferences.Privacy && Preferences.Flag("LocalSend");}
    internal bool Running {get{return Row.State=="inProgress";}}
    internal string Name {get{return BubbleInfo.Clean(Row.Title,120)+"  ·  "+Row.Id.Substring(Row.Id.Length-6);}}
    internal static PromptTarget Resolve(string owner,string id,bool permit,bool includeDirect=true)
    {
        Guid parsed;
        if((includeDirect?Preferences.Privacy:Preferences.Flag("Privacy")) || String.IsNullOrEmpty(owner) || !Guid.TryParseExact(id,"D",out parsed) ||
            parsed==Guid.Empty || owner!=ChatData.Owner()) return null;
        var row=Catalog.List(permit,owner).SingleOrDefault(r=>r.Id==id);
        if(row==null) return null;
        using(var db=new TipStore(ClientFiles.History))
        {
            var latest=db.Query(@"SELECT turn_id,status FROM thread_turns WHERE thread_id=?
                ORDER BY rollout_ordinal DESC LIMIT 1",row.Id);
            if(latest.Count==0) return null;
            row.Turn=latest[0][0];
            row.State=latest[0][1];
            var request=includeDirect?PromptDispatch.Pending(row):null;
            return new PromptTarget {Row=row,Question=request!=null?request.Copy():
                (row.State=="inProgress" || row.State=="completed" && ChatQuestion.LastIsQuestion(db,id,row.Turn)
                    ?ChatQuestion.Current(db,id,row.Turn):null)};
        }
    }
    internal bool Valid(bool permit,bool answer)
    {
        var next=Resolve(Row.Owner,Row.Id,permit);
        return next!=null && next.Row.Workspace==Row.Workspace && next.Row.Local==Row.Local &&
            next.Row.Turn==Row.Turn && next.Row.State==Row.State &&
            (Question==null?!answer && next.Question==null:Question.Same(next.Question) && (answer || Question.RequestId==null));
    }
}
