using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(StructureDialogDefaults.Width == 202 && StructureDialogDefaults.Height == 257, "DFM bounds");
Check(StructureDialogDefaults.TreeIndent == 19 && StructureDialogDefaults.TreeMultiSelect && StructureDialogDefaults.TreeReadOnly, "DFM tree options");
Check(StructureDialogDefaults.AddCaption == "新建" && StructureDialogDefaults.DeleteCaption == "删除", "DFM menu labels");

var host = new TestHost();
var controller = new StructureDialogController(host);
controller.OnCreate();
Check(host.MagneticWindowAdded && host.MagneticAddCount == 1, "magnetic window registration");
controller.OnCreate();
Check(host.MagneticAddCount == 1, "magnetic registration guard");

object background = host.CreateBackgroundEngine();
host.SetSize(background, 640, 480);
host.AttachMainMouseDown(background); host.AttachMainClick(background); host.AttachMainDoubleClick(background);
var root = new StructureTreeNode("Background", background);
host.SetTreeNode(background, root);
controller.OnTreeClick(root);
Check(ReferenceEquals(host.Background, background) && host.Caption == "Background" && host.SelectedComponent is null, "root selection");

object pageControl = new();
object tabSheet = new();
object component = new();
host.SetOwner(component, tabSheet); host.SetTabPageControl(tabSheet, pageControl); host.TabSheets.Add(tabSheet);
var child = new StructureTreeNode("button", component); root.AddChild(child); host.SetTreeNode(component, child);
controller.OnTreeClick(child);
Check(ReferenceEquals(host.SelectedComponent, component) && ReferenceEquals(host.Background, background), "component selection");
Check(host.ActivePages.SequenceEqual([(pageControl, tabSheet)]), "tab page activation");
Check(host.Clicked.SequenceEqual([component]), "selection invokes control click");

host.Clicked.Clear(); controller.OnDoubleClick(child);
Check(host.Inspector.SequenceEqual([component]) && host.Clicked.SequenceEqual([component]), "designer double click");
host.IsClientExe = true; host.Inspector.Clear(); controller.OnDoubleClick(child);
Check(host.Inspector.Count == 0, "client build omits inspector action");

controller.OnAdd();
object newBackground = host.Created.Last();
Check(host.Sizes[newBackground] == (640, 480), "new background size");
Check(host.AddedSubMenus.Contains(newBackground) && host.GetTreeNode(newBackground) is { Parent: null }, "new background attached to tree and main menu");

host.DeleteEnabled = true; controller.OnTreeClick(null);
Check(!host.DeleteEnabled, "empty selection disables delete");
controller.OnDelete(child);
Check(host.DeletedNodes.Contains(child) && host.Disposed.Contains(component) && host.SelectedComponent is null, "delete child and clear selection");
Check(!host.DeletedSubMenus.Contains(component), "deleting a child never deletes a main-menu submenu after tree detachment");
Check(child.Parent is null, "the test host detaches the deleted child from its tree parent");

host.DeleteEnabled = true; controller.OnDelete(root);
Check(host.DeletedNodes.Contains(root) && host.Disposed.Contains(background) && host.DeletedSubMenus.Contains(background), "delete root cleanup");
Check(host.Background is null && host.InspectorClearCount == 2 && !host.DeleteEnabled, "root delete state");

host.MessageCalls.Clear(); host.HasMagneticWindowProc = false; controller.OnWindowMessage(new(StructureWindowMessages.WmCommand, 1, 2));
Check(host.MessageCalls.SequenceEqual(["inherited"]), "without magnetic proc use inherited window proc");
host.MessageCalls.Clear(); host.HasMagneticWindowProc = true;
controller.OnWindowMessage(new(StructureWindowMessages.WmMoving, 0, 0));
Check(host.MessageCalls.SequenceEqual(["magnetic", "inherited"]), "unhandled moving message reaches inherited proc");
host.MessageCalls.Clear(); host.HandleMessage = (id) => true;
controller.OnWindowMessage(new(StructureWindowMessages.WmSizing, 0, 0));
Check(host.MessageCalls.SequenceEqual(["magnetic"]), "handled sizing message suppresses inherited proc");
host.MessageCalls.Clear();
controller.OnWindowMessage(new(StructureWindowMessages.WmCommand, 0, 0));
Check(host.MessageCalls.SequenceEqual(["inherited", "magnetic"]), "command reaches inherited before magnetic hook");

