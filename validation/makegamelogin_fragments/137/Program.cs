using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void CheckThat(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckOps(FakeHost host, params string[] expected) =>
    CheckEx.That(host.Events.SequenceEqual(expected), "expected events [" + string.Join(", ", expected) + "] but got [" + string.Join(", ", host.Events) + "]");

var fields = new FakeFields();
var host = new FakeHost(fields);

// Clear is the first and only effect if there is no selected object.
host.Surface.Selected = Array.Empty<object?>();
TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
CheckOps(host, "Inspector.Clear", "Surface.Selected");
CheckThat(host.Inspector.Categories.Count == 0, "empty selection creates no category");

// A selected array may still return a nil selection at index zero; the inspector remains cleared.
host.ResetEvents();
host.Surface.Selected = new object?[] { null };
host.Surface.SelectionZero = null;
TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
CheckOps(host, "Inspector.Clear", "Surface.Selected", "Surface.GetSelection(0)");
CheckThat(host.Inspector.Categories.Count == 0, "nil selected control creates no category");

// Background image has a special early-return path with only one property.
host.ResetEvents();
host.Surface.Selected = new object?[] { fields.BackgroundImage };
host.Surface.SelectionZero = fields.BackgroundImage;
TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
CheckThat(host.Inspector.Categories.Count == 1, "background creates one category");
var background = host.Inspector.Categories[0];
CheckThat(background.DisplayName == "背景图片" && background.Expanded && background.SortKindNone, "background category settings");
CheckThat(background.Items.Count == 1 && background.Items[0] == "Property:Picture:图片", "background exposes Picture only");
CheckOps(host, "Inspector.Clear", "Surface.Selected", "Surface.GetSelection(0)", "Inspector.CreateCategory", "Category.Expanded=True",
    "Category.SortKind=iskNone", "Category.DisplayName=背景图片", "Inspector.Property=Picture", "Property.DisplayName=图片");

// Exact field identity selects the category label; a different object with a similar name is unmatched.
host.ResetEvents();
host.Surface.Selected = new object?[] { fields.ScreenModeComboBox };
host.Surface.SelectionZero = fields.ScreenModeComboBox;
TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
var combo = host.Inspector.Categories.Single();
CheckThat(combo.DisplayName == "分辨率", "screen mode combo category");
CheckThat(combo.Items.SequenceEqual(new[] { "Property:Font:字体", "Property:Left:左", "Property:Top:上", "Property:Width:宽", "Property:Height:高", "Property:Visible:显示" }),
    "common inspector properties and display labels preserve order");
CheckOps(host, "Inspector.Clear", "Surface.Selected", "Surface.GetSelection(0)", "Inspector.CreateCategory", "Category.Expanded=True",
    "Category.SortKind=iskNone", "Inspector.Property=Font", "Property.DisplayName=字体", "Inspector.Property=Left", "Property.DisplayName=左",
    "Inspector.Property=Top", "Property.DisplayName=上", "Inspector.Property=Width", "Property.DisplayName=宽", "Inspector.Property=Height",
    "Property.DisplayName=高", "Inspector.Property=Visible", "Property.DisplayName=显示", "Category.DisplayName=分辨率");

foreach ((object control, string expectedName) in new (object, string)[]
{
    (fields.BitCountLabel, "标签"), (fields.MirPathLabel, "标签"),
    (fields.BitCountComboBox, "色彩模式"),
    (fields.WindowModeCheckBox, "窗口模式选项"), (fields.VSyncCheckBox, "垂直同步选项"),
    (fields.HardwareCheckBox, "硬件加速选项")
})
{
    host.ResetEvents();
    host.Surface.Selected = new object?[] { control };
    host.Surface.SelectionZero = control;
    TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
    CheckThat(host.Inspector.Categories.Single().DisplayName == expectedName,
        $"control identity {control.GetHashCode()} maps to category {expectedName}");
}

host.ResetEvents();
var unmatched = new object();
host.Surface.Selected = new object?[] { unmatched };
host.Surface.SelectionZero = unmatched;
TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
CheckThat(host.Inspector.Categories.Single().DisplayName == "", "unmatched object retains default empty category name");
CheckThat(host.Inspector.Categories.Single().Items.Count == 6, "unmatched object still receives common properties");

// The button branch is a separate if after common properties and adds Up, Hot, Down, Disabled in order.
host.ResetEvents();
host.Surface.Selected = new object?[] { fields.BrowserButton };
host.Surface.SelectionZero = fields.BrowserButton;
TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
var button = host.Inspector.Categories.Single();
CheckThat(button.DisplayName == "按钮", "button category overrides earlier category");
CheckThat(button.Items.Take(6).SequenceEqual(new[] { "Property:Font:字体", "Property:Left:左", "Property:Top:上", "Property:Width:宽", "Property:Height:高", "Property:Visible:显示" }),
    "button still has common properties first");
CheckThat(button.Items.Skip(6).SequenceEqual(new[] { "Bitmap:Up:默认按钮图片", "Bitmap:Hot:鼠标移动图片", "Bitmap:Down:鼠标按下图片", "Bitmap:Disabled:按钮禁用图片" }),
    "button bitmap variable order and captions");
CheckOps(host, "Inspector.Clear", "Surface.Selected", "Surface.GetSelection(0)", "Inspector.CreateCategory", "Category.Expanded=True",
    "Category.SortKind=iskNone", "Inspector.Property=Font", "Property.DisplayName=字体", "Inspector.Property=Left", "Property.DisplayName=左",
    "Inspector.Property=Top", "Property.DisplayName=上", "Inspector.Property=Width", "Property.DisplayName=宽", "Inspector.Property=Height",
    "Property.DisplayName=高", "Inspector.Property=Visible", "Property.DisplayName=显示", "Category.DisplayName=按钮", "Cast.TRzBmpButton",
    "Inspector.Bitmap=Up", "Bitmap.DisplayName=默认按钮图片", "Inspector.Bitmap=Hot", "Bitmap.DisplayName=鼠标移动图片",
    "Inspector.Bitmap=Down", "Bitmap.DisplayName=鼠标按下图片", "Inspector.Bitmap=Disabled", "Bitmap.DisplayName=按钮禁用图片");

foreach (object control in new[] { fields.SearchButton, fields.CompatibilityButton, fields.OkButton, fields.CancelButton })
{
    host.ResetEvents();
    host.Surface.Selected = new object?[] { control };
    host.Surface.SelectionZero = control;
    TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host);
    CheckThat(host.Inspector.Categories.Single().DisplayName == "按钮" && host.Inspector.Categories.Single().Items.Count == 10,
        "each source button identity adds four bitmap inspector entries");
}

