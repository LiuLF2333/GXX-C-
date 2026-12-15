namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Check state values used by VirtualTrees' TCheckState enum.</summary>
public static class ItemHintVirtualTreeCheckState
{
    public const int CheckedNormal = 2;
}

/// <summary>The node information consumed by TfrmGUI.vstItemHintChecked.</summary>
public interface IItemHintCheckedNode
{
    int CheckState { get; }
}

/// <summary>Explicit adapter for TVirtualStringTree.GetNodeData(Node).</summary>
public interface IItemHintCheckedTree
{
    Memory<byte> GetNodeData(IItemHintCheckedNode node);
}

/// <summary>Explicit adapter for btnSaveHintText.Enabled.</summary>
public interface IItemHintSaveButton
{
    bool Enabled { get; set; }
}

/// <summary>Recovered translation of TfrmGUI.vstItemHintChecked.</summary>
public static class TfrmGUI_vstItemHintChecked
{
    public const int CheckedFlagOffset = 2;

    /// <summary>
    /// Stores 1 only for csCheckedNormal (enum value 2), otherwise stores 0, then
    /// enables Save Hint Text. The tree data write must complete before Enabled is set.
    /// </summary>
    public static void Execute(
        IItemHintCheckedTree tree,
        IItemHintCheckedNode node,
        IItemHintSaveButton saveButton)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(saveButton);

        // Keep the source expression's effective order: obtain the node-data address,
        // inspect the node's state, mutate byte +2, and only then enable the button.
        Memory<byte> nodeData = tree.GetNodeData(node);
        Span<byte> data = nodeData.Span;
        if (data.Length <= CheckedFlagOffset)
            throw new ArgumentException("Item-hint node data must contain byte offset 2.", nameof(tree));

        data[CheckedFlagOffset] = node.CheckState == ItemHintVirtualTreeCheckState.CheckedNormal ? (byte)1 : (byte)0;
        saveButton.Enabled = true;
    }
}
