using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var success = new RecordingHost(["10.0.0.1", "10.0.0.2"], [1, 1, 1, 1]);
Wave7TempAddToBlock.OnClick(new object(), success);
Check(success.Events.SequenceEqual(new[] {
    "index:1", "index:1", "count:2", "index:1", "item:1", "lock-temp", "copy:10.0.0.2",
    "remove-temp:10.0.0.2", "unlock-temp", "index:1", "delete-temp:1",
    "add-block:10.0.0.2", "add-permanent:10.0.0.2", "save-permanent"
}), "source call order and all four independent index reads");
Check(success.Temp.SequenceEqual(["10.0.0.1"]), "selected temp row removed");
Check(success.Block.SequenceEqual(["10.0.0.2"]), "selected row appended to block list");
Check(success.TempAddresses.SequenceEqual(["10.0.0.1"]) && success.PermanentAddresses.SequenceEqual(["10.0.0.2"]),
    "backend temp address removed and permanent address added");

var changing = new RecordingHost(["a", "b", "c"], [0, 0, 2, 0]);
Wave7TempAddToBlock.OnClick(null, changing);
Check(changing.Events.Contains("item:2") && changing.Events.Contains("delete-temp:0"),
    "read-time selection changes are not cached between source accesses");

var invalidNegative = new RecordingHost(["x"], [-1]);
Wave7TempAddToBlock.OnClick(null, invalidNegative);
Check(invalidNegative.Events.SequenceEqual(["index:-1"]), "negative selection exits immediately");
var invalidUpper = new RecordingHost(["x"], [0, 1]);
Wave7TempAddToBlock.OnClick(null, invalidUpper);
Check(invalidUpper.Events.SequenceEqual(["index:0", "index:1", "count:1"]), "upper-bound selection exits before item lookup");

var removeFails = new RecordingHost(["x"], [0, 0, 0, 0]) { FailAt = "remove-temp" };
Expect(() => Wave7TempAddToBlock.OnClick(null, removeFails), "remove failure propagates");
Check(removeFails.Events.TakeLast(2).SequenceEqual(["copy:x", "remove-temp:x"]),
    "remove failure prevents unlock and all later mutations, matching missing finally");

var deleteFails = new RecordingHost(["x"], [0, 0, 0, 0]) { FailAt = "delete-temp" };
Expect(() => Wave7TempAddToBlock.OnClick(null, deleteFails), "delete failure propagates");
Check(deleteFails.Events.Contains("unlock-temp") && !deleteFails.Events.Contains("add-block:x"),
    "delete failure occurs after unlock and before block append");

var saveFails = new RecordingHost(["x"], [0, 0, 0, 0]) { FailAt = "save-permanent" };
Expect(() => Wave7TempAddToBlock.OnClick(null, saveFails), "save failure propagates");
Check(saveFails.Block.SequenceEqual(["x"]) && saveFails.PermanentAddresses.SequenceEqual(["x"]),
    "save failure preserves preceding UI/backend mutations");
Console.WriteLine("Wave 7 temp-to-block handler checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}
static void Expect(Action action, string detail)
{
    bool threw = false;
    try { action(); } catch (InvalidOperationException) { threw = true; }
    Check(threw, detail);
}

sealed class RecordingHost(List<string> temp, int[] indexes) : IWave7TempAddToBlockHost
{
    public List<string> Temp { get; } = temp;
    public List<string> Block { get; } = [];
    public List<string> TempAddresses { get; } = temp.ToList();
    public List<string> PermanentAddresses { get; } = [];
    public List<string> Events { get; } = [];
    public int[] Indexes { get; } = indexes;
    public int IndexReads { get; private set; }
    public string? FailAt { get; init; }
    public int ReadTempItemIndex() { int value = Indexes[Math.Min(IndexReads, Indexes.Length - 1)]; IndexReads++; Events.Add($"index:{value}"); return value; }
    public int ReadTempItemCount() { Events.Add($"count:{Temp.Count}"); return Temp.Count; }
    public string ReadTempItem(int index) { Events.Add($"item:{index}"); return Temp[index]; }
    public void LockTempAddressList() => Events.Add("lock-temp");
    public string CopyAddressString(string value) { Events.Add($"copy:{value}"); return value; }
    public void RemoveTempAddress(string value) { Events.Add($"remove-temp:{value}"); if (FailAt == "remove-temp") throw new InvalidOperationException("remove-temp"); TempAddresses.Remove(value); }
    public void UnlockTempAddressList() => Events.Add("unlock-temp");
    public void DeleteTempItem(int index) { Events.Add($"delete-temp:{index}"); if (FailAt == "delete-temp") throw new InvalidOperationException("delete-temp"); Temp.RemoveAt(index); }
    public void AddBlockItem(string value) { Events.Add($"add-block:{value}"); Block.Add(value); }
    public void AddPermanentAddress(string value) { Events.Add($"add-permanent:{value}"); PermanentAddresses.Add(value); }
    public void SavePermanentAddressList() { Events.Add("save-permanent"); if (FailAt == "save-permanent") throw new InvalidOperationException("save-permanent"); }
}



