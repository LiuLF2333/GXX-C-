using System;
using System.Text;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Tree node identity passed by the VirtualTree adapter. Index is the node's
/// zero-based sibling index, matching PVirtualNode.Index in the Delphi handler.
/// </summary>
public readonly record struct ItemHintTreeNode(int Index, object NativeNode);

/// <summary>Host bridge for TBaseVirtualTree.GetNodeData(Node).</summary>
public interface IItemHintTreeNodeDataSource
{
    ReadOnlyMemory<byte> GetNodeData(ItemHintTreeNode node);
}

/// <summary>
/// Recovered text behavior of TfrmGUI.vstItemHintGetText. Delphi's CellText is
/// a var parameter: columns outside the jump-table cases retain the caller's
/// existing value. ShortString bytes are decoded with the caller's legacy ANSI
/// encoding, because the original ShortString-to-Unicode assignment used the
/// active Delphi ANSI code page.
/// </summary>
public static class TfrmGUI_vstItemHintGetText
{
    public const int RequiredNodeDataSize = 96;
    public const int ShortStringOffset = 12;

    private static readonly string[] HintLineKindNames =
    [
        "装备名称", "顶行描述", "装备图标(Ask)", "升级次数(星星)", "自定义进度条", "基础属性"
    ];

    private static readonly string[] HintAlignNames = ["左", "右", "中"];

    /// <summary>
    /// Computes CellText for one tree cell. Column 0 is the one-based row number;
    /// columns 1 and 4 are a single space; 2/3/5/7 read the exact Delphi node
    /// offsets; column 6 and all other columns leave CellText untouched.
    /// </summary>
    public static void GetText(
        IItemHintTreeNodeDataSource sender,
        ItemHintTreeNode node,
        int column,
        Encoding shortStringEncoding,
        ref string cellText)
    {
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(node.NativeNode);
        ArgumentNullException.ThrowIfNull(shortStringEncoding);

        // The Delphi routine eagerly calls Sender.GetNodeData(Node) before its
        // case statement, including index, placeholder, checkbox, and unknown columns.
        ReadOnlyMemory<byte> memory = sender.GetNodeData(node);

        switch (column)
        {
            case 0:
                cellText = checked(node.Index + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                return;
            case 1:
            case 4:
                cellText = " ";
                return;
            case 6:
                // This column paints its own checkbox and has no OnGetText case.
                return;
        }

        if (memory.Length < RequiredNodeDataSize)
            throw new ArgumentException($"Item-hint node data must be at least {RequiredNodeDataSize} bytes.", nameof(sender));
        ReadOnlySpan<byte> data = memory.Span;

        switch (column)
        {
            case 2:
                cellText = Lookup(HintLineKindNames, data[1], "hint line kind");
                return;
            case 3:
                cellText = ReadShortString(data, ShortStringOffset, shortStringEncoding);
                return;
            case 5:
                cellText = data[3].ToString(System.Globalization.CultureInfo.InvariantCulture);
                return;
            case 7:
                cellText = Lookup(HintAlignNames, data[5], "hint alignment");
                return;
            default:
                // Delphi's case statement does not assign CellText for other columns.
                return;
        }
    }

    private static string Lookup(string[] names, byte index, string fieldName)
    {
        if (index >= names.Length)
            throw new ArgumentOutOfRangeException(fieldName, index, $"Expected an ordinal in [0, {names.Length - 1}].");
        return names[index];
    }

    private static string ReadShortString(ReadOnlySpan<byte> data, int offset, Encoding encoding)
    {
        if ((uint)offset >= (uint)data.Length)
            throw new ArgumentOutOfRangeException(nameof(offset));
        int length = data[offset];
        if (length > data.Length - offset - 1)
            throw new FormatException("The ShortString length exceeds the node-data buffer.");
        return encoding.GetString(data.Slice(offset + 1, length));
    }
}
