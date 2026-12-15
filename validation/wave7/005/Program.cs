using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var fullNameRows = new[]
{
    new Node("C:\\packages\\Alpha.PAK"),
    new Node("D:/archive/beta.pak"),
    new Node(null),
    new Node("gamma.pak.backup")
};
var host = new RecordingHost(fullNameRows, "PaK") { FileNameOnlyChecked = false };
PakFilterPolicy.Apply(new object(), host);
Check(fullNameRows.Select(n => n.Visible).SequenceEqual([true, true, false, true]),
    "filter searches the stored full path using lowercased substring matching");
Check(host.BeginCount == 1 && host.EndCount == 1, "non-empty filter brackets both passes in one tree update");
Check(host.FirstCalls == 2 && host.NextCalls == 8, "non-empty filter traverses all nodes once to hide and once to match");
Check(host.NameReadCalls == 4, "node data is read only in the second pass");
Check(host.Events.Take(4).SequenceEqual(["edit", "filename-only", "begin", "first"]),
    "edit text and filename-only setting are read before BeginUpdate");
Check(host.IncludeHiddenArguments.All(v => !v), "both traversals pass False to GetFirst/GetNext");

var fileOnlyRows = new[]
{
    new Node("C:\\dir\\Alpha.PAK"),
    new Node("D:/dir/beta.pak"),
    new Node("plain-alpha.dat"),
    new Node(null)
};
var fileOnly = new RecordingHost(fileOnlyRows, "ALPHA") { FileNameOnlyChecked = true };
PakFilterPolicy.Apply(new object(), fileOnly);
Check(fileOnlyRows.Select(n => n.Visible).SequenceEqual([true, false, true, false]),
    "filename-only mode extracts the last slash or backslash component before matching");

var emptyRows = new[] { new Node("one.pak", false), new Node(null, false) };
var empty = new RecordingHost(emptyRows, string.Empty);
PakFilterPolicy.Apply(new object(), empty);
Check(emptyRows.All(n => n.Visible), "empty filter restores visibility even when node data is nil");
Check(empty.NameReadCalls == 0 && empty.FirstCalls == 1 && empty.NextCalls == 2,
    "empty-filter path does not read node data and walks only once");
Check(empty.Events[^1] == "end", "EndUpdate follows the final visibility update");

var throwingRows = new[] { new Node("throws.pak") };
var throwing = new RecordingHost(throwingRows, "throws") { ThrowOnVisibleNode = throwingRows[0] };
bool propagated = false;
try { PakFilterPolicy.Apply(new object(), throwing); }
catch (InvalidOperationException ex) when (ex.Message == "visible failed") { propagated = true; }
Check(propagated, "visibility errors propagate unchanged");
Check(throwing.EndCount == 0, "source has no finally: failed traversal skips EndUpdate");

var invalidSender = new RecordingHost([], "x") { SenderException = new InvalidCastException("sender is not TEdit") };
propagated = false;
try { PakFilterPolicy.Apply(new object(), invalidSender); }
catch (InvalidCastException ex) when (ex.Message == "sender is not TEdit") { propagated = true; }
Check(propagated && invalidSender.BeginCount == 0,
    "failed Sender-to-TEdit read happens before any tree update");

Console.WriteLine("PakFilterPolicy checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Node(string? name, bool visible = true)
{
    public string? Name { get; } = name;
    public bool Visible { get; set; } = visible;
}

sealed class RecordingHost(IReadOnlyList<Node> nodes, string filter) : IPakFilterTreeHost
{
    private Node? _throwNode;
    private bool _fileNameOnlyChecked;
    public bool FileNameOnlyChecked
    {
        get { Events.Add("filename-only"); return _fileNameOnlyChecked; }
        set => _fileNameOnlyChecked = value;
    }
    public int BeginCount { get; private set; }
    public int EndCount { get; private set; }
    public int FirstCalls { get; private set; }
    public int NextCalls { get; private set; }
    public int NameReadCalls { get; private set; }
    public int Cursor { get; private set; } = -1;
    public List<string> Events { get; } = [];
    public List<bool> IncludeHiddenArguments { get; } = [];
    public Node? ThrowOnVisibleNode { get => _throwNode; set => _throwNode = value; }
    public Exception? SenderException { get; set; }

    public string ReadEditText(object sender)
    {
        Events.Add("edit");
        if (SenderException is not null) throw SenderException;
        return filter;
    }

    public void BeginUpdate() { BeginCount++; Events.Add("begin"); }
    public void EndUpdate() { EndCount++; Events.Add("end"); }

    public object? GetFirst(bool includeHidden)
    {
        FirstCalls++;
        IncludeHiddenArguments.Add(includeHidden);
        Cursor = nodes.Count == 0 ? -1 : 0;
        Events.Add("first");
        return Cursor < 0 ? null : nodes[Cursor];
    }

    public object? GetNext(object node, bool includeHidden)
    {
        NextCalls++;
        IncludeHiddenArguments.Add(includeHidden);
        Cursor++;
        Events.Add("next");
        return Cursor < nodes.Count ? nodes[Cursor] : null;
    }

    public string? GetPakNodeName(object node)
    {
        NameReadCalls++;
        Events.Add("name");
        return ((Node)node).Name;
    }

    public void SetVisible(object node, bool visible)
    {
        Events.Add(visible ? "show" : "hide");
        if (ReferenceEquals(node, ThrowOnVisibleNode)) throw new InvalidOperationException("visible failed");
        ((Node)node).Visible = visible;
    }
}
