using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

var initialRows = new[] { "10.0.0.1", "host.example", "10.0.0.1" };
var host = new RecordingHost(initialRows.ToList());
Wave7_043_BlockAddAllToTemp.Execute(host);
Sequence(
    ["count", "get:0", "temp:10.0.0.1", "register:10.0.0.1", "get:1", "temp:host.example",
     "register:host.example", "get:2", "temp:10.0.0.1", "register:10.0.0.1",
     "clear-addresses", "clear-block", "save"],
    host.Events,
    "all source rows append/register in order before the three trailing cleanup/persistence calls");
Check(host.CountReads == 1, "the source count/for upper bound is read exactly once");
Check(host.TempItems.SequenceEqual(initialRows), "duplicates and source order are preserved in the temporary list");
Check(host.RegisteredAddresses.SequenceEqual(initialRows), "every appended row is registered, including duplicates");

var empty = new RecordingHost([]);
Wave7_043_BlockAddAllToTemp.Execute(empty);
Sequence(["count", "clear-addresses", "clear-block", "save"], empty.Events,
    "empty source skips the loop but still clears both lists and persists");
Check(empty.CountReads == 1, "empty source count is read once");

// Delphi evaluates Count once when establishing the for-loop upper bound. A change made
// by the first iteration does not extend the current pass.
var changing = new RecordingHost(["first", "second"]);
changing.OnAddTemp = () => changing.InitialItems.Add("late");
Wave7_043_BlockAddAllToTemp.Execute(changing);
Check(changing.GetIndices.SequenceEqual([0, 1]), "loop uses the captured initial Count despite live-list growth");
Check(changing.CountReads == 1, "mutating source during transfer does not reread Count");

var marker = new IOException("sentinel");
foreach (string failedOperation in new[] { "get:0", "temp:a", "register:a", "clear-addresses", "clear-block", "save" })
{
    var failing = new RecordingHost(["a", "b"]) { ThrowOn = failedOperation, Failure = marker };
    bool sameException = false;
    try { Wave7_043_BlockAddAllToTemp.Execute(failing); }
    catch (IOException ex) when (ReferenceEquals(ex, marker)) { sameException = true; }
    Check(sameException, $"{failedOperation} exception propagates unchanged");
    int failedAt = failing.Events.IndexOf(failedOperation);
    Check(failedAt >= 0 && failedAt == failing.Events.Count - 1,
        $"{failedOperation} failure stops subsequent operations and leaves prior mutations observable");
}

bool nullHostRejected = false;
try { Wave7_043_BlockAddAllToTemp.Execute(null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullHostRejected = true; }
Check(nullHostRejected, "missing host is rejected explicitly");

Console.WriteLine("Wave7_043 block-to-temp handler checks passed.");

sealed class RecordingHost(List<string> items) : IBlockToTempHost
{
    public List<string> InitialItems { get; } = items;
    public List<string> TempItems { get; } = [];
    public List<string> RegisteredAddresses { get; } = [];
    public List<string> Events { get; } = [];
    public List<int> GetIndices { get; } = [];
    public int CountReads { get; private set; }
    public string? ThrowOn { get; init; }
    public Exception? Failure { get; init; }
    public Action? OnAddTemp { get; set; }

    public int BlockCount
    {
        get
        {
            CountReads++;
            Events.Add("count");
            ThrowIf("count");
            return InitialItems.Count;
        }
    }

    public string GetBlockItem(int index)
    {
        Events.Add($"get:{index}");
        GetIndices.Add(index);
        ThrowIf($"get:{index}");
        return InitialItems[index];
    }

    public void AddTempItem(string value)
    {
        Events.Add($"temp:{value}");
        ThrowIf($"temp:{value}");
        TempItems.Add(value);
        OnAddTemp?.Invoke();
    }

    public void RegisterTemporaryAddress(string value)
    {
        Events.Add($"register:{value}");
        ThrowIf($"register:{value}");
        RegisteredAddresses.Add(value);
    }

    public void ClearGlobalBlockAddressList()
    {
        Events.Add("clear-addresses");
        ThrowIf("clear-addresses");
    }

    public void ClearBlockItems()
    {
        Events.Add("clear-block");
        ThrowIf("clear-block");
        InitialItems.Clear();
    }

    public void SavePermanentFilter()
    {
        Events.Add("save");
        ThrowIf("save");
    }

    private void ThrowIf(string operation)
    {
        if (ThrowOn == operation) throw Failure ?? new IOException(operation);
    }
}
