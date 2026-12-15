using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new FakeHost();
TFrmJSYDesign_FormCreate.Execute(host);

Check(host.Calls.SequenceEqual(new[]
{
    "designSurface.get",
    "messengerClass.get",
    "surface.messenger.set",
    "surface.active.set",
    "surface.selector.get",
    "selector.handleWidth.set",
    "objectTree.get",
    "tree.nodeDataSize.set",
    "tree.addChild",
    "tree.getNodeData",
    "helper.addObjects",
    "tree.setExpanded"
}), "The event operations execute in the recovered machine-code order.");

Check(ReferenceEquals(host.Surface.MessengerClass, host.MessengerType), "Assigns the exact hook messenger class reference.");
Check(host.Surface.Active, "Activates the design surface.");
Check(host.Selector.HandleWidth == 4, "Sets selector handle width to four.");
Check(host.Tree.NodeDataSize == 8, "Sets the virtual tree node data size before adding its root.");
Check(host.Tree.ParentArguments.SequenceEqual(new object?[] { null }), "Adds the root node with nil parent.");
Check(host.Tree.ExpandedNodes.SequenceEqual(new[] { host.Node }), "Expands the root only after the recursive helper returns.");
Check(host.Tree.Entry.Name == "及时雨界面" && ReferenceEquals(host.Tree.Entry.Control, host.Panel),
    "Initializes the root node data with the exact Chinese caption and PaintPanel reference.");
Check(ReferenceEquals(host.HelperForm, host.Form) && ReferenceEquals(host.HelperControl, host.Panel) &&
      ReferenceEquals(host.HelperParent, host.Node), "Passes Self, PaintPanel and the root node to AddObjectsToTree.");

var failure = new FakeHost { FailureAt = "helper.addObjects" };
Throws<InvalidOperationException>(() => TFrmJSYDesign_FormCreate.Execute(failure), "Helper failures propagate.");
Check(failure.Calls[^1] == "helper.addObjects" && !failure.Tree.ExpandedNodes.Contains(failure.Node),
    "An AddObjectsToTree exception prevents the subsequent expansion and is not swallowed.");

var addFailure = new FakeHost { FailureAt = "tree.addChild" };
Throws<InvalidOperationException>(() => TFrmJSYDesign_FormCreate.Execute(addFailure), "Tree allocation failures propagate.");
Check(addFailure.Calls[^1] == "tree.addChild" && !addFailure.Calls.Contains("tree.getNodeData"),
    "An AddChild failure stops later node initialization.");

var expandFailure = new FakeHost { FailureAt = "tree.setExpanded" };
Throws<InvalidOperationException>(() => TFrmJSYDesign_FormCreate.Execute(expandFailure), "Expansion failures propagate.");
Check(expandFailure.Tree.Entry.Name == "及时雨界面" && expandFailure.HelperParent == expandFailure.Node,
    "Expansion occurs after node initialization and helper population.");

var nullHostFailure = new FakeHost();
Throws<ArgumentNullException>(() => TFrmJSYDesign_FormCreate.Execute(null!), "Null host is rejected before host access.");
Check(nullHostFailure.Calls.Count == 0, "No side effects occur before the host null check.");

