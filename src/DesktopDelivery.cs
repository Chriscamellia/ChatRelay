using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Windows.Automation;

// A second app-server cannot steer a desktop-owned turn. Only a user's
// explicit submit can enter this adapter. Never switch threads, type keys,
// set focus, read the clipboard, or invoke a general confirmation button.
sealed class DesktopDelivery
{
    readonly AutomationElement document;
    readonly int pid;
    readonly string title;
    readonly Func<bool> valid;
    readonly Stopwatch clock=Stopwatch.StartNew();
    bool touched;

    DesktopDelivery(AutomationElement doc,string caption,Func<bool> check)
    {
        document=doc;
        pid=doc.Current.ProcessId;
        title=caption;
        valid=check;
    }

    static string T(string zh,string en){return Ui.T(zh,en);}
    internal static bool CurrentRoute(ChatRef row)
    {
        Guid id;
        if(row==null || !Guid.TryParseExact(row.Id,"D",out id) || id==Guid.Empty ||
            String.IsNullOrWhiteSpace(row.Title) || String.IsNullOrEmpty(row.Owner) ||
            row.Owner.Length!=64 || Preferences.Privacy) return false;
        try
        {
            using(var db=new TipStore(ClientFiles.Owner))
                return db.Query(@"SELECT 1 FROM settings s
                    WHERE s.scope=?1 AND s.key='desktop-last-route-v1' AND json_valid(s.value)
                    AND coalesce(json_extract(s.value,'$.route'),json_extract(s.value,'$'))=?2
                    AND s.scope='electron-owner-atoms:'||(SELECT json_extract(value,'$') FROM settings
                        WHERE scope='global' AND key='electron-renderer-content-owner' LIMIT 1)
                    LIMIT 1","electron-owner-atoms:"+row.Owner,"/local/"+row.Id).Count==1;
        }
        catch {return false;}
    }

    static IntPtr SingleWindow()
    {
        var windows=new HashSet<IntPtr>();
        bool minimized=false;
        using(var self=Process.GetCurrentProcess())
            foreach(var name in new[]{"ChatGPT","Codex"})
                foreach(var p in Process.GetProcessesByName(name))
                    using(p)
                    {
                        if(p.SessionId!=self.SessionId || p.MainWindowHandle==IntPtr.Zero || !Native.IsChat(p.MainWindowHandle)) continue;
                        if(Native.IsIconic(p.MainWindowHandle)) minimized=true;
                        foreach(var h in SceneSource.Windows(p.MainWindowHandle)) windows.Add(h);
                    }
        if(minimized && windows.Count==0)
            throw new InvalidOperationException(T("后台未连接。下次请用喵传启动 Codex，或先还原窗口。","Start Codex with MewRelay, or restore the window."));
        if(windows.Count>1)
            throw new InvalidOperationException(T("有多个 Codex 窗口，无法确认目标。请在原聊天发送。","Multiple Codex windows. Send in the original chat."));
        return windows.Count==1 && !Native.IsIconic(windows.First())?windows.First():IntPtr.Zero;
    }

    static InvalidOperationException Unavailable()
    {
        return new InvalidOperationException(T("后台未连接。下次请用喵传启动 Codex，或显示原聊天。","Start Codex with MewRelay, or show this chat."));
    }
    static IEnumerable<AutomationElement> Nodes(AutomationElement parent,ControlType kind)
    {
        return parent.FindAll(TreeScope.Descendants,new PropertyCondition(
            AutomationElement.ControlTypeProperty,kind)).Cast<AutomationElement>();
    }
    static AutomationElement Only(IEnumerable<AutomationElement> nodes)
    {
        var matches=nodes.Take(2).ToArray();
        return matches.Length==1?matches[0]:null;
    }
    internal static bool IsSubmit(string name,bool answer)
    {
        return name=="发送" || name=="发送消息" || name=="發送" || name=="傳送" || name=="Send" || name=="Send message" ||
            (answer ? name=="发送回答" || name=="Submit answers" || name=="Send answers" :
              name=="引导" || name=="引導" || name=="引导提示词" || name=="立即发送" || name=="Steer" || name=="Steer prompt" || name=="Send now");
    }
    internal static bool QueueButton(string name)
    {
        return name=="排队" || name=="排隊" || name=="加入队列" || name=="将提示词加入队列" ||
            name=="Queue" || name=="Queue message" || name=="Queue prompt";
    }
    static bool Visible(AutomationElement node,int pid)
    {
        if(node==null) return false;
        var c=node.Current;
        return c.ProcessId==pid && !c.IsOffscreen && !c.BoundingRectangle.IsEmpty && c.BoundingRectangle.Width>1;
    }
    internal static AutomationElement Document(AutomationElement root,string title)
    {
        var doc=Only(Nodes(root,ControlType.Document).Where(e=>Visible(e,root.Current.ProcessId)));
        return doc!=null && doc.Current.Name==title?doc:null;
    }
    internal static void Submit(PromptTarget target,string text,bool answer,bool allow,DispatchReceipt receipt)
    {
        var row=target.Row;
        if(!CurrentRoute(row)) throw Unavailable();
        var handle=SingleWindow();
        if(handle==IntPtr.Zero) throw Unavailable();
        var root=AutomationElement.FromHandle(handle);
        var doc=Document(root,row.Title);
        if(doc==null || !target.Valid(allow,answer)) throw Unavailable();
        if(Catalog.List(allow,row.Owner).Count(r=>r.Title==row.Title)!=1)
            throw new InvalidOperationException(T("同名聊天，请在原窗发送","Duplicate title · Use Codex"));
        receipt.BeginDesktop(row,text,answer);
        Deliver(doc,row.Title,target,text,answer,delegate {
            return !Preferences.Privacy && Native.Pid(handle)==root.Current.ProcessId &&
                Native.IsWindowVisible(handle) && !Native.IsIconic(handle) &&
                CurrentRoute(row) && target.Valid(allow,answer);
        });
    }

    // Tests supply an isolated accessibility tree. Production also checks
    // the signed-in owner, current route and conversation before each action.
    internal static void Deliver(AutomationElement doc,string title,PromptTarget target,string text,bool answer,Func<bool> check)
    {
        var delivery=new DesktopDelivery(doc,title,check);
        try {delivery.Write(target,text,answer);}
        catch(InvalidOperationException) {throw;}
        catch
        {
            if(delivery.touched) throw Draft();
            throw Unavailable();
        }
    }
    static InvalidOperationException OnlyQueue()
    {
        return new InvalidOperationException(T("Codex 当前只提供排队。要直接发送，请在 Codex 设置 → 常规 → 后续消息处理方式选「引导」。",
            "Queue mode is on. For direct sending, choose Steer in Codex Settings → General → Follow-up behavior."));
    }
    static InvalidOperationException Draft()
    {
        return new InvalidOperationException(T("未点发送，请核对原窗草稿","Check draft in Codex"));
    }
    void Verify()
    {
        if(clock.ElapsedMilliseconds>9000 || !Visible(document,pid) || document.Current.Name!=title || !valid())
            throw touched?Draft():Unavailable();
    }
    static string Lines(string s) {return (s??"").Replace("\r\n","\n").Replace("\r","\n");}
    static string Flat(string s){return String.Join(" ",(s??"").Split((char[])null,StringSplitOptions.RemoveEmptyEntries));}
    internal static bool QuestionLabel(string group,string question)
    {
        var label=Flat(group);
        var expected=Flat(question);
        if(expected.Length==0) return false;
        if(label==expected) return true;
        int index=label.IndexOf(expected,StringComparison.Ordinal);
        if(index<1 || index>64) return false;
        var prefix=label.Substring(0,index).Trim();
        var suffix=label.Substring(index+expected.Length).Trim();
        return (prefix=="问题" || prefix=="问题 忽略" || prefix=="Question" || prefix=="Question Dismiss" ||
            prefix=="Question Ignore") && (suffix=="" || suffix=="听写 跳过 发送" || suffix=="跳过 发送" ||
            suffix=="Dictate Skip Send" || suffix=="Skip Send" || suffix=="Dictate Skip Submit");
    }
    internal static bool IsEditor(string style)
    {
        return (style??"").Split(' ').Contains("ProseMirror");
    }
    sealed class Surface
    {
        internal AutomationElement Field,Panel;
        internal ValuePattern Value;
    }
    // A question card can be nested inside the prompt group. Only the
    // nearest matching editor may supply the action for this submission.
    bool InPanel(AutomationElement action,AutomationElement panel)
    {
        var walk=TreeWalker.ControlViewWalker;
        var node=action;
        for(int i=0;i<9;i++)
        {
            node=walk.GetParent(node);
            if(node==null) return false;
            if(Automation.Compare(node,panel)) return true;
            if(node.Current.ControlType==ControlType.Group &&
                !String.IsNullOrWhiteSpace(node.Current.Name) &&
                Nodes(node,ControlType.Edit).Any(e=>IsEditor(e.Current.ClassName))) return false;
        }
        return false;
    }
    Surface Match(Choice question)
    {
        var candidates=new List<Surface>();
        foreach(var element in Nodes(document,ControlType.Edit))
        {
            if(!Visible(element,pid)) continue;
            var c=element.Current;
            if(!IsEditor(c.ClassName) || !c.IsEnabled || c.IsPassword) continue;
            var group=TreeWalker.ControlViewWalker.GetParent(element);
            if(!Visible(group,pid) || group.Current.ControlType!=ControlType.Group) continue;
            if(question!=null)
            {
                if(!QuestionLabel(group.Current.Name,question.Title)) continue;
                var radios=Nodes(group,ControlType.RadioButton).Where(r=>Visible(r,pid)).Select(r=>r.Current.Name);
                if(!radios.SequenceEqual(question.Options)) continue;
            }
            else
            {
                if(!String.IsNullOrWhiteSpace(group.Current.Name) ||
                    Nodes(group,ControlType.Edit).Count(e=>Visible(e,pid) && InPanel(e,group))!=1 ||
                    Nodes(group,ControlType.RadioButton).Any(e=>Visible(e,pid) && InPanel(e,group))) continue;
                if(!Nodes(group,ControlType.Button).Any(b=>Visible(b,pid) &&
                    b.Current.ClassName.Contains("composer") && (IsSubmit(b.Current.Name,false) ||
                    QueueButton(b.Current.Name) || b.Current.Name=="停止" || b.Current.Name=="Stop" || b.Current.Name=="Stop responding")
                    && InPanel(b,group))) continue;
            }
            object pattern;
            if(!element.TryGetCurrentPattern(ValuePattern.Pattern,out pattern) || ((ValuePattern)pattern).Current.IsReadOnly) continue;
            candidates.Add(new Surface{Field=element,Panel=group,Value=(ValuePattern)pattern});
        }
        if(candidates.Count!=1) throw Unavailable();
        return candidates[0];
    }

    static bool Empty(string value){return String.IsNullOrEmpty(value) || value=="\n" || value=="\r\n";}
    static bool SameText(string field,string text)
    {
        string value=Lines(field),expected=Lines(text);
        return value==expected || value==expected+"\n";
    }
    void Write(PromptTarget target,string text,bool answer)
    {
        if(answer && (target.Question==null || target.Question.RequestId!=null || target.Question.Answer()!=text))
            throw Unavailable();
        if(answer && target.Question.Rows.Count!=1)
            throw new InvalidOperationException(T("多题请在原窗口回答","Answer all in Codex"));
        Choice choice=answer?target.Question.Rows[0]:null;
        var surface=Match(choice);
        var value=answer?choice.Value.Trim():text;
        Verify();
        var current=surface.Value.Current.Value;
        if(!Empty(current) && !SameText(current,value))
            throw new InvalidOperationException(T("原窗口有草稿，已保留","Codex has a draft"));
        var radios=Nodes(surface.Panel,ControlType.RadioButton).Where(n=>answer && Visible(n,pid)).ToList();
        var selected=radios.Where(r=>((SelectionItemPattern)r.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected).ToList();
        if(selected.Any(r=>r.Current.Name!=value))
            throw new InvalidOperationException(T("原窗已选其他答案","Different choice in Codex"));
        var radio=Only(radios.Where(r=>r.Current.Name==value));
        if(radio!=null)
        {
            if(!Empty(current) || !radio.Current.IsEnabled) throw Draft();
            if(selected.Count==0)
            {
                var option=(SelectionItemPattern)radio.GetCurrentPattern(SelectionItemPattern.Pattern);
                Verify();
                touched=true;
                option.Select();
            }
        }
        else if(Empty(current))
        {
            Verify();
            if(!Empty(surface.Value.Current.Value)) throw Draft();
            touched=true;
            surface.Value.SetValue(Lines(value));
        }
        // Wait for the editor's own state change. Never click the Stop
        // button occupying the same spot, a permission, or an implicit queue.
        var timer=Stopwatch.StartNew();
        bool queueOnly=false;
        while(timer.ElapsedMilliseconds<1650)
        {
            Thread.Sleep(65);
            var actions=Nodes(surface.Panel,ControlType.Button).Where(b=>Visible(b,pid) &&
                b.Current.IsEnabled && b.Current.ClassName.Contains("composer") &&
                (IsSubmit(b.Current.Name,answer) || QueueButton(b.Current.Name)) && InPanel(b,surface.Panel)).ToArray();
            var button=Only(actions.Where(b=>IsSubmit(b.Current.Name,answer)));
            if(button==null)
            {
                queueOnly=!answer && actions.Length==1 && QueueButton(actions[0].Current.Name);
                if(queueOnly && timer.ElapsedMilliseconds>260) break;
                continue;
            }
            var reread=Match(choice);
            if(!Automation.Compare(reread.Field,surface.Field)) throw Draft();
            if(radio!=null)
            {
                if(!((SelectionItemPattern)radio.GetCurrentPattern(SelectionItemPattern.Pattern)).Current.IsSelected ||
                   !Empty(reread.Value.Current.Value)) throw Draft();
            }
            else if(!SameText(reread.Value.Current.Value,value)) continue;
            object invoke;
            if(!button.TryGetCurrentPattern(InvokePattern.Pattern,out invoke)) throw Draft();
            Verify();
            if(!Visible(button,pid) || !button.Current.IsEnabled || !IsSubmit(button.Current.Name,answer) ||
                !InPanel(button,surface.Panel)) throw Draft();
            if(radio==null && !SameText(surface.Value.Current.Value,value)) throw Draft();
            try {((InvokePattern)invoke).Invoke();}
            catch { /* Invocation may have succeeded. Only a matching receipt settles this. */ }
            return;
        }
        if(queueOnly)
        {
            // No queue is created by Send now. Remove only text we just
            // inserted into an empty field while it still exactly matches.
            if(touched && Empty(current))
            {
                var same=Match(null);
                Verify();
                if(!Automation.Compare(surface.Field,same.Field) || !SameText(same.Value.Current.Value,value)) throw Draft();
                same.Value.SetValue("");
            }
            throw OnlyQueue();
        }
        throw Draft();
    }
}
