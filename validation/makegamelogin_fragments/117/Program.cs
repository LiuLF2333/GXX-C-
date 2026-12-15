using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

TestEmptySelectionClearsInspectorThenTree();
TestSelectedControlBuildsInspectorThenSelectsAndExpandsTree();
TestUnmatchedControlStillBuildsInspector();
TestNullSelectionReturnsAfterLookup();
Console.WriteLine("MakeGameLogin fragment 117 checks passed.");

static void TestEmptySelectionClearsInspectorThenTree()
{
    var log = new List<string>();
    var host = new FakeHost(log, selected: Array.Empty<object?>(), tree: new FakeTree(log, Array.Empty<FakeNode>()));
    TFrmJSYDesign_JvDesignPanelSelectionChange.Execute(host);
    Equal(log, "selection.count", "inspector.clear", "tree.clear:false");
}

static void TestSelectedControlBuildsInspectorThenSelectsAndExpandsTree()
{
    var log = new List<string>();
    object selected = new();
    var grandchild = new FakeNode("grandchild", new object());
    var firstChild = new FakeNode("child1", new object());
    var secondChild = new FakeNode("child2", new object());
    firstChild.NextSibling = secondChild;
    secondChild.NextSibling = null;
    firstChild.FirstChild = grandchild;
    var unrelated = new FakeNode("other", new object());
    var match = new FakeNode("match", selected) { FirstChild = firstChild };
    var tree = new FakeTree(log, new[] { unrelated, match }, root: new FakeNode("root", null));
    var host = new FakeHost(log, [selected], tree)
    {
        ControlName = "chkShowHP"
    };
    host.PropertyPresence["Visible"] = true;
    host.PropertyPresence["Caption"] = false;
    host.PropertyPresence["Hint"] = true;
    host.PropertyPresence["ParentFont"] = true;

    TFrmJSYDesign_JvDesignPanelSelectionChange.Execute(host);

    Equal(log,
        "selection.count", "selection.get:0", "inspector.clear", "inspector.category",
        "category.expanded:True", "category.sort:0", "host.name", "category.name:chkShowHP",
        "property.create:Left", "property.display:字体",
        "property.create:Top", "property.display:标题",
        "property.create:Width", "property.display:宽度",
        "property.create:Height", "property.display:高度",
        $"host.has:Visible:{TFrmJSYDesign_JvDesignPanelSelectionChange.PropertyTypeKindsMask:X8}",
        "property.create:Visible", "property.display:显示",
        $"host.has:Caption:{TFrmJSYDesign_JvDesignPanelSelectionChange.PropertyTypeKindsMask:X8}",
        $"host.has:Hint:{TFrmJSYDesign_JvDesignPanelSelectionChange.PropertyTypeKindsMask:X8}",
        "property.create:Hint", "property.display:信息文本",
        $"host.has:ParentFont:{TFrmJSYDesign_JvDesignPanelSelectionChange.PropertyTypeKindsMask:X8}",
        "property.create:ParentFont", "property.display:父体体",
        "tree.first:False", "tree.next:other:False", "tree.clear:false", "tree.select:match:True",
        "tree.scroll:match:True", "tree.expand:child1:True", "tree.expand:child2:True");
    Check(!log.Contains("tree.expand:grandchild:True"), "only direct children expand");
    Check(!log.Any(item => item.StartsWith("property.create:Font", StringComparison.Ordinal)),
        "Font property remains omitted");
}

static void TestUnmatchedControlStillBuildsInspector()
{
    var log = new List<string>();
    object selected = new();
    var tree = new FakeTree(log, [new FakeNode("unmatched", new object())]);
    var host = new FakeHost(log, [selected], tree) { ControlName = "Button1" };

    TFrmJSYDesign_JvDesignPanelSelectionChange.Execute(host);

    Check(log.Contains("category.name:Button1"), "inspector populated before tree lookup");
    Check(log.Contains("tree.first:False") && log.Contains("tree.next:unmatched:False"), "tree traversal completes on miss");
    Check(!log.Any(item => item.StartsWith("tree.clear:", StringComparison.Ordinal)), "tree stays unchanged on miss");
}

static void TestNullSelectionReturnsAfterLookup()
{
    var log = new List<string>();
    var host = new FakeHost(log, [null], new FakeTree(log, Array.Empty<FakeNode>()));
    TFrmJSYDesign_JvDesignPanelSelectionChange.Execute(host);
    Equal(log, "selection.count", "selection.get:0");
}

