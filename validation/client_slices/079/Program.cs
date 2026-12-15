using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var queue = new FakeQueue(7, 42, 42, 9, 42, 7);
int removed = ClientMessageClearPolicy.ClearByIdentifier(queue, 42);
Check(removed == 3, "returns all removed matching records");
Check(queue.Records.Select(item => item.Ident).SequenceEqual(new ushort[] { 7, 9, 7 }), "retains nonmatching IDs and relative order");
Check(queue.Disposed.Select(item => item.Serial).SequenceEqual(new[] { 4, 2, 1 }), "disposes each duplicate in descending original index order");
Check(queue.Events.SequenceEqual(new[]
{
    "lock", "count", "get:5", "get:4", "delete:4", "dispose:4", "get:3", "get:2", "delete:2", "dispose:2",
    "get:1", "delete:1", "dispose:1", "get:0", "unlock"
}), "preserves descending scan and delete-before-dispose order under one lock");
Check(!queue.IsLocked, "queue unlocks after completion");

var noMatch = new FakeQueue(1, 2, 3);
Check(ClientMessageClearPolicy.ClearByIdentifier(noMatch, 99) == 0, "no-match removal count");
Check(noMatch.Records.Select(item => item.Ident).SequenceEqual(new ushort[] { 1, 2, 3 }), "no-match leaves queue unchanged");
Check(noMatch.Events.SequenceEqual(new[] { "lock", "count", "get:2", "get:1", "get:0", "unlock" }), "no-match still locks and scans backward");

var throwsOnDispose = new FakeQueue(5, 5) { ThrowOnDispose = true };
bool exceptionPropagated = false;
try { ClientMessageClearPolicy.ClearByIdentifier(throwsOnDispose, 5); }
catch (InvalidOperationException ex) when (ex.Message == "dispose failure") { exceptionPropagated = true; }
Check(exceptionPropagated && !throwsOnDispose.IsLocked, "disposal exception propagates and finally unlocks");
Check(throwsOnDispose.Events.SequenceEqual(new[] { "lock", "count", "get:1", "delete:1", "dispose:1", "unlock" }), "exception aborts later entries after current dispose");

Console.WriteLine("ClientMessageClearPolicy queue checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed record Message(int Serial, ushort Ident) : IQueuedClientProcessMessage;

sealed class FakeQueue : IClientProcessMessageQueue
{
    private readonly List<Message> _records;
    private int _nextSerial;
    public List<string> Events { get; } = new();
    public List<Message> Disposed { get; } = new();
    public bool IsLocked { get; private set; }
    public bool ThrowOnDispose { get; init; }
    public IReadOnlyList<Message> Records => _records;
    public int Count { get { AssertLocked(); Events.Add("count"); return _records.Count; } }

    public FakeQueue(params ushort[] identifiers)
    {
        _records = identifiers.Select(ident => new Message(_nextSerial++, ident)).ToList();
    }

    public IQueuedClientProcessMessage GetAt(int index)
    {
        AssertLocked();
        Events.Add($"get:{index}");
        return _records[index];
    }

    public void Lock()
    {
        if (IsLocked) throw new InvalidOperationException("double lock");
        IsLocked = true;
        Events.Add("lock");
    }

    public void Unlock()
    {
        AssertLocked();
        Events.Add("unlock");
        IsLocked = false;
    }

    public void DeleteAt(int index)
    {
        AssertLocked();
        Message removed = _records[index];
        Events.Add($"delete:{removed.Serial}");
        _records.RemoveAt(index);
    }

    public void DisposeRemovedRecord(IQueuedClientProcessMessage message)
    {
        AssertLocked();
        var removed = (Message)message;
        Events.Add($"dispose:{removed.Serial}");
        Disposed.Add(removed);
        if (ThrowOnDispose) throw new InvalidOperationException("dispose failure");
    }

    private void AssertLocked()
    {
        if (!IsLocked) throw new InvalidOperationException("Queue accessed without lock.");
    }
}
