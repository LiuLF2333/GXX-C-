namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>VirtualTrees insertion mode used by the recovered handler.</summary>
public enum HintNodeAttachMode
{
    InsertAfter = 2
}

/// <summary>Live node projection; Index must reflect its current root position.</summary>
public interface IHintOrderNode
{
    int Index { get; }
}

/// <summary>
/// Required form/tree operations for the recovered event. Implementations map
/// these calls to the real TVirtualStringTree and TfrmGUI controls.
/// </summary>
public interface IGuiEditHintMoveHost
{
    void TreePreEdit();
    IHintOrderNode? FocusedNode { get; }
    IHintOrderNode? GetNext(IHintOrderNode? node, bool considerHiddenNodes);
    void MoveTo(IHintOrderNode source, IHintOrderNode target, HintNodeAttachMode mode, bool childrenOnly);
    int RootNodeCount { get; }
    bool MoveUpEnabled { set; }
    bool MoveDownEnabled { set; }
    bool SaveHintTextEnabled { set; }
}

/// <summary>
/// Port of TfrmGUI.btnMoveDownClick. This handler preserves the original call
/// sequence and guards: end edit, read focused node, request GetNext even when
/// focused is nil, then exit without changing button state if either node is nil.
/// The tree's MoveTo implementation performs the actual list mutation.
/// </summary>
public static class TfrmGUI_btnMoveDownClick
{
    public static void Execute(IGuiEditHintMoveHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.TreePreEdit();
        IHintOrderNode? focused = host.FocusedNode;
        IHintOrderNode? target = host.GetNext(focused, considerHiddenNodes: false);
        if (focused is null || target is null)
            return;

        host.MoveTo(focused, target, HintNodeAttachMode.InsertAfter, childrenOnly: false);
        host.MoveUpEnabled = focused.Index > 0;
        host.MoveDownEnabled = (host.RootNodeCount - 1) > focused.Index;
        host.SaveHintTextEnabled = true;
    }
}
