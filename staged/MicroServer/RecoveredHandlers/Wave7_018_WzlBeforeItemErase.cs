namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host reads needed by TFrmFileList.vstWzlBeforeItemErase.</summary>
public interface IWzlBeforeItemEraseHost
{
    object? GetFocusedNode(object? sender);
    int GetNodeIndex(object? node);
}

/// <summary>
/// Exact source-backed projection of the shared VirtualTree BeforeItemErase handler.
/// Focused rows and odd-index rows leave both by-ref outputs unchanged; other rows
/// request the source color and eaColor action (ordinal zero).
/// </summary>
public static class WzlBeforeItemErasePolicy
{
    public const int AlternateRowColor = 0x00FAFAFA;
    public const int EraseActionColor = 0;

    public static void Apply(
        object? sender,
        object? node,
        IWzlBeforeItemEraseHost host,
        ref int itemColor,
        ref int eraseAction)
    {
        ArgumentNullException.ThrowIfNull(host);
        object? focusedNode = host.GetFocusedNode(sender);
        if (ReferenceEquals(node, focusedNode))
            return;

        int index = host.GetNodeIndex(node);
        if ((index & 1) != 0)
            return;

        itemColor = AlternateRowColor;
        eraseAction = EraseActionColor;
    }
}
