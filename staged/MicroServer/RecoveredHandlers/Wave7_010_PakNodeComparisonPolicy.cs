namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VirtualTrees data access used by the Delphi comparison callback.</summary>
public interface IPakNodeComparisonHost
{
    object? GetNodeData(object? node);
    string ReadFileName(object? nodeData);
}

/// <summary>
/// Behavioral port of TFrmFileList.vstPakCompareNodes. Both node-data pointers are
/// fetched before the column gate. Only column 1 writes Result; other columns leave
/// the caller's existing value unchanged. String comparison follows the observed
/// Delphi RTL path: ordinal UTF-16 units with ASCII a-z folding and a length delta
/// for equal prefixes, without culture-specific collation.
/// </summary>
public static class PakNodeComparisonPolicy
{
    public static void Compare(
        IPakNodeComparisonHost host,
        object? node1,
        object? node2,
        int column,
        ref int result)
    {
        ArgumentNullException.ThrowIfNull(host);

        object? data1 = host.GetNodeData(node1);
        object? data2 = host.GetNodeData(node2);
        if (column != 1)
            return;

        string name1 = host.ReadFileName(data1);
        string name2 = host.ReadFileName(data2);
        result = CompareTextOrdinalAscii(name1, name2);
    }

    public static int CompareTextOrdinalAscii(string first, string second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);

        int commonLength = Math.Min(first.Length, second.Length);
        for (int i = 0; i < commonLength; i++)
        {
            char left = FoldAsciiLower(first[i]);
            char right = FoldAsciiLower(second[i]);
            if (left != right)
                return left - right;
        }

        return first.Length - second.Length;
    }

    private static char FoldAsciiLower(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value ^ 0x20) : value;
}