// The original also sends MirPathEdit through `as TRzBmpButton`; preserve the cast failure and partial side effects.
host.ResetEvents();
host.Surface.Selected = new object?[] { fields.MirPathEdit };
host.Surface.SelectionZero = fields.MirPathEdit;
host.ThrowOnButtonCast = true;
bool castThrew = false;
try { TFrmLoginSkin_pnlCtrlsSettingSelectionChange.Execute(host); }
catch (InvalidCastException) { castThrew = true; }
CheckThat(castThrew, "MirPathEdit follows the original unconditional TRzBmpButton cast");
CheckThat(host.Inspector.Categories.Single().DisplayName == "按钮", "button category assignment occurs before cast");
CheckThat(host.Inspector.Categories.Single().Items.Count == 6, "cast failure leaves common properties already created");
CheckThat(host.Events[^2] == "Category.DisplayName=按钮" && host.Events[^1] == "Cast.TRzBmpButton", "failure order is preserved");

Console.WriteLine("TFrmLoginSkin.pnlCtrlsSettingSelectionChange behavior checks passed.");

sealed class FakeHost : ITFrmLoginSkinSettingSelectionHost
{
    public FakeHost(FakeFields fields)
    {
        Controls = fields;
        Inspector = new FakeInspector(Events);
        Surface = new FakeSurface(Events);
    }
    public List<string> Events { get; } = new();
    public FakeInspector Inspector { get; }
    public FakeSurface Surface { get; }
    public FakeFields Controls { get; }
    public ILoginSkinSettingInspector IInspector => Inspector;
    public ILoginSkinSettingDesignPanel ISettingPanel => new FakePanel(Surface);
    public bool ThrowOnButtonCast { get; set; }
    ILoginSkinSettingInspector ITFrmLoginSkinSettingSelectionHost.Inspector => Inspector;
    ILoginSkinSettingDesignPanel ITFrmLoginSkinSettingSelectionHost.SettingPanel => new FakePanel(Surface);
    ILoginSkinSettingControlMap ITFrmLoginSkinSettingSelectionHost.Controls => Controls;
    public ILoginSkinRzButtonBitmaps GetRzBmpButtonBitmaps(object control)
    {
        Events.Add("Cast.TRzBmpButton");
        if (ThrowOnButtonCast) throw new InvalidCastException("source `as TRzBmpButton` failed");
        return new FakeBitmaps();
    }
    public void ResetEvents() { Events.Clear(); Inspector.Categories.Clear(); ThrowOnButtonCast = false; }
}

