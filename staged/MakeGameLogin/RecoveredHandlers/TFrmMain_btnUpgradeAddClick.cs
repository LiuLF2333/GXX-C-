using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Recovered TUpgradeInfo heap record used by the upgrade list.</summary>
public sealed class TUpgradeInfo
{
    public byte FileType { get; set; }
    public string SaveDir { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public string MD5 { get; set; } = string.Empty;
    public string DownloadUrl { get; set; } = string.Empty;
}

/// <summary>Only the form controls and global operations touched by this event.</summary>
public interface ITFrmMainUpgradeAddClickHost
{
    string FileNameText { get; }
    string DownloadUrlText { get; }
    string FileMD5Text { get; }
    int ClientSaveDirItemIndex { get; }
    string ClientSaveDirText { get; }
    int UpdateFileTypeItemIndex { get; }

    IList<TUpgradeInfo>? UpgradeList { get; set; }
    void ShowMessageBox(string message, string caption, uint flags);
    void RebuildUpgradeList();
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Behavior translation of MakeGameLogin/ports/Main/TFrmMain.btnUpgradeAddClick.pas.
/// It preserves validation order, MD5's untrimmed comparison, the directory-index-3
/// backslash append, byte narrowing, and mutation/rebuild/dirty-flag ordering.
/// </summary>
public static class TFrmMain_btnUpgradeAddClick
{
    public const string InformationCaption = "提示信息";
    public const string MissingSaveDirectoryMessage = "请选择存放目录 ！！！";
    public const string MissingFileNameMessage = "请输入文件名称 ！！！";
    public const string MissingDownloadAddressMessage = "请输入下载地址 ！！！";
    public const uint MB_ICONQUESTION = 0x20;

    public static void Execute(ITFrmMainUpgradeAddClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // These reads and trims occur before any validation in the Delphi handler.
        string inputName = DelphiTrim(host.FileNameText);
        string inputUrl = DelphiTrim(host.DownloadUrlText);
        string inputMd5 = host.FileMD5Text;

        if (host.ClientSaveDirItemIndex < 0)
        {
            host.ShowMessageBox(MissingSaveDirectoryMessage, InformationCaption, MB_ICONQUESTION);
            return;
        }

        if (inputName.Length == 0)
        {
            host.ShowMessageBox(MissingFileNameMessage, InformationCaption, MB_ICONQUESTION);
            return;
        }

        if (inputUrl.Length == 0)
        {
            host.ShowMessageBox(MissingDownloadAddressMessage, InformationCaption, MB_ICONQUESTION);
            return;
        }

        if (IsMD5InUpgradeList(host.UpgradeList, inputMd5))
        {
            host.ShowMessageBox("“" + inputName + "”已经在更新列表中了 ！！！", InformationCaption, MB_ICONQUESTION);
            return;
        }

        string saveDir = host.ClientSaveDirText;
        if (host.ClientSaveDirItemIndex == 3)
            saveDir += "\\";

        var info = new TUpgradeInfo
        {
            FileType = unchecked((byte)host.UpdateFileTypeItemIndex),
            SaveDir = saveDir,
            FileName = inputName,
            MD5 = inputMd5,
            DownloadUrl = inputUrl
        };

        IList<TUpgradeInfo> list = host.UpgradeList ??= new List<TUpgradeInfo>();
        list.Add(info);
        host.RebuildUpgradeList();
        host.ResourcesChanged = true;
    }

    /// <summary>The original IsMD5InUpgradeList helper compares stored MD5 text exactly.</summary>
    public static bool IsMD5InUpgradeList(IList<TUpgradeInfo>? upgradeList, string md5)
    {
        if (upgradeList is null) return false;
        for (int i = 0; i < upgradeList.Count; i++)
        {
            TUpgradeInfo? info = upgradeList[i];
            if (info is not null && string.Equals(info.MD5, md5, StringComparison.Ordinal))
                return true;
        }
        return false;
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
