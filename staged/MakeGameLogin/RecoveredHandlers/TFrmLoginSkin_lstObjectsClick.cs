using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

public enum LoginSkinComponent
{
    BackgroundImage,
    MainAnnouncement,
    ServerTree,
    ServerCombo,
    ScreenModeCombo,
    WindowModeCheckBox,
    StatusTitle,
    ProgressTitle,
    ProgressAllTitle,
    StatusLabel,
    CurrentProgress,
    TotalProgress,
    MinimizeButton,
    CloseButton,
    RunButton,
    SettingButton,
    HomePageButton,
    AddServerButton,
    NewAccountButton,
    ChangePasswordButton,
    GetBackPasswordButton,
    CancelButton,
    GameExitButton,
    CustomerServiceButton
}

public enum InspectorValueType
{
    Boolean,
    Color,
    Bitmap,
    Picture
}

public enum InspectorSortKind
{
    None = 0
}

public interface ILoginSkinObjectList
{
    int Count { get; }
    int ItemIndex { get; }
    object? GetObject(int index);
}

public interface ILoginSkinObjectClickDesignSurface
{
    int SelectedCount { get; }
    object? GetSelection(int index);
    void ClearSelection();

    /// <summary>
    /// Mirrors TJvDesignSurface.Select exactly: it clears selection, then adds the non-null
    /// control to the selector. LoadSelectedObject has already explicitly cleared once.
    /// </summary>
    void Select(object control);
}

public interface ILoginSkinInspectorCategory
{
    bool Expanded { get; set; }
    InspectorSortKind SortKind { get; set; }
    string DisplayName { get; set; }
}

public interface ILoginSkinInspector
{
    void Clear();
    ILoginSkinInspectorCategory CreateCategory();
    void AddProperty(ILoginSkinInspectorCategory category, object instance,
        string propertyName, string displayName);
    void AddSkinVariable(ILoginSkinInspectorCategory category, string variableName,
        InspectorValueType valueType, int skinDataByteOffset, string? displayName = null);
    void AddControlStorageVariable(ILoginSkinInspectorCategory category, string variableName,
        InspectorValueType valueType, LoginSkinComponent component, int componentByteOffset,
        string displayName);
}

/// <summary>
/// Host boundary for TFrmLoginSkin.lstObjectsClick and its direct refresh chain. Components
/// must return the exact instances placed in lstObjects.Items.Objects; the skin inspector
/// adapter binds property reflection and the source's private-field addresses.
/// </summary>
public interface ILoginSkinObjectClickHost
{
    ILoginSkinObjectList Objects { get; }
    ILoginSkinObjectClickDesignSurface Surface { get; }
    ILoginSkinInspector Inspector { get; }
    object? GetComponent(LoginSkinComponent component);
    bool IsProgressBar(object control);
    bool IsPictureButton(object control);
}

/// <summary>
/// Managed behavior port of MakeGameLogin/ports/uFrmLoginSkin/TFrmLoginSkin.lstObjectsClick.pas.
/// It includes the exactly identified LoadSelectedObject and selection-change calls made by
/// this handler, preserving the selection and inspector item construction sequence.
/// </summary>
public static class TFrmLoginSkinListObjectsClick
{
    public static void Execute(ILoginSkinObjectClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The click method's sole guard is Count > 0. The helper then reads ItemIndex,
        // exits on -1, reads the associated object, and exits when that object is nil.
        if (host.Objects.Count <= 0) return;
        int index = host.Objects.ItemIndex;
        if (index < 0) return;
        object? selectedObject = host.Objects.GetObject(index);
        if (selectedObject is null) return;

        // LoadSelectedObject: explicit clear, followed by TJvDesignSurface.Select (which
        // clears again and then calls selector AddToSelection), then the form callback.
        host.Surface.ClearSelection();
        host.Surface.Select(selectedObject);
        RefreshInspectorFromSelection(host);
    }

