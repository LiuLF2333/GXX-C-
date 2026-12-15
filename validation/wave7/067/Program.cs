using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

CheckRun(3, 1, ["count", "sort:true", "index", "index", "count", "delete:true"], "valid selection enables sorting and deletion");
CheckRun(0, -1, ["count", "sort:false", "index", "delete:false"], "empty list and no selection short-circuit the second index/count reads");
CheckRun(4, -1, ["count", "sort:true", "index", "delete:false"], "negative selection short-circuits the second index/count reads");
CheckRun(2, 2, ["count", "sort:true", "index", "index", "count", "delete:false"], "index equal to Count is not selected");
CheckRun(2, 3, ["count", "sort:true", "index", "index", "count", "delete:false"], "index beyond Count is not selected");

var countFailure = new InvalidOperationException("count");
var host = new RecordingHost { CountFailure = countFailure };
bool propagated = false;
try { Wave7_067_IpSectionPopupPolicy.Execute(host); }
catch (InvalidOperationException ex) when (ReferenceEquals(ex, countFailure)) { propagated = true; }
Check(propagated && host.Events.SequenceEqual(["count"]), "initial Count failure stops before menu assignment");

var sortFailure = new InvalidOperationException("sort setter");
host = new RecordingHost { Count = 1, SortFailure = sortFailure };
propagated = false;
try { Wave7_067_IpSectionPopupPolicy.Execute(host); }
catch (InvalidOperationException ex) when (ReferenceEquals(ex, sortFailure)) { propagated = true; }
Check(propagated && host.Events.SequenceEqual(["count", "sort:true"]), "sort setter failure stops selection reads");

var secondCountFailure = new InvalidOperationException("second count");
host = new RecordingHost { Count = 2, ItemIndex = 0, LaterCountFailure = secondCountFailure };
propagated = false;
try { Wave7_067_IpSectionPopupPolicy.Execute(host); }
catch (InvalidOperationException ex) when (ReferenceEquals(ex, secondCountFailure)) { propagated = true; }
Check(propagated && host.Events.SequenceEqual(["count", "sort:true", "index", "index", "count"]), "second Count failure leaves delete setter untouched");

var deleteFailure = new InvalidOperationException("delete setter");
host = new RecordingHost { Count = 1, ItemIndex = 0, DeleteFailure = deleteFailure };
propagated = false;
try { Wave7_067_IpSectionPopupPolicy.Execute(host); }
catch (InvalidOperationException ex) when (ReferenceEquals(ex, deleteFailure)) { propagated = true; }
Check(propagated && host.Events[^1] == "delete:true", "delete setter failure propagates after all reads");

Console.WriteLine("IP-section popup policy checks passed.");

static void CheckRun(int count, int itemIndex, string[] expected, string message)
{
    var host = new RecordingHost { Count = count, ItemIndex = itemIndex };
    Wave7_067_IpSectionPopupPolicy.Execute(host);
    Check(host.Events.SequenceEqual(expected), message + ": " + string.Join(",", host.Events));
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : IIpSectionPopupHost
{
    private int _countReads;
    private int _indexReads;
    public int Count { get; init; }
    public int ItemIndex { get; init; } = -1;
    public Exception? CountFailure { get; init; }
    public Exception? LaterCountFailure { get; init; }
    public Exception? SortFailure { get; init; }
    public Exception? DeleteFailure { get; init; }
    public List<string> Events { get; } = [];

    public int ReadItemCount()
    {
        Events.Add("count");
        _countReads++;
        if (_countReads == 1 && CountFailure is not null) throw CountFailure;
        if (_countReads > 1 && LaterCountFailure is not null) throw LaterCountFailure;
        return Count;
    }

    public int ReadItemIndex()
    {
        Events.Add("index");
        _indexReads++;
        return ItemIndex;
    }

    public void WriteSortEnabled(bool value)
    {
        Events.Add("sort:" + value.ToString().ToLowerInvariant());
        if (SortFailure is not null) throw SortFailure;
    }

    public void WriteDeleteEnabled(bool value)
    {
        Events.Add("delete:" + value.ToString().ToLowerInvariant());
        if (DeleteFailure is not null) throw DeleteFailure;
    }
}
