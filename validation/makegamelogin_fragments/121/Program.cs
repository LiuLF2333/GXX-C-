using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

// PageControl is the direct parent of the selected TabSheet object.
var direct = new FakeHost();
var pageControl = new FakeNode("pageControl", NodeKind.PageControl);
var page = new FakeNode("tab", NodeKind.TabSheet) { Parent = pageControl };
direct.SetNodeData(page);
TFrmJSYDesign_vstObjectListNodeClick.Execute(direct, new JsyObjectTreeHitInfo(page, 2), direct.Callback);
Assert(direct.ActivePages.SequenceEqual(new (object PageControl, object TabSheet)[] { (pageControl, page) }), "direct page-control activation uses selected object");
Assert(direct.PointerOffsets.SequenceEqual(new[] { 4 }), "design object read from node-data offset +4");
var directExpected = new[]
{
    "selected:tab", "read-object:tab:+4", "parent:tab", "is-page-control:pageControl",
    "is-page-control:pageControl", "is-tab:tab",
    "activate:pageControl:tab", "handler:null", "surface.clear", "surface.select:tab",
    "update:false", "handler:restored"
};
Assert(direct.Events.SequenceEqual(directExpected), $"direct-parent activation precedes exact callback/surface/property order: expected={string.Join("|", directExpected)} actual={string.Join("|", direct.Events)}");

// A nested design control activates the first TabSheet ancestor, not a later one.
var nested = new FakeHost();
var outerPageControl = new FakeNode("outerPageControl", NodeKind.PageControl);
var outerSheet = new FakeNode("outerSheet", NodeKind.TabSheet) { Parent = outerPageControl };
var innerPanel = new FakeNode("innerPanel", NodeKind.Control) { Parent = outerSheet };
var child = new FakeNode("child", NodeKind.Control) { Parent = innerPanel };
nested.SetNodeData(child);
TFrmJSYDesign_vstObjectListNodeClick.Execute(nested, new JsyObjectTreeHitInfo(child, 9), nested.Callback);
Assert(nested.ActivePages.SequenceEqual(new (object PageControl, object TabSheet)[] { (outerPageControl, outerSheet) }), "nearest tab-sheet ancestor activated");
Assert(nested.Events.SequenceEqual(new[]
{
    "selected:child", "read-object:child:+4", "parent:child", "is-page-control:innerPanel",
    "is-tab:innerPanel", "parent:innerPanel", "is-tab:outerSheet", "parent:outerSheet",
    "is-page-control:outerPageControl", "is-tab:outerSheet", "activate:outerPageControl:outerSheet",
    "handler:null", "surface.clear", "surface.select:child", "update:false", "handler:restored"
}), "ancestor traversal stops after first TabSheet and preserves order");

// Null node, unselected node, missing node data, and nil object each return before surface/callback changes.
var nullNode = new FakeHost();
TFrmJSYDesign_vstObjectListNodeClick.Execute(nullNode, new JsyObjectTreeHitInfo(null, 0), nullNode.Callback);
Assert(nullNode.Events.Count == 0, "nil hit node exits immediately");

var unselected = new FakeHost { Selected = false };
var unselectedNode = new FakeNode("unselected", NodeKind.Control);
unselected.SetNodeData(unselectedNode);
TFrmJSYDesign_vstObjectListNodeClick.Execute(unselected, new JsyObjectTreeHitInfo(unselectedNode, 0), unselected.Callback);
Assert(unselected.Events.SequenceEqual(new[] { "selected:unselected" }), "unselected node exits before reading data");

var missingData = new FakeHost { NodeDataResult = null };
var missingNode = new FakeNode("missing", NodeKind.Control);
TFrmJSYDesign_vstObjectListNodeClick.Execute(missingData, new JsyObjectTreeHitInfo(missingNode, 0), missingData.Callback);
Assert(missingData.Events.SequenceEqual(new[] { "selected:missing", "read-object:missing:+4" }), "nil node data exits before parent/callback");

var nilObject = new FakeHost();
var nilNode = new FakeNode("nil", NodeKind.Control);
nilObject.SetNodeData(nilNode, storedObject: null);
TFrmJSYDesign_vstObjectListNodeClick.Execute(nilObject, new JsyObjectTreeHitInfo(nilNode, 1), nilObject.Callback);
Assert(nilObject.Events.SequenceEqual(new[] { "selected:nil", "read-object:nil:+4" }), "nil stored object exits before parent/callback");

// Parent ancestry that has no tab sheet still proceeds with designer selection.
var noPage = new FakeHost();
var rootControl = new FakeNode("root", NodeKind.Control);
var leaf = new FakeNode("leaf", NodeKind.Control) { Parent = rootControl };
noPage.SetNodeData(leaf);
TFrmJSYDesign_vstObjectListNodeClick.Execute(noPage, new JsyObjectTreeHitInfo(leaf, 0), noPage.Callback);
Assert(noPage.ActivePages.Count == 0, "no tab ancestor causes no page activation");
Assert(noPage.Events.TakeLast(5).SequenceEqual(new[]
{
    "handler:null", "surface.clear", "surface.select:leaf", "update:false", "handler:restored"
}), "selection still updates without page control");

