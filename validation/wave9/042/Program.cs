using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var popup = new object();
var rootControl = new object();
var root = new StructureTreeNode("root", rootControl);
var rootHost = new ProbeHost(popup);
rootHost.Background = rootControl;
rootHost.SetTreeNode(rootControl, root);
new StructureDialogController(rootHost).OnDelete(root);
Check(rootHost.Events.SequenceEqual(new[]
{
    "get-node", "delete-node", "clear-inspector", "delete-submenu", "dispose",
    "popup-null", "popup-restore"
}), "root deletion follows source order and resets popup after disposal");
Check(rootHost.Background is null && !rootHost.DeleteEnabled, "root globals and menu state are cleared");
Check(ReferenceEquals(rootHost.TreePopupMenu, popup), "root deletion restores the original popup menu");

var childControl = new object();
var child = new StructureTreeNode("child", childControl);
root.AddChild(child);
var childHost = new ProbeHost(popup) { SelectedComponent = childControl };
childHost.SetTreeNode(childControl, child);
new StructureDialogController(childHost).OnDelete(child);
Check(childHost.Events.SequenceEqual(new[]
{
    "get-node", "delete-node", "clear-inspector", "dispose", "popup-null", "popup-restore"
}), "child deletion clears selection before disposal then resets popup");
Check(childHost.SelectedComponent is null && !childHost.DeleteEnabled, "child selection and delete state are cleared");
Check(ReferenceEquals(childHost.TreePopupMenu, popup), "child deletion restores the original popup menu");

var emptyHost = new ProbeHost(popup) { DeleteEnabled = true };
new StructureDialogController(emptyHost).OnDelete(null);
Check(emptyHost.Events.Count == 0 && !emptyHost.DeleteEnabled, "empty selection only disables delete");

var failingHost = new ProbeHost(popup) { FreeFailure = new InvalidOperationException("dispose") };
var failingControl = new object();
var failingNode = new StructureTreeNode("failing", failingControl);
failingHost.SetTreeNode(failingControl, failingNode);
try
{
    new StructureDialogController(failingHost).OnDelete(failingNode);
    throw new Exception("expected dispose failure");
}
catch (InvalidOperationException ex) when (ex.Message == "dispose") { }
Check(!failingHost.Events.Contains("popup-null"), "dispose failure prevents popup reset");

Console.WriteLine("Wave9/042 Structure delete controller checks passed.");

sealed class ProbeHost : IStructureHost
{
    private readonly Dictionary<object, StructureTreeNode> _nodes = new(ReferenceEqualityComparer.Instance);
    private readonly object _popupMenu;

    public ProbeHost(object popupMenu)
    {
        _popupMenu = popupMenu;
        TreePopupMenu = popupMenu;
    }

    public List<string> Events { get; } = [];
    public bool DeleteEnabled { get; set; } = true;
    public object? Background { get; set; }
    public object? SelectedComponent { get; set; }
    public string Caption { get; set; } = "StructureDlg";
    public object PopupMenu => _popupMenu;
    public object? TreePopupMenu { get; private set; }
    public Exception? FreeFailure { get; init; }
    public int MainClientWidth => 640;
    public int MainClientHeight => 480;
    public bool IsClientExe => false;
    public bool HasMagneticWindowProc => false;
    public bool HasMagneticWindow => false;
    public bool MagneticWindowAdded { get; set; }
    public nint DialogHandle => 0;
    public nint MainHandle => 0;

    public object CreateBackgroundEngine() => new();
    public string GetControlName(object control) => "control";
    public void SetSize(object control, int width, int height) { }
    public void AttachMainMouseDown(object control) { }
    public void AttachMainClick(object control) { }
    public void AttachMainDoubleClick(object control) { }
    public void AddSubMenu(object control) { }
    public void DeleteSubMenu(object control) => Events.Add("delete-submenu");
    public StructureTreeNode AddRoot(string text, object control) => new(text, control);
    public void SetTreeNode(object control, StructureTreeNode node) => _nodes[control] = node;
    public StructureTreeNode? GetTreeNode(object control)
    {
        Events.Add("get-node");
        return _nodes.GetValueOrDefault(control);
    }
    public void DeleteTreeNode(StructureTreeNode node) => Events.Add("delete-node");
    public void SetTreePopupMenu(object? value)
    {
        TreePopupMenu = value;
        Events.Add(value is null ? "popup-null" : "popup-restore");
    }
    public void ClearInspector() => Events.Add("clear-inspector");
    public void DisposeControl(object control)
    {
        Events.Add("dispose");
        if (FreeFailure is not null) throw FreeFailure;
    }
    public object? GetOwner(object control) => null;
    public bool IsTabSheet(object control) => false;
    public object? GetTabPageControl(object tabSheet) => null;
    public void SetActivePage(object pageControl, object tabSheet) { }
    public void InvokeClick(object control, int x, int y) { }
    public void AddInspectorComponent(object control) { }
    public void AddMagneticWindow(nint dialogHandle, nint mainHandle) { }
    public void InheritedWindowProc(StructureWindowMessage message) { }
    public void InvokeMagneticWindowProc(nint handle, StructureWindowMessage message, out bool handled) => handled = false;
}
