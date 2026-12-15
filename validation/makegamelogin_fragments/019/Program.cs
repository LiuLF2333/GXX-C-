using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var list = new FakeTree("A", "B", "C", "D");
list.Focused = list.Nodes[1];
list.MoveUp = false;
list.MoveDown = false;
list.Save = false;
TfrmGUI_btnMoveDownClick.Execute(list);
Check(list.Nodes.Select(node => node.Name).SequenceEqual(new[] { "A", "C", "B", "D" }), "focused node moves after next root sibling");
Check(((Node?)list.Focused)?.Name == "B" && list.Focused?.Index == 2, "focused node identity is preserved and its index is read after mutation");
Check(list.LastMoveMode == HintNodeAttachMode.InsertAfter && !list.LastChildrenOnly && list.LastConsiderHidden is false, "exact MoveTo/GetNext arguments");
Check(list.MoveUp && list.MoveDown && list.Save, "button state after moving into a middle position");
Check(list.Calls.SequenceEqual(new[] { "pre-edit", "focused", "next:B:False", "move:B:C:InsertAfter:False", "set-up:True", "root-count", "set-down:True", "set-save:True" }), "event order and root-count read order");

var last = new FakeTree("A", "B", "C");
last.Focused = last.Nodes[2];
last.MoveUp = false;
last.MoveDown = true;
last.Save = false;
TfrmGUI_btnMoveDownClick.Execute(last);
Check(last.Nodes.Select(node => node.Name).SequenceEqual(new[] { "A", "B", "C" }), "last node is not moved");
Check(last.Calls.SequenceEqual(new[] { "pre-edit", "focused", "next:C:False" }), "last-node target lookup happens before nil-target exit");
Check(!last.MoveUp && last.MoveDown && !last.Save, "last-node early exit leaves button state untouched");

var noFocus = new FakeTree("A", "B");
noFocus.Focused = null;
noFocus.MoveUp = true;
noFocus.MoveDown = false;
noFocus.Save = true;
TfrmGUI_btnMoveDownClick.Execute(noFocus);
Check(noFocus.Calls.SequenceEqual(new[] { "pre-edit", "focused", "next:nil:False" }), "GetNext is invoked with nil focused node before nil guard");
Check(noFocus.MoveUp && !noFocus.MoveDown && noFocus.Save, "no-focus early exit leaves button state untouched");

Console.WriteLine("btnMoveDownClick recovered-handler checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Check failed: " + message);
}

sealed class Node(string name) : IHintOrderNode
{
    public string Name { get; } = name;
    public int Index { get; set; }
}

sealed class FakeTree : IGuiEditHintMoveHost
{
    public List<Node> Nodes { get; }
    public List<string> Calls { get; } = new();
    public IHintOrderNode? Focused { get; set; }
    public bool MoveUp { get; set; }
    public bool MoveDown { get; set; }
    public bool Save { get; set; }
    public HintNodeAttachMode? LastMoveMode { get; private set; }
    public bool LastChildrenOnly { get; private set; }
    public bool? LastConsiderHidden { get; private set; }

    public FakeTree(params string[] names)
    {
        Nodes = names.Select(name => new Node(name)).ToList();
        Reindex();
    }

    public void TreePreEdit() => Calls.Add("pre-edit");
    public IHintOrderNode? FocusedNode { get { Calls.Add("focused"); return Focused; } }

    public IHintOrderNode? GetNext(IHintOrderNode? node, bool considerHiddenNodes)
    {
        LastConsiderHidden = considerHiddenNodes;
        string name = node is Node n ? n.Name : "nil";
        Calls.Add($"next:{name}:{considerHiddenNodes}");
        if (node is not Node current) return null;
        int index = Nodes.IndexOf(current);
        return index >= 0 && index + 1 < Nodes.Count ? Nodes[index + 1] : null;
    }

    public void MoveTo(IHintOrderNode source, IHintOrderNode target, HintNodeAttachMode mode, bool childrenOnly)
    {
        var sourceNode = (Node)source;
        var targetNode = (Node)target;
        Calls.Add($"move:{sourceNode.Name}:{targetNode.Name}:{mode}:{childrenOnly}");
        LastMoveMode = mode;
        LastChildrenOnly = childrenOnly;
        int sourceIndex = Nodes.IndexOf(sourceNode);
        int targetIndex = Nodes.IndexOf(targetNode);
        if (sourceIndex < 0 || targetIndex < 0 || sourceIndex == targetIndex) throw new InvalidOperationException("Invalid MoveTo nodes.");
        Nodes.RemoveAt(sourceIndex);
        targetIndex = Nodes.IndexOf(targetNode);
        Nodes.Insert(targetIndex + 1, sourceNode);
        Reindex();
    }

    public int RootNodeCount { get { Calls.Add("root-count"); return Nodes.Count; } }
    public bool MoveUpEnabled { set { MoveUp = value; Calls.Add("set-up:" + value); } }
    public bool MoveDownEnabled { set { MoveDown = value; Calls.Add("set-down:" + value); } }
    public bool SaveHintTextEnabled { set { Save = value; Calls.Add("set-save:" + value); } }

    private void Reindex()
    {
        for (int i = 0; i < Nodes.Count; i++) Nodes[i].Index = i;
    }
}
