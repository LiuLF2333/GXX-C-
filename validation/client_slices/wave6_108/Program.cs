using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var host = new SearchHost();
host.Map.Entries.AddRange([new(0, "same.map"), new(1, "Map.MAP")]);
host.Threads.Add(new SearchThread("thread0", host.Events));
host.Threads.Add(new SearchThread("thread1", host.Events));
host.Threads[0].Requested.Entries.Add(new(2, "first.wav"));
host.Threads[0].TimedOut.Entries.Add(new(3, "late.wav"));
host.Threads[1].Requested.Entries.Add(new(4, "next.pak"));

Check(!UpdateRequestFileSearchPolicy.Find("absent.map", 2, 1, host),
    "non-map request does not inspect the map list, and name matching delegates SameText");
Check(host.Map.LockCount == 0 && host.Map.UnlockCount == 0, "map list is skipped for non-map data");

host.Events.Clear();
host.Map.Entries.Add(new(1, "MAP.MAP"));
Check(UpdateRequestFileSearchPolicy.Find("map.map", 1, 1, host), "map filename match is case-insensitive through the host");
Check(host.Events.SequenceEqual(["lock:map", "get:map:0", "get:map:1", "unlock:map"]),
    "map list is locked and completely searched before thread lists");
Check(host.Threads.All(t => t.Requested.LockCount == 0 && t.TimedOut.LockCount == 0),
    "map match bypasses update thread scans");

host.Events.Clear();
Check(UpdateRequestFileSearchPolicy.Find("late.wav", 3, 1, host), "timeout list is searched after requested list");
Check(host.Events.SequenceEqual([
    "lock:thread0-requested", "get:thread0-requested", "unlock:thread0-requested",
    "lock:thread0-timeout", "get:thread0-timeout", "unlock:thread0-timeout"]),
    "each thread checks requested then timeout and stops on the first match");

host.Events.Clear();
Check(UpdateRequestFileSearchPolicy.Find("next.pak", 4, 1, host), "later thread is consulted after both lists of earlier threads");
Check(host.Events.SequenceEqual([
    "lock:thread0-requested", "get:thread0-requested", "unlock:thread0-requested",
    "lock:thread0-timeout", "get:thread0-timeout", "unlock:thread0-timeout",
    "lock:thread1-requested", "get:thread1-requested", "unlock:thread1-requested"]),
    "thread order is stable; requested and timed-out lists are interleaved per thread");

host.Events.Clear();
host.Threads[0].Requested.ThrowOnGet = true;
try
{
    UpdateRequestFileSearchPolicy.Find("absent", 9, 1, host);
    throw new InvalidOperationException("expected list-read failure");
}
catch (IOException ex) when (ex.Message == "read")
{
}
Check(host.Threads[0].Requested.LockCount == 0, "list unlock runs when reading throws");
Check(host.Events.SequenceEqual(["lock:thread0-requested", "get:thread0-requested", "unlock:thread0-requested"]),
    "read failure propagates after finally unlock and skips later lists");

Console.WriteLine("UpdateRequestFileSearchPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class SearchHost : IUpdateRequestFileSearchHost
{
    public SearchHost() => Map = new RecordingList("map", Events);
    public RecordingList Map { get; }
    public List<SearchThread> Threads { get; } = [];
    public List<string> Events { get; } = [];
    public IUpdateRequestFileList MapRequests => Map;
    public int UpdateThreadCount => Threads.Count;
    public IUpdateRequestFileThread GetUpdateThread(int index) => Threads[index];
    public bool SameText(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
}

sealed class SearchThread : IUpdateRequestFileThread
{
    public RecordingList Requested { get; }
    public RecordingList TimedOut { get; }
    IUpdateRequestFileList IUpdateRequestFileThread.Requested => Requested;
    IUpdateRequestFileList IUpdateRequestFileThread.TimedOut => TimedOut;

    public SearchThread(string prefix, List<string> events)
    {
        Requested = new RecordingList($"{prefix}-requested", events);
        TimedOut = new RecordingList($"{prefix}-timeout", events);
    }
}

sealed class RecordingList(string name, List<string> sharedEvents) : IUpdateRequestFileList
{
    public readonly string Name = name;
    public List<UpdateRequestFileKey> Entries { get; } = [];
    public int LockCount { get; private set; }
    public int UnlockCount { get; private set; }
    public bool ThrowOnGet { get; set; }
    private readonly List<string> _events = sharedEvents;

    public void Lock()
    {
        LockCount++;
        _events.Add($"lock:{Name}");
    }

    public void Unlock()
    {
        LockCount--;
        UnlockCount++;
        _events.Add($"unlock:{Name}");
    }

    public int Count => Entries.Count;

    public UpdateRequestFileKey GetAt(int index)
    {
        _events.Add(Name == "map" ? $"get:map:{index}" : $"get:{Name}");
        if (ThrowOnGet) throw new IOException("read");
        return Entries[index];
    }
}
