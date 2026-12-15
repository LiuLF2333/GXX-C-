using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}
static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

var stable = new RecordingHost(["alpha", "beta", "gamma"], [1, 1, 1]);
Wave7_053_TempAddAllToBlock.Execute(stable);
Check(stable.Blocked.SequenceEqual(["beta", "beta", "beta"]), "selected row is copied once per captured source count");
Check(stable.Persisted.SequenceEqual(stable.Blocked), "each row is registered in permanent storage in order");
Check(stable.IndexReads == 3, "ItemIndex is re-read during every loop iteration");
Check(stable.CountReads == 1, "Temp Count is read once for the for-loop upper bound");
Sequence(["count", "index", "get:1", "block:beta", "register:beta",
          "index", "get:1", "block:beta", "register:beta",
          "index", "get:1", "block:beta", "register:beta",
          "clear-global-temp", "clear-temp-ui", "save-permanent-block"],
    stable.Events, "source instruction ordering");

var changing = new RecordingHost(["first", "second", "third"], [0, 2, 1]);
changing.OnAddBlocked = () => changing.ChangeReportedCount(0);
Wave7_053_TempAddAllToBlock.Execute(changing);
Check(changing.Blocked.SequenceEqual(["first", "third", "second"]), "selection is re-read each iteration");
Check(changing.CountReads == 1, "changing live count does not change the captured loop bound");

var empty = new RecordingHost([], []);
Wave7_053_TempAddAllToBlock.Execute(empty);
Sequence(["count", "clear-global-temp", "clear-temp-ui", "save-permanent-block"], empty.Events,
    "zero rows still clear both temp stores and save the permanent list");

var marker = new IOException("sentinel");
foreach (string failure in new[] { "count", "index", "get:0", "block:a", "register:a", "clear-global-temp", "clear-temp-ui", "save-permanent-block" })
{
    var failing = new RecordingHost(["a", "b"], [0, 0]) { ThrowOn = failure, Failure = marker };
    bool same = false;
    try { Wave7_053_TempAddAllToBlock.Execute(failing); }
    catch (IOException ex) when (ReferenceEquals(ex, marker)) { same = true; }
    Check(same, $"{failure} exception propagates unchanged");
    Check(failing.Events.Last() == failure, $"{failure} short-circuits later operations");
}

bool nullRejected = false;
try { Wave7_053_TempAddAllToBlock.Execute(null!); }
catch (ArgumentNullException ex) when (ex.ParamName == "host") { nullRejected = true; }
Check(nullRejected, "null host is explicitly rejected");

Console.WriteLine("Wave7_053 temp-to-block checks passed.");

sealed class RecordingHost(List<string> items, int[] selectedIndices) : ITempToBlockHost
{
    private readonly Queue<int> _selections = new(selectedIndices);
    private int _indexReads;
    private int _reportedCount = items.Count;
    public List<string> Events { get; } = [];
    public List<string> Blocked { get; } = [];
    public List<string> Persisted { get; } = [];
    public int CountReads { get; private set; }
    public int IndexReads => _indexReads;
    public Action? OnAddBlocked { get; set; }
    public string? ThrowOn { get; init; }
    public Exception? Failure { get; init; }
    public int TempItemCount
    {
        get { CountReads++; Events.Add("count"); ThrowIf("count"); return _reportedCount; }
    }
    public int TempItemIndex
    {
        get
        {
            _indexReads++;
            Events.Add("index");
            ThrowIf("index");
            if (_selections.Count == 0) throw new InvalidOperationException("No selected index was supplied.");
            return _selections.Dequeue();
        }
    }
    public string GetTempItem(int index) { Events.Add($"get:{index}"); ThrowIf($"get:{index}"); return items[index]; }
    public void AddBlockedItem(string value)
    {
        Events.Add($"block:{value}");
        ThrowIf($"block:{value}");
        Blocked.Add(value);
        OnAddBlocked?.Invoke();
    }
    public void RegisterPermanentAddress(string value)
    {
        Events.Add($"register:{value}");
        ThrowIf($"register:{value}");
        Persisted.Add(value);
    }
    public void ClearGlobalTemporaryAddressList() { Events.Add("clear-global-temp"); ThrowIf("clear-global-temp"); }
    public void ClearTempItems() { Events.Add("clear-temp-ui"); ThrowIf("clear-temp-ui"); items.Clear(); }
    public void SavePermanentBlockList() { Events.Add("save-permanent-block"); ThrowIf("save-permanent-block"); }
    public void ChangeReportedCount(int value) => _reportedCount = value;
    private void ThrowIf(string operation)
    {
        if (ThrowOn == operation) throw Failure ?? new IOException("injected failure");
    }
}