static void Equal(IReadOnlyList<string> actual, params string[] expected)
{
    if (!actual.SequenceEqual(expected))
        throw new InvalidOperationException($"Expected [{string.Join(" | ", expected)}], got [{string.Join(" | ", actual)}]");
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

sealed class FakeHost(List<string> log, IReadOnlyList<object?> selected, FakeTree tree) : IJSYDesignSelectionHost
{
    public string ControlName { get; init; } = "SelectedControl";
    public Dictionary<string, bool> PropertyPresence { get; } = new(StringComparer.Ordinal);
    public IJSYDesignSurfaceSelection SurfaceSelection { get; } = new FakeSelection(log, selected);
    public IJSYInspectorSelectionView Inspector { get; } = new FakeInspector(log);
    public IJSYObjectListTree ObjectList => tree;
    public string GetControlName(object control) { log.Add("host.name"); return ControlName; }
    public bool HasProperty(object control, string propertyName, uint typeKindsMask)
    {
        log.Add($"host.has:{propertyName}:{typeKindsMask:X8}");
        return PropertyPresence.GetValueOrDefault(propertyName, defaultValue: true);
    }
}

sealed class FakeSelection(List<string> log, IReadOnlyList<object?> selected) : IJSYDesignSurfaceSelection
{
    public int Count { get { log.Add("selection.count"); return selected.Count; } }
    public object? GetSelection(int index) { log.Add($"selection.get:{index}"); return selected[index]; }
}

sealed class FakeInspector(List<string> log) : IJSYInspectorSelectionView
{
    public void Clear() => log.Add("inspector.clear");
    public IJSYInspectorCategoryItem CreateRootCategoryItem()
    {
        log.Add("inspector.category");
        return new FakeCategory(log);
    }
}

sealed class FakeCategory(List<string> log) : IJSYInspectorCategoryItem
{
    public bool Expanded { set => log.Add($"category.expanded:{value}"); }
    public int SortKind { set => log.Add($"category.sort:{value}"); }
    public string DisplayName { set => log.Add($"category.name:{value}"); }
    public IJSYInspectorPropertyItem CreatePropertyItem(object control, string propertyName)
    {
        log.Add($"property.create:{propertyName}");
        return new FakeProperty(log);
    }
}

sealed class FakeProperty(List<string> log) : IJSYInspectorPropertyItem
{
    public string DisplayName { set => log.Add($"property.display:{value}"); }
}

sealed class FakeNode(string name, object? control) : IJSYObjectListNode
{
    public string Name { get; } = name;
    public object? Control { get; } = control;
    public IJSYObjectListNode? FirstChild { get; set; }
    public IJSYObjectListNode? NextSibling { get; set; }
}

sealed class FakeTree(List<string> log, IReadOnlyList<FakeNode> nodes, FakeNode? root = null) : IJSYObjectListTree
{
    private readonly Dictionary<FakeNode, FakeNode?> _next = BuildNext(nodes);
    public IJSYObjectListNode? RootNode { get; } = root;
    public IJSYObjectListNode? GetFirst(bool considerChildrenAbove)
    {
        log.Add($"tree.first:{considerChildrenAbove}");
        return nodes.Count == 0 ? null : nodes[0];
    }
    public IJSYObjectListNode? GetNext(IJSYObjectListNode node, bool considerChildrenAbove)
    {
        var fake = (FakeNode)node;
        log.Add($"tree.next:{fake.Name}:{considerChildrenAbove}");
        return _next.GetValueOrDefault(fake);
    }
    public void ClearSelection(bool fireOnChange) => log.Add($"tree.clear:{fireOnChange.ToString().ToLowerInvariant()}");
    public void SetSelected(IJSYObjectListNode node, bool selected) => log.Add($"tree.select:{((FakeNode)node).Name}:{selected}");
    public void ScrollIntoView(IJSYObjectListNode node, bool center) => log.Add($"tree.scroll:{((FakeNode)node).Name}:{center}");
    public void SetExpanded(IJSYObjectListNode node, bool expanded) => log.Add($"tree.expand:{((FakeNode)node).Name}:{expanded}");

    private static Dictionary<FakeNode, FakeNode?> BuildNext(IReadOnlyList<FakeNode> nodes)
    {
        var result = new Dictionary<FakeNode, FakeNode?>();
        for (int i = 0; i < nodes.Count; i++) result[nodes[i]] = i + 1 < nodes.Count ? nodes[i + 1] : null;
        return result;
    }
}
