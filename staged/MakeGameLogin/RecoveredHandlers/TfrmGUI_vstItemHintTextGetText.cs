using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Supplies the node index and the exact node-data bytes used by the Delphi
/// <c>vstItemHintText.GetNodeData(Node)</c> lookup.
/// </summary>
public interface IItemHintTextCellTree
{
    int GetNodeIndex(object node);
    ReadOnlyMemory<byte> GetNodeData(object node);
}

/// <summary>
/// Decodes Delphi ShortString payload bytes using the host process's ANSI code page.
/// This keeps the code-page choice outside the recovered callback.
/// </summary>
public interface IDelphiAnsiTextDecoder
{
    string Decode(ReadOnlyMemory<byte> bytes);
}

/// <summary>
/// Port of TfrmGUI.vstItemHintTextGetText. The TextType argument is intentionally ignored;
/// the original callback selects its result using only Column and the node-data record.
/// </summary>
public static class TfrmGUI_vstItemHintTextGetText
{
    public const int NodeDataSize = 83;
    public const int ShortStringOffset = 2;

    private static readonly string[] HintPropertyNames = ["重量", "持久", "数量", "品质"];
    private static readonly string[] HintPropertyTexts =
        ["重量: <$v>", "持久: <$v>", "数量: <$v>", "品质: <$v>"];
    private static readonly string[] HintAlignmentNames = ["左", "右", "中"];

    /// <summary>
    /// Gets node data before dispatch, matching the Delphi callback even for unsupported columns.
    /// Columns 0 through 4 replace <paramref name="cellText"/>; other columns leave it intact.
    /// </summary>
    public static void Handle(
        IItemHintTextCellTree tree,
        object node,
        int column,
        int textType,
        IDelphiAnsiTextDecoder ansiDecoder,
        ref string cellText)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(ansiDecoder);

        // The source addresses the form's vstItemHintText field rather than Sender.
        // The tree adapter therefore represents that specific tree and is always queried.
        ReadOnlyMemory<byte> nodeData = tree.GetNodeData(node);
        ReadOnlySpan<byte> data = nodeData.Span;

        switch (column)
        {
            case 0:
                cellText = (unchecked(tree.GetNodeIndex(node) + 1)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                break;
            case 1:
                cellText = HintPropertyNames[data[0]];
                break;
            case 2:
                cellText = HintPropertyTexts[data[0]];
                break;
            case 3:
            {
                if (data.Length <= ShortStringOffset)
                    throw new ArgumentException("Node data is too short for the Delphi ShortString length byte.", nameof(tree));
                int length = data[ShortStringOffset];
                int payloadOffset = ShortStringOffset + 1;
                if (length > data.Length - payloadOffset)
                    throw new ArgumentException("The Delphi ShortString length exceeds the available node data.", nameof(tree));
                cellText = ansiDecoder.Decode(nodeData.Slice(payloadOffset, length));
                break;
            }
            case 4:
                cellText = HintAlignmentNames[data[1]];
                break;
            default:
                // Delphi's case statement has no else branch, so the incoming value survives.
                break;
        }
    }
}
