// Behavior slice of Client-HGE/DxComponent/Structure.pas.
// The Delphi unit is a WinForms/VCL-like structure-tree window over the
// DirectX control graph, not a record/layout declaration unit. The tree and
// editor controls are host-owned, so this port expresses the selection,
// background creation/deletion and magnetic-window rules through an adapter.

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>DFM defaults for TStructureDlg.</summary>
public static class StructureDialogDefaults
{
    public const int Left = 1142;
    public const int Top = 211;
    public const int Width = 202;
    public const int Height = 257;
    public const string Caption = "StructureDlg";
    public const int TreeIndent = 19;
    public const bool TreeReadOnly = true;
    public const bool TreeMultiSelect = true;
    public const string AddCaption = "新建";
    public const string DeleteCaption = "删除";
}

/// <summary>A small tree-node view used by the editor adapter and unit tests.</summary>
public sealed class StructureTreeNode(string text, object? data = null)
{
    public string Text { get; set; } = text;
    public object? Data { get; set; } = data;
    public StructureTreeNode? Parent { get; private set; }
    public IList<StructureTreeNode> Children { get; } = new List<StructureTreeNode>();

    public void AddChild(StructureTreeNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        child.Parent?.Children.Remove(child);
        child.Parent = this;
        Children.Add(child);
    }

    public bool RemoveChild(StructureTreeNode child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (!Children.Remove(child)) return false;
        child.Parent = null;
        return true;
    }
}

/// <summary>
/// Host services for the existing DirectX editor control graph, inspector,
/// popup menu, main form, and magnetic-window manager.
/// </summary>
public interface IStructureHost
{
    object? Background { get; set; }
    object? SelectedComponent { get; set; }
    bool DeleteEnabled { get; set; }
    string Caption { get; set; }
    object PopupMenu { get; }
    int MainClientWidth { get; }
    int MainClientHeight { get; }
    bool IsClientExe { get; }

    object CreateBackgroundEngine();
    string GetControlName(object control);
    void SetSize(object control, int width, int height);
    void AttachMainMouseDown(object control);
    void AttachMainClick(object control);
    void AttachMainDoubleClick(object control);
    void AddSubMenu(object control);
    void DeleteSubMenu(object control);
    StructureTreeNode AddRoot(string text, object control);
    void SetTreeNode(object control, StructureTreeNode node);
    StructureTreeNode? GetTreeNode(object control);
    void DeleteTreeNode(StructureTreeNode node);
    void SetTreePopupMenu(object? popupMenu);
    void ClearInspector();
    void DisposeControl(object control);

    object? GetOwner(object control);
    bool IsTabSheet(object control);
    object? GetTabPageControl(object tabSheet);
    void SetActivePage(object pageControl, object tabSheet);
    void InvokeClick(object control, int x, int y);
    void AddInspectorComponent(object control);

    bool HasMagneticWindowProc { get; }
    bool HasMagneticWindow { get; }
    bool MagneticWindowAdded { get; set; }
    nint DialogHandle { get; }
    nint MainHandle { get; }
    void AddMagneticWindow(nint dialogHandle, nint mainHandle);
    void InheritedWindowProc(StructureWindowMessage message);
    void InvokeMagneticWindowProc(nint handle, StructureWindowMessage message, out bool handled);
}

public readonly record struct StructureWindowMessage(int Id, nint WParam, nint LParam);

/// <summary>Messages routed through the source's magnetic-window subclass.</summary>
public static class StructureWindowMessages
{
    public const int WmSysCommand = 0x0112;
    public const int WmEnterSizeMove = 0x0231;
    public const int WmExitSizeMove = 0x0232;
    public const int WmWindowPosChanged = 0x0047;
    public const int WmCommand = 0x0111;
    public const int WmMoving = 0x0216;
    public const int WmSizing = 0x0214;
}

/// <summary>
/// Implements the active behavior in Structure.pas. Clipboard keyboard actions
/// in that unit are commented out and are intentionally not enabled here.
/// </summary>
public sealed class StructureDialogController(IStructureHost host)
{
    private readonly IStructureHost _host = host ?? throw new ArgumentNullException(nameof(host));
    private int _backgroundCount;
    public void OnCreate()
    {
        _host.MagneticWindowAdded = false;
        if (!_host.HasMagneticWindowProc && _host.HasMagneticWindow && !_host.MagneticWindowAdded)
        {
            _host.MagneticWindowAdded = true;
            _host.AddMagneticWindow(_host.DialogHandle, _host.MainHandle);
        }
    }

