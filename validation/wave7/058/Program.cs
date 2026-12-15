using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new RecordingHost([new TemporaryAddressRecord(0x01020304), new TemporaryAddressRecord(unchecked((int)0xC0A80101))]);
TemporaryListRefreshPolicy.Handle(new object(), host);
Check(host.Events.SequenceEqual(new[] { "clear", "lock", "count", "get:0", "format:16909060", "add:1.2.3.4", "get:1", "format:-1062731519", "add:192.168.1.1", "unlock" }),
    "clear, lock, one captured count, ordered lookup/format/add, then unlock");
Check(host.CountReads == 1, "Count is captured once before iterating");
Check(host.Items.SequenceEqual(new[] { "1.2.3.4", "192.168.1.1" }), "refresh appends converted addresses in source order");

var emptyHost = new RecordingHost([]);
TemporaryListRefreshPolicy.Handle(null, emptyHost);
Check(emptyHost.Events.SequenceEqual(new[] { "clear", "lock", "count", "unlock" }), "empty source still locks/counts/unlocks");

foreach (string failingStage in new[] { "count", "get", "format", "add" })
{
    var failureHost = new RecordingHost([new TemporaryAddressRecord(42)]) { FailAt = failingStage };
    bool threw = false;
    try { TemporaryListRefreshPolicy.Handle(null, failureHost); }
    catch (InvalidOperationException ex) when (ex.Message == failingStage) { threw = true; }
    Check(threw, $"{failingStage} exception propagates");
    Check(!failureHost.Events.Contains("unlock"), $"{failingStage} failure skips unlock (no finally)");
}

var clearFailure = new RecordingHost([]) { FailAt = "clear" };
try { TemporaryListRefreshPolicy.Handle(null, clearFailure); throw new InvalidOperationException("clear should throw"); }
catch (InvalidOperationException ex) when (ex.Message == "clear") { }
Check(clearFailure.Events.SequenceEqual(new[] { "clear" }), "clear failure occurs before lock acquisition");

var lockFailure = new RecordingHost([]) { FailAt = "lock" };
try { TemporaryListRefreshPolicy.Handle(null, lockFailure); throw new InvalidOperationException("lock should throw"); }
catch (InvalidOperationException ex) when (ex.Message == "lock") { }
Check(lockFailure.Events.SequenceEqual(new[] { "clear", "lock" }), "lock failure propagates before count read");

Console.WriteLine("Wave7 058 temporary-list refresh checks passed.");

sealed class RecordingHost(IReadOnlyList<TemporaryAddressRecord> records) : ITemporaryListRefreshHost
{
    public List<string> Events { get; } = [];
    public List<string> Items { get; } = [];
    public string? FailAt { get; init; }
    public int CountReads { get; private set; }

    private void Event(string name)
    {
        Events.Add(name);
        if (FailAt == name || FailAt == name.Split(':')[0]) throw new InvalidOperationException(FailAt);
    }

    public void ClearTemporaryListBox() => Event("clear");
    public void LockGlobalTemporaryAddressList() => Event("lock");
    public int GlobalTemporaryAddressCount { get { CountReads++; Event("count"); return records.Count; } }
    public TemporaryAddressRecord? GetGlobalTemporaryAddressRecord(int index) { Event($"get:{index}"); return records[index]; }
    public string Method74DC00(int value)
    {
        Event($"format:{value}");
        uint address = unchecked((uint)value);
        return $"{(address >> 24) & 255}.{(address >> 16) & 255}.{(address >> 8) & 255}.{address & 255}";
    }
    public void AddTemporaryListItem(string value) { Event($"add:{value}"); Items.Add(value); }
    public void UnlockGlobalTemporaryAddressList() => Event("unlock");
}
