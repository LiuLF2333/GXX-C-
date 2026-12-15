using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

VerifyEmptySelectionOnlyClears();
VerifyNilFirstSelectionOnlyClears();
VerifyBackgroundBranch();
VerifyMarqueeBranchAndEarlyReturn();
VerifyServerTreePropertiesAndFieldOffsets();
VerifyStatusColors();
VerifyProgressBarAndBitmapPointers();
VerifyCancelButtonOrderingAndPictures();
VerifyUnmatchedControlRetainsCommonPropertiesAndUnsetCategoryName();
Console.WriteLine("MakeGameLogin fragment 136 checks passed.");

static void VerifyEmptySelectionOnlyClears()
{
    var host = new FakeHost { SelectedObjects = Array.Empty<object?>() };
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    Check(host.Events.SequenceEqual(["inspector.clear", "surface.selected"]), "empty selection clears before reading selection and returns");
    Check(host.Inspector.Categories.Count == 0 && host.SelectionCalls == 0, "empty selection creates no category or Selection[0] access");
}

static void VerifyNilFirstSelectionOnlyClears()
{
    var host = new FakeHost { SelectedObjects = new object?[] { new object() }, FirstSelection = null };
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    Check(host.Events.SequenceEqual(["inspector.clear", "surface.selected", "surface.selection[0]"]), "nil Selection[0] exits before category creation");
    Check(host.Inspector.Categories.Count == 0, "nil selection creates no category");
}

static void VerifyBackgroundBranch()
{
    var host = HostFor(LoginSkinMainControl.ImageBackground);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName == "背景图片", "background category label");
    Check(category.Items.Select(i => (i.Kind, i.Name, i.DisplayName)).SequenceEqual([("property", "Picture", "图片")]),
        "background branch adds only Picture");
    Check(host.Events.SequenceEqual([
        "inspector.clear", "surface.selected", "surface.selection[0]", "inspector.category",
        "category.expanded", "category.sort", "display:背景图片", "property:Picture", "display:图片"]),
        "background branch preserves observable call order");
}

static void VerifyMarqueeBranchAndEarlyReturn()
{
    var host = HostFor(LoginSkinMainControl.Marquee);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName == "公告显示", "reachable marquee label");
    Check(category.Items.Select(i => (i.Name, i.DisplayName)).SequenceEqual([
        ("Left", "左"), ("Top", "上"), ("Width", "宽"), ("Height", "高"), ("Visible", "显示")]),
        "marquee skips Font and adds common geometry before the early return");
    Check(!category.Items.Any(i => i.Name == "公告栏"), "later legacy wbMain branch is unreachable");
}

static void VerifyServerTreePropertiesAndFieldOffsets()
{
    var host = HostFor(LoginSkinMainControl.ServerTree);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName == "服务器树形列表", "server tree category label");
    Check(category.Items.Select(i => (i.Kind, i.Name, i.DisplayName)).SequenceEqual([
        ("property", "Font", "字体"), ("property", "Left", "左"), ("property", "Top", "上"),
        ("property", "Width", "宽"), ("property", "Height", "高"), ("property", "Visible", "显示"),
        ("property", "DefaultNodeHeight", "行高"), ("property", "Color", "颜色"),
        ("variable", "背景透明", "背景透明"), ("variable", "显示树线", "显示树线"),
        ("variable", "整行选中", "整行选中"), ("variable", "选中边框色", "选中边框色"),
        ("variable", "选中区域色", "选中区域色")]), "server tree property and variable order");
    Check(host.SkinFieldOffsets.SequenceEqual([0x6C7, 0x6C8, 0x6C9, 0x6CE, 0x6D2]), "server tree skin fields are addressed at their exact offsets");
    Check(category.Items.Where(i => i.Kind == "variable").Select(i => i.ValueType).SequenceEqual([
        LoginSkinInspectorValueType.Boolean, LoginSkinInspectorValueType.Boolean, LoginSkinInspectorValueType.Boolean,
        LoginSkinInspectorValueType.Color, LoginSkinInspectorValueType.Color]), "server tree field types");
}

static void VerifyStatusColors()
{
    var host = HostFor(LoginSkinMainControl.StatusLabel);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName == "状态文字", "status label category");
    Check(category.Items.Select(i => (i.Name, i.DisplayName, i.ValueType)).SequenceEqual([
        ("Font", "字体", (LoginSkinInspectorValueType?)null), ("Left", "左", null), ("Top", "上", null),
        ("Width", "宽", null), ("Height", "高", null), ("Visible", "显示", null),
        ("成功颜色", "成功颜色", LoginSkinInspectorValueType.Color), ("失败颜色", "失败颜色", LoginSkinInspectorValueType.Color)]),
        "status fields follow common properties");
    Check(host.SkinFieldOffsets.SequenceEqual([0x67B, 0x67F]), "status colors use exact skin byte offsets");
}

