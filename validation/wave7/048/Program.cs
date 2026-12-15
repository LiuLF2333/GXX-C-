using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Sequence(IEnumerable<string> actual, params string[] expected)
{
    if (!actual.SequenceEqual(expected)) throw new InvalidOperationException($"Expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}

// Source order: clear UI, lock global table, read Count once, Get/convert/add each
// record in ascending order, then unlock. Sender is not observed.
var host = new FakeHost([0x01020304, -7]);
BlockRefreshPolicy.Handle(new object(), host);
Sequence(host.Events,
    "clear", "lock", "count", "get:0", "convert:16909060", "add:16909060", "get:1", "convert:-7", "add:-7", "unlock");
Check(host.Items.SequenceEqual(["16909060", "-7"]), "converted record values are appended in source order");
Check(host.CountReads == 1, "Delphi for-loop upper bound reads Count once");

// Empty list still clears/locks/reads Count/unlocks and performs no item callbacks.
var empty = new FakeHost([]);
BlockRefreshPolicy.Handle(null, empty);
Sequence(empty.Events, "clear", "lock", "count", "unlock");

// A list mutation after Count is captured does not change the loop bound.
var mutating = new FakeHost([1]);
mutating.OnGet = _ => mutating.Records.Add(new BlockAddressRecord(2));
BlockRefreshPolicy.Handle(null, mutating);
Check(mutating.Items.SequenceEqual(["1"]), "captured Count prevents observing later appended records");
Check(mutating.CountReads == 1, "mutating collection still reads Count once");

// Failures before the explicit Delphi Unlock skip unlocking (there is no finally).
foreach (string failurePoint in new[] { "clear", "lock", "count", "get", "convert", "add" })
{
    var failing = new FakeHost([9]) { FailurePoint = failurePoint };
    bool propagated = false;
    try { BlockRefreshPolicy.Handle(null, failing); }
    catch (InvalidOperationException ex) when (ex.Message == failurePoint) { propagated = true; }
    Check(propagated, $"{failurePoint} failure propagates");
    bool lockWasEntered = failing.Events.Contains("lock");
    bool unlockWasCalled = failing.Events.Contains("unlock");
    Check(!unlockWasCalled, "failure before normal completion skips explicit unlock");
    if (failurePoint == "clear") Check(!lockWasEntered, "clear failure occurs before lock");
}

// A nil record is dereferenced before conversion and leaves the list locked, matching PInteger(Rec)^.
var nilRecord = new FakeHost([1]) { ReturnNilAt = 0 };
bool nullRecordFailed = false;
try { BlockRefreshPolicy.Handle(null, nilRecord); }
catch (NullReferenceException) { nullRecordFailed = true; }
Check(nullRecordFailed && !nilRecord.Events.Contains("unlock") &&
      !nilRecord.Events.Any(e => e.StartsWith("convert:", StringComparison.Ordinal)),
    "nil address record fails at first-dword dereference and skips unlock");

Console.WriteLine("Wave 7 block refresh checks passed.");

sealed class FakeHost(List<int> values) : IBlockRefreshHost
{
    public List<BlockAddressRecord> Records { get; } = values.Select(v => new BlockAddressRecord(v)).ToList();
    public List<string> Events { get; } = [];
    public List<string> Items { get; } = [];
    public int CountReads { get; private set; }
    public string? FailurePoint { get; init; }
    public int? ReturnNilAt { get; init; }
    public Action<int>? OnGet { get; set; }

    private void Fail(string point)
    {
        if (FailurePoint == point) throw new InvalidOperationException(point);
    }
    public void ClearBlockListBox() { Events.Add("clear"); Items.Clear(); Fail("clear"); }
    public void LockPermanentAddressList() { Events.Add("lock"); Fail("lock"); }
    public int PermanentAddressCount { get { Events.Add("count"); CountReads++; Fail("count"); return Records.Count; } }
    public BlockAddressRecord? GetPermanentAddressRecord(int index)
    {
        Events.Add($"get:{index}");
        Fail("get");
        OnGet?.Invoke(index);
        if (ReturnNilAt == index) return null;
        return Records[index];
    }
    public string Method74DC00(int value)
    {
        Events.Add($"convert:{value}");
        Fail("convert");
        return value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    public void AddBlockListItem(string value) { Events.Add($"add:{value}"); Fail("add"); Items.Add(value); }
    public void UnlockPermanentAddressList() { Events.Add("unlock"); Fail("unlock"); }
}

