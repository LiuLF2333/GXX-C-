using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Two selected rows, including a duplicate string. The actual VCL DeleteSelected
// removes rows by index; duplicates in remaining items are copied as-is.
var multi = new FakeHost(new[] { "a.pak", "b.pak", "a.pak", "c.pak" }, 1, 2);
TFrmLoginConfig_ButtonDelFileNameClick.Execute(multi);
Check(multi.ListBoxItems.SequenceEqual(new[] { "a.pak", "c.pak" }),
    "selected listbox rows deleted");
Check(multi.GlobalFileNames.SequenceEqual(new[] { "a.pak", "c.pak" }),
    "shared list rebuilt from remaining listbox items");
Check(multi.ResourcesChanged, "resources-changed flag set");
Check(multi.Calls.SequenceEqual(new[] { "DeleteSelected", "GlobalClear", "GlobalAddStrings", "MarkChanged" }),
    "exact side-effect order");

// No selection still invokes DeleteSelected, clears and rebuilds from every row,
// and sets the global changed flag.
var none = new FakeHost(new[] { "one", "two" });
TFrmLoginConfig_ButtonDelFileNameClick.Execute(none);
Check(none.ListBoxItems.SequenceEqual(new[] { "one", "two" }) &&
      none.GlobalFileNames.SequenceEqual(new[] { "one", "two" }) && none.ResourcesChanged,
    "empty selection still performs rebuild and marks changed");

// The observable order remains useful if the backing global list is stale.
var stale = new FakeHost(new[] { "kept" }, selectedIndices: Array.Empty<int>(), initialGlobal: new[] { "stale" });
TFrmLoginConfig_ButtonDelFileNameClick.Execute(stale);
Check(stale.GlobalFileNames.SequenceEqual(new[] { "kept" }), "stale global entries replaced by listbox items");

// Each host failure propagates and prevents all later side effects.
foreach (string failurePoint in new[] { "DeleteSelected", "GlobalClear", "GlobalAddStrings", "MarkChanged" })
{
    var failing = new FakeHost(new[] { "x", "y" }, selectedIndices: new[] { 0 }, throwOn: failurePoint);
    Exception? error = null;
    try { TFrmLoginConfig_ButtonDelFileNameClick.Execute(failing); }
    catch (Exception ex) { error = ex; }
    Check(error is HostFailure && error.Message == failurePoint + " failed", failurePoint + " exception propagates");
    int failedAt = failing.Calls.IndexOf(failurePoint);
    Check(failedAt >= 0 && failedAt == failing.Calls.Count - 1,
        failurePoint + " failure stops later calls");
}

Console.WriteLine("ButtonDelFileName selection, rebuild order and exception checks passed.");

sealed class FakeHost : ITFrmLoginConfigButtonDelFileNameClickHost
{
    private readonly HashSet<int> _selected;
    private readonly string? _throwOn;

    public FakeHost(IEnumerable<string> listBoxItems, params int[] selectedIndices)
        : this(listBoxItems, selectedIndices, initialGlobal: Array.Empty<string>(), throwOn: null) { }

    public FakeHost(IEnumerable<string> listBoxItems, int[] selectedIndices,
        IEnumerable<string>? initialGlobal = null, string? throwOn = null)
    {
        ListBoxItems = listBoxItems.ToList();
        GlobalFileNames = initialGlobal?.ToList() ?? new List<string>();
        _selected = selectedIndices.ToHashSet();
        _throwOn = throwOn;
    }

    public List<string> ListBoxItems { get; }
    public List<string> GlobalFileNames { get; }
    public List<string> Calls { get; } = new();
    public bool ResourcesChanged { get; private set; }

    public void DeleteSelectedListBoxFileNames()
    {
        Calls.Add("DeleteSelected");
        ThrowIf("DeleteSelected");
        foreach (int index in _selected.OrderByDescending(x => x))
            if ((uint)index < (uint)ListBoxItems.Count) ListBoxItems.RemoveAt(index);
    }

    public void ClearGlobalFileNameList()
    {
        Calls.Add("GlobalClear");
        ThrowIf("GlobalClear");
        GlobalFileNames.Clear();
    }

    public void AddRemainingListBoxFileNamesToGlobalList()
    {
        Calls.Add("GlobalAddStrings");
        ThrowIf("GlobalAddStrings");
        GlobalFileNames.AddRange(ListBoxItems);
    }

    public void MarkResourcesChanged()
    {
        Calls.Add("MarkChanged");
        ThrowIf("MarkChanged");
        ResourcesChanged = true;
    }

    private void ThrowIf(string point)
    {
        if (_throwOn == point) throw new HostFailure(point + " failed");
    }
}

sealed class HostFailure(string message) : Exception(message);