// A direct RzPageControl parent is only activated if the selected object is an RzTabSheet.
var directNonTab = new FakeHost();
var nonTabPageControl = new FakeNode("pageControl", NodeKind.PageControl);
var nonTabControl = new FakeNode("control", NodeKind.Control) { Parent = nonTabPageControl };
directNonTab.SetNodeData(nonTabControl);
TFrmJSYDesign_vstObjectListNodeClick.Execute(directNonTab, new JsyObjectTreeHitInfo(nonTabControl, 0), directNonTab.Callback);
Assert(directNonTab.ActivePages.Count == 0, "page activation type guard preserved");

// finally restores the original callback on every surface/property operation failure.
foreach (string failurePoint in new[] { "surface.clear", "surface.select:selected", "update:false" })
{
    var failing = new FakeHost { ThrowAt = failurePoint };
    var selected = new FakeNode("selected", NodeKind.Control);
    failing.SetNodeData(selected);
    bool propagated = false;
    try
    {
        TFrmJSYDesign_vstObjectListNodeClick.Execute(failing,
            new JsyObjectTreeHitInfo(selected, 0), failing.Callback);
    }
    catch (InvalidOperationException error) when (error.Message == failurePoint)
    {
        propagated = true;
    }
    Assert(propagated, $"{failurePoint} exception propagates");
    Assert(failing.Events.Contains("handler:restored"), $"{failurePoint} still restores selection callback");
    Assert(failing.Events.Last() == "handler:restored", $"{failurePoint} callback restoration is last");
}

Console.WriteLine("MakeGameLogin fragment 121 checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

enum NodeKind { Control, PageControl, TabSheet }

sealed class FakeNode(string name, NodeKind kind)
{
    public string Name { get; } = name;
    public NodeKind Kind { get; } = kind;
    public FakeNode? Parent { get; set; }
}

sealed class FakeHost : ITFrmJSYDesignNodeClickHost, ITFrmJSYObjectTree
{
    private object? _node;
    private object? _storedObject;
    private bool _hasNodeData;

    public bool Selected { get; set; } = true;
    public object? NodeDataResult { get; set; } = new object();
    public string? ThrowAt { get; set; }
    public List<string> Events { get; } = new();
    public List<int> PointerOffsets { get; } = new();
    public List<(object PageControl, object TabSheet)> ActivePages { get; } = new();
    public Action Callback { get; }
    public ITFrmJSYObjectTree ObjectTree => this;

    public FakeHost() => Callback = () => { };

    public void SetNodeData(object node) => SetNodeData(node, node);

    public void SetNodeData(object node, object? storedObject)
    {
        _node = node;
        _storedObject = storedObject;
        _hasNodeData = true;
    }

    public bool IsSelected(object node)
    {
        Events.Add($"selected:{((FakeNode)node).Name}");
        return Selected;
    }

    public object? ReadDesignObjectPointer(object node, int byteOffset)
    {
        PointerOffsets.Add(byteOffset);
        Events.Add($"read-object:{((FakeNode)node).Name}:+{byteOffset}");
        if (!ReferenceEquals(node, _node)) return null;
        return _hasNodeData && NodeDataResult is not null ? _storedObject : null;
    }

    public object? ParentOf(object control)
    {
        var item = (FakeNode)control;
        Events.Add($"parent:{item.Name}");
        return item.Parent;
    }

    public bool IsRzPageControl(object control)
    {
        var item = (FakeNode)control;
        Events.Add($"is-page-control:{item.Name}");
        return item.Kind == NodeKind.PageControl;
    }

    public bool IsRzTabSheet(object control)
    {
        var item = (FakeNode)control;
        Events.Add($"is-tab:{item.Name}");
        return item.Kind == NodeKind.TabSheet;
    }

    public void SetActivePage(object pageControl, object tabSheet)
    {
        var container = (FakeNode)pageControl;
        var page = (FakeNode)tabSheet;
        Events.Add($"activate:{container.Name}:{page.Name}");
        ActivePages.Add((pageControl, tabSheet));
    }

    public void SetSelectionChangeHandler(Action? handler) =>
        Events.Add(handler is null ? "handler:null" : "handler:restored");

    public void SurfaceClear() => AddEvent("surface.clear");
    public void SurfaceSelect(object control) => AddEvent($"surface.select:{((FakeNode)control).Name}");
    public void UpdateDesignPanelObjects(bool mode) => AddEvent($"update:{mode.ToString().ToLowerInvariant()}");

    private void AddEvent(string value)
    {
        Events.Add(value);
        if (value == ThrowAt) throw new InvalidOperationException(value);
    }
}
