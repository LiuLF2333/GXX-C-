namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The managed representation of the original 20-byte Delphi PUpgradeDeleteInfo record.</summary>
public sealed class UpgradeDeleteInfo
{
    public byte FileType { get; set; }
    public string SaveDir { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string Md5 { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

/// <summary>List-view row carrying the PUpgradeDeleteInfo identity in SubItems.Objects[0].</summary>
public sealed record UpgradeDeleteListItem(UpgradeDeleteInfo? BoundRecord);

/// <summary>
/// Explicit host boundary for the recovered event handler. Each method is a separate operation
/// because observable order matters: record disposal precedes list deletion, then the view rebuild,
/// button disable, and resource-dirty flag assignment.
/// </summary>
public interface IUpgradeDeleteHost
{
    UpgradeDeleteListItem? SelectedUpgradeItem { get; }
    int UpgradeCount { get; }
    UpgradeDeleteInfo? GetUpgradeAt(int index);
    void DisposeUpgradeRecord(UpgradeDeleteInfo record);
    void DeleteUpgradeAt(int index);
    void RebuildUpgradeList();
    void SetUpgradeDeleteEnabled(bool enabled);
    void SetResourcesChanged(bool changed);
}

/// <summary>
/// C# port of TFrmMain.btnUpgradeDelClick. It follows the recovered Delphi instruction sequence,
/// including reverse search and the source quirk that final UI/dirty-state updates still happen
/// when the selected record is absent from the global list (or that list is null).
/// </summary>
public static class TFrmMainUpgradeDeleteHandler
{
    public static void BtnUpgradeDelClick(IUpgradeDeleteHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        UpgradeDeleteListItem? item = host.SelectedUpgradeItem;
        if (item is null) return;

        UpgradeDeleteInfo? record = item.BoundRecord;
        if (record is null) return;

        int count = host.UpgradeCount;
        for (int index = count - 1; index >= 0; index--)
        {
            if (!ReferenceEquals(host.GetUpgradeAt(index), record)) continue;

            host.DisposeUpgradeRecord(host.GetUpgradeAt(index)!);
            host.DeleteUpgradeAt(index);
            break;
        }

        host.RebuildUpgradeList();
        host.SetUpgradeDeleteEnabled(false);
        host.SetResourcesChanged(true);
    }
}