    public void OnTreeClick(StructureTreeNode? selected)
    {
        if (selected is null)
        {
            _host.DeleteEnabled = false;
            return;
        }

        _host.DeleteEnabled = true;
        if (selected.Parent is null)
        {
            _host.SelectedComponent = null;
            _host.Background = selected.Data;
            _host.Caption = selected.Text;
            return;
        }

        if (_host.Background is null) return;

        object? control = selected.Data;
        _host.SelectedComponent = control;
        StructureTreeNode root = selected;
        while (root.Parent is not null) root = root.Parent;
        if (root.Parent is null) _host.Background = root.Data;

        // Walk control owners, activating every tab page in the selected
        // control's ancestor chain, just as the Delphi code does.
        object? current = control;
        while (current is not null)
        {
            if (_host.IsTabSheet(current))
            {
                object? pageControl = _host.GetTabPageControl(current);
                if (pageControl is not null) _host.SetActivePage(pageControl, current);
            }
            current = _host.GetOwner(current);
        }

        if (control is not null) _host.InvokeClick(control, 0, 0);
    }

    public void OnAdd()
    {
        _backgroundCount++;
        object background = _host.CreateBackgroundEngine();
        _host.SetSize(background, _host.MainClientWidth, _host.MainClientHeight);
        _host.AttachMainMouseDown(background);
        _host.AttachMainClick(background);
        _host.AttachMainDoubleClick(background);
        _host.AddSubMenu(background);

        // The original assignment Background.Name := Background.Name leaves
        // the generated name unchanged; retain that exact displayed name.
        string name = _host.GetControlName(background);
        StructureTreeNode node = _host.AddRoot(name, background);
        _host.SetTreeNode(background, node);
    }

    public void OnDelete(StructureTreeNode? selected)
    {
        if (selected is null)
        {
            _host.DeleteEnabled = false;
            return;
        }

        object? control = selected.Data;
        if (control is null)
        {
            _host.DeleteEnabled = false;
            return;
        }

        StructureTreeNode? actualNode = _host.GetTreeNode(control);
        bool isRoot = selected.Parent is null;
        if (actualNode is not null) _host.DeleteTreeNode(actualNode);
        _host.ClearInspector();

        if (isRoot)
        {
            if (ReferenceEquals(_host.Background, control)) _host.Background = null;
            _host.DeleteSubMenu(control);
        }
        else if (ReferenceEquals(_host.SelectedComponent, control))
        {
            _host.SelectedComponent = null;
        }

        _host.DisposeControl(control);
        _host.DeleteEnabled = false;
        _host.SetTreePopupMenu(null);
        _host.SetTreePopupMenu(_host.PopupMenu);
    }

    public void OnDoubleClick(StructureTreeNode? selected)
    {
        if (selected is null)
        {
            _host.DeleteEnabled = false;
            return;
        }

        _host.DeleteEnabled = true;
        if (selected.Parent is null)
        {
            _host.Background = selected.Data;
            _host.Caption = selected.Text;
            return;
        }

        if (_host.Background is null || selected.Data is not object control) return;
        if (!_host.IsClientExe) _host.AddInspectorComponent(control);
        _host.InvokeClick(control, 0, 0);
    }

    public void OnWindowMessage(StructureWindowMessage message)
    {
        if (!_host.HasMagneticWindowProc)
        {
            _host.InheritedWindowProc(message);
            return;
        }

        switch (message.Id)
        {
            case StructureWindowMessages.WmSysCommand:
            case StructureWindowMessages.WmEnterSizeMove:
            case StructureWindowMessages.WmExitSizeMove:
            case StructureWindowMessages.WmWindowPosChanged:
            case StructureWindowMessages.WmCommand:
                _host.InheritedWindowProc(message);
                _host.InvokeMagneticWindowProc(_host.DialogHandle, message, out _);
                break;
            case StructureWindowMessages.WmMoving:
            case StructureWindowMessages.WmSizing:
                _host.InvokeMagneticWindowProc(_host.DialogHandle, message, out bool handled);
                if (!handled) _host.InheritedWindowProc(message);
                break;
            default:
                _host.InheritedWindowProc(message);
                break;
        }
    }
}
