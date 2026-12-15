using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var a = new Node("A");
var b = new Node("B");
var c = new Node("C");
var d = new Node("D");
var tree = new FakeTree([a, b, c, d]) { FocusedNode = c };
var host = new FakeHost(tree)
{
    MoveUpEnabled = false,
    MoveDownEnabled = false,
    SaveHintTextEnabled = false
};

TfrmGUI_btnMoveUpClick.Execute(host);
Sequence(["A", "C", "B", "D"], tree.Nodes.Select(node => node.Name), "middle node moves before its prior sibling");
Check(ReferenceEquals(c, tree.FocusedNode), "focused node identity is retained");
Equal(1, tree.GetNodeIndex(c), "moved node index is recomputed after mutation");
Check(host.MoveUpEnabled && host.MoveDownEnabled && host.SaveHintTextEnabled, "middle node button/save state");
Sequence(["end-edit", "previous:C:hidden=False", "move:childrenOnly=False"], tree.Calls, "successful operation order and options");

var first = new FakeTree([new Node("A"), new Node("B")]) { FocusedNode = null };
var noFocusedHost = new FakeHost(first) { MoveUpEnabled = true, MoveDownEnabled = false, SaveHintTextEnabled = false };
TfrmGUI_btnMoveUpClick.Execute(noFocusedHost);
Sequence(["end-edit", "previous:nil:hidden=False"], first.Calls, "nil focus still asks for previous after EndEditNode");
Check(noFocusedHost.MoveUpEnabled && !noFocusedHost.MoveDownEnabled && !noFocusedHost.SaveHintTextEnabled,
    "nil focused node exits without touching buttons");

var atTop = new FakeTree([new Node("A"), new Node("B"), new Node("C")]) { FocusedNode = null };
atTop.FocusedNode = atTop.Nodes[0];
var topHost = new FakeHost(atTop) { MoveUpEnabled = false, MoveDownEnabled = true, SaveHintTextEnabled = false };
TfrmGUI_btnMoveUpClick.Execute(topHost);
Sequence(["A", "B", "C"], atTop.Nodes.Select(node => node.Name), "first node does not move");
Check(!topHost.MoveUpEnabled && topHost.MoveDownEnabled && !topHost.SaveHintTextEnabled,
    "no-target exit leaves prior button state untouched");
Sequence(["end-edit", "previous:A:hidden=False"], atTop.Calls, "first node boundary query");

var secondTree = new FakeTree([new Node("A"), new Node("B"), new Node("C")]);
secondTree.FocusedNode = secondTree.Nodes[1];
var secondHost = new FakeHost(secondTree);
TfrmGUI_btnMoveUpClick.Execute(secondHost);
Sequence(["B", "A", "C"], secondTree.Nodes.Select(node => node.Name), "second node becomes first");
Check(!secondHost.MoveUpEnabled && secondHost.MoveDownEnabled && secondHost.SaveHintTextEnabled,
    "first index disables up while retaining down");

var lastTree = new FakeTree([new Node("A"), new Node("B"), new Node("C")]);
lastTree.FocusedNode = lastTree.Nodes[2];
var lastHost = new FakeHost(lastTree);
TfrmGUI_btnMoveUpClick.Execute(lastHost);
Sequence(["A", "C", "B"], lastTree.Nodes.Select(node => node.Name), "last node moves before penultimate");
Check(lastHost.MoveUpEnabled && lastHost.MoveDownEnabled && lastHost.SaveHintTextEnabled,
    "non-singleton moved node index predicates");

var singleTree = new FakeTree([new Node("only")]);
singleTree.FocusedNode = singleTree.Nodes[0];
var singleHost = new FakeHost(singleTree) { MoveUpEnabled = true, MoveDownEnabled = true };
TfrmGUI_btnMoveUpClick.Execute(singleHost);
Check(singleHost.MoveUpEnabled && singleHost.MoveDownEnabled && !singleHost.SaveHintTextEnabled,
    "single-node no-target exit leaves buttons untouched");

Console.WriteLine("TfrmGUI.btnMoveUpClick: edit flush, previous-node boundary, insert-before mutation, focus retention, and button predicates passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    string[] expectedArray = expected.ToArray();
    string[] actualArray = actual.ToArray();
    if (!expectedArray.SequenceEqual(actualArray))
        throw new InvalidOperationException($"{message}: expected [{string.Join(",", expectedArray)}], got [{string.Join(",", actualArray)}]");
}

sealed record Node(string Name);

sealed class FakeHost(FakeTree tree) : ITfrmGUIBtnMoveUpHost
{
    public ITfrmGUIHintReorderTree ItemHintTree { get; } = tree;
    public bool MoveUpEnabled { get; set; }
    public bool MoveDownEnabled { get; set; }
    public bool SaveHintTextEnabled { get; set; }
}

sealed class FakeTree(List<Node> nodes) : ITfrmGUIHintReorderTree
{
    public List<Node> Nodes { get; } = nodes;
    public object? FocusedNode { get; set; }
    public int RootNodeCount => Nodes.Count;
    public List<string> Calls { get; } = new();

    public bool EndEditNode()
    {
        Calls.Add("end-edit");
        return false; // The handler must continue regardless of this result.
    }

    public object? GetPrevious(object? node, bool includeHidden)
    {
        if (node is null)
        {
            Calls.Add($"previous:nil:hidden={includeHidden}");
            return null;
        }
        int index = Nodes.IndexOf((Node)node);
        Calls.Add($"previous:{((Node)node).Name}:hidden={includeHidden}");
        return index > 0 ? Nodes[index - 1] : null;
    }

    public void MoveToInsertBefore(object source, object target, bool childrenOnly)
    {
        Calls.Add($"move:childrenOnly={childrenOnly}");
        Node sourceNode = (Node)source;
        Node targetNode = (Node)target;
        int sourceIndex = Nodes.IndexOf(sourceNode);
        int targetIndex = Nodes.IndexOf(targetNode);
        if (sourceIndex < 0 || targetIndex < 0 || ReferenceEquals(sourceNode, targetNode))
            throw new InvalidOperationException("Invalid fake VirtualTreeView MoveTo arguments.");
        Nodes.RemoveAt(sourceIndex);
        targetIndex = Nodes.IndexOf(targetNode);
        Nodes.Insert(targetIndex, sourceNode);
    }

    public int GetNodeIndex(object node) => Nodes.IndexOf((Node)node);
}
