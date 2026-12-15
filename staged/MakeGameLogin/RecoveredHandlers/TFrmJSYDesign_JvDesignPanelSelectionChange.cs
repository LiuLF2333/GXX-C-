namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Design-surface selection access used by the recovered event handler.</summary>
public interface IJSYDesignSurfaceSelection
{
    int Count { get; }
    object? GetSelection(int index);
}

/// <summary>One property item created by the legacy JvInspector.</summary>
public interface IJSYInspectorPropertyItem
{
    string DisplayName { set; }
}

/// <summary>The category item placed under the inspector root for the selected control.</summary>
public interface IJSYInspectorCategoryItem
{
    bool Expanded { set; }
    int SortKind { set; }
    string DisplayName { set; }

    /// <summary>
    /// Creates TJvInspectorPropData for the named property. The original unguarded
    /// Left/Top/Width/Height paths assume the control exposes each property.
    /// </summary>
    IJSYInspectorPropertyItem CreatePropertyItem(object control, string propertyName);
}

public interface IJSYInspectorSelectionView
{
    void Clear();
    IJSYInspectorCategoryItem CreateRootCategoryItem();
}

/// <summary>Virtual-tree node data reconstructed from the original 8-byte entry.</summary>
public interface IJSYObjectListNode
{
    object? Control { get; }
    IJSYObjectListNode? FirstChild { get; }
    IJSYObjectListNode? NextSibling { get; }
}

/// <summary>Operations corresponding to the original vstObjectList calls.</summary>
public interface IJSYObjectListTree
{
    IJSYObjectListNode? RootNode { get; }
    IJSYObjectListNode? GetFirst(bool considerChildrenAbove);
    IJSYObjectListNode? GetNext(IJSYObjectListNode node, bool considerChildrenAbove);
    void ClearSelection(bool fireOnChange);
    void SetSelected(IJSYObjectListNode node, bool selected);
    void ScrollIntoView(IJSYObjectListNode node, bool center);
    void SetExpanded(IJSYObjectListNode node, bool expanded);
}

/// <summary>
/// Host access to the selected control, inspector and object tree. HasProperty mirrors
/// GetClassPropInfo(ClassType, name, $0003FFFF); the mask is passed explicitly because
/// it is part of the recovered guard, not a host preference.
/// </summary>
public interface IJSYDesignSelectionHost
{
    IJSYDesignSurfaceSelection SurfaceSelection { get; }
    IJSYInspectorSelectionView Inspector { get; }
    IJSYObjectListTree ObjectList { get; }
    string GetControlName(object control);
    bool HasProperty(object control, string propertyName, uint typeKindsMask);
}

/// <summary>
/// Translation of TFrmJSYDesign.JvDesignPanelSelectionChange (VA 0x005FBFC4).
/// The source consists of a single call to UpdateDesignPanelObjects(Self, True);
/// the recovered helper body is expressed here through explicit host operations.
/// </summary>
public static class TFrmJSYDesign_JvDesignPanelSelectionChange
{
    public const int PropertyTypeKindsMask = 0x0003FFFF;
    private const int InspectorSortKindNone = 0;

    private static readonly (string PropertyName, string DisplayName)[] UnguardedProperties =
    [
        ("Left", "字体"),
        ("Top", "标题"),
        ("Width", "宽度"),
        ("Height", "高度")
    ];

    private static readonly (string PropertyName, string DisplayName)[] GuardedProperties =
    [
        ("Visible", "显示"),
        ("Caption", "提示"),
        ("Hint", "信息文本"),
        ("ParentFont", "父体体")
    ];

    public static void Execute(IJSYDesignSelectionHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        UpdateDesignPanelObjects(host, mode: true);
    }

    private static void UpdateDesignPanelObjects(IJSYDesignSelectionHost host, bool mode)
    {
        IJSYDesignSurfaceSelection selection = host.SurfaceSelection;
        if (selection.Count <= 0)
        {
            host.Inspector.Clear();
            host.ObjectList.ClearSelection(fireOnChange: false);
            return;
        }

        object? control = selection.GetSelection(0);
        if (control is null) return;

        IJSYInspectorSelectionView inspector = host.Inspector;
        inspector.Clear();
        IJSYInspectorCategoryItem category = inspector.CreateRootCategoryItem();
        category.Expanded = true;
        category.SortKind = InspectorSortKindNone;
        category.DisplayName = host.GetControlName(control);

        foreach ((string propertyName, string displayName) in UnguardedProperties)
            category.CreatePropertyItem(control, propertyName).DisplayName = displayName;

        foreach ((string propertyName, string displayName) in GuardedProperties)
        {
            if (host.HasProperty(control, propertyName, PropertyTypeKindsMask))
                category.CreatePropertyItem(control, propertyName).DisplayName = displayName;
        }

        IJSYObjectListTree tree = host.ObjectList;
        IJSYObjectListNode? node = tree.GetFirst(considerChildrenAbove: false);
        while (node is not null)
        {
            if (ReferenceEquals(node.Control, control))
            {
                tree.ClearSelection(fireOnChange: false);
                tree.SetSelected(node, selected: true);
                if (mode)
                    tree.ScrollIntoView(node, center: true);

                IJSYObjectListNode? child = node.FirstChild;
                while (child is not null && !ReferenceEquals(child, tree.RootNode))
                {
                    tree.SetExpanded(child, expanded: true);
                    child = child.NextSibling;
                }
                return;
            }

            node = tree.GetNext(node, considerChildrenAbove: false);
        }
    }
}
