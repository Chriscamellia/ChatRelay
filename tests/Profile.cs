using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

// Write access exists only in the test runner. The release executable
// contains no fixture writer or command to create/modify client stores.
internal sealed class Profile : IDisposable
{
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] path, out IntPtr database, int flags, IntPtr vfs);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr context, IntPtr error);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr database);

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_busy_timeout(IntPtr database, int milliseconds);

    static byte[] Buffer(string value)
    {
        return Encoding.UTF8.GetBytes(value + '\0');
    }

    internal readonly string Id = Guid.NewGuid().ToString("D");
    internal readonly string OtherId = Guid.NewGuid().ToString("D");
    internal readonly string Root = Path.Combine(
        Path.GetTempPath(),
        "chatrelay-tests-" + Guid.NewGuid().ToString("N")
    );
    internal readonly string Log;
    internal readonly long Now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
    internal const string Example = "Review dashboard layout";
    internal const string History = "thread_history_12.sqlite";
    internal const string Index = "state_20.sqlite";
    internal const string Text =
        "Plan a compact page with a clear headline and useful examples for new readers. Keep the results on one screen.";

    static string Hash(string workspace)
    {
        using (var sha = SHA256.Create())
            return BitConverter
                .ToString(sha.ComputeHash(Encoding.UTF8.GetBytes("[\"user\",\"" + workspace + "\"]")))
                .Replace("-", "")
                .ToLowerInvariant();
    }

    internal void Execute(string filename, string sql)
    {
        if (filename != History && filename != Index && filename != ClientFiles.Owner)
            throw new ArgumentException();
        IntPtr db;
        int status = sqlite3_open_v2(Buffer(Path.Combine(Root, filename)), out db, 6, IntPtr.Zero);
        try
        {
            if(status==0) status=sqlite3_busy_timeout(db,2500);
            if(status==0) status=sqlite3_exec(db, Buffer(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if(status!=0) throw new Exception("Fixture write error "+status+" in "+filename);
        }
        finally
        {
            if (db != IntPtr.Zero)
                sqlite3_close(db);
        }
    }

    internal void SetWorkspace(string name)
    {
        Execute(
            ClientFiles.Owner,
            "DELETE FROM settings;INSERT INTO settings VALUES('global','electron-renderer-content-owner','\""
                + Hash(name)
                + "\"');"
        );
    }

    internal Profile()
    {
        if (Directory.Exists(Root))
            throw new IOException("Unexpected test directory.");
        Directory.CreateDirectory(Root);
        try
        {
            ClientFiles.TestHome = Root;
            ClientFiles.Refresh();
            string dir = Path.Combine(Root, "sessions", "2026", "01", "02");
            Directory.CreateDirectory(dir);
            Log = Path.Combine(dir, "rollout-2026-01-02T10-00-00-" + Id + ".jsonl");
            File.WriteAllText(Log, "", new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(Root, "state_9.sqlite"), "older fixture");
            File.WriteAllText(Path.Combine(Root, "thread_history_misc.sqlite"), "ignored");
            Execute(ClientFiles.Owner, "CREATE TABLE settings(scope TEXT,key TEXT,value TEXT);");
            SetWorkspace("local");
            Execute(
                Index,
                @"CREATE TABLE threads(id TEXT PRIMARY KEY,name TEXT,title TEXT,creator_user_id TEXT,creator_account_id TEXT,
       updated_at INTEGER,archived INTEGER,source TEXT,thread_source TEXT,preview TEXT,first_user_message TEXT,
       agent_nickname TEXT,agent_role TEXT,rollout_path TEXT);"
            );
            Add(Id, Example, "local", 1, "user");
            Add(OtherId, "Other workspace", "guest", 2, "user");
            Add("old", "Equal names", "local", 5, "user");
            Add("fresh", "Equal names", "local", 3, "user");
            Add("competing", "Review dashboard navigation", "local", 4, "user");
            Add("temporary", Text, "local", 4, null);
            Add("cpp", "C++", "local", 7, "user");
            Add("cs", "C#", "local", 6, "user");
            Execute(
                Index,
                "UPDATE threads SET rollout_path='" + Log.Replace("'", "''") + "' WHERE id='" + Id + "';"
            );
            Execute(
                History,
                @"CREATE TABLE thread_turns(thread_id TEXT,turn_id TEXT,status TEXT,rollout_ordinal INTEGER, started_at INTEGER);
       CREATE TABLE thread_items(thread_id TEXT, turn_id TEXT, item_type TEXT, item_id TEXT,item_json TEXT,
       rollout_ordinal INTEGER, updated_at_ordinal INTEGER, created_at_ms INTEGER,started_at_ms INTEGER,completed_at_ms INTEGER);"
            );
            for (int i = 1; i <= 11; i++)
                Round(Id, i, i == 11 ? "inProgress" : "completed", Now - 60000 + (i * 1000));
            Round("fresh", 1, "completed", Now - 12000);
            Round("old", 1, "completed", Now - 18000);
            Round(OtherId, 1, "completed", Now - 30000);
            Round("cpp", 1, "completed", Now - 30000);
            Round("cs", 1, "completed", Now - 30000);
            Round("temporary", 1, "completed", Now - 30000);
            Item(
                "agentMessage",
                22,
                @"{""phase"":""final_answer"",""delivery"":""async"",""text"":""Background update""}",
                Now - 11000
            );
            Item(
                "fileChange",
                23,
                @"{""status"":""completed"",""changes"":[{""path"":""project/src/Panel.cs"",""kind"":{""type"":""update""},""diff"":""NEVER_SHOW""}]}",
                Now - 10000
            );
            Item(
                "commandExecution",
                24,
                @"{""status"":""failed"",""command"":""npm test --private NO_DISPLAY"",""exitCode"":1,""aggregatedOutput"":""NO_DISPLAY""}",
                Now - 8500
            );
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    void Add(string id, string name, string account, int when, string source)
    {
        string named = source != null ? "'" + name + "'" : "NULL";
        string origin = source != null ? "'" + source + "'" : "NULL";
        Execute(
            Index,
            "INSERT INTO threads VALUES('"
                + id
                + "',"
                + named
                + ",'"
                + name
                + "','user','"
                + account
                + "',"
                + when
                + ",0,'vscode',"
                + origin
                + ",'demo','hello',NULL,NULL,NULL);"
        );
    }

    void Round(string id, int n, string state, long when)
    {
        Execute(
            History,
            "INSERT INTO thread_turns VALUES('"
                + id
                + "','r"
                + n
                + "','"
                + state
                + "',"
                + n
                + ","
                + (when / 1000)
                + ");"
                + "INSERT INTO thread_items VALUES('"
                + id
                + "','r"
                + n
                + "','userMessage','msg"
                + n
                + "','{\"content\":[{\"type\":\"text\",\"text\":\"Example question "
                + n
                + "\"}]}',"
                + n
                + ","
                + n
                + ","
                + when
                + ","
                + when
                + ","
                + when
                + ");"
        );
    }

    internal void Item(string kind, int ord, string data, long when)
    {
        Execute(
            History,
            "INSERT INTO thread_items VALUES('"
                + Id
                + "','r11','"
                + kind
                + "','item"
                + ord
                + "','"
                + data.Replace("'", "''")
                + "',"
                + ord
                + ","
                + ord
                + ","
                + when
                + ","
                + when
                + ","
                + when
                + ");"
        );
    }

    internal void Append(string type, string fields)
    {
        string at = DateTimeOffset.UtcNow.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
            CultureInfo.InvariantCulture
        );
        string line =
            "{\"timestamp\":\""
            + at
            + "\",\"ordinal\":55,\"type\":\"response_item\",\"payload\":{\"type\":\""
            + type
            + "\",\"call_id\":\"demo\","
            + fields
            + "}}\n";
        File.AppendAllText(Log, line, new UTF8Encoding(false));
    }

    public void Dispose()
    {
        ClientFiles.TestHome = null;
        ClientFiles.Refresh();
        if (!Directory.Exists(Root))
            return;
        var directory = new DirectoryInfo(Root);
        if (
            directory.Parent.FullName
                != new DirectoryInfo(Path.GetTempPath()).FullName.TrimEnd(Path.DirectorySeparatorChar)
            || (directory.Attributes & FileAttributes.ReparsePoint) != 0
        )
            throw new IOException("Unsafe test path");
        // Remove only the files this isolated fixture creates. Directory.Delete
        // without recursion refuses to remove unexpected files or nested folders.
        if (Log != null)
        {
            File.Delete(Log);
            var child = new FileInfo(Log).Directory;
            while (
                child != null
                && child.FullName.StartsWith(
                    directory.FullName + Path.DirectorySeparatorChar,
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                if ((child.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Unexpected junction");
                child.Delete();
                child = child.Parent;
            }
        }
        foreach (
            string file in new[]
            {
                Index,
                History,
                ClientFiles.Owner,
                "state_9.sqlite",
                "thread_history_misc.sqlite",
            }
        )
            File.Delete(Path.Combine(Root, file));
        var library=new DirectoryInfo(Path.Combine(Root,"ChatRelay"));
        if(library.Exists)
        {
            if((library.Attributes&FileAttributes.ReparsePoint)!=0) throw new IOException("Unexpected link");
            File.Delete(Path.Combine(library.FullName,"library.v1"));
            library.Delete();
        }
        directory.Delete();
    }
}
