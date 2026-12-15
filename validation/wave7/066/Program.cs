using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

VerifyProjectionAndReadOrder();
VerifyNegativeSelectionShortCircuits();
VerifyOutOfRangeSelection();
VerifyDynamicReadsAreNotCached();
VerifyExceptionsStopLaterOperations();
Console.WriteLine("TFrmSafeFilter.pmBlockPopup checks passed.");

static void VerifyProjectionAndReadOrder()
{
    var host = new RecordingHost { Counts = [3, 3], Indexes = [1, 1] };
    BlockPopupPolicy.Apply(host);
    Check(host.SortEnabled && host.ClearEnabled && host.AddAllEnabled, "non-empty block list enables bulk actions");
    Check(host.DeleteEnabled && host.AddToTempEnabled, "valid selected row enables selected-row actions");
    Sequence(["count:3", "set-sort:True", "get-sort:True", "set-clear:True", "get-sort:True",
        "set-add-all:True", "index:1", "index:1", "count:3", "set-delete:True", "set-add-temp:True"],
        host.Events, "source access and menu assignment order");
}

static void VerifyNegativeSelectionShortCircuits()
{
    var host = new RecordingHost { Counts = [0], Indexes = [-1] };
    BlockPopupPolicy.Apply(host);
    Check(!host.SortEnabled && !host.ClearEnabled && !host.AddAllEnabled, "empty list disables bulk actions");
    Check(!host.DeleteEnabled && !host.AddToTempEnabled, "negative selection disables selected actions");
    Sequence(["count:0", "set-sort:False", "get-sort:False", "set-clear:False", "get-sort:False",
        "set-add-all:False", "index:-1", "set-delete:False", "set-add-temp:False"], host.Events,
        "negative ItemIndex short-circuits second index and Count reads");
}

static void VerifyOutOfRangeSelection()
{
    var host = new RecordingHost { Counts = [2, 2], Indexes = [2, 2] };
    BlockPopupPolicy.Apply(host);
    Check(!host.DeleteEnabled && !host.AddToTempEnabled, "ItemIndex equal to Count is not a valid selection");
    Check(host.Events.TakeLast(5).SequenceEqual(["index:2", "index:2", "count:2", "set-delete:False", "set-add-temp:False"]),
        "upper-bound comparison uses the second ItemIndex and Count reads");
}

static void VerifyDynamicReadsAreNotCached()
{
    // Delphi evaluates the property expressions independently. Simulate the selection
    // changing between reads: first value passes >=0, second value fails < Count.
    var host = new RecordingHost { Counts = [1, 1], Indexes = [0, 1] };
    BlockPopupPolicy.Apply(host);
    Check(!host.DeleteEnabled && !host.AddToTempEnabled, "selection is not cached between two ItemIndex reads");
    Check(host.Events.Contains("index:0") && host.Events.Contains("index:1"), "both ItemIndex reads are observable");
}

static void VerifyExceptionsStopLaterOperations()
{
    var marker = new InvalidOperationException("read count failed");
    var host = new RecordingHost { Counts = [1], Indexes = [0], ThrowOn = "count:1", Failure = marker };
    Exception? observed = null;
    try { BlockPopupPolicy.Apply(host); } catch (Exception ex) { observed = ex; }
    Check(ReferenceEquals(marker, observed), "host exception propagates unchanged");
    Check(!host.Events.Any(e => e.StartsWith("set-delete:", StringComparison.Ordinal)),
        "later menu writes do not execute after failing Count read");

    marker = new InvalidOperationException("sort setter failed");
    host = new RecordingHost { Counts = [1], Indexes = [0], ThrowOn = "set-sort:True", Failure = marker };
    observed = null;
    try { BlockPopupPolicy.Apply(host); } catch (Exception ex) { observed = ex; }
    Check(ReferenceEquals(marker, observed), "setter exception propagates unchanged");
    Check(host.Events.SequenceEqual(["count:1", "set-sort:True"]), "no later read or assignment after setter error");
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

sealed class RecordingHost : IBlockPopupHost
{
    public List<int> Counts { get; init; } = [];
    public List<int> Indexes { get; init; } = [];
    public string? ThrowOn { get; init; }
    public Exception? Failure { get; init; }
    public List<string> Events { get; } = [];
    private int _countAt, _indexAt;
    private bool _sort;
    public bool SortEnabled => _sort;
    public bool ClearEnabled { get; private set; }
    public bool AddAllEnabled { get; private set; }
    public bool DeleteEnabled { get; private set; }
    public bool AddToTempEnabled { get; private set; }

    public int ReadBlockItemCount()
    {
        int value = Counts[_countAt++];
        Record($"count:{value}");
        return value;
    }
    public int ReadBlockItemIndex()
    {
        int value = Indexes[_indexAt++];
        Record($"index:{value}");
        return value;
    }
    public bool BlockSortEnabled
    {
        get { Events.Add($"get-sort:{_sort}"); return _sort; }
        set { Record($"set-sort:{value}"); _sort = value; }
    }
    public bool BlockClearEnabled
    {
        get => ClearEnabled;
        set { Record($"set-clear:{value}"); ClearEnabled = value; }
    }
    public bool BlockAddAllToTempEnabled
    {
        get => AddAllEnabled;
        set { Record($"set-add-all:{value}"); AddAllEnabled = value; }
    }
    public bool BlockDeleteEnabled
    {
        get => DeleteEnabled;
        set { Record($"set-delete:{value}"); DeleteEnabled = value; }
    }
    public bool BlockAddToTempEnabled
    {
        get => AddToTempEnabled;
        set { Record($"set-add-temp:{value}"); AddToTempEnabled = value; }
    }
    private void Record(string value)
    {
        Events.Add(value);
        if (ThrowOn == value) throw Failure ?? new InvalidOperationException(value);
    }
}
