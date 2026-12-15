namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Operations observed in TStructureDlg.Menu_DeleteClick.</summary>
public interface IWave9_042_StructureDeleteHost
{
    bool DeleteEnabled { get; set; }
    object? Background { get; set; }
    object? SelectedComponent { get; set; }
    object GetNodeStoredByControl(object control);
    void DeleteTreeNode(object node);
    void ClearInspector();
    void DeleteSubMenu(object control);
    void FreeControl(object control);
    void SetTreePopupMenu(object? popupMenu);
    object PopupMenu { get; }
}

/// <summary>
/// Isolated exact-order policy for the legacy delete event. In particular,
/// popup detachment/re-attachment occurs only after successful object cleanup.
/// </summary>
public static class Wave9_042_StructureDeletePolicy
{
    public static void Execute(IWave9_042_StructureDeleteHost host, object? selectedNode, object? selectedNodeData, bool isRoot)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (selectedNode is null)
        {
            host.DeleteEnabled = false;
            return;
        }

        // Delphi casts node.Data to TDxControl and then reads its Data field;
        // preserve a failing null-data access instead of treating it as an
        // empty selection.
        object control = selectedNodeData ?? throw new NullReferenceException("Selected tree node has no control data.");
        object actualTreeNode = host.GetNodeStoredByControl(control);
        host.DeleteTreeNode(actualTreeNode);
        host.ClearInspector();

        if (isRoot)
        {
            if (ReferenceEquals(host.Background, control))
                host.Background = null;
            host.DeleteSubMenu(control);
        }
        else if (ReferenceEquals(host.SelectedComponent, control))
        {
            host.SelectedComponent = null;
        }

        host.FreeControl(control);
        host.DeleteEnabled = false;
        host.SetTreePopupMenu(null);
        host.SetTreePopupMenu(host.PopupMenu);
    }
}
