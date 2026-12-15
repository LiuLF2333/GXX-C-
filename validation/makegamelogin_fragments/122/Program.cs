using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifyCancelDoesNothing();
VerifyEmptyDoesNotQueryDuplicate();
VerifyDuplicateDoesNotRefreshOrMarkChanged();
VerifySuccessfulAddPreservesExactValueAndOrder();
VerifyFailureOrderingAndExceptionPropagation();
Console.WriteLine("MakeGameLogin fragment 122 checks passed.");

static void VerifyCancelDoesNothing()
{
    var host = new RecordingHost { DialogAccepted = false, DialogValue = "ignored" };
    TFrmLoginConfig_ButtonAddDirectoryClick.Execute(host);
    Check(host.Events.SequenceEqual(new[] { "query|检测目录|目录名称:|" }), "cancel only opens and cancels query");
    Check(host.Directories.Count == 0 && !host.ResourcesChanged, "cancel does not mutate global/listbox state");
}

static void VerifyEmptyDoesNotQueryDuplicate()
{
    var host = new RecordingHost { DialogAccepted = true, DialogValue = "" };
    TFrmLoginConfig_ButtonAddDirectoryClick.Execute(host);
    Check(host.Events.SequenceEqual(new[] { "query|检测目录|目录名称:|" }), "empty accepted value stops before IndexOf");
    Check(host.Directories.Count == 0 && !host.ResourcesChanged, "empty value no mutation");
}

static void VerifyDuplicateDoesNotRefreshOrMarkChanged()
{
    var host = new RecordingHost { DialogAccepted = true, DialogValue = "textures" };
    host.Directories.Add("Textures");
    host.ListBoxItems.AddRange(host.Directories);
    host.Events.Clear();
    TFrmLoginConfig_ButtonAddDirectoryClick.Execute(host);
    Check(host.Events.SequenceEqual(new[] { "query|检测目录|目录名称:|", "index:textures" }), "duplicate query happens after dialog and before any mutation");
    Check(host.Directories.SequenceEqual(new[] { "Textures" }), "duplicate is not appended");
    Check(host.ListBoxItems.SequenceEqual(new[] { "Textures" }) && !host.ResourcesChanged, "duplicate leaves listbox and changed flag alone");
}

static void VerifySuccessfulAddPreservesExactValueAndOrder()
{
    var host = new RecordingHost { DialogAccepted = true, DialogValue = "  custom path  " };
    host.ListBoxItems.Add("stale");
    TFrmLoginConfig_ButtonAddDirectoryClick.Execute(host);
    Check(host.Events.SequenceEqual(new[]
    {
        "query|检测目录|目录名称:|", "index:  custom path  ", "add:  custom path  ", "listbox.clear", "listbox.addstrings", "resourcesChanged:true"
    }), "success side effect order");
    Check(host.Directories.SequenceEqual(new[] { "  custom path  " }), "input is not trimmed");
    Check(host.ListBoxItems.SequenceEqual(new[] { "  custom path  " }), "listbox mirrors global directory list");
    Check(host.ResourcesChanged, "resource change flag is set last");

    var whitespace = new RecordingHost { DialogAccepted = true, DialogValue = "   " };
    TFrmLoginConfig_ButtonAddDirectoryClick.Execute(whitespace);
    Check(whitespace.Directories.SequenceEqual(new[] { "   " }), "non-empty whitespace value is accepted unchanged");
}