sealed class FakePanel(ILoginSkinSettingSurface surface) : ILoginSkinSettingDesignPanel
{
    public ILoginSkinSettingSurface Surface { get; } = surface;
}

sealed class FakeSurface(List<string> events) : ILoginSkinSettingSurface
{
    public IReadOnlyList<object?>? Selected { get; set; } = Array.Empty<object?>();
    public object? SelectionZero { get; set; }
    public IReadOnlyList<object?>? SelectedValue { get { events.Add("Surface.Selected"); return Selected; } }
    IReadOnlyList<object?>? ILoginSkinSettingSurface.Selected => SelectedValue;
    public object? GetSelection(int index)
    {
        events.Add($"Surface.GetSelection({index})");
        return SelectionZero;
    }
}

sealed class FakeInspector(List<string> events) : ILoginSkinSettingInspector
{
    public List<FakeCategory> Categories { get; } = new();
    public object? Root { get; } = new();
    public void Clear() { events.Add("Inspector.Clear"); Categories.Clear(); }
    public ILoginSkinSettingInspectorCategory CreateCategory(object? parent, object? data)
    {
        CheckEx.That(ReferenceEquals(parent, Root) && data is null, "category receives Root and nil data");
        events.Add("Inspector.CreateCategory");
        var category = new FakeCategory(events);
        Categories.Add(category);
        return category;
    }
    public ILoginSkinSettingInspectorItem CreateProperty(ILoginSkinSettingInspectorCategory category, object control, string propertyName)
    {
        events.Add("Inspector.Property=" + propertyName);
        return new FakeItem(events, "Property:" + propertyName + ":", ((FakeCategory)category).Items.Add);
    }
    public ILoginSkinSettingInspectorItem CreateBitmapVariable(ILoginSkinSettingInspectorCategory category, string name, object? bitmap)
    {
        events.Add("Inspector.Bitmap=" + name);
        return new FakeItem(events, "Bitmap:" + name + ":", ((FakeCategory)category).Items.Add);
    }
}

sealed class FakeCategory(List<string> events) : ILoginSkinSettingInspectorCategory
{
    private string _display = string.Empty;
    public string DisplayName { get => _display; set { _display = value; events.Add("Category.DisplayName=" + value); } }
    public bool Expanded { get; private set; }
    public bool SortKindNone { get; private set; }
    public List<string> Items { get; } = new();
    bool ILoginSkinSettingInspectorCategory.Expanded { set { Expanded = value; events.Add("Category.Expanded=" + value); } }
    void ILoginSkinSettingInspectorCategory.SetSortKindNone() { SortKindNone = true; events.Add("Category.SortKind=iskNone"); }
    string ILoginSkinSettingInspectorCategory.DisplayName { set { DisplayName = value; } }
}

sealed class FakeItem : ILoginSkinSettingInspectorItem
{
    private readonly List<string> _events;
    private readonly string _prefix;
    private readonly Action<string> _addItem;
    public FakeItem(List<string> events, string prefix, Action<string> addItem) { _events = events; _prefix = prefix; _addItem = addItem; }
    public string DisplayName { set { _addItem(_prefix + value); _events.Add(_prefix.StartsWith("Bitmap:", StringComparison.Ordinal) ? "Bitmap.DisplayName=" + value : "Property.DisplayName=" + value); } }
}

sealed class FakeFields : ILoginSkinSettingControlMap
{
    public object BackgroundImage { get; } = new();
    public object ScreenModeLabel { get; } = new();
    public object BitCountLabel { get; } = new();
    public object MirPathLabel { get; } = new();
    public object ScreenModeComboBox { get; } = new();
    public object BitCountComboBox { get; } = new();
    public object WindowModeCheckBox { get; } = new();
    public object VSyncCheckBox { get; } = new();
    public object HardwareCheckBox { get; } = new();
    public object MirPathEdit { get; } = new();
    public object BrowserButton { get; } = new();
    public object SearchButton { get; } = new();
    public object CompatibilityButton { get; } = new();
    public object OkButton { get; } = new();
    public object CancelButton { get; } = new();
}

sealed class FakeBitmaps : ILoginSkinRzButtonBitmaps
{
    public object Up { get; } = new();
    public object Hot { get; } = new();
    public object Down { get; } = new();
    public object Disabled { get; } = new();
}

static class CheckEx
{
    public static void That(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }
}
