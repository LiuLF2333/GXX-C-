using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var first = new Magic(4, "first");
var duplicate = new Magic(4, "duplicate");
var host = new RecordingHost { Items = [new Magic(3, "other"), first, duplicate] };
var found = CustomMagicLookupPolicy.Find(4, host);
Check(ReferenceEquals(first, found), "duplicate IDs return the first source-list object");
Sequence(["lock:6", "count", "item:0", "id:other", "item:1", "id:first", "unlock"], host.Events,
    "locked lookup uses reason 6 and stops on first match before finally unlocking");

var missingHost = new RecordingHost { MultiThreadRun = false, Items = [new Magic(3, "only")] };
Check(CustomMagicLookupPolicy.Find(4, missingHost) is null, "missing ID returns nil/null");
Sequence(["count", "item:0", "id:only"], missingHost.Events,
    "single-thread mode omits both read-lock calls");

var empty = new RecordingHost();
Check(CustomMagicLookupPolicy.Find(7, empty) is null, "empty list returns null");
Sequence(["lock:6", "count", "unlock"], empty.Events, "empty range performs no indexed reads");

var countFailure = new RecordingHost { FailAt = "count" };
Expect<InvalidOperationException>(() => CustomMagicLookupPolicy.Find(1, countFailure),
    "count exceptions propagate");
Sequence(["lock:6", "count", "unlock"], countFailure.Events,
    "count failure still releases the reader lock");

var itemFailure = new RecordingHost { Items = [new Magic(1, "first")], FailAt = "item:0" };
Expect<InvalidOperationException>(() => CustomMagicLookupPolicy.Find(1, itemFailure),
    "item access exceptions propagate");
Sequence(["lock:6", "count", "item:0", "unlock"], itemFailure.Events,
    "item failure still releases the reader lock");

var nilEntry = new RecordingHost { Items = [null] };
Expect<NullReferenceException>(() => CustomMagicLookupPolicy.Find(1, nilEntry),
    "nil source entries retain the source dereference failure");
Check(nilEntry.Events[^1] == "unlock", "nil entry failure unlocks in finally");

var lockFailure = new RecordingHost { FailAt = "lock:6" };
Expect<InvalidOperationException>(() => CustomMagicLookupPolicy.Find(1, lockFailure),
    "lock exceptions propagate before the try/finally");
Sequence(["lock:6"], lockFailure.Events, "failed lock acquisition is not followed by unlock");

var changedMode = new RecordingHost { TurnOffMultiThreadOnLock = true, Items = [new Magic(1, "x")] };
Check(CustomMagicLookupPolicy.Find(1, changedMode) is not null, "lookup can succeed after the runtime flag changes");
Check(!changedMode.Events.Contains("unlock"), "Delphi re-reads the flag and skips unlock if it turned off");

Console.WriteLine("CustomMagicLookupPolicy checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string detail)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"Failed: {detail}; got [{string.Join(",", actual)}]");
}

static void Expect<TException>(Action action, string detail) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException("Failed: expected exception: " + detail);
}

sealed record Magic(ushort Id, string Name);

sealed class RecordingHost : ICustomMagicLookupHost<Magic>
{
    public List<string> Events { get; } = [];
    public IReadOnlyList<Magic?> Items { get; init; } = [];
    public string? FailAt { get; init; }
    public bool MultiThreadRun { get; set; } = true;
    public bool TurnOffMultiThreadOnLock { get; init; }

    public int Count
    {
        get { Record("count"); return Items.Count; }
    }

    public void LockRead(int reason)
    {
        Record($"lock:{reason}");
        if (TurnOffMultiThreadOnLock) MultiThreadRun = false;
    }

    public Magic? GetAt(int index)
    {
        Record($"item:{index}");
        return Items[index];
    }

    public ushort GetMagicId(Magic magic)
    {
        Record("id:" + magic.Name);
        return magic.Id;
    }

    public void UnlockRead() => Record("unlock");

    private void Record(string value)
    {
        Events.Add(value);
        if (value == FailAt) throw new InvalidOperationException(value);
    }
}
