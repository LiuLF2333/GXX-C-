using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var host = new TestHost { MultiThreadRun = true };
var first = new object();
var second = new object();
host.Entries.Add(("Sword", 83, first));
host.Entries.Add(("sword", 91, second));

int unchanged = 1234;
Check(StandardItemExLookupPolicy.Find("", ref unchanged, host) is null, "empty Delphi string misses");
Check(unchanged == 1234 && host.Events.Count == 0, "empty-name early return leaves Idx and lock untouched");

int missingIndex = -44;
Check(StandardItemExLookupPolicy.Find("missing", ref missingIndex, host) is null, "unknown name misses");
Check(missingIndex == -44, "missing name leaves caller's var Idx untouched");
Sequence(["enter", "find:missing", "exit"], host.Events, "miss still releases read lock");

host.Events.Clear();
int foundIndex = 6;
var found = StandardItemExLookupPolicy.Find("SWORD", ref foundIndex, host);
Check(ReferenceEquals(found, first), "IndexOf result returns the first matching entry identity");
Check(foundIndex == 84, "IdX is stored zero-based ItemIdx plus one, not sorted-list position");
Sequence(["enter", "find:SWORD", "stored-index:0", "item:0", "exit"], host.Events,
    "source property access and output assignment order is preserved");

host.Events.Clear();
host.MultiThreadRun = false;
int unlockedIndex = 12;
Check(ReferenceEquals(StandardItemExLookupPolicy.Find("Sword", ref unlockedIndex, host), first),
    "non-threaded lookup still returns the selected item");
Sequence(["find:Sword", "stored-index:0", "item:0"], host.Events,
    "disabled runtime lock omits enter and exit calls");

var indexFailureHost = new TestHost { MultiThreadRun = true, ThrowAt = "stored-index:0" };
indexFailureHost.Entries.Add(("x", 5, first));
int indexBeforeFailure = 99;
Expect<InvalidOperationException>(() => StandardItemExLookupPolicy.Find("x", ref indexBeforeFailure, indexFailureHost),
    "stored-index accessor failure propagates");
Check(indexBeforeFailure == 99, "failed stored-index read leaves Idx unchanged");
Check(indexFailureHost.Events.Last() == "exit", "stored-index failure releases lock");

var itemFailureHost = new TestHost { MultiThreadRun = true, ThrowAt = "item:0" };
itemFailureHost.Entries.Add(("x", 5, first));
int indexBeforeItemFailure = 99;
Expect<InvalidOperationException>(() => StandardItemExLookupPolicy.Find("x", ref indexBeforeItemFailure, itemFailureHost),
    "item accessor failure propagates");
Check(indexBeforeItemFailure == 6, "Delphi assigns Idx before reading StdItem");
Check(itemFailureHost.Events.Last() == "exit", "item accessor failure releases lock");

Console.WriteLine("StandardItemExLookupPolicy checks passed.");

static void Check(bool value, string detail)
{
    if (!value) throw new InvalidOperationException("Failed: " + detail);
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

sealed class TestHost : IStandardItemExLookupHost<object>
{
    public bool MultiThreadRun { get; set; }
    public List<(string Name, int ItemIndex, object Item)> Entries { get; } = [];
    public List<string> Events { get; } = [];
    public string? ThrowAt { get; init; }

    private void Record(string value)
    {
        Events.Add(value);
        if (value == ThrowAt) throw new InvalidOperationException(value);
    }

    public void EnterSortListReadLock() => Record("enter");
    public void ExitSortListReadLock() => Record("exit");

    public int IndexOf(string itemName)
    {
        Record("find:" + itemName);
        return Entries.FindIndex(entry => string.Equals(entry.Name, itemName, StringComparison.OrdinalIgnoreCase));
    }

    public int GetStoredItemIndex(int sortedListPosition)
    {
        Record($"stored-index:{sortedListPosition}");
        return Entries[sortedListPosition].ItemIndex;
    }

    public object? GetStandardItem(int sortedListPosition)
    {
        Record($"item:{sortedListPosition}");
        return Entries[sortedListPosition].Item;
    }
}
