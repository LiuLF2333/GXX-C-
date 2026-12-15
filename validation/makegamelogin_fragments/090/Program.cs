using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new FakeHost(new TFrmMainUpgradeListRow(new TFrmMainUpgradeRowData(
    FileType: 2, SaveDir: "\\", FileName: "client.dat", DownloadUrl: "https://example.invalid/file", MD5: "0123456789ABCDEF")));
TFrmMain_ListViewUpgradeClick.Execute(host);
Check(host.Events.SequenceEqual(new[]
{
    "change:false", "delete:false", "selected", "filetype:2", "directory-index:3",
    "filename:client.dat", "url:https://example.invalid/file", "md5:0123456789ABCDEF",
    "change:true", "delete:true"
}), "backslash save-dir mapping and exact control update order");
Check(host.DirectoryText == "unchanged", "directory text is untouched for root marker");

var nonRoot = new FakeHost(new TFrmMainUpgradeListRow(new TFrmMainUpgradeRowData(
    FileType: 1, SaveDir: "Data\\Patch", FileName: "patch.zip", DownloadUrl: "url", MD5: "abc")));
TFrmMain_ListViewUpgradeClick.Execute(nonRoot);
Check(nonRoot.Events.SequenceEqual(new[]
{
    "change:false", "delete:false", "selected", "filetype:1", "directory-text:Data\\Patch",
    "filename:patch.zip", "url:url", "md5:abc", "change:true", "delete:true"
}), "non-root directory mapping");
Check(nonRoot.DirectoryIndex == 7, "directory index remains unchanged when assigning text");

var noSelection = new FakeHost(null);
TFrmMain_ListViewUpgradeClick.Execute(noSelection);
Check(noSelection.Events.SequenceEqual(new[] { "change:false", "delete:false", "selected" }), "nil selected row exits with buttons disabled");

var nilRecord = new FakeHost(new TFrmMainUpgradeListRow(null));
TFrmMain_ListViewUpgradeClick.Execute(nilRecord);
Check(nilRecord.Events.SequenceEqual(new[] { "change:false", "delete:false", "selected" }), "nil row data exits with buttons disabled");
Console.WriteLine("MakeGameLogin fragment 090 checks passed.");

sealed class FakeHost(TFrmMainUpgradeListRow? selected) : ITFrmMainListViewUpgradeClickHost
{
    public List<string> Events { get; } = new();
    public int DirectoryIndex { get; private set; } = 7;
    public string DirectoryText { get; private set; } = "unchanged";
    public TFrmMainUpgradeListRow? GetSelectedUpgradeRow() { Events.Add("selected"); return selected; }
    public void SetUpgradeChangeEnabled(bool enabled) => Events.Add($"change:{enabled.ToString().ToLowerInvariant()}");
    public void SetUpgradeDeleteEnabled(bool enabled) => Events.Add($"delete:{enabled.ToString().ToLowerInvariant()}");
    public void SetUpdateFileTypeIndex(int itemIndex) => Events.Add($"filetype:{itemIndex}");
    public void SetClientSaveDirectoryIndex(int itemIndex) { DirectoryIndex = itemIndex; Events.Add($"directory-index:{itemIndex}"); }
    public void SetClientSaveDirectoryText(string text) { DirectoryText = text; Events.Add($"directory-text:{text}"); }
    public void SetUpgradeFileNameText(string text) => Events.Add($"filename:{text}");
    public void SetUpgradeDownloadUrlText(string text) => Events.Add($"url:{text}");
    public void SetUpgradeFileMD5Text(string text) => Events.Add($"md5:{text}");
}
