using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var eventLog = new List<string>();
var tree = new FakeTree(eventLog);
var buttons = new FakeButtons(eventLog);
var node = new FakeNode(0);

tree.Selected = false;
TfrmGUI_vstItemHintFocusChanged.Execute(tree, node, buttons);
Assert(!buttons.MoveUpEnabled && !buttons.MoveDownEnabled, "unselected node disables both movement buttons");
Assert(eventLog.SequenceEqual(["selected", "move-up:false", "move-down:false"]),
    "unselected branch only checks selection then disables up and down in order");
Assert(tree.IndexReads == 0 && tree.RootNodeCountReads == 0, "unselected branch does not read node position or root count");

eventLog.Clear();
tree.Selected = false;
TfrmGUI_vstItemHintFocusChanged.Execute(tree, null, buttons);
Assert(eventLog.SequenceEqual(["selected", "move-up:false", "move-down:false"]),
    "nil node follows VirtualTreeView's unselected path");

eventLog.Clear();
tree.Selected = true;
tree.Index = 0;
tree.Count = 4;
TfrmGUI_vstItemHintFocusChanged.Execute(tree, node, buttons);
Assert(!buttons.MoveUpEnabled && buttons.MoveDownEnabled, "first selected root node can move down only");
Assert(eventLog.SequenceEqual([
    "selected", "index", "move-up:false", "root-count", "index", "move-down:true"]),
    "selected branch preserves read/write order");

eventLog.Clear();
tree.Index = 2;
tree.Count = 3;
TfrmGUI_vstItemHintFocusChanged.Execute(tree, node, buttons);
Assert(buttons.MoveUpEnabled && !buttons.MoveDownEnabled, "last selected root node can move up only");
Assert(eventLog.SequenceEqual([
    "selected", "index", "move-up:true", "root-count", "index", "move-down:false"]),
    "last-node branch preserves event order");

eventLog.Clear();
tree.Index = 1;
tree.Count = 3;
TfrmGUI_vstItemHintFocusChanged.Execute(tree, node, buttons);
Assert(buttons.MoveUpEnabled && buttons.MoveDownEnabled, "interior selected root node can move both directions");

Console.WriteLine("MGL fragment 043 focus-changed behavior checks passed.");

sealed record FakeNode(int Id);

sealed class FakeTree(List<string> events) : ITfrmGUIItemHintFocusTree
{
    public bool Selected { get; set; }
    public int Index { get; set; }
    public int Count { get; set; }
    public int IndexReads { get; private set; }
    public int RootNodeCountReads { get; private set; }

    public bool IsSelected(object? node)
    {
        events.Add("selected");
        return node is not null && Selected;
    }

    public int GetNodeIndex(object node)
    {
        ArgumentNullException.ThrowIfNull(node);
        events.Add("index");
        IndexReads++;
        return Index;
    }

    public int RootNodeCount
    {
        get
        {
            events.Add("root-count");
            RootNodeCountReads++;
            return Count;
        }
    }
}

sealed class FakeButtons(List<string> events) : ITfrmGUIItemHintFocusButtons
{
    private bool _moveUpEnabled;
    private bool _moveDownEnabled;

    public bool MoveUpEnabled
    {
        get => _moveUpEnabled;
        set { _moveUpEnabled = value; events.Add($"move-up:{value.ToString().ToLowerInvariant()}"); }
    }

    public bool MoveDownEnabled
    {
        get => _moveDownEnabled;
        set { _moveDownEnabled = value; events.Add($"move-down:{value.ToString().ToLowerInvariant()}"); }
    }
}
