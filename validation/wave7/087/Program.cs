using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

// Nil node short-circuits before reading Sender, comparing the tree, or asking for data.
var nilHost = new RecordingHost { ThrowOnSenderRead = true };
GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(0, 6), nilHost);
Check(nilHost.Events.Count == 0, "nil node performs no host operations");

// The item-hint tree routes columns 3..5 and 7 through message 1804, after GetNodeData.
foreach (int column in new[] { 3, 4, 5, 7 })
{
    var host = new RecordingHost();
    host.Sender = host.Tree;
    GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(0x1234, column), host);
    Sequence(new[] { "sender", "tree", "data:tree:4660", "handle", $"notify:1804:4660:{column}" },
        host.Events, $"tree notification order for column {column}");
}

// Column 6 toggles byte offset 4, then invalidates, then enables Save.
var toggleHost = new RecordingHost();
toggleHost.Sender = toggleHost.Tree;
toggleHost.NodeData = [0, 0, 0, 0, 0xFE];
GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(55, 6), toggleHost);
Check(toggleHost.NodeData[4] == 0xFF, "column 6 flips only the low bit in byte 4");
Sequence(new[] { "sender", "tree", "data:tree:55", "invalidate:55", "save-enabled:True" },
    toggleHost.Events, "toggle/invalidate/save order");

// Other columns on the tree still retrieve node data before leaving without side effects.
var otherTreeColumn = new RecordingHost();
otherTreeColumn.Sender = otherTreeColumn.Tree;
GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(8, 2), otherTreeColumn);
Sequence(new[] { "sender", "tree", "data:tree:8" }, otherTreeColumn.Events,
    "unsupported item-hint column reads data then exits");

// Other trees still retrieve node data before routing only columns 3 and 4 through 1805.
foreach (int column in new[] { 3, 4 })
{
    var host = new RecordingHost { Sender = new object() };
    GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(99, column), host);
    Sequence(new[] { "sender", "tree", "data:other:99", "handle", $"notify:1805:99:{column}" },
        host.Events, $"other-tree route order for column {column}");
}

var otherTreeColumn6 = new RecordingHost { Sender = new object() };
GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(100, 6), otherTreeColumn6);
Sequence(new[] { "sender", "tree", "data:other:100" }, otherTreeColumn6.Events,
    "column 6 on another tree only reads data");

// Tree identity must be reference identity even when another sender compares equal.
var equalTree = new EqualTree();
var identityHost = new RecordingHost { Tree = equalTree, Sender = new EqualTree() };
GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(12, 3), identityHost);
Sequence(new[] { "sender", "tree", "data:other:12", "handle", "notify:1805:12:3" }, identityHost.Events,
    "tree branch uses object identity, not Equals");

// Nil node data stops before messages, mutation, invalidation, and save enablement.
var nilDataHost = new RecordingHost { NodeData = null };
nilDataHost.Sender = nilDataHost.Tree;
GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(21, 6), nilDataHost);
Sequence(new[] { "sender", "tree", "data:tree:21" }, nilDataHost.Events, "nil data short-circuit");

// Host exceptions propagate at the same point; later source side effects do not run.
var getFailure = new RecordingHost { ThrowOnGetNodeData = true };
getFailure.Sender = getFailure.Tree;
Expect<IOException>(() => GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(4, 6), getFailure), "GetNodeData exception propagates");
Sequence(new[] { "sender", "tree", "data:tree:4" }, getFailure.Events, "GetNodeData failure stops handler");

var notifyFailure = new RecordingHost { NotifyFailure = new IOException("notify") };
notifyFailure.Sender = notifyFailure.Tree;
Expect<IOException>(() => GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(5, 3), notifyFailure), "notification exception propagates");
Sequence(new[] { "sender", "tree", "data:tree:5", "handle", "notify:1804:5:3" }, notifyFailure.Events,
    "notification failure has no later effects");

var invalidateFailure = new RecordingHost { InvalidateFailure = new IOException("invalidate") };
invalidateFailure.Sender = invalidateFailure.Tree;
Expect<IOException>(() => GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(6, 6), invalidateFailure), "invalidation exception propagates");
Check(invalidateFailure.NodeData![4] == 1, "byte mutation remains when invalidation fails");
Check(!invalidateFailure.SaveEnabled, "save is not enabled if invalidation fails");
Sequence(new[] { "sender", "tree", "data:tree:6", "invalidate:6" }, invalidateFailure.Events,
    "invalidation failure stops before save enablement");

var shortDataHost = new RecordingHost { NodeData = new byte[4] };
shortDataHost.Sender = shortDataHost.Tree;
Expect<IndexOutOfRangeException>(() => GuiItemHintNodeClickPolicy.Handle(new GuiItemHintHitInfo(7, 6), shortDataHost),
    "short node data fails at byte offset 4 before later calls");
Sequence(new[] { "sender", "tree", "data:tree:7" }, shortDataHost.Events,
    "short node data fails before invalidation");

Console.WriteLine("Wave7 087 GuiItemHintNodeClick checks passed.");

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class EqualTree
{
    public override bool Equals(object? obj) => obj is EqualTree;
    public override int GetHashCode() => 1;
}

sealed class RecordingHost : IGuiItemHintNodeClickHost
{
    private object? _sender;
    public List<string> Events { get; } = [];
    public object Tree { get; set; } = new();
    public object ItemHintTree { get { Events.Add("tree"); return Tree; } set => Tree = value; }
    public object? Sender { get { Events.Add("sender"); if (ThrowOnSenderRead) throw new IOException("sender"); return _sender; }
        set => _sender = value; }
    public byte[]? NodeData { get; set; } = new byte[8];
    public bool ThrowOnSenderRead { get; set; }
    public bool ThrowOnGetNodeData { get; set; }
    public Exception? NotifyFailure { get; set; }
    public Exception? InvalidateFailure { get; set; }
    public bool SaveEnabled { get; private set; }
    public nint Handle { get { Events.Add("handle"); return 0x9876; } }

    public byte[]? GetNodeData(object? sender, nint node)
    {
        Events.Add($"data:{(ReferenceEquals(sender, Tree) ? "tree" : "other")}:{node}");
        if (ThrowOnGetNodeData) throw new IOException("data");
        return NodeData;
    }

    public void NotifyUiEditClick(nint windowHandle, int message, nint node, int column)
    {
        Events.Add($"notify:{message}:{node}:{column}");
        if (NotifyFailure is not null) throw NotifyFailure;
    }

    public void InvalidateNode(object? sender, nint node)
    {
        Events.Add($"invalidate:{node}");
        if (InvalidateFailure is not null) throw InvalidateFailure;
    }

    public bool SaveHintTextEnabled
    {
        set { SaveEnabled = value; Events.Add($"save-enabled:{value}"); }
    }
}




