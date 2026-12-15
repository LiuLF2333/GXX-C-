namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

public enum PakHeaderMouseButton
{
    Left = 0,
    Other = 1
}

public enum PakHeaderSortDirection
{
    Ascending = 0,
    Descending = 1
}

public readonly record struct PakHeaderHitInfo(
    PakHeaderMouseButton Button,
    int ShiftMask,
    int Column);

/// <summary>Required TVTHeader state and TVirtualStringTree.SortTree operations.</summary>
public interface IPakHeaderClickHost
{
    int SortColumn { get; set; }
    PakHeaderSortDirection SortDirection { get; set; }
    void SortTree(int column, PakHeaderSortDirection direction, bool initialize);
}

/// <summary>Exact behavior of TFrmFileList.vstPakHeaderClick.</summary>
public static class Wave7_014_PakHeaderClick
{
    public const int NoColumn = -1;
    public const int ShiftKeyMask = 1;

    public static void Execute(IPakHeaderClickHost sender, PakHeaderHitInfo hitInfo)
    {
        ArgumentNullException.ThrowIfNull(sender);

        if (hitInfo.Button != PakHeaderMouseButton.Left)
            return;

        // Delphi compares the entire set value to [ssShift], not just bit membership.
        if (hitInfo.ShiftMask != ShiftKeyMask)
        {
            sender.SortColumn = NoColumn;
            return;
        }

        if (sender.SortColumn == NoColumn || sender.SortColumn != hitInfo.Column)
        {
            sender.SortColumn = hitInfo.Column;
            sender.SortDirection = PakHeaderSortDirection.Ascending;
        }
        else if (sender.SortDirection == PakHeaderSortDirection.Ascending)
        {
            sender.SortDirection = PakHeaderSortDirection.Descending;
        }
        else
        {
            sender.SortDirection = PakHeaderSortDirection.Ascending;
        }

        sender.SortTree(sender.SortColumn, sender.SortDirection, initialize: false);
    }
}
