// Translation of MakeGameLogin/ports/uFrmLoginSkin/TFrmLoginSkin.pnlCtrlsSettingSelectionChange.pas.
namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Selection API of the TJvDesignSurface used by this event.</summary>
public interface ILoginSkinSettingSurface
{
    /// <summary>Mirrors TJvDesignSurface.GetSelected; null is treated as an empty array.</summary>
    IReadOnlyList<object?>? Selected { get; }

    /// <summary>Mirrors TJvDesignSurface.GetSelection(index).</summary>
    object? GetSelection(int index);
}

public interface ILoginSkinSettingDesignPanel
{
    ILoginSkinSettingSurface Surface { get; }
}

public interface ILoginSkinSettingInspectorCategory
{
    bool Expanded { set; }
    /// <summary>Sets the category's JvInspector SortKind to the named iskNone value.</summary>
    void SetSortKindNone();
    string DisplayName { set; }
}

public interface ILoginSkinSettingInspectorItem
{
    string DisplayName { set; }
}

/// <summary>
/// Explicit JvInspector adapter. The host translates CreateBitmapVariable to
/// TJvInspectorVarData.New(..., TypeInfo(TBitmap), bitmap-field-address).
/// </summary>
public interface ILoginSkinSettingInspector
{
    void Clear();
    object? Root { get; }
    ILoginSkinSettingInspectorCategory CreateCategory(object? parent, object? data);
    ILoginSkinSettingInspectorItem CreateProperty(ILoginSkinSettingInspectorCategory category, object control, string propertyName);
    ILoginSkinSettingInspectorItem CreateBitmapVariable(ILoginSkinSettingInspectorCategory category, string name, object? bitmap);
}

/// <summary>Identity fields compared by the original event, in source order.</summary>
public interface ILoginSkinSettingControlMap
{
    object? BackgroundImage { get; }
    object? ScreenModeLabel { get; }
    object? BitCountLabel { get; }
    object? MirPathLabel { get; }
    object? ScreenModeComboBox { get; }
    object? BitCountComboBox { get; }
    object? WindowModeCheckBox { get; }
    object? VSyncCheckBox { get; }
    object? HardwareCheckBox { get; }
    object? MirPathEdit { get; }
    object? BrowserButton { get; }
    object? SearchButton { get; }
    object? CompatibilityButton { get; }
    object? OkButton { get; }
    object? CancelButton { get; }
}

/// <summary>Access to the real TRzBmpButton.Bitmaps object; a bad cast must throw.</summary>
public interface ILoginSkinRzButtonBitmaps
{
    object? Up { get; }
    object? Hot { get; }
    object? Down { get; }
    object? Disabled { get; }
}

public interface ITFrmLoginSkinSettingSelectionHost
{
    ILoginSkinSettingInspector Inspector { get; }
    ILoginSkinSettingDesignPanel SettingPanel { get; }
    ILoginSkinSettingControlMap Controls { get; }

    /// <summary>
    /// Performs the source's `Ctrl as TRzBmpButton` cast and returns its Bitmaps.
    /// Implementations must throw InvalidCastException for non-TRzBmpButton controls.
    /// </summary>
    ILoginSkinRzButtonBitmaps GetRzBmpButtonBitmaps(object control);
}

/// <summary>
/// Rebuilds the settings inspector for the currently selected design control.
/// The order matches RefreshSettingSelection in uFrmLoginSkin/helpers.inc.
/// </summary>
public static class TFrmLoginSkin_pnlCtrlsSettingSelectionChange
{
    public static void Execute(ITFrmLoginSkinSettingSelectionHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        ILoginSkinSettingInspector inspector = host.Inspector;
        inspector.Clear();

        ILoginSkinSettingSurface surface = host.SettingPanel.Surface;
        IReadOnlyList<object?>? selected = surface.Selected;
        if (selected is null || selected.Count == 0)
            return;

        object? control = surface.GetSelection(0);
        if (control is null)
            return;

        ILoginSkinSettingInspectorCategory category = inspector.CreateCategory(inspector.Root, data: null);
        category.Expanded = true;
        category.SetSortKindNone();

        ILoginSkinSettingControlMap fields = host.Controls;
        if (ReferenceEquals(control, fields.BackgroundImage))
        {
            category.DisplayName = "背景图片";
            inspector.CreateProperty(category, control, "Picture").DisplayName = "图片";
            return;
        }

        inspector.CreateProperty(category, control, "Font").DisplayName = "字体";
        inspector.CreateProperty(category, control, "Left").DisplayName = "左";
        inspector.CreateProperty(category, control, "Top").DisplayName = "上";
        inspector.CreateProperty(category, control, "Width").DisplayName = "宽";
        inspector.CreateProperty(category, control, "Height").DisplayName = "高";
        inspector.CreateProperty(category, control, "Visible").DisplayName = "显示";

        if (ReferenceEquals(control, fields.ScreenModeLabel) ||
            ReferenceEquals(control, fields.BitCountLabel) ||
            ReferenceEquals(control, fields.MirPathLabel))
        {
            category.DisplayName = "标签";
        }
        else if (ReferenceEquals(control, fields.ScreenModeComboBox))
        {
            category.DisplayName = "分辨率";
        }
        else if (ReferenceEquals(control, fields.BitCountComboBox))
        {
            category.DisplayName = "色彩模式";
        }
        else if (ReferenceEquals(control, fields.WindowModeCheckBox))
        {
            category.DisplayName = "窗口模式选项";
        }
        else if (ReferenceEquals(control, fields.VSyncCheckBox))
        {
            category.DisplayName = "垂直同步选项";
        }
        else if (ReferenceEquals(control, fields.HardwareCheckBox))
        {
            category.DisplayName = "硬件加速选项";
        }

        // This is intentionally a separate if, so a matching button identity sets
        // the final category name after the label/combobox/checkbox identity chain.
        if (ReferenceEquals(control, fields.MirPathEdit) ||
            ReferenceEquals(control, fields.BrowserButton) ||
            ReferenceEquals(control, fields.SearchButton) ||
            ReferenceEquals(control, fields.CompatibilityButton) ||
            ReferenceEquals(control, fields.OkButton) ||
            ReferenceEquals(control, fields.CancelButton))
        {
            category.DisplayName = "按钮";
            ILoginSkinRzButtonBitmaps bitmaps = host.GetRzBmpButtonBitmaps(control);
            inspector.CreateBitmapVariable(category, "Up", bitmaps.Up).DisplayName = "默认按钮图片";
            inspector.CreateBitmapVariable(category, "Hot", bitmaps.Hot).DisplayName = "鼠标移动图片";
            inspector.CreateBitmapVariable(category, "Down", bitmaps.Down).DisplayName = "鼠标按下图片";
            inspector.CreateBitmapVariable(category, "Disabled", bitmaps.Disabled).DisplayName = "按钮禁用图片";
        }
    }
}
