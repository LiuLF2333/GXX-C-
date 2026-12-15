namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The VirtualTreeView operations read by vstItemHintFocusChanged.</summary>
public interface ITfrmGUIItemHintFocusTree
{
    /// <summary>Equivalent to Sender.Selected[Node]; the VCL getter returns false for a nil node.</summary>
    bool IsSelected(object? node);

    int GetNodeIndex(object node);

    /// <summary>Equivalent to TVirtualStringTreeAccess(Sender).RootNodeCount.</summary>
    int RootNodeCount { get; }
}

/// <summary>Button state updated by the recovered focus-changed event.</summary>
public interface ITfrmGUIItemHintFocusButtons
{
    bool MoveUpEnabled { get; set; }
    bool MoveDownEnabled { get; set; }
}

/// <summary>Recovered translation of TfrmGUI.vstItemHintFocusChanged.</summary>
public static class TfrmGUI_vstItemHintFocusChanged
{
    /// <summary>
    /// Enables movement according to the focused node's root-sibling index when it is
    /// selected. An unselected (including nil) node disables both buttons. Reads and
    /// writes intentionally follow the Delphi statement order because the adapters can
    /// observe property access and button-change events.
    /// </summary>
    public static void Execute(
        ITfrmGUIItemHintFocusTree sender,
        object? node,
        ITfrmGUIItemHintFocusButtons buttons)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(buttons);

        if (sender.IsSelected(node))
        {
            object selectedNode = node
                ?? throw new InvalidOperationException("The tree reported a nil node as selected.");

            buttons.MoveUpEnabled = sender.GetNodeIndex(selectedNode) > 0;
            buttons.MoveDownEnabled = (sender.RootNodeCount - 1) > sender.GetNodeIndex(selectedNode);
        }
        else
        {
            buttons.MoveUpEnabled = false;
            buttons.MoveDownEnabled = false;
        }
    }
}
