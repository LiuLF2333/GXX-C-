// Recovered translation of MakeGameLogin/ports/GuiEdit/TfrmGUI.btn1Click.pas.
// The handler updates a byte in every visible-or-hidden node's backing data in the
// selected page, invalidates only that page's tree, then enables the save button.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Minimal host view of the virtual tree used by the Delphi event.</summary>
public interface ITfrmGUIHintTree
{
    object? GetFirst(bool includeHidden);
    object? GetNext(object node, bool includeHidden);
    Memory<byte> GetNodeData(object node);
    void Invalidate();
}

/// <summary>Controls and tree adapters read or mutated by TfrmGUI.btn1Click.</summary>
public interface ITfrmGUIBtn1Host
{
    int AlignmentAdjustItemIndex { get; }
    int ActivePageIndex { get; }
    ITfrmGUIHintTree ItemHintTree { get; }
    ITfrmGUIHintTree ItemHintTextTree { get; }
    bool SaveHintTextEnabled { get; set; }
}

public static class TfrmGUI_btn1Click
{
    /// <summary>
    /// Uses the Delphi virtual-tree data offsets exactly: byte 5 on page 0, byte 1 on
    /// every other page. The source casts ItemIndex to Byte before traversal.
    /// </summary>
    public static void Execute(ITfrmGUIBtn1Host host)
    {
        ArgumentNullException.ThrowIfNull(host);

        byte alignment = unchecked((byte)host.AlignmentAdjustItemIndex);
        if (host.ActivePageIndex == 0)
        {
            UpdateTree(host.ItemHintTree, dataOffset: 5, alignment);
        }
        else
        {
            UpdateTree(host.ItemHintTextTree, dataOffset: 1, alignment);
        }

        host.SaveHintTextEnabled = true;
    }

    private static void UpdateTree(ITfrmGUIHintTree tree, int dataOffset, byte alignment)
    {
        ArgumentNullException.ThrowIfNull(tree);
        object? node = tree.GetFirst(includeHidden: false);
        while (node is not null)
        {
            tree.GetNodeData(node).Span[dataOffset] = alignment;
            node = tree.GetNext(node, includeHidden: false);
        }

        tree.Invalidate();
    }
}
