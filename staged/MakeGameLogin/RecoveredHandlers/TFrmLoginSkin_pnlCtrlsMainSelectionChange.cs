namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Control identities compared by the original TFrmLoginSkin event.</summary>
public enum LoginSkinMainControl
{
    ImageBackground,
    Marquee,
    ServerTree,
    ServerCombo,
    ScreenModeCombo,
    WindowModeCheckBox,
    StatusTitleLabel,
    ProgressTitleLabel,
    ProgressAllLabel,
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

/// <summary>Operations on the JVCL inspector used by the recovered handler.</summary>
public interface ILoginSkinMainInspector
{
    void Clear();
    object? Root { get; }
    object CreateCategory(object? parent, object? data);
    void SetExpanded(object category, bool value);
    void SetSortKind(object category, int sortKind);
    void SetDisplayName(object item, string value);
    object AddProperty(object category, object instance, string propertyName);
    object AddVariable(object category, string name, LoginSkinInspectorValueType valueType, object address);
}

/// <summary>Host boundary for the TJvDesignPanel selection and TFrmLoginSkin controls.</summary>
public interface ITFrmLoginSkinMainSelectionHost
{
    ILoginSkinMainInspector Inspector { get; }
    IReadOnlyList<object?> GetSelectedObjects();
    object? GetSelection(int index);
    object? GetControl(LoginSkinMainControl control);
    object GetSkinDataFieldAddress(int byteOffset);
    object GetProgressBarBitmapFieldAddress(object progressBar, int byteOffset);
    object GetPictureButtonPictureFieldAddress(object pictureButton, int byteOffset);
    object RequireProgressBar(object control);
    object RequirePictureButton(object control);
}

public enum LoginSkinInspectorValueType { Boolean, Color, Bitmap, Picture }

/// <summary>Recovered translation of MakeGameLogin/ports/uFrmLoginSkin/TFrmLoginSkin.pnlCtrlsMainSelectionChange.pas.</summary>
public static class TFrmLoginSkin_pnlCtrlsMainSelectionChange
{
    public const int InspectorSortKindNone = 0;

    /// <summary>
    /// Preserves the source order: clear inspector; obtain Selected and return on length zero;
    /// independently fetch Selection[0] and return when nil; only then create/configure a
    /// category. Property/variable entries and labels are appended in the original order.
    /// </summary>
    public static void Execute(ITFrmLoginSkinMainSelectionHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ILoginSkinMainInspector inspector = host.Inspector;
        inspector.Clear();

        IReadOnlyList<object?> selected = host.GetSelectedObjects();
        if (selected.Count == 0)
            return;

        object? control = host.GetSelection(0);
        if (control is null)
            return;

        object category = inspector.CreateCategory(inspector.Root, data: null);
        inspector.SetExpanded(category, true);
        inspector.SetSortKind(category, InspectorSortKindNone);

        if (Is(host, control, LoginSkinMainControl.ImageBackground))
        {
            inspector.SetDisplayName(category, "背景图片");
            AddProperty(inspector, category, control, "Picture", "图片");
            return;
        }

        if (!Is(host, control, LoginSkinMainControl.Marquee))
            AddProperty(inspector, category, control, "Font", "字体");
        AddProperty(inspector, category, control, "Left", "左");
        AddProperty(inspector, category, control, "Top", "上");
        AddProperty(inspector, category, control, "Width", "宽");
        AddProperty(inspector, category, control, "Height", "高");
        AddProperty(inspector, category, control, "Visible", "显示");

        // This early branch is intentional: the later Delphi `Ctrl = wbMain` “公告栏”
        // branch is unreachable because the same object already exits here as “公告显示”.
        if (Is(host, control, LoginSkinMainControl.Marquee))
        {
            inspector.SetDisplayName(category, "公告显示");
            return;
        }

        if (Is(host, control, LoginSkinMainControl.ServerTree))
        {
            inspector.SetDisplayName(category, "服务器树形列表");
            AddProperty(inspector, category, control, "DefaultNodeHeight", "行高");
            AddProperty(inspector, category, control, "Color", "颜色");
            AddSkinVariable(host, inspector, category, "背景透明", LoginSkinInspectorValueType.Boolean, 0x6C7);
            AddSkinVariable(host, inspector, category, "显示树线", LoginSkinInspectorValueType.Boolean, 0x6C8);
            AddSkinVariable(host, inspector, category, "整行选中", LoginSkinInspectorValueType.Boolean, 0x6C9);
            AddSkinVariable(host, inspector, category, "选中边框色", LoginSkinInspectorValueType.Color, 0x6CE);
            AddSkinVariable(host, inspector, category, "选中区域色", LoginSkinInspectorValueType.Color, 0x6D2);
            return;
        }

        if (Is(host, control, LoginSkinMainControl.ServerCombo))
        {
            inspector.SetDisplayName(category, "服务器下拉列表");
            return;
        }
        if (Is(host, control, LoginSkinMainControl.ScreenModeCombo))
        {
            inspector.SetDisplayName(category, "分辨率");
            return;
        }
        if (Is(host, control, LoginSkinMainControl.WindowModeCheckBox))
        {
            inspector.SetDisplayName(category, "窗口模式选项");
            return;
        }
        if (Is(host, control, LoginSkinMainControl.StatusTitleLabel) ||
            Is(host, control, LoginSkinMainControl.ProgressTitleLabel) ||
            Is(host, control, LoginSkinMainControl.ProgressAllLabel))
        {
            inspector.SetDisplayName(category, "标签");
            return;
        }
        if (Is(host, control, LoginSkinMainControl.StatusLabel))
        {
            inspector.SetDisplayName(category, "状态文字");
            AddSkinVariable(host, inspector, category, "成功颜色", LoginSkinInspectorValueType.Color, 0x67B);
            AddSkinVariable(host, inspector, category, "失败颜色", LoginSkinInspectorValueType.Color, 0x67F);
            return;
        }
        if (Is(host, control, LoginSkinMainControl.CurrentProgress) ||
            Is(host, control, LoginSkinMainControl.TotalProgress))
        {
            inspector.SetDisplayName(category, "进度");
            object progressBar = host.RequireProgressBar(control);
            AddProperty(inspector, category, control, "ShowText", "显示进度文字");
            AddProperty(inspector, category, control, "BackColor", "背景色");
            AddProperty(inspector, category, control, "ForeColor", "前景色");
            AddProperty(inspector, category, control, "Color", "边框色");
            AddObjectVariable(host, inspector, category, "Border", LoginSkinInspectorValueType.Bitmap, progressBar, 4, "进度条背景");
            AddObjectVariable(host, inspector, category, "Progress", LoginSkinInspectorValueType.Bitmap, progressBar, 8, "进度");
            return;
        }

        if (IsAnyButton(host, control))
        {
            inspector.SetDisplayName(category, "按钮");
            if (Is(host, control, LoginSkinMainControl.CancelButton))
                AddSkinVariable(host, inspector, category, "显示在开始运行处", LoginSkinInspectorValueType.Boolean, 4);

            object pictureButton = host.RequirePictureButton(control);
            AddObjectVariable(host, inspector, category, "Up", LoginSkinInspectorValueType.Picture, pictureButton, 4, "默认按钮图片");
            AddObjectVariable(host, inspector, category, "Hot", LoginSkinInspectorValueType.Picture, pictureButton, 8, "鼠标移动图片");
            AddObjectVariable(host, inspector, category, "Down", LoginSkinInspectorValueType.Picture, pictureButton, 12, "鼠标按下图片");
            AddObjectVariable(host, inspector, category, "Disabled", LoginSkinInspectorValueType.Picture, pictureButton, 16, "按钮禁用图片");
        }
    }

