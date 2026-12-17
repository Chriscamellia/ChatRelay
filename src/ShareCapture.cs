using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

// A single explicitly armed interval. Remember the sequence number only,
// never earlier clipboard text. Untouched in the default drag-and-drop path.
sealed class ShareCapture
{
    long until;
    uint previous;
    internal bool Armed { get { return until!=0; } }
    internal void Arm(uint original,long now)
    {
        previous=original;
        until=now+60000;
    }
    internal void Cancel() { until=0;previous=0; }
    internal int Remaining(long now)
    {
        if(!Armed || now>=until) { Cancel();return 0; }
        return (int)((until-now+999)/1000);
    }

    // Separate timing and source checks so regression tests need no clipboard.
    internal SharedLink Changed(uint current,long now,Func<bool> trusted,Func<string> read)
    {
        if(Remaining(now)==0 || current==0 || current==previous) return null;
        previous=current;
        if(!trusted()) return null;
        var link=SharedLink.Parse(read());
        if(link!=null) Cancel();
        return link;
    }

#if !RELAY_TESTS
    [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr window);
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    [DllImport("user32.dll")] static extern bool IsClipboardFormatAvailable(uint format);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardData(uint format);
    [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr h);
    [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr h);

    static bool Trusted(IntPtr owner)
    {
        var focus=Native.GetForegroundWindow();
        return focus!=IntPtr.Zero && owner!=IntPtr.Zero && Native.GetClipboardOwner()==owner &&
            Native.Pid(focus)==Native.Pid(owner) && Native.IsChat(focus) && Native.IsChat(owner);
    }

    // Only inspect a short CF_UNICODETEXT value owned by the foreground
    // desktop client. Do not deserialize rich content or load clipboard files.
    static string ReadLink(IntPtr owner,uint sequence)
    {
        const uint unicode=13;
        const string prefix="https://chatgpt.com/share/";
        if(!IsClipboardFormatAvailable(unicode) || !Trusted(owner) || !OpenClipboard(IntPtr.Zero)) return null;
        try
        {
            if(Native.GetClipboardSequenceNumber()!=sequence || Native.GetClipboardOwner()!=owner) return null;
            var h=GetClipboardData(unicode);
            if(h==IntPtr.Zero) return null;
            ulong bytes=GlobalSize(h).ToUInt64();
            if(bytes<(ulong)(prefix.Length+37)*2 || bytes>1024) return null;
            var ptr=GlobalLock(h);
            if(ptr==IntPtr.Zero) return null;
            try
            {
                for(int i=0;i<prefix.Length;i++)
                    if((char)Marshal.ReadInt16(ptr,i*2)!=prefix[i]) return null;
                int length=prefix.Length,limit=Math.Min((int)bytes/2,prefix.Length+40);
                while(length<limit && Marshal.ReadInt16(ptr,length*2)!=0) length++;
                if(length>=limit || Native.GetClipboardSequenceNumber()!=sequence ||
                    Native.GetClipboardOwner()!=owner) return null;
                return Marshal.PtrToStringUni(ptr,length);
            }
            finally { GlobalUnlock(h); }
        }
        finally { CloseClipboard(); }
    }
#endif

    internal void Start(Stopwatch clock)
    {
#if !RELAY_TESTS
        Arm(Native.GetClipboardSequenceNumber(),clock.ElapsedMilliseconds);
#else
        Arm(1,clock.ElapsedMilliseconds);
#endif
    }
    internal SharedLink Poll(Stopwatch clock)
    {
        if(Remaining(clock.ElapsedMilliseconds)==0) return null;
#if !RELAY_TESTS
        uint current=Native.GetClipboardSequenceNumber();
        if(current==0 || current==previous) return null;
        var owner=Native.GetClipboardOwner();
        var result=Changed(current,clock.ElapsedMilliseconds,()=>Trusted(owner),()=>ReadLink(owner,current));
        if(result!=null && Native.GetClipboardSequenceNumber()==current && Trusted(owner)) return result;
#endif
        return null;
    }
}
