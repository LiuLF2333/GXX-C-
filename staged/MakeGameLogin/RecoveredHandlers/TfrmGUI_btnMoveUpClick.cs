namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The VirtualTreeView operations used by the recovered btnMoveUpClick event.</summary>
public interface ITfrmGUIHintReorderTree
{
    /// <summary>Delphi TreePreEdit: calls EndEditNode; its Boolean result is discarded by the handler.</summary>
    bool EndEditNode();

    object? FocusedNode { get; }

    /// <summary>Equivalent to GetPrevious(Node, IncludeHidden).</summary>
    object? GetPrevious(object? node, bool includeHidden);

    /// <summary>Equivalent to MoveTo(Source, Target, amInsertBefore, ChildrenOnly).</summary>
    void MoveToInsertBefore(object source, object target, bool childrenOnly);

    int RootNodeCount { get; }
    int GetNodeIndex(object node);
}

/// <summary>Button state read or written by TfrmGUI.btnMoveUpClick.</summary>
public interface ITfrmGUIBtnMoveUpHost
{
    ITfrmGUIHintReorderTree ItemHintTree { get; }
    bool MoveUpEnabled { get; set; }
    bool MoveDownEnabled { get; set; }
    bool SaveHintTextEnabled { get; set; }
}

/// <summary>Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.btnMoveUpClick.pas.</summary>
public static class TfrmGUI_btnMoveUpClick
{
    /// <summary>
    /// Ends any pending edit, moves the focused node immediately before its previous
    /// visible sibling, then recomputes the two movement buttons from the moved node's
    /// current index. If either node is nil, the handler exits without changing buttons.
    /// </summary>
    public static void Execute(ITfrmGUIBtnMoveUpHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        ITfrmGUIHintReorderTree tree = host.ItemHintTree
            ?? throw new InvalidOperationException("The item-hint tree host returned null.");

        _ = tree.EndEditNode(); // TreePreEdit's result is deliberately discarded.
        object? focused = tree.FocusedNode;
        object? target = tree.GetPrevious(focused, includeHidden: false);
        if (focused is null || target is null)
            return;

        tree.MoveToInsertBefore(focused, target, childrenOnly: false);
        int focusedIndex = tree.GetNodeIndex(focused);
        host.MoveUpEnabled = focusedIndex > 0;
        host.MoveDownEnabled = (tree.RootNodeCount - 1) > focusedIndex;
        host.SaveHintTextEnabled = true;
    }
}