static void VerifyProgressBarAndBitmapPointers()
{
    var host = HostFor(LoginSkinMainControl.CurrentProgress);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName == "进度", "progress category label");
    Check(host.RequireProgressBarCalls == 1, "progress cast follows category assignment");
    Check(category.Items.Select(i => (i.Kind, i.Name, i.DisplayName)).SequenceEqual([
        ("property", "Font", "字体"), ("property", "Left", "左"), ("property", "Top", "上"),
        ("property", "Width", "宽"), ("property", "Height", "高"), ("property", "Visible", "显示"),
        ("property", "ShowText", "显示进度文字"), ("property", "BackColor", "背景色"),
        ("property", "ForeColor", "前景色"), ("property", "Color", "边框色"),
        ("variable", "Border", "进度条背景"), ("variable", "Progress", "进度")]), "progress property order");
    Check(host.ProgressBitmapOffsets.SequenceEqual([4, 8]), "progress bitmap fields use offsets +4 and +8");
    Check(category.Items[^2].ValueType == LoginSkinInspectorValueType.Bitmap && category.Items[^1].ValueType == LoginSkinInspectorValueType.Bitmap,
        "both progress subobjects use bitmap RTTI");
}

static void VerifyCancelButtonOrderingAndPictures()
{
    var host = HostFor(LoginSkinMainControl.CancelButton);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName == "按钮", "button category label");
    Check(host.SkinFieldOffsets.SequenceEqual([4]), "cancel-only Boolean is bound to skin byte offset four");
    Check(host.RequirePictureButtonCalls == 1, "picture-button cast occurs after cancel-specific binding");
    Check(category.Items.Select(i => (i.Kind, i.Name, i.DisplayName)).SequenceEqual([
        ("property", "Font", "字体"), ("property", "Left", "左"), ("property", "Top", "上"),
        ("property", "Width", "宽"), ("property", "Height", "高"), ("property", "Visible", "显示"),
        ("variable", "显示在开始运行处", "显示在开始运行处"),
        ("variable", "Up", "默认按钮图片"), ("variable", "Hot", "鼠标移动图片"),
        ("variable", "Down", "鼠标按下图片"), ("variable", "Disabled", "按钮禁用图片")]), "cancel button entries retain source order");
    Check(host.PictureOffsets.SequenceEqual([4, 8, 12, 16]), "button picture offsets");
    Check(category.Items[^1].ValueType == LoginSkinInspectorValueType.Picture, "button subobjects use picture RTTI");
    int cancelBinding = host.Events.IndexOf("variable:显示在开始运行处");
    int cast = host.Events.IndexOf("cast.pictureButton");
    int firstPicture = host.Events.IndexOf("variable:Up");
    Check(cancelBinding >= 0 && cancelBinding < cast && cast < firstPicture,
        "cancel-specific skin pointer is registered before the class cast and image fields");
}

static void VerifyUnmatchedControlRetainsCommonPropertiesAndUnsetCategoryName()
{
    var host = HostFor(null);
    TFrmLoginSkin_pnlCtrlsMainSelectionChange.Execute(host);
    var category = OnlyCategory(host);
    Check(category.DisplayName is null, "unmatched control leaves category display name unset");
    Check(category.Items.Select(i => i.Name).SequenceEqual(["Font", "Left", "Top", "Width", "Height", "Visible"]),
        "unmatched non-marquee control receives only common properties");
}

static FakeHost HostFor(LoginSkinMainControl? role)
{
    object selected = new();
    var host = new FakeHost { SelectedObjects = new object?[] { selected }, FirstSelection = selected };
    if (role is not null) host.Controls[role.Value] = selected;
    return host;
}

