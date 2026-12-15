namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host access to the VirtualTrees sender and the node record.</summary>
public interface ITFrmJSYObjectTree
{
    bool IsSelected(object node);

    /// <summary>
    /// Read the TObject reference stored at the specified byte offset in the
    /// tree node data. The recovered 32-bit node record stores Control at +4.
    /// Return null when GetNodeData returned nil or the stored reference is nil.
    /// </summary>
    object? ReadDesignObjectPointer(object node, int byteOffset);
}

/// <summary>
/// Host view of the selected VCL control ancestry, design surface, and property
/// inspector refresh callback. Type tests correspond to TRzPageControl and
/// TRzTabSheet checks in the recovered event.
/// </summary>
public interface ITFrmJSYDesignNodeClickHost
{
    ITFrmJSYObjectTree ObjectTree { get; }
    object? ParentOf(object control);
    bool IsRzPageControl(object control);
    bool IsRzTabSheet(object control);
    void SetActivePage(object pageControl, object tabSheet);

    void SetSelectionChangeHandler(Action? handler);
    void SurfaceClear();
    void SurfaceSelect(object control);
    void UpdateDesignPanelObjects(bool mode);
}

/// <summary>VirtualTrees THitInfo fields read by the event handler.</summary>
public readonly record struct JsyObjectTreeHitInfo(object? HitNode, int HitColumn);

/// <summary>
/// Recovered translation of TFrmJSYDesign.vstObjectListNodeClick. It guards on
/// HitInfo.HitNode and Selected[Node], reads the control pointer at node-data
/// offset +4, activates an enclosing page when the ancestry identifies one,
/// detaches selection notifications while rebuilding the design selection,
/// updates the property panel in mode false, and restores the callback in a
/// finally block.
/// </summary>
public static class TFrmJSYDesign_vstObjectListNodeClick
{
    public const int ControlPointerOffset = 4;

    /// <param name="selectionChangeHandler">The form's original
    /// JvDesignPanelSelectionChange method callback to reattach after mutation.</param>
    public static void Execute(ITFrmJSYDesignNodeClickHost host,
        JsyObjectTreeHitInfo hitInfo, Action selectionChangeHandler)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(selectionChangeHandler);

        object? node = hitInfo.HitNode;
        if (node is null)
            return;

        ITFrmJSYObjectTree tree = host.ObjectTree;
        if (!tree.IsSelected(node))
            return;

        object? designObject = tree.ReadDesignObjectPointer(node, ControlPointerOffset);
        if (designObject is null)
            return;

        ActivateContainingPage(host, designObject);

        // The original event is assigned nil before entering try and restored
        // to this specific callback in finally, even when surface or inspector
        // operations throw.
        host.SetSelectionChangeHandler(null);
        try
        {
            host.SurfaceClear();
            host.SurfaceSelect(designObject);
            host.UpdateDesignPanelObjects(mode: false);
        }
        finally
        {
            host.SetSelectionChangeHandler(selectionChangeHandler);
        }
    }

    private static void ActivateContainingPage(ITFrmJSYDesignNodeClickHost host, object designObject)
    {
        object? control = host.ParentOf(designObject);
        if (control is null)
            return;

        if (host.IsRzPageControl(control))
        {
            TrySetActivePage(host, control, designObject);
            return;
        }

        while (control is not null)
        {
            if (host.IsRzTabSheet(control))
            {
                object? pageControl = host.ParentOf(control);
                if (pageControl is not null)
                    TrySetActivePage(host, pageControl, control);
                break;
            }

            control = host.ParentOf(control);
        }
    }

    private static void TrySetActivePage(ITFrmJSYDesignNodeClickHost host,
        object pageControl, object page)
    {
        if (host.IsRzPageControl(pageControl) && host.IsRzTabSheet(page))
            host.SetActivePage(pageControl, page);
    }
}