    private static void RefreshInspectorFromSelection(ILoginSkinObjectClickHost host)
    {
        // This is the exact work of pnlCtrlsMainSelectionChange called by the click handler.
        host.Inspector.Clear();
        if (host.Surface.SelectedCount == 0) return;
        object? control = host.Surface.GetSelection(0);
        if (control is null) return;

        ILoginSkinInspectorCategory category = host.Inspector.CreateCategory();
        category.Expanded = true;
        category.SortKind = InspectorSortKind.None;

        if (Is(host, control, LoginSkinComponent.BackgroundImage))
        {
            category.DisplayName = "背景图片";
            host.Inspector.AddProperty(category, control, "Picture", "图片");
            return;
        }

        bool isAnnouncement = Is(host, control, LoginSkinComponent.MainAnnouncement);
        if (!isAnnouncement)
            host.Inspector.AddProperty(category, control, "Font", "字体");
        host.Inspector.AddProperty(category, control, "Left", "左");
        host.Inspector.AddProperty(category, control, "Top", "上");
        host.Inspector.AddProperty(category, control, "Width", "宽");
        host.Inspector.AddProperty(category, control, "Height", "高");
        host.Inspector.AddProperty(category, control, "Visible", "显示");

        if (isAnnouncement)
        {
            category.DisplayName = "公告显示";
            return;
        }
        if (Is(host, control, LoginSkinComponent.ServerTree))
        {
            category.DisplayName = "服务器树形列表";
            host.Inspector.AddProperty(category, control, "DefaultNodeHeight", "行高");
            host.Inspector.AddProperty(category, control, "Color", "颜色");
            host.Inspector.AddSkinVariable(category, "背景透明", InspectorValueType.Boolean, 0x6C7);
            host.Inspector.AddSkinVariable(category, "显示树线", InspectorValueType.Boolean, 0x6C8);
            host.Inspector.AddSkinVariable(category, "整行选中", InspectorValueType.Boolean, 0x6C9);
            host.Inspector.AddSkinVariable(category, "选中边框色", InspectorValueType.Color, 0x6CE);
            host.Inspector.AddSkinVariable(category, "选中区域色", InspectorValueType.Color, 0x6D2);
            return;
        }
        if (Is(host, control, LoginSkinComponent.ServerCombo))
        {
            category.DisplayName = "服务器下拉列表";
            return;
        }
        if (Is(host, control, LoginSkinComponent.ScreenModeCombo))
        {
            category.DisplayName = "分辨率";
            return;
        }
        if (Is(host, control, LoginSkinComponent.WindowModeCheckBox))
        {
            category.DisplayName = "窗口模式选项";
            return;
        }
        if (Is(host, control, LoginSkinComponent.StatusTitle) ||
            Is(host, control, LoginSkinComponent.ProgressTitle) ||
            Is(host, control, LoginSkinComponent.ProgressAllTitle))
        {
            category.DisplayName = "标签";
            return;
        }
        if (Is(host, control, LoginSkinComponent.StatusLabel))
        {
            category.DisplayName = "状态文字";
            host.Inspector.AddSkinVariable(category, "成功颜色", InspectorValueType.Color, 0x67B);
            host.Inspector.AddSkinVariable(category, "失败颜色", InspectorValueType.Color, 0x67F);
            return;
        }
        if (Is(host, control, LoginSkinComponent.CurrentProgress) ||
            Is(host, control, LoginSkinComponent.TotalProgress))
        {
            if (!host.IsProgressBar(control))
                throw new InvalidCastException("The selected progress control is not TBmpProgressBar.");
            category.DisplayName = "进度";
            host.Inspector.AddProperty(category, control, "ShowText", "显示进度文字");
            host.Inspector.AddProperty(category, control, "BackColor", "背景色");
            host.Inspector.AddProperty(category, control, "ForeColor", "前景色");
            host.Inspector.AddProperty(category, control, "Color", "边框色");
            host.Inspector.AddControlStorageVariable(category, "Border", InspectorValueType.Bitmap,
                Is(host, control, LoginSkinComponent.CurrentProgress) ? LoginSkinComponent.CurrentProgress : LoginSkinComponent.TotalProgress,
                4, "进度条背景");
            host.Inspector.AddControlStorageVariable(category, "Progress", InspectorValueType.Bitmap,
                Is(host, control, LoginSkinComponent.CurrentProgress) ? LoginSkinComponent.CurrentProgress : LoginSkinComponent.TotalProgress,
                8, "进度");
            return;
        }
        if (isAnnouncement)
        {
            // Kept to mirror the source's later unreachable announcement test. The earlier
            // branch returned above, so this code is intentionally unreachable.
            category.DisplayName = "公告栏";
            return;
        }

        if (IsButton(host, control))
        {
            category.DisplayName = "按钮";
            if (Is(host, control, LoginSkinComponent.CancelButton))
                host.Inspector.AddSkinVariable(category, "显示在开始运行处", InspectorValueType.Boolean, 4);
            if (!host.IsPictureButton(control))
                throw new InvalidCastException("The selected button is not TPictureButton.");
            LoginSkinComponent button = FindButton(host, control);
            host.Inspector.AddControlStorageVariable(category, "Up", InspectorValueType.Picture, button, 4, "默认按钮图片");
            host.Inspector.AddControlStorageVariable(category, "Hot", InspectorValueType.Picture, button, 8, "鼠标移动图片");
            host.Inspector.AddControlStorageVariable(category, "Down", InspectorValueType.Picture, button, 12, "鼠标按下图片");
            host.Inspector.AddControlStorageVariable(category, "Disabled", InspectorValueType.Picture, button, 16, "按钮禁用图片");
        }
    }

    private static bool Is(ILoginSkinObjectClickHost host, object control, LoginSkinComponent component) =>
        ReferenceEquals(control, host.GetComponent(component));

    private static bool IsButton(ILoginSkinObjectClickHost host, object control) =>
        Is(host, control, LoginSkinComponent.MinimizeButton) ||
        Is(host, control, LoginSkinComponent.CloseButton) ||
        Is(host, control, LoginSkinComponent.RunButton) ||
        Is(host, control, LoginSkinComponent.SettingButton) ||
        Is(host, control, LoginSkinComponent.HomePageButton) ||
        Is(host, control, LoginSkinComponent.AddServerButton) ||
        Is(host, control, LoginSkinComponent.NewAccountButton) ||
        Is(host, control, LoginSkinComponent.ChangePasswordButton) ||
        Is(host, control, LoginSkinComponent.GetBackPasswordButton) ||
        Is(host, control, LoginSkinComponent.CancelButton) ||
        Is(host, control, LoginSkinComponent.GameExitButton) ||
        Is(host, control, LoginSkinComponent.CustomerServiceButton);

    private static LoginSkinComponent FindButton(ILoginSkinObjectClickHost host, object control)
    {
        foreach (LoginSkinComponent component in new[]
        {
            LoginSkinComponent.MinimizeButton, LoginSkinComponent.CloseButton, LoginSkinComponent.RunButton,
            LoginSkinComponent.SettingButton, LoginSkinComponent.HomePageButton, LoginSkinComponent.AddServerButton,
            LoginSkinComponent.NewAccountButton, LoginSkinComponent.ChangePasswordButton,
            LoginSkinComponent.GetBackPasswordButton, LoginSkinComponent.CancelButton,
            LoginSkinComponent.GameExitButton, LoginSkinComponent.CustomerServiceButton
        })
            if (Is(host, control, component)) return component;
        throw new InvalidOperationException("The object is not a mapped LoginSkin button.");
    }
}
