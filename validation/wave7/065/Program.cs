using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var selected = new RecordingHost(count: 3, indices: [1, 1]);
Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(selected);
Check(selected.Events.SequenceEqual(new[]
{
    "count:3", "sort:set:true", "sort:get:true", "all-temp:true", "sort:get:true", "all-block:true",
    "index:1", "index:1", "count:3", "one-temp:true", "one-block:true", "kick:true"
}), "source order, two ItemIndex reads, one selected-count read, and three selected assignments");

var empty = new RecordingHost(count: 0, indices: [-1]);
Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(empty);
Check(empty.Events.SequenceEqual(new[]
{
    "count:0", "sort:set:false", "sort:get:false", "all-temp:false", "sort:get:false", "all-block:false",
    "index:-1", "one-temp:false", "one-block:false", "kick:false"
}), "negative first ItemIndex short-circuits the second ItemIndex and selected Count getters");

var lastValid = new RecordingHost(count: 2, indices: [1, 1]);
Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(lastValid);
Check(lastValid.Events.Contains("one-temp:true"), "last valid index is less than count");

var indexEqualsCount = new RecordingHost(count: 2, indices: [2, 2]);
Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(indexEqualsCount);
Check(indexEqualsCount.Events.Contains("one-temp:false"), "index equal to Count is rejected by strict less-than");

var changingIndex = new RecordingHost(count: 4, indices: [0, 4]);
Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(changingIndex);
Check(changingIndex.Events.Contains("one-block:false"), "the second ItemIndex read is not cached from the first");

var fieldReadback = new RecordingHost(count: 5, indices: [-1]) { SortSetterValue = false };
fieldReadback.SortFieldOverride = false;
Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(fieldReadback);
Check(fieldReadback.Events.Contains("all-temp:false") && fieldReadback.Events.Contains("all-block:false"),
    "all-list commands use the Enabled field read after setting Sort.Enabled");

var setterFailure = new RecordingHost(count: 1, indices: [0, 0]) { ThrowAt = "all-temp" };
bool propagated = false;
try { Wave7_065_ActiveMenuEnablePolicy.OnActiveChange(setterFailure); }
catch (InvalidOperationException ex) when (ex.Message == "all-temp") { propagated = true; }
Check(propagated, "host setter failure propagates");
Check(setterFailure.Events.SequenceEqual(new[] { "count:1", "sort:set:true", "sort:get:true", "all-temp:true" }),
    "failure stops later getter/setter calls with no cleanup side effects");

Console.WriteLine("Wave7/065 active menu enable policy checks passed.");

sealed class RecordingHost(int count, int[] indices) : IActiveFilterMenuHost
{
    private int _nextIndex;
    private bool _sortEnabled;
    public List<string> Events { get; } = [];
    public string? ThrowAt { get; set; }
    public bool? SortFieldOverride { get; set; }
    public bool? SortSetterValue { get; set; }

    public int ReadActiveItemCount() { Events.Add($"count:{count}"); return count; }
    public void SetActiveSortEnabled(bool enabled)
    {
        Events.Add($"sort:set:{enabled.ToString().ToLowerInvariant()}");
        _sortEnabled = SortSetterValue ?? enabled;
        ThrowIf("sort-set");
    }
    public bool ReadActiveSortEnabled()
    {
        bool value = SortFieldOverride ?? _sortEnabled;
        Events.Add($"sort:get:{value.ToString().ToLowerInvariant()}");
        return value;
    }
    public void SetAddAllToTemporaryEnabled(bool enabled) => Set("all-temp", enabled);
    public void SetAddAllToPermanentEnabled(bool enabled) => Set("all-block", enabled);
    public int ReadActiveItemIndex()
    {
        int value = indices[Math.Min(_nextIndex, indices.Length - 1)];
        _nextIndex++;
        Events.Add($"index:{value}");
        return value;
    }
    public void SetAddSelectedToTemporaryEnabled(bool enabled) => Set("one-temp", enabled);
    public void SetAddSelectedToPermanentEnabled(bool enabled) => Set("one-block", enabled);
    public void SetKickSelectedEnabled(bool enabled) => Set("kick", enabled);

    private void Set(string name, bool value)
    {
        Events.Add($"{name}:{value.ToString().ToLowerInvariant()}");
        ThrowIf(name);
    }
    private void ThrowIf(string name)
    {
        if (ThrowAt == name) throw new InvalidOperationException(name);
    }
}