Console.WriteLine("Fragment 114 JSY FormCreate behavior checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Throws<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

static class CheckUtil
{
    public static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

sealed class FakeHost : ITFrmJSYDesignFormCreateHost
{
    public readonly object Form = new();
    public readonly object Panel = new();
    public readonly object Node = new();
    public readonly Type MessengerType = typeof(FakeMessenger);
    public readonly FakeSelector Selector;
    public readonly FakeSurface Surface;
    public readonly FakeTree Tree;
    public readonly List<string> Calls = new();
    public string? FailureAt { get; init; }
    public object? HelperForm { get; private set; }
    public object? HelperControl { get; private set; }
    public object? HelperParent { get; private set; }

    public FakeHost()
    {
        Selector = new FakeSelector(this);
        Surface = new FakeSurface(this, Selector);
        Tree = new FakeTree(this, Node);
    }

    public object FormInstance => Form;
    public object PaintPanel => Panel;
    public Type WinControlHookMessengerClass { get { Calls.Add("messengerClass.get"); return MessengerType; } }
    public IJSYDesignSurfaceFormCreate DesignSurface { get { Calls.Add("designSurface.get"); return Surface; } }
    public IJSYObjectTreeFormCreate ObjectTree { get { Calls.Add("objectTree.get"); return Tree; } }

    public void AddObjectsToTree(object formInstance, object control, object parentNode)
    {
        Calls.Add("helper.addObjects");
        HelperForm = formInstance;
        HelperControl = control;
        HelperParent = parentNode;
        FailIf("helper.addObjects");
    }

    public void FailIf(string call)
    {
        if (FailureAt == call) throw new InvalidOperationException("synthetic " + call + " failure");
    }

    private sealed class FakeMessenger { }

    public sealed class FakeSelector : IJSYDesignSelectorFormCreate
    {
        private readonly FakeHost _owner;
        private int _handleWidth;
        public FakeSelector(FakeHost owner) => _owner = owner;
        public int HandleWidth => _handleWidth;
        int IJSYDesignSelectorFormCreate.HandleWidth
        {
            get => _handleWidth;
            set { _owner.Calls.Add("selector.handleWidth.set"); _handleWidth = value; _owner.FailIf("selector.handleWidth.set"); }
        }
    }

    public sealed class FakeSurface : IJSYDesignSurfaceFormCreate
    {
        private readonly FakeHost _owner;
        private Type? _messenger;
        private bool _active;
        public FakeSurface(FakeHost owner, FakeSelector selector)
        {
            _owner = owner;
            InternalSelector = selector;
        }
        public FakeSelector InternalSelector { get; }
        public Type MessengerClass
        {
            get => _messenger ?? throw new InvalidOperationException("Messenger class not assigned.");
            set { _owner.Calls.Add("surface.messenger.set"); _messenger = value; _owner.FailIf("surface.messenger.set"); }
        }
        public bool Active
        {
            get => _active;
            set { _owner.Calls.Add("surface.active.set"); _active = value; _owner.FailIf("surface.active.set"); }
        }
        public IJSYDesignSelectorFormCreate Selector { get { _owner.Calls.Add("surface.selector.get"); return InternalSelector; } }
    }

    public sealed class FakeTree : IJSYObjectTreeFormCreate
    {
        private readonly FakeHost _owner;
        private readonly object _node;
        private int _nodeDataSize;
        public JSYObjectEntryFormCreate Entry { get; } = new();
        public List<object?> ParentArguments { get; } = new();
        public List<object> ExpandedNodes { get; } = new();
        public FakeTree(FakeHost owner, object node) { _owner = owner; _node = node; }
        public int NodeDataSize
        {
            get => _nodeDataSize;
            set { _owner.Calls.Add("tree.nodeDataSize.set"); _nodeDataSize = value; _owner.FailIf("tree.nodeDataSize.set"); }
        }
        public object AddChild(object? parent)
        {
            _owner.Calls.Add("tree.addChild");
            ParentArguments.Add(parent);
            _owner.FailIf("tree.addChild");
            return _node;
        }
        public JSYObjectEntryFormCreate GetNodeData(object node)
        {
            _owner.Calls.Add("tree.getNodeData");
            CheckUtil.Check(ReferenceEquals(node, _node), "GetNodeData receives the newly allocated root node.");
            return Entry;
        }
        public void SetExpanded(object node, bool expanded)
        {
            _owner.Calls.Add("tree.setExpanded");
            _owner.FailIf("tree.setExpanded");
            CheckUtil.Check(expanded, "The root is expanded to true.");
            ExpandedNodes.Add(node);
        }
    }
}
