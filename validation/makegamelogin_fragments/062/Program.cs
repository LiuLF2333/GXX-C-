using System.Collections.Generic;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new Host();

// Validation order is observable: directory, name, URL, duplicate MD5.
host.ClientSaveDirItemIndex = -1;
host.FileNameText = "";
host.DownloadUrlText = "";
TFrmMain_btnUpgradeAddClick.Execute(host);
Check(host.Messages[^1].Message == TFrmMain_btnUpgradeAddClick.MissingSaveDirectoryMessage, "save directory validates first");
Check(host.Events.SequenceEqual(new[] { "message" }), "directory failure has no mutation side effects");

host.ClientSaveDirItemIndex = 0;
TFrmMain_btnUpgradeAddClick.Execute(host);
Check(host.Messages[^1].Message == TFrmMain_btnUpgradeAddClick.MissingFileNameMessage, "name validates second");

host.FileNameText = "  upgrade.pkg  ";
TFrmMain_btnUpgradeAddClick.Execute(host);
Check(host.Messages[^1].Message == TFrmMain_btnUpgradeAddClick.MissingDownloadAddressMessage, "url validates third");

host.DownloadUrlText = " https://example.test/file  ";
host.UpgradeList = new List<TUpgradeInfo> { new() { MD5 = "AbC" } };
host.FileMD5Text = "AbC";
TFrmMain_btnUpgradeAddClick.Execute(host);
Check(host.Messages[^1].Message == "“upgrade.pkg”已经在更新列表中了 ！！！", "duplicate message uses trimmed name");
Check(host.UpgradeList.Count == 1 && host.Events.Count(e => e == "rebuild") == 0, "duplicate leaves list unchanged");

// MD5 is not trimmed and comparison is case-sensitive, as in Delphi string equality.
host.FileMD5Text = " AbC ";
host.ClientSaveDirItemIndex = 3;
host.ClientSaveDirText = "ClientData";
host.UpdateFileTypeItemIndex = 258;
host.DownloadUrlText = "  https://example.test/file  ";
host.UpgradeList = null;
host.ResourcesChanged = false;
TFrmMain_btnUpgradeAddClick.Execute(host);
Check(host.UpgradeList is List<TUpgradeInfo>, "nil global list is allocated");
TUpgradeInfo inserted = host.UpgradeList![0];
Check(inserted.FileName == "upgrade.pkg" && inserted.DownloadUrl == "https://example.test/file", "name and URL are trimmed");
Check(inserted.MD5 == " AbC " && inserted.SaveDir == "ClientData\\" && inserted.FileType == 2, "MD5 stays raw, index 3 appends slash, file type narrows to byte");
Check(host.Events.TakeLast(2).SequenceEqual(new[] { "rebuild:1", "resources-changed:true" }), "list mutation precedes rebuild and dirty flag");

// Index other than 3 retains directory text exactly, including trailing separators.
host.Events.Clear();
host.ClientSaveDirItemIndex = 2;
host.ClientSaveDirText = "Target/";
host.FileMD5Text = "different";
TFrmMain_btnUpgradeAddClick.Execute(host);
Check(host.UpgradeList![1].SaveDir == "Target/", "only save-directory index 3 appends a backslash");

Check(TFrmMain_btnUpgradeAddClick.DelphiTrim("\u0001 x \u001f") == "x", "Delphi trim removes control chars through U+0020");
Console.WriteLine("Upgrade add handler compatibility checks passed.");

static void Check(bool condition, string scenario)
{
    if (!condition) throw new InvalidOperationException("Failed: " + scenario);
}

sealed class Host : ITFrmMainUpgradeAddClickHost
{
    public string FileNameText { get; set; } = "";
    public string DownloadUrlText { get; set; } = "";
    public string FileMD5Text { get; set; } = "";
    public int ClientSaveDirItemIndex { get; set; } = -1;
    public string ClientSaveDirText { get; set; } = "";
    public int UpdateFileTypeItemIndex { get; set; }
    public IList<TUpgradeInfo>? UpgradeList { get; set; }
    public bool ResourcesChanged { get; set; }
    public List<(string Message, string Caption, uint Flags)> Messages { get; } = new();
    public List<string> Events { get; } = new();

    public void ShowMessageBox(string message, string caption, uint flags)
    {
        Messages.Add((message, caption, flags));
        Events.Add("message");
    }

    public void RebuildUpgradeList() => Events.Add("rebuild:" + (UpgradeList?.Count ?? 0));

    bool ITFrmMainUpgradeAddClickHost.ResourcesChanged
    {
        get => ResourcesChanged;
        set
        {
            ResourcesChanged = value;
            Events.Add("resources-changed:" + (value ? "true" : "false"));
        }
    }

    IList<TUpgradeInfo>? ITFrmMainUpgradeAddClickHost.UpgradeList
    {
        get => UpgradeList;
        set => UpgradeList = value;
    }
}
