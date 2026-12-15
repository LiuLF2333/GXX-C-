using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var critical = new RecordingCriticalSection();
var adapter = new RecordingBackupAdapter(critical)
{
    Compare = static (left, right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase)
};
var registry = new BackupJobRegistry(critical, adapter);

var duplicateA = new BackupJob("C:\\Data", 1);
var middle = new BackupJob("D:\\Archive", 2);
var duplicateB = new BackupJob("c:\\data", 3);
registry.AddObjectToList(duplicateA);
registry.AddObjectToList(middle);
registry.AddObjectToList(duplicateB);
Check(registry.Count == 3, "Add appends duplicate source paths without deduplication");
Check(adapter.FindCalls.Count == 0 && adapter.DisposeCalls.Count == 0, "registration does not inspect or dispose objects");
Check(critical.Entries == critical.Leaves, "add/count lock enter-leave balance");

var found = registry.FindObject("C:\\DATA");
Check(ReferenceEquals(found, duplicateA), "Find uses host CompareText and returns first forward match");
Check(adapter.ComparisonPairs.SequenceEqual(new[] { ("C:\\Data", "C:\\DATA") }), "Find stops comparing after first match");
Check(critical.IsHeld == false, "Find leaves critical section before returning");

Check(registry.DeleteObject("C:\\DATA"), "Delete reports a matching object");
Check(adapter.DisposeCalls.Count == 1 && ReferenceEquals(adapter.DisposeCalls[0], duplicateB), "Delete scans backward and disposes last duplicate");
Check(adapter.DisposeSawLock.All(value => value), "Delete disposes while holding manager lock");
Check(registry.Count == 2, "Delete removes only one matching entry");
Check(ReferenceEquals(registry.FindObject("c:\\data"), duplicateA), "forward Find returns remaining duplicate");
Check(!registry.DeleteObject("missing"), "Delete reports absent path as false");

adapter.TickValues.Enqueue(0xFFFFFFF0);
adapter.TickValues.Enqueue(17);
var tickStart = adapter.EventLog.Count;
registry.ClearStartTick();
Check(duplicateA.BackupTick == 0xFFFFFFF0 && middle.BackupTick == 17, "ClearStartTick writes a fresh DWORD tick per item");
Check(adapter.TickSawLock.SequenceEqual(new[] { true, true }), "tick reads occur inside critical section");
Check(adapter.EventLog.Skip(tickStart).SequenceEqual(new[] { "tick", "set:1", "tick", "set:2" }), "tick update order follows list order");

registry.Clear();
Check(adapter.DisposeCalls.Count == 3, "Delete plus Clear dispose each owned object exactly once");
Check(ReferenceEquals(adapter.DisposeCalls[1], duplicateA) && ReferenceEquals(adapter.DisposeCalls[2], middle), "Clear disposes in forward list order");
Check(adapter.DisposeSawLock.All(value => value), "all disposal occurs while lock is held");
Check(registry.Count == 0, "Clear empties list after disposal");

// If host disposal fails, the source finally block still releases the lock; the Delphi
// implementation would likewise stop before m_BackUpList.Clear executes.
var throwing = new RecordingBackupAdapter(critical) { ThrowOnDispose = true };
var secondRegistry = new BackupJobRegistry(critical, throwing);
secondRegistry.AddObjectToList(new BackupJob("Throw", 4));
var threw = false;
try { secondRegistry.Clear(); }
catch (InvalidOperationException) { threw = true; }
Check(threw && !critical.IsHeld, "Clear propagates disposal failure after releasing critical section");
Check(secondRegistry.Count == 1, "list clear is not reached when an owned Free raises");

Console.WriteLine("Backup job registry behavior checks passed.");

sealed record BackupJob(string Source, int Id)
{
    public uint BackupTick { get; set; }
}

sealed class RecordingCriticalSection : IDelphiCriticalSectionAdapter
{
    private int _depth;
    public int Entries { get; private set; }
    public int Leaves { get; private set; }
    public bool IsHeld => _depth > 0;

    public void Enter()
    {
        Entries++;
        _depth++;
    }

    public void Leave()
    {
        if (_depth <= 0) throw new SynchronizationLockException("Leave without Enter");
        Leaves++;
        _depth--;
    }
}

sealed class RecordingBackupAdapter(RecordingCriticalSection critical) : IBackupJobObjectAdapter
{
    public Func<string, string, bool> Compare { get; init; } = static (left, right) => left == right;
    public Queue<uint> TickValues { get; } = new();
    public List<(string Left, string Right)> ComparisonPairs { get; } = new();
    public List<object?> DisposeCalls { get; } = new();
    public List<bool> DisposeSawLock { get; } = new();
    public List<bool> TickSawLock { get; } = new();
    public List<string> EventLog { get; } = new();
    public List<string> FindCalls { get; } = new();
    public bool ThrowOnDispose { get; init; }

    public string SourceDirectory(object backupJob)
    {
        var source = ((BackupJob)backupJob).Source;
        FindCalls.Add(source);
        return source;
    }

    public uint GetTickCount()
    {
        TickSawLock.Add(critical.IsHeld);
        EventLog.Add("tick");
        if (TickValues.Count == 0) throw new InvalidOperationException("No synthetic tick configured.");
        return TickValues.Dequeue();
    }

    public void SetBackupTick(object backupJob, uint tick)
    {
        ((BackupJob)backupJob).BackupTick = tick;
        EventLog.Add("set:" + ((BackupJob)backupJob).Id);
    }

    public bool CompareText(string left, string right)
    {
        ComparisonPairs.Add((left, right));
        return Compare(left, right);
    }

    public void Dispose(object? backupJob)
    {
        DisposeSawLock.Add(critical.IsHeld);
        DisposeCalls.Add(backupJob);
        if (ThrowOnDispose) throw new InvalidOperationException("synthetic Dispose failure");
    }
}