static FakeCategory OnlyCategory(FakeHost host)
{
    Check(host.Inspector.Categories.Count == 1, "one category created");
    var category = host.Inspector.Categories[0];
    Check(category.Expanded && category.SortKind == TFrmLoginSkin_pnlCtrlsMainSelectionChange.InspectorSortKindNone,
        "category expanded then given iskNone");
    return category;
}

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeHost : ITFrmLoginSkinMainSelectionHost
{
    public FakeInspector Inspector { get; } = new();
    public List<string> Events { get; } = [];
    public Dictionary<LoginSkinMainControl, object?> Controls { get; } = [];
    public IReadOnlyList<object?> SelectedObjects { get; set; } = Array.Empty<object?>();
    public object? FirstSelection { get; set; }
    public List<int> SkinFieldOffsets { get; } = [];
    public List<int> ProgressBitmapOffsets { get; } = [];
    public List<int> PictureOffsets { get; } = [];
    public int RequireProgressBarCalls { get; private set; }
    public int RequirePictureButtonCalls { get; private set; }
    public int SelectionCalls { get; private set; }
    private readonly Dictionary<int, object> skinAddresses = [];

    public FakeHost() => Inspector.Events = Events;
    public ILoginSkinMainInspector InspectorAdapter => Inspector;
    ILoginSkinMainInspector ITFrmLoginSkinMainSelectionHost.Inspector => Inspector;

    public IReadOnlyList<object?> GetSelectedObjects() { Events.Add("surface.selected"); return SelectedObjects; }
    public object? GetSelection(int index) { Events.Add($"surface.selection[{index}]"); SelectionCalls++; if (index != 0) throw new ArgumentOutOfRangeException(nameof(index)); return FirstSelection; }
    public object? GetControl(LoginSkinMainControl control) => Controls.GetValueOrDefault(control);
    public object GetSkinDataFieldAddress(int byteOffset) { SkinFieldOffsets.Add(byteOffset); return Address(skinAddresses, byteOffset); }
    public object GetProgressBarBitmapFieldAddress(object progressBar, int byteOffset) { ProgressBitmapOffsets.Add(byteOffset); return (progressBar, byteOffset); }
    public object GetPictureButtonPictureFieldAddress(object pictureButton, int byteOffset) { PictureOffsets.Add(byteOffset); return (pictureButton, byteOffset); }
    public object RequireProgressBar(object control) { RequireProgressBarCalls++; Events.Add("cast.progress"); return control; }
    public object RequirePictureButton(object control) { RequirePictureButtonCalls++; Events.Add("cast.pictureButton"); return control; }

    private static object Address(Dictionary<int, object> addresses, int offset)
    {
        if (!addresses.TryGetValue(offset, out object? value)) addresses[offset] = value = new SkinAddress(offset);
        return value;
    }
}

sealed record SkinAddress(int Offset);

sealed class FakeCategory(object? parent, object? data)
{
    public object? Parent { get; } = parent;
    public object? Data { get; } = data;
    public bool Expanded { get; set; }
    public int SortKind { get; set; } = -1;
    public string? DisplayName { get; set; }
    public List<FakeInspectorItem> Items { get; } = [];
}

sealed record FakeInspectorItem(string Kind, string Name, string? DisplayName, LoginSkinInspectorValueType? ValueType, object? Target, object? Address);

sealed class FakeInspector : ILoginSkinMainInspector
{
    public List<FakeCategory> Categories { get; } = [];
    public List<string>? Events { get; set; }
    public object Root { get; } = new();
    public void Clear() { Events?.Add("inspector.clear"); Categories.Clear(); }
    public object CreateCategory(object? parent, object? data)
    {
        Events?.Add("inspector.category");
        var result = new FakeCategory(parent, data); Categories.Add(result); return result;
    }
    public void SetExpanded(object category, bool value) { Events?.Add("category.expanded"); ((FakeCategory)category).Expanded = value; }
    public void SetSortKind(object category, int sortKind) { Events?.Add("category.sort"); ((FakeCategory)category).SortKind = sortKind; }
    public void SetDisplayName(object item, string value)
    {
        Events?.Add("display:" + value);
        if (item is FakeCategory category) category.DisplayName = value;
        else
        {
            var targetCategory = Categories.Single(c => c.Items.Contains((FakeInspectorItem)item));
            int index = targetCategory.Items.IndexOf((FakeInspectorItem)item);
            targetCategory.Items[index] = ((FakeInspectorItem)item) with { DisplayName = value };
        }
    }
    public object AddProperty(object category, object instance, string propertyName)
    {
        Events?.Add("property:" + propertyName);
        var item = new FakeInspectorItem("property", propertyName, null, null, instance, null);
        ((FakeCategory)category).Items.Add(item); return item;
    }
    public object AddVariable(object category, string name, LoginSkinInspectorValueType valueType, object address)
    {
        Events?.Add("variable:" + name);
        var item = new FakeInspectorItem("variable", name, null, valueType, null, address);
        ((FakeCategory)category).Items.Add(item); return item;
    }
}
