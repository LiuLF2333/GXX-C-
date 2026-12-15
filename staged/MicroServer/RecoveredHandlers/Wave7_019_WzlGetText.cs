namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host operations required by TFrmFileList.vstWzlGetText.</summary>
public interface IWzlGetTextHost
{
    /// <summary>Equivalent to TVirtualStringTree.GetNodeData followed by a 32-bit read.</summary>
    int ReadNodeFileNameIndex();
    int SharedFileNameCount { get; }
    string GetSharedFileName(int index);
}

/// <summary>Exact column projection for TFrmFileList.vstWzlGetText.</summary>
public static class Wave7_019_WzlGetText
{
    public static void Execute(uint nodeIndex, int column, IWzlGetTextHost host, ref string cellText)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (column == 0)
        {
            // TVirtualNode.Index is a Cardinal; preserve unchecked Delphi arithmetic.
            uint displayIndex = unchecked(nodeIndex + 1u);
            cellText = displayIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (column == 1)
        {
            // Read node data before querying the shared list, matching GetNodeData/PInteger order.
            int fileNameIndex = host.ReadNodeFileNameIndex();
            if (fileNameIndex < 0)
                return;

            int count = host.SharedFileNameCount;
            if (fileNameIndex > count - 1)
                return;

            cellText = host.GetSharedFileName(fileNameIndex);
        }
    }
}
