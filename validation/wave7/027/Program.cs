using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

VerifySelectedRecordOrderAndLiveIndex();
VerifyNoSelectionStillRefreshes();
VerifyNilRecordStillRefreshes();
VerifyEmptyRecordStillRefreshes();
VerifyCountFailureSkipsRefresh();
VerifyItemFailureKeepsPartialRowsAndSkipsRefresh();
Console.WriteLine("Wave7 027 ProtectFileSelectionIndexPolicy checks passed.");

static void VerifySelectedRecordOrderAndLiveIndex()
{
    var record = new object();
    var host = new FakeHost(record)
    {
        SelectionReads = [5, 2],
        Count = 3,
        Values = [int.MaxValue, int.MinValue, -42]
    };
    host.AfterGetImageIndex = (_, index) =>
    {
        if (index == 0) host.Count = 1; // Source loop uses the count captured before entering.
    };

    ProtectFileSelectionIndexPolicy.OnProtectFileSelectionChanged(host);

    Check(host.Rows.SequenceEqual(["2147483647", "-2147483648", "-42"]),
        "integer indices are rendered as invariant signed decimal strings");
    Check(host.Events.SequenceEqual([
        "clear", "selected:5", "selected:2", "object:2", "count", "index:0", "add:2147483647",
        "index:1", "add:-2147483648", "index:2", "add:-42", "refresh"]),
        "clear, repeated selection lookup, single count snapshot, ascending reads, appends, and refresh order");
    Check(ReferenceEquals(host.CountOwner, record) && host.IndexOwners.All(x => ReferenceEquals(x, record)),
        "count and each value lookup receive the selected Objects[] record");
}

static void VerifyNoSelectionStillRefreshes()
{
    var host = new FakeHost(new object()) { SelectionReads = [-1] };
    ProtectFileSelectionIndexPolicy.OnProtectFileSelectionChanged(host);
    Check(host.Events.SequenceEqual(["clear", "selected:-1", "refresh"]),
        "negative ItemIndex skips Objects lookup but still refreshes buttons");
}

static void VerifyNilRecordStillRefreshes()
{
    var host = new FakeHost(null) { SelectionReads = [0, 0] };
    ProtectFileSelectionIndexPolicy.OnProtectFileSelectionChanged(host);
    Check(host.Events.SequenceEqual(["clear", "selected:0", "selected:0", "object:0", "refresh"]),
        "nil Objects[] entry skips count/iteration but still refreshes buttons");
}

static void VerifyEmptyRecordStillRefreshes()
{
    var host = new FakeHost(new object()) { SelectionReads = [0, 0], Count = 0 };
    ProtectFileSelectionIndexPolicy.OnProtectFileSelectionChanged(host);
    Check(host.Events.SequenceEqual(["clear", "selected:0", "selected:0", "object:0", "count", "refresh"]),
        "zero count performs the count call and refreshes after an empty loop");
}

static void VerifyCountFailureSkipsRefresh()
{
    var host = new FakeHost(new object())
    {
        SelectionReads = [0, 0],
        CountException = new InvalidOperationException("count failed")
    };
    bool propagated = false;
    try { ProtectFileSelectionIndexPolicy.OnProtectFileSelectionChanged(host); }
    catch (InvalidOperationException ex) when (ex.Message == "count failed") { propagated = true; }

    Check(propagated, "count exception propagates unchanged");
    Check(host.Events.SequenceEqual(["clear", "selected:0", "selected:0", "object:0", "count"]),
        "count exception occurs after clear/object lookup and skips button refresh");
}

static void VerifyItemFailureKeepsPartialRowsAndSkipsRefresh()
{
    var host = new FakeHost(new object())
    {
        SelectionReads = [0, 0],
        Count = 3,
        Values = [11, 22, 33],
        ThrowOnIndex = 1
    };
    bool propagated = false;
    try { ProtectFileSelectionIndexPolicy.OnProtectFileSelectionChanged(host); }
    catch (InvalidOperationException ex) when (ex.Message == "item failed") { propagated = true; }

    Check(propagated, "item getter exception propagates unchanged");
    Check(host.Rows.SequenceEqual(["11"]), "rows appended before a later item error remain visible");
    Check(host.Events.SequenceEqual([
        "clear", "selected:0", "selected:0", "object:0", "count", "index:0", "add:11", "index:1"]),
        "item failure leaves the partial list and skips later calls and final refresh");
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeHost(object? protectFile) : IProtectFileSelectionIndexHost
{
    private int _selectionRead;
    public int[] SelectionReads { get; set; } = [];
    public int Count { get; set; }
    public int[] Values { get; set; } = [];
    public int? ThrowOnIndex { get; set; }
    public Exception? CountException { get; set; }
    public Action<object, int>? AfterGetImageIndex { get; set; }
    public List<string> Events { get; } = [];
    public List<string> Rows { get; } = [];
    public List<object> IndexOwners { get; } = [];
    public object? CountOwner { get; private set; }

    public int ProtectFileItemIndex
    {
        get
        {
            int value = _selectionRead < SelectionReads.Length ? SelectionReads[_selectionRead] : -1;
            _selectionRead++;
            Events.Add($"selected:{value}");
            return value;
        }
    }

    public void ClearImageIndexRows()
    {
        Events.Add("clear");
        Rows.Clear();
    }

    public object? GetProtectFileObject(int index)
    {
        Events.Add($"object:{index}");
        return protectFile;
    }

    public int GetImageIndexCount(object owner)
    {
        Events.Add("count");
        CountOwner = owner;
        if (CountException is not null) throw CountException;
        return Count;
    }

    public int GetImageIndex(object owner, int index)
    {
        Events.Add($"index:{index}");
        IndexOwners.Add(owner);
        if (ThrowOnIndex == index) throw new InvalidOperationException("item failed");
        int value = Values[index];
        AfterGetImageIndex?.Invoke(owner, index);
        return value;
    }

    public void AddImageIndexRow(string text)
    {
        Events.Add($"add:{text}");
        Rows.Add(text);
    }

    public void RefreshProtectFileButtons() => Events.Add("refresh");
}