    private static bool Is(ITFrmLoginSkinMainSelectionHost host, object selected, LoginSkinMainControl role) =>
        ReferenceEquals(selected, host.GetControl(role));

    private static bool IsAnyButton(ITFrmLoginSkinMainSelectionHost host, object selected)
    {
        return Is(host, selected, LoginSkinMainControl.MinimizeButton) ||
               Is(host, selected, LoginSkinMainControl.CloseButton) ||
               Is(host, selected, LoginSkinMainControl.RunButton) ||
               Is(host, selected, LoginSkinMainControl.SettingButton) ||
               Is(host, selected, LoginSkinMainControl.HomePageButton) ||
               Is(host, selected, LoginSkinMainControl.AddServerButton) ||
               Is(host, selected, LoginSkinMainControl.NewAccountButton) ||
               Is(host, selected, LoginSkinMainControl.ChangePasswordButton) ||
               Is(host, selected, LoginSkinMainControl.GetBackPasswordButton) ||
               Is(host, selected, LoginSkinMainControl.CancelButton) ||
               Is(host, selected, LoginSkinMainControl.GameExitButton) ||
               Is(host, selected, LoginSkinMainControl.CustomerServiceButton);
    }

    private static void AddProperty(ILoginSkinMainInspector inspector, object category, object target,
        string propertyName, string displayName)
    {
        object property = inspector.AddProperty(category, target, propertyName);
        inspector.SetDisplayName(property, displayName);
    }

    private static void AddSkinVariable(ITFrmLoginSkinMainSelectionHost host,
        ILoginSkinMainInspector inspector, object category, string name,
        LoginSkinInspectorValueType valueType, int byteOffset)
    {
        object address = host.GetSkinDataFieldAddress(byteOffset);
        object item = inspector.AddVariable(category, name, valueType, address);
        inspector.SetDisplayName(item, name);
    }

    private static void AddObjectVariable(ITFrmLoginSkinMainSelectionHost host,
        ILoginSkinMainInspector inspector, object category, string name,
        LoginSkinInspectorValueType valueType, object target, int fieldOffset, string displayName)
    {
        object address = valueType == LoginSkinInspectorValueType.Bitmap
            ? host.GetProgressBarBitmapFieldAddress(target, fieldOffset)
            : host.GetPictureButtonPictureFieldAddress(target, fieldOffset);
        object item = inspector.AddVariable(category, name, valueType, address);
        inspector.SetDisplayName(item, displayName);
    }
}
