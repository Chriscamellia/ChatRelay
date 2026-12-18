using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

// Only non-secret text questions are held, in memory, until resolution.
// The wire request ID stays in the host. An editor gets a one-use token.
sealed class DesktopQuestions
{
    sealed class Entry
    {
        internal ChatQuestion Prompt;
        internal TaskCompletionSource<bool> Reply;
    }
    readonly Dictionary<object,Entry> requests=new Dictionary<object,Entry>();
    EventWaitHandle signal;
    internal bool Any {get{lock(requests) return requests.Count>0;}}
    void Changed()
    {
        if(requests.Count==0)
        {
            if(signal!=null){signal.Reset();signal.Dispose();signal=null;}
            return;
        }
        if(signal==null) signal=DesktopChannel.QuestionSignal();
        signal.Set();
    }
    void Remove(object id,bool acknowledged)
    {
        Entry item;
        if(id==null || !requests.TryGetValue(id,out item)) return;
        requests.Remove(id);
        if(item.Reply!=null) item.Reply.TrySetResult(acknowledged);
        Changed();
    }
    internal void Clear()
    {
        lock(requests) foreach(var key in requests.Keys.ToArray()) Remove(key,false);
    }
    internal void DesktopResponded(object id) {lock(requests) Remove(id,false);}
    internal void Observe(string method,object p,object id)
    {
        lock(requests)
        {
            string chat=Wire.Get(p,"threadId");
            if(method=="account/updated") {Clear();return;}
            if(method=="item/tool/requestUserInput")
            {
                if(id==null || requests.Count>=64 || Preferences.Flag("Privacy")) return;
                var question=ChatQuestion.FromRequest(p,id);
                if(question==null) return;
                question.RequestId=Guid.NewGuid().ToString("N");
                Remove(id,false);
                requests.Add(id,new Entry{Prompt=question});
                Changed();
            }
            else if(method=="serverRequest/resolved")
            {
                var key=Wire.Field(p,"requestId");
                Entry item;
                if(key!=null && requests.TryGetValue(key,out item) && item.Prompt.Chat==chat) Remove(key,true);
            }
            else if(method=="turn/completed" || method=="turn/started" || method=="thread/closed")
            {
                string turn=Wire.Get(p,"turn","id");
                foreach(var pair in requests.ToArray())
                {
                    var q=pair.Value.Prompt;
                    if(q.Chat==chat && (method=="thread/closed" ||
                        (method=="turn/completed"?q.Turn==turn:q.Turn!=turn))) Remove(pair.Key,false);
                }
            }
        }
    }
    internal ChatQuestion Current(string chat,string turn)
    {
        lock(requests)
        {
            var found=requests.Values.Where(x=>x.Prompt.Chat==chat && x.Prompt.Turn==turn).Take(2).ToArray();
            return found.Length==1 && found[0].Reply==null?found[0].Prompt.Copy():null;
        }
    }
    internal Task<bool> Claim(ChatQuestion q,out object id)
    {
        id=null;
        lock(requests)
        {
            if(q==null || !q.Same(Current(q.Chat,q.Turn))) return null;
            foreach(var item in requests)
            {
                if(item.Value.Reply!=null || !item.Value.Prompt.Same(q)) continue;
                id=item.Key;
                item.Value.Reply=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                return item.Value.Reply.Task;
            }
        }
        return null;
    }
}
