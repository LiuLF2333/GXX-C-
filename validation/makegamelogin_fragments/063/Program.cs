using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new TestHost { DirectoryIndex = -1 };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Messages.SequenceEqual(new[] { TFrmMain_btnUpgradeChgClick.SelectDirectoryMessage }), "validation order begins with directory");
Check(host.Events.SequenceEqual(new[] { "message:" + TFrmMain_btnUpgradeChgClick.SelectDirectoryMessage }), "invalid directory stops before selection");
Check(host.SelectedReads == 0, "selection is not read before validation passes");

host = new TestHost { DirectoryIndex = 0, Name = "  \t ", Url = "url" };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Messages.Single() == TFrmMain_btnUpgradeChgClick.FileNameRequiredMessage && host.SelectedReads == 0, "empty name rejected second");

host = new TestHost { DirectoryIndex = 0, Name = " file.bin ", Url = "  \t", Md5 = "  md5 raw  " };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Messages.Single() == TFrmMain_btnUpgradeChgClick.DownloadUrlRequiredMessage && host.SelectedReads == 0, "empty URL rejected third");

host = new TestHost { DirectoryIndex = 3, Name = "  \u00A0file.bin\u00A0  ", Url = "  \u00A0https://host/file\u00A0  ", Md5 = "  md5 raw  ", TypeIndex = 258 };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Info.FileType == 2, "Delphi byte cast truncates index");
Check(host.Info.SaveDir == "custom\\", "directory index 3 appends backslash");
Check(host.Info.FileName == "\u00A0file.bin\u00A0" && host.Info.DownloadUrl == "\u00A0https://host/file\u00A0", "ASCII edges trimmed while NBSP is preserved like SysUtils.Trim");
Check(host.Info.MD5 == "  md5 raw  ", "MD5 remains untrimmed");
Check(host.Events.SequenceEqual(new[] { "rebuild", "button:false", "resources:true" }), "success side effect order");

host = new TestHost { DirectoryIndex = 1, Name = "name", Url = "url", DirectoryText = "dir" };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Info.SaveDir == "dir", "only directory index 3 adds slash");
Check(host.Events.SequenceEqual(new[] { "rebuild", "button:false", "resources:true" }), "successful update sequence");

host = new TestHost { DirectoryIndex = 0, Name = "\u00A0", Url = "\u00A0" };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Info.FileName == "\u00A0" && host.Info.DownloadUrl == "\u00A0", "NBSP-only name and URL remain non-empty under SysUtils.Trim");

host = new TestHost { DirectoryIndex = 0, Name = "name", Url = "url", UseNullSelection = true };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.SelectedReads == 1 && host.Events.Count == 0 && host.Info.FileName == "old", "nil selection exits without mutation or followup");

host = new TestHost { DirectoryIndex = 0, Name = "name", Url = "url", UseNullRecord = true };
TFrmMain_btnUpgradeChgClick.Execute(host);
Check(host.Events.Count == 0 && host.Info.FileName == "old", "nil bound record exits without mutation or followup");

Console.WriteLine("MGL fragment 063 behavior checks passed.");

sealed class TestHost : ITFrmMainUpgradeChangeHost
{
    public string Name { get; init; } = "name";
    public string Url { get; init; } = "url";
    public string Md5 { get; init; } = "md5";
    public int DirectoryIndex { get; init; } = 0;
    public string DirectoryText { get; init; } = "custom";
    public int TypeIndex { get; init; } = 1;
    public UpgradeChangeInfo Info { get; } = new() { FileName = "old" };
    public bool UseNullRecord { get; init; }
    public bool UseNullSelection { get; init; }
    public List<string> Messages { get; } = new();
    public List<string> Events { get; } = new();
    public int SelectedReads { get; private set; }

    public string FileNameText => Name;
    public string DownloadUrlText => Url;
    public string FileMD5Text => Md5;
    public int ClientSaveDirectoryIndex => DirectoryIndex;
    public string ClientSaveDirectoryText => DirectoryText;
    public int UpdateFileTypeIndex => TypeIndex;
    public UpgradeChangeListItem? SelectedUpgrade
    {
        get
        {
            SelectedReads++;
            return UseNullSelection ? null : new UpgradeChangeListItem(UseNullRecord ? null : Info);
        }
    }

    public void ShowQuestion(string message, string caption, uint messageBoxFlags)
    {
        Check(caption == TFrmMain_btnUpgradeChgClick.MessageCaption, "message caption");
        Check(messageBoxFlags == TFrmMain_btnUpgradeChgClick.MessageBoxIconQuestion, "message flags");
        Messages.Add(message);
        Events.Add("message:" + message);
    }

    public void RebuildUpgradeList() => Events.Add("rebuild");
    public void SetChangeButtonEnabled(bool enabled) => Events.Add("button:" + enabled.ToString().ToLowerInvariant());
    public void SetResourcesChanged(bool changed) => Events.Add("resources:" + changed.ToString().ToLowerInvariant());

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
