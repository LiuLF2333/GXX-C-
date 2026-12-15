using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

SelectionMappingAndButtonInspectorOrder();
ServerTreeVariablesAndBackgroundShortcut();
EmptyAndInvalidSelectionsDoNotMutateSurface();
AnnouncementUsesTheEarlierCategoryBranch();
Console.WriteLine("MGL fragment 134 lstObjectsClick checks passed.");

static void SelectionMappingAndButtonInspectorOrder()
{
    var host = new Host();
    var unrelated = new object();
    var cancelButton = host.Register(LoginSkinComponent.CancelButton);
    host.Objects.Items = [unrelated, cancelButton];
    host.Objects.ItemIndex = 1;

    TFrmLoginSkinListObjectsClick.Execute(host);

    Check(host.Surface.SelectedCount == 1 && ReferenceEquals(host.Surface.GetSelection(0), cancelButton),
        "list row object becomes the only selected design control");
    Sequence(host.Events.Take(9), [
        "list.count", "list.object:1", "surface.clear", "surface.clear", "surface.add:CancelButton",
        "inspector.clear", "surface.selected-count", "surface.selection:0", "inspector.category"],
        "double clear, add, then inspector selection refresh order");
    Check(host.Inspector.Category is { Expanded: true, SortKind: InspectorSortKind.None, DisplayName: "按钮" },
        "button category defaults and display name");
    Sequence(host.Inspector.Actions, [
        "property:Font:字体", "property:Left:左", "property:Top:上", "property:Width:宽", "property:Height:高", "property:Visible:显示",
        "skin:显示在开始运行处:Boolean:4", "control:Up:Picture:4:默认按钮图片", "control:Hot:Picture:8:鼠标移动图片",
        "control:Down:Picture:12:鼠标按下图片", "control:Disabled:Picture:16:按钮禁用图片"
    ], "button inspector property and private storage order");
    Check(host.Inspector.PropertyInstances.All(x => ReferenceEquals(x, cancelButton)),
        "reflected properties bind to the mapped list object");
}

static void ServerTreeVariablesAndBackgroundShortcut()
{
    var treeHost = new Host();
    object tree = treeHost.Register(LoginSkinComponent.ServerTree);
    treeHost.Objects.Items = [tree];
    treeHost.Objects.ItemIndex = 0;
    TFrmLoginSkinListObjectsClick.Execute(treeHost);
    Sequence(treeHost.Inspector.Actions, [
        "property:Font:字体", "property:Left:左", "property:Top:上", "property:Width:宽", "property:Height:高", "property:Visible:显示",
        "property:DefaultNodeHeight:行高", "property:Color:颜色",
        "skin:背景透明:Boolean:1735", "skin:显示树线:Boolean:1736", "skin:整行选中:Boolean:1737",
        "skin:选中边框色:Color:1742", "skin:选中区域色:Color:1746"
    ], "server-tree inspector ordering and source offsets");
    Check(treeHost.Inspector.Category?.DisplayName == "服务器树形列表", "server tree display name");

    var backgroundHost = new Host();
    object background = backgroundHost.Register(LoginSkinComponent.BackgroundImage);
    backgroundHost.Objects.Items = [background];
    backgroundHost.Objects.ItemIndex = 0;
    TFrmLoginSkinListObjectsClick.Execute(backgroundHost);
    Check(backgroundHost.Inspector.Category?.DisplayName == "背景图片", "background inspector category");
    Sequence(backgroundHost.Inspector.Actions, ["property:Picture:图片"],
        "background exits before generic properties");
}

static void EmptyAndInvalidSelectionsDoNotMutateSurface()
{
    var emptyHost = new Host();
    TFrmLoginSkinListObjectsClick.Execute(emptyHost);
    Sequence(emptyHost.Events, ["list.count"], "empty list returns after only Count query");

    var noIndexHost = new Host();
    noIndexHost.Objects.Items = [new object()];
    noIndexHost.Objects.ItemIndex = -1;
    TFrmLoginSkinListObjectsClick.Execute(noIndexHost);
    Sequence(noIndexHost.Events, ["list.count"], "no selected row exits before reading an object or touching surface");

    var nilObjectHost = new Host();
    nilObjectHost.Objects.Items = [null];
    nilObjectHost.Objects.ItemIndex = 0;
    TFrmLoginSkinListObjectsClick.Execute(nilObjectHost);
    Sequence(nilObjectHost.Events, ["list.count", "list.object:0"], "nil associated object exits before touching surface");
}

static void AnnouncementUsesTheEarlierCategoryBranch()
{
    var host = new Host();
    object announcement = host.Register(LoginSkinComponent.MainAnnouncement);
    host.Objects.Items = [announcement];
    host.Objects.ItemIndex = 0;
    TFrmLoginSkinListObjectsClick.Execute(host);
    Check(host.Inspector.Category?.DisplayName == "公告显示", "earlier source branch wins");
    Sequence(host.Inspector.Actions, [
        "property:Left:左", "property:Top:上", "property:Width:宽", "property:Height:高", "property:Visible:显示"
    ], "announcement skips Font and returns before later unreachable branch");
}

