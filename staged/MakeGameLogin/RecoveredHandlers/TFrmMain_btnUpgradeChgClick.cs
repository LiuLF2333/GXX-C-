namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Mutable update row bound to a Delphi TListItem.Data value.</summary>
public sealed class UpgradeChangeInfo
{
    public byte FileType { get; set; }
    public string SaveDir { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MD5 { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

/// <summary>Selected row and its associated PUpgradeInfo, both of which can be absent.</summary>
public sealed class UpgradeChangeListItem(UpgradeChangeInfo? info)
{
    public UpgradeChangeInfo? Info { get; } = info;
}

/// <summary>
/// Explicit boundary for the recovered handler's VCL controls and Main.pas globals.
/// SetResourcesChanged and SetChangeButtonEnabled are separate to preserve call order.
/// </summary>
public interface ITFrmMainUpgradeChangeHost
{
    string FileNameText { get; }
    string DownloadUrlText { get; }
    string FileMD5Text { get; }
    int ClientSaveDirectoryIndex { get; }
    string ClientSaveDirectoryText { get; }
    int UpdateFileTypeIndex { get; }
    UpgradeChangeListItem? SelectedUpgrade { get; }

    void ShowQuestion(string message, string caption, uint messageBoxFlags);
    void RebuildUpgradeList();
    void SetChangeButtonEnabled(bool enabled);
    void SetResourcesChanged(bool changed);
}

/// <summary>
/// Recovered behavior of TFrmMain.btnUpgradeChgClick (VA 0x00612CEC).
/// Validation precedes selection access; the MD5 field is intentionally not trimmed;
/// directory index 3 alone receives a trailing backslash; record writes happen before
/// rebuilding, disabling the button, and marking resources dirty.
/// </summary>
public static class TFrmMain_btnUpgradeChgClick
{
    public const string MessageCaption = "提示信息";
    public const string SelectDirectoryMessage = "请选择存放目录 ！！！";
    public const string FileNameRequiredMessage = "请输入文件名称 ！！！";
    public const string DownloadUrlRequiredMessage = "请输入下载地址 ！！！";
    public const uint MessageBoxIconQuestion = 0x20;

    public static void Execute(ITFrmMainUpgradeChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Preserve the Delphi's eager reads, including MD5, before validation begins.
        string inputName = DelphiTrim(host.FileNameText);
        string inputUrl = DelphiTrim(host.DownloadUrlText);
        string inputMD5 = host.FileMD5Text;

        if (host.ClientSaveDirectoryIndex < 0)
        {
            host.ShowQuestion(SelectDirectoryMessage, MessageCaption, MessageBoxIconQuestion);
            return;
        }
        if (inputName.Length == 0)
        {
            host.ShowQuestion(FileNameRequiredMessage, MessageCaption, MessageBoxIconQuestion);
            return;
        }
        if (inputUrl.Length == 0)
        {
            host.ShowQuestion(DownloadUrlRequiredMessage, MessageCaption, MessageBoxIconQuestion);
            return;
        }

        UpgradeChangeListItem? selected = host.SelectedUpgrade;
        if (selected is null) return;
        UpgradeChangeInfo? record = selected.Info;
        if (record is null) return;

        int directoryIndex = host.ClientSaveDirectoryIndex;
        string saveDirectory = host.ClientSaveDirectoryText;
        if (directoryIndex == 3) saveDirectory += "\\";

        record.FileType = unchecked((byte)host.UpdateFileTypeIndex);
        record.SaveDir = saveDirectory;
        record.FileName = inputName;
        record.MD5 = inputMD5;
        record.DownloadUrl = inputUrl;

        host.RebuildUpgradeList();
        host.SetChangeButtonEnabled(false);
        host.SetResourcesChanged(true);
    }

    /// <summary>SysUtils.Trim-compatible boundary: remove leading/trailing chars U+0000..U+0020.</summary>
    public static string DelphiTrim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1 ? value : value.Substring(start, end - start + 1);
    }
}