static void VerifyFailureOrderingAndExceptionPropagation()
{
    var listFailure = new RecordingHost { DialogAccepted = true, DialogValue = "new" , FailOn = "index" };
    ExpectIOException(() => TFrmLoginConfig_ButtonAddDirectoryClick.Execute(listFailure), "index failed");
    Check(listFailure.Events.Select(StripException).SequenceEqual(new[] { "query|检测目录|目录名称:|", "index:new" }), "index failure has no mutations");
    Check(listFailure.Directories.Count == 0 && !listFailure.ResourcesChanged, "index failure state");

    var addFailure = new RecordingHost { DialogAccepted = true, DialogValue = "new", FailOn = "add" };
    ExpectIOException(() => TFrmLoginConfig_ButtonAddDirectoryClick.Execute(addFailure), "add failed");
    Check(addFailure.Events.Select(StripException).SequenceEqual(new[] { "query|检测目录|目录名称:|", "index:new", "add:new" }), "Add failure stops UI refresh");
    Check(addFailure.Directories.Count == 0 && addFailure.ListBoxItems.Count == 0 && !addFailure.ResourcesChanged, "Add failure state");

    var clearFailure = new RecordingHost { DialogAccepted = true, DialogValue = "new", FailOn = "clear" };
    ExpectIOException(() => TFrmLoginConfig_ButtonAddDirectoryClick.Execute(clearFailure), "clear failed");
    Check(clearFailure.Events.Select(StripException).SequenceEqual(new[] { "query|检测目录|目录名称:|", "index:new", "add:new", "listbox.clear" }), "clear failure occurs after global append");
    Check(clearFailure.Directories.SequenceEqual(new[] { "new" }) && clearFailure.ListBoxItems.Count == 0 && !clearFailure.ResourcesChanged, "clear failure partial state");

    var populateFailure = new RecordingHost { DialogAccepted = true, DialogValue = "new", FailOn = "addstrings" };
    populateFailure.ListBoxItems.Add("stale");
    ExpectIOException(() => TFrmLoginConfig_ButtonAddDirectoryClick.Execute(populateFailure), "addstrings failed");
    Check(populateFailure.Events.Select(StripException).SequenceEqual(new[] { "query|检测目录|目录名称:|", "index:new", "add:new", "listbox.clear", "listbox.addstrings" }), "AddStrings failure ordering");
    Check(populateFailure.Directories.SequenceEqual(new[] { "new" }) && populateFailure.ListBoxItems.Count == 0 && !populateFailure.ResourcesChanged, "AddStrings failure leaves cleared UI and unmarked resources");
}

static string StripException(string value) => value;
static void ExpectIOException(Action action, string expected)
{
    try { action(); throw new InvalidOperationException("expected " + expected); }
    catch (IOException ex) when (ex.Message == expected) { }
}
static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + description);
}

sealed class RecordingHost : ITFrmLoginConfigAddDirectoryHost
{
    private bool _resourcesChanged;
    public bool DialogAccepted { get; init; }
    public string DialogValue { get; init; } = "";
    public string? FailOn { get; init; }
    public List<string> Directories { get; } = [];
    public List<string> ListBoxItems { get; } = [];
    public List<string> Events { get; } = [];
    public bool ResourcesChanged
    {
        get => _resourcesChanged;
        set { _resourcesChanged = value; Events.Add("resourcesChanged:" + value.ToString().ToLowerInvariant()); }
    }

    // TStringList default CaseSensitive=False; this host models the live list's IndexOf contract.
    public bool InputQuery(string caption, string prompt, ref string value)
    {
        Events.Add($"query|{caption}|{prompt}|{value}");
        value = DialogValue;
        return DialogAccepted;
    }
    public int FindDirectoryIndex(string value)
    {
        Events.Add("index:" + value);
        if (FailOn == "index") throw new IOException("index failed");
        return Directories.FindIndex(item => string.Equals(item, value, StringComparison.OrdinalIgnoreCase));
    }
    public void AddDirectory(string value)
    {
        Events.Add("add:" + value);
        if (FailOn == "add") throw new IOException("add failed");
        Directories.Add(value);
    }
    public void ClearDirectoryListBox()
    {
        Events.Add("listbox.clear");
        if (FailOn == "clear") throw new IOException("clear failed");
        ListBoxItems.Clear();
    }
    public void AddStringsToDirectoryListBox()
    {
        Events.Add("listbox.addstrings");
        if (FailOn == "addstrings") throw new IOException("addstrings failed");
        ListBoxItems.AddRange(Directories);
    }
}
