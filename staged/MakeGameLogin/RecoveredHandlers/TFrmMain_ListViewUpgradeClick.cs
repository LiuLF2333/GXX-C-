namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Managed data attached to a ListViewUpgrade row by NodeUpgradeInfo.</summary>
public sealed record TFrmMainUpgradeRowData(byte FileType, string SaveDir, string FileName, string DownloadUrl, string MD5);

/// <summary>Selected VCL row; the row may have no associated upgrade record.</summary>
public sealed record TFrmMainUpgradeListRow(TFrmMainUpgradeRowData? UpgradeInfo);

/// <summary>
/// Host adapter for the exact controls touched by ListViewUpgradeClick.
/// Individual setters preserve the event's externally observable update order.
/// </summary>
public interface ITFrmMainListViewUpgradeClickHost
{
    TFrmMainUpgradeListRow? GetSelectedUpgradeRow();
    void SetUpgradeChangeEnabled(bool enabled);
    void SetUpgradeDeleteEnabled(bool enabled);
    void SetUpdateFileTypeIndex(int itemIndex);
    void SetClientSaveDirectoryIndex(int itemIndex);
    void SetClientSaveDirectoryText(string text);
    void SetUpgradeFileNameText(string text);
    void SetUpgradeDownloadUrlText(string text);
    void SetUpgradeFileMD5Text(string text);
}

/// <summary>Behavior recovered from TFrmMain.ListViewUpgradeClick.</summary>
public static class TFrmMain_ListViewUpgradeClick
{
    public static void Execute(ITFrmMainListViewUpgradeClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The Delphi handler disables both buttons before it reads Selected.
        host.SetUpgradeChangeEnabled(false);
        host.SetUpgradeDeleteEnabled(false);

        TFrmMainUpgradeListRow? item = host.GetSelectedUpgradeRow();
        if (item is null) return;

        TFrmMainUpgradeRowData? record = item.UpgradeInfo;
        if (record is null) return;

        host.SetUpdateFileTypeIndex(record.FileType);
        if (record.SaveDir == "\\")
            host.SetClientSaveDirectoryIndex(3);
        else
            host.SetClientSaveDirectoryText(record.SaveDir);

        host.SetUpgradeFileNameText(record.FileName);
        host.SetUpgradeDownloadUrlText(record.DownloadUrl);
        host.SetUpgradeFileMD5Text(record.MD5);

        host.SetUpgradeChangeEnabled(true);
        host.SetUpgradeDeleteEnabled(true);
    }
}
