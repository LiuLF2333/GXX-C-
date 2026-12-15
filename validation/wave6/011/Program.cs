using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var first = new PendingDbTask(PendingDbTaskKind.LoadHuman, new(2, 7), 32, "first");
var latest = new PendingDbTask(PendingDbTaskKind.LoadHuman, new(2, 7), 64, "latest");
var unrelated = new PendingDbTask(PendingDbTaskKind.Other, null, 5, "other");
var queue = new FakeQueue(new PendingDbTask?[] { first, null, unrelated, latest });
Check(DeleteHumanPendingTaskPolicy.RemoveLatestMatching(queue, 2, 7), "a matching pending human load is removed");
Check(queue.Items.SequenceEqual(new PendingDbTask?[] { first, null, unrelated }), "reverse scan removes only the newest match");
Check(queue.Events.SequenceEqual(new[] { "lock", "get:3", "free:latest:64", "dispose:latest", "remove:3", "unlock" }),
    "buffer free, record dispose, removal, and unlock preserve Delphi order");

queue = new FakeQueue(new PendingDbTask?[]
{
    new(PendingDbTaskKind.LoadHuman, new(2, 6), 12, "wrong-socket"),
    new(PendingDbTaskKind.LoadHuman, new(3, 7), 13, "wrong-gate"),
    new(PendingDbTaskKind.Other, new(2, 7), 14, "wrong-kind"),
    null
});
Check(!DeleteHumanPendingTaskPolicy.RemoveLatestMatching(queue, 2, 7), "nonmatching or non-load tasks are retained");
Check(queue.Items.Count == 4 && queue.Events.SequenceEqual(new[] { "lock", "get:3", "get:2", "get:1", "get:0", "unlock" }),
    "miss scans backward and leaves task queue unchanged");

var throwing = new FakeQueue(new PendingDbTask?[] { latest }) { ThrowOnFree = true };
try
{
    DeleteHumanPendingTaskPolicy.RemoveLatestMatching(throwing, 2, 7);
    throw new InvalidOperationException("free failure should propagate");
}
catch (TestFailure) { }
Check(throwing.Events.SequenceEqual(new[] { "lock", "get:0", "free:latest:64", "unlock" }),
    "exception propagates without later disposal/removal and still unlocks");

Console.WriteLine("DeleteHumanPendingTaskPolicy checks passed.");

sealed class TestFailure : Exception;

static class Guard
{
    public static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

sealed class FakeQueue(PendingDbTask?[] initial) : IPendingDbTaskQueue
{
    public List<PendingDbTask?> Items { get; } = initial.ToList();
    public List<string> Events { get; } = [];
    public bool ThrowOnFree { get; init; }
    private bool _locked;
    public int Count { get { CheckLocked(); return Items.Count; } }
    public PendingDbTask? GetAt(int index) { CheckLocked(); Events.Add($"get:{index}"); return Items[index]; }
    public void EnterTaskLock() { Guard.Require(!_locked, "not already locked"); _locked = true; Events.Add("lock"); }
    public void LeaveTaskLock() { CheckLocked(); Events.Add("unlock"); _locked = false; }
    public void FreeBuffer(PendingDbTask task, int bufferLength)
    {
        CheckLocked(); Events.Add($"free:{task.Label}:{bufferLength}");
        if (ThrowOnFree) throw new TestFailure();
    }
    public void DisposeTask(PendingDbTask task) { CheckLocked(); Events.Add($"dispose:{task.Label}"); }
    public void RemoveAt(int index) { CheckLocked(); Events.Add($"remove:{index}"); Items.RemoveAt(index); }
    private void CheckLocked() => Guard.Require(_locked, "queue access requires lock");
}