static void Sequence(IEnumerable<string> actual, IEnumerable<string> expected, string message)
{
    if (!actual.SequenceEqual(expected))
        throw new InvalidOperationException(message + Environment.NewLine +
            "Expected: " + string.Join(" | ", expected) + Environment.NewLine +
            "Actual:   " + string.Join(" | ", actual));
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class Host : ILoginSkinObjectClickHost
{
    private readonly Dictionary<LoginSkinComponent, object> _components = [];
    public List<string> Events { get; } = [];
    public ObjectList Objects { get; }
    public Surface Surface { get; }
    public Inspector Inspector { get; }
    ILoginSkinObjectList ILoginSkinObjectClickHost.Objects => Objects;
    ILoginSkinObjectClickDesignSurface ILoginSkinObjectClickHost.Surface => Surface;
    ILoginSkinInspector ILoginSkinObjectClickHost.Inspector => Inspector;

    public Host()
    {
        Objects = new ObjectList(Events);
        Surface = new Surface(Events);
        Inspector = new Inspector(Events);
    }

    public object Register(LoginSkinComponent component)
    {
        bool isProgress = component is LoginSkinComponent.CurrentProgress or LoginSkinComponent.TotalProgress;
        bool isButton = component is LoginSkinComponent.MinimizeButton or LoginSkinComponent.CloseButton or
            LoginSkinComponent.RunButton or LoginSkinComponent.SettingButton or LoginSkinComponent.HomePageButton or
            LoginSkinComponent.AddServerButton or LoginSkinComponent.NewAccountButton or LoginSkinComponent.ChangePasswordButton or
            LoginSkinComponent.GetBackPasswordButton or LoginSkinComponent.CancelButton or LoginSkinComponent.GameExitButton or
            LoginSkinComponent.CustomerServiceButton;
        var value = new TestObject(component.ToString(), isProgress, isButton);
        _components.Add(component, value);
        return value;
    }

    public object? GetComponent(LoginSkinComponent component) => _components.GetValueOrDefault(component);
    public bool IsProgressBar(object control) => control is TestObject { IsProgress: true };
    public bool IsPictureButton(object control) => control is TestObject { IsButton: true };
}

sealed record TestObject(string Name, bool IsProgress = false, bool IsButton = false);

sealed class ObjectList(List<string> events) : ILoginSkinObjectList
{
    public object?[] Items { get; set; } = [];
    public int Count { get { events.Add("list.count"); return Items.Length; } }
    public int ItemIndex { get; set; } = -1;
    public object? GetObject(int index) { events.Add("list.object:" + index); return Items[index]; }
}

sealed class Surface(List<string> events) : ILoginSkinObjectClickDesignSurface
{
    private readonly List<object> _selected = [];
    public int SelectedCount { get { events.Add("surface.selected-count"); return _selected.Count; } }
    public object? GetSelection(int index) { events.Add("surface.selection:" + index); return _selected[index]; }
    public void ClearSelection() { events.Add("surface.clear"); _selected.Clear(); }
    public void Select(object control)
    {
        ClearSelection();
        events.Add("surface.add:" + (control as TestObject)?.Name);
        _selected.Add(control);
    }
}

sealed class Inspector(List<string> events) : ILoginSkinInspector
{
    public List<string> Actions { get; } = [];
    public List<object> PropertyInstances { get; } = [];
    public Category? Category { get; private set; }
    public void Clear() { events.Add("inspector.clear"); Actions.Clear(); PropertyInstances.Clear(); Category = null; }
    public ILoginSkinInspectorCategory CreateCategory()
    {
        events.Add("inspector.category");
        Category = new Category();
        return Category;
    }
    public void AddProperty(ILoginSkinInspectorCategory category, object instance, string propertyName, string displayName)
    {
        PropertyInstances.Add(instance);
        Actions.Add($"property:{propertyName}:{displayName}");
    }
    public void AddSkinVariable(ILoginSkinInspectorCategory category, string variableName, InspectorValueType valueType,
        int skinDataByteOffset, string? displayName = null) =>
        Actions.Add($"skin:{variableName}:{valueType}:{skinDataByteOffset}");
    public void AddControlStorageVariable(ILoginSkinInspectorCategory category, string variableName, InspectorValueType valueType,
        LoginSkinComponent component, int componentByteOffset, string displayName) =>
        Actions.Add($"control:{variableName}:{valueType}:{componentByteOffset}:{displayName}");
}

sealed class Category : ILoginSkinInspectorCategory
{
    public bool Expanded { get; set; }
    public InspectorSortKind SortKind { get; set; }
    public string DisplayName { get; set; } = string.Empty;
}