Console.WriteLine("Structure dialog behavior checks passed.");

sealed class TestHost : IStructureHost
{
    private readonly Dictionary<object, string> _names = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, StructureTreeNode> _nodes = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, object?> _owners = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<object, object?> _pages = new(ReferenceEqualityComparer.Instance);
    public object? Background { get; set; }
    public object? SelectedComponent { get; set; }
    public bool DeleteEnabled { get; set; }
    public string Caption { get; set; } = "StructureDlg";
    public object PopupMenu { get; } = new();
    public object? TreePopupMenu { get; private set; }
    public int MainClientWidth => 640;
    public int MainClientHeight => 480;
    public bool IsClientExe { get; set; }
    public List<object> Created { get; } = [];
    public Dictionary<object, (int Width, int Height)> Sizes { get; } = new(ReferenceEqualityComparer.Instance);
    public List<object> AddedSubMenus { get; } = [];
    public List<object> DeletedSubMenus { get; } = [];
    public List<StructureTreeNode> DeletedNodes { get; } = [];
    public List<object> Disposed { get; } = [];
    public List<object> Clicked { get; } = [];
    public List<object> Inspector { get; } = [];
    public int InspectorClearCount { get; private set; }
    public HashSet<object> TabSheets { get; } = new(ReferenceEqualityComparer.Instance);
    public List<(object PageControl, object Tab)> ActivePages { get; } = [];
    public bool HasMagneticWindowProc { get; set; }
    public bool HasMagneticWindow { get; set; } = true;
    public bool MagneticWindowAdded { get; set; }
    public nint DialogHandle => 11;
    public nint MainHandle => 12;
    public int MagneticAddCount { get; private set; }
    public List<string> MessageCalls { get; } = [];
    public Func<int, bool> HandleMessage { get; set; } = _ => false;

    public object CreateBackgroundEngine()
    {
        var item = new object();
        Created.Add(item);
        _names[item] = "Background" + Created.Count;
        return item;
    }
    public string GetControlName(object control) => _names.TryGetValue(control, out string? name) ? name : "control";
    public void SetSize(object control, int width, int height) => Sizes[control] = (width, height);
    public void AttachMainMouseDown(object control) { }
    public void AttachMainClick(object control) { }
    public void AttachMainDoubleClick(object control) { }
    public void AddSubMenu(object control) => AddedSubMenus.Add(control);
    public void DeleteSubMenu(object control) => DeletedSubMenus.Add(control);
    public StructureTreeNode AddRoot(string text, object control)
    {
        var item = new StructureTreeNode(text, control);
        _nodes[control] = item;
        return item;
    }
    public void SetTreeNode(object control, StructureTreeNode node) => _nodes[control] = node;
    public StructureTreeNode? GetTreeNode(object control) => _nodes.GetValueOrDefault(control);
    public void DeleteTreeNode(StructureTreeNode node)
    {
        DeletedNodes.Add(node);
        node.Parent?.RemoveChild(node);
    }
    public void SetTreePopupMenu(object? popupMenu) => TreePopupMenu = popupMenu;
    public void ClearInspector() { Inspector.Clear(); InspectorClearCount++; }
    public void DisposeControl(object control) => Disposed.Add(control);
    public object? GetOwner(object control) => _owners.GetValueOrDefault(control);
    public bool IsTabSheet(object control) => TabSheets.Contains(control);
    public object? GetTabPageControl(object tabSheet) => _pages.GetValueOrDefault(tabSheet);
    public void SetActivePage(object pageControl, object tabSheet) => ActivePages.Add((pageControl, tabSheet));
    public void InvokeClick(object control, int x, int y) => Clicked.Add(control);
    public void AddInspectorComponent(object control) => Inspector.Add(control);
    public void AddMagneticWindow(nint dialogHandle, nint mainHandle) { MagneticAddCount++; HasMagneticWindowProc = true; }
    public void InheritedWindowProc(StructureWindowMessage message) => MessageCalls.Add("inherited");
    public void InvokeMagneticWindowProc(nint handle, StructureWindowMessage message, out bool handled)
    {
        MessageCalls.Add("magnetic");
        handled = HandleMessage(message.Id);
    }
    public void SetOwner(object child, object owner) => _owners[child] = owner;
    public void SetTabPageControl(object tab, object page) => _pages[tab] = page;
}
