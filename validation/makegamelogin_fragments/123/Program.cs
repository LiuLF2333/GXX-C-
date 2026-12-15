using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var events = new List<string>();
var host = new FakeHost(events, "Assets\\Login.dat");
TFrmLoginConfig_ButtonAddFileNameClick.Execute(host);
Check(host.Added.SequenceEqual(new[] { "Assets\\Login.dat" }), "untrimmed name is appended");
Check(host.Items.SequenceEqual(new[] { "first.dat", "Assets\\Login.dat" }), "ListBox is rebuilt from global list");
Check(host.ResourcesChanged, "successful insertion marks resources changed");
Check(events.SequenceEqual(new[]
{
    "query:检测文件|文件名称:", "indexof:Assets\\Login.dat", "list.add:Assets\\Login.dat",
    "listbox.clear", "listbox.addstrings", "changed:True"
}), "successful branch ordering");

var cancelEvents = new List<string>();
var cancelled = new FakeHost(cancelEvents, "ignored") { Accept = false };
TFrmLoginConfig_ButtonAddFileNameClick.Execute(cancelled);
Check(cancelEvents.SequenceEqual(new[] { "query:检测文件|文件名称:" }), "cancel short-circuits after prompt");
Check(cancelled.Added.Count == 0 && !cancelled.ResourcesChanged, "cancel has no state changes");

var emptyEvents = new List<string>();
var empty = new FakeHost(emptyEvents, string.Empty);
TFrmLoginConfig_ButtonAddFileNameClick.Execute(empty);
Check(emptyEvents.SequenceEqual(new[] { "query:检测文件|文件名称:" }), "empty value skips IndexOf and mutations");

var duplicateEvents = new List<string>();
var duplicate = new FakeHost(duplicateEvents, "FIRST.DAT");
TFrmLoginConfig_ButtonAddFileNameClick.Execute(duplicate);
Check(duplicateEvents.SequenceEqual(new[] { "query:检测文件|文件名称:", "indexof:FIRST.DAT" }),
    "duplicate uses host TStringList IndexOf and performs no UI refresh");
Check(duplicate.Added.Count == 0 && !duplicate.ResourcesChanged, "duplicate has no mutations");

var failureEvents = new List<string>();
var failure = new FakeHost(failureEvents, "new.dat") { ThrowOn = "listbox.addstrings" };
try
{
    TFrmLoginConfig_ButtonAddFileNameClick.Execute(failure);
    throw new InvalidOperationException("host exception should propagate");
}
catch (IOException ex) when (ex.Message == "listbox.addstrings failed")
{
    Check(failureEvents.SequenceEqual(new[]
    {
        "query:检测文件|文件名称:", "indexof:new.dat", "list.add:new.dat", "listbox.clear", "listbox.addstrings"
    }), "exception interrupts later statements without rollback");
    Check(failure.Added.SequenceEqual(new[] { "new.dat" }) && !failure.ResourcesChanged,
        "earlier backing-list update remains when UI rebuild throws");
}

Console.WriteLine("MakeGameLogin fragment 123 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost(List<string> events, string input) : ITFrmLoginConfigAddFileNameHost
{
    public bool Accept { get; init; } = true;
    public string? ThrowOn { get; init; }
    public List<string> Added { get; } = new();
    public List<string> Items { get; } = new() { "first.dat" };
    public bool ResourcesChanged { get; private set; }

    public bool InputQuery(string caption, string prompt, out string value)
    {
        events.Add($"query:{caption}|{prompt}");
        value = input;
        return Accept;
    }

    public int FileNameListIndexOf(string value)
    {
        events.Add($"indexof:{value}");
        return Items.Contains(value, StringComparer.OrdinalIgnoreCase) ? Items.FindIndex(x => string.Equals(x, value, StringComparison.OrdinalIgnoreCase)) : -1;
    }

    public void AddFileName(string value)
    {
        events.Add($"list.add:{value}");
        MaybeThrow("list.add");
        Added.Add(value);
        Items.Add(value);
    }

    public void ClearFileNameListBox()
    {
        events.Add("listbox.clear");
        MaybeThrow("listbox.clear");
    }

    public void AddFileNameListToListBox()
    {
        events.Add("listbox.addstrings");
        MaybeThrow("listbox.addstrings");
    }

    public void SetResourcesChanged(bool value)
    {
        events.Add($"changed:{value}");
        MaybeThrow("changed");
        ResourcesChanged = value;
    }

    private void MaybeThrow(string operation)
    {
        if (ThrowOn == operation) throw new IOException(operation + " failed");
    }
}
