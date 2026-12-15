namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Virtual-tree operations used by the recovered save handler.</summary>
public interface IHintTextSaveTree
{
    void TreePreEdit();
    object? GetFirst(bool includeHidden);
    object? GetNext(object node, bool includeHidden);
    ReadOnlyMemory<byte> GetNodeData(object node);
}

/// <summary>
/// Host services and shared tables touched by TfrmGUI.btnSaveHintTextClick.
/// Save methods write the same application INI files as the Delphi helpers.
/// </summary>
public interface ITfrmGUISaveHintTextHost
{
    IHintTextSaveTree ItemHintTextTree { get; }
    IHintTextSaveTree ItemHintTree { get; }
    Memory<byte> HintTextTable { get; }
    Memory<byte> HintTable { get; }
    void SaveItemHintTextIni();
    void SaveItemHintIni();
    bool SaveHintTextEnabled { set; }
}

/// <summary>Recovered port of TfrmGUI.btnSaveHintTextClick (VA 0x00601708).</summary>
public static class TfrmGUI_btnSaveHintTextClick
{
    public const int HintTextRowSize = 82;
    public const int HintWindowRowSize = 96;

    /// <summary>
    /// Copies each tree node back into the corresponding global records, then saves
    /// ItemHintText.ini before ItemHint.ini. Operations deliberately remain ordered:
    /// if the first save fails, the second tree is not traversed; if the second save
    /// fails, the first file and table are already updated. The save button is only
    /// disabled after both saves complete.
    /// </summary>
    public static void Execute(ITfrmGUISaveHintTextHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        IHintTextSaveTree textTree = host.ItemHintTextTree;
        textTree.TreePreEdit();
        object? node = textTree.GetFirst(includeHidden: false);
        while (node is not null)
        {
            ReadOnlySpan<byte> data = textTree.GetNodeData(node).Span;
            int tableOffset = data[0] * HintTextRowSize;
            data.Slice(1, HintTextRowSize).CopyTo(host.HintTextTable.Span.Slice(tableOffset, HintTextRowSize));
            node = textTree.GetNext(node, includeHidden: false);
        }
        host.SaveItemHintTextIni();

        IHintTextSaveTree hintTree = host.ItemHintTree;
        hintTree.TreePreEdit();
        int row = 0;
        node = hintTree.GetFirst(includeHidden: false);
        while (node is not null)
        {
            ReadOnlySpan<byte> data = hintTree.GetNodeData(node).Span;
            int tableOffset = row * HintWindowRowSize;
            Span<byte> tableRow = host.HintTable.Span.Slice(tableOffset, HintWindowRowSize);
            data[..6].CopyTo(tableRow[..6]);
            data.Slice(8, 4).CopyTo(tableRow.Slice(8, 4));
            data.Slice(12, 80).CopyTo(tableRow.Slice(12, 80));
            row++;
            node = hintTree.GetNext(node, includeHidden: false);
        }
        host.SaveItemHintIni();
        host.SaveHintTextEnabled = false;
    }
}
