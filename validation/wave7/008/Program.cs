using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new FakeHost();
FileListFormCreateHandler.Execute(host);

Assert(host.Events.Take(5).SequenceEqual(new[]
{
    "page:Wzl", "get-page:Wzl", "save-visible:False", "get-page:Wzl", "password-visible:False"
}), "active page is set before both visibility checks");
Assert(host.Events[5] == "save-enabled:False" && host.Events[6] == "pak-size:32",
    "save is disabled before Pak node size is set");
Assert(host.FileTreeRows.SequenceEqual(new[]
{
    (FileListTree.Wzl, (nint)1),
    (FileListTree.Wav, (nint)2),
    (FileListTree.Map, (nint)3),
    (FileListTree.Other, (nint)4)
}), "low byte object-kind dispatch and user-data index are preserved; kind zero is skipped");
Assert(host.Events.IndexOf("add-password-node:1") < host.Events.IndexOf("filename:1:encrypted-good") &&
       host.Events.IndexOf("plain:1:") < host.Events.IndexOf("cipher-read:encrypted-good"),
    "password node is allocated and initialized before dictionary value lookup");
Assert(host.PasswordRows[1].CheckFlag == 1 && host.PasswordRows[2].CheckFlag == 0 && host.PasswordRows[3].CheckFlag == 0,
    "encrypted check succeeds, encrypted exceptions clear the flag, and empty values use GEEM2");
Assert(host.Events.Contains("decrypt:cipher-good:CHINA") && host.Events.Contains("check:empty-default:GEEM2"),
    "encrypted and empty-password verification use their respective source keys");
Assert(host.Events.IndexOf("pak-sort-column:1") < host.Events.IndexOf("pak-sort-direction:True") &&
       host.Events.IndexOf("pak-sort-direction:True") < host.Events.IndexOf("pak-sort:1:True:False"),
    "Pak header fields are set before sorting once");
Assert(host.CountCaptions.SequenceEqual(new[]
{
    (FileListTree.Wzl, "文件数量: 1"),
    (FileListTree.Pak, "文件数量: 3"),
    (FileListTree.Map, "文件数量: 1"),
    (FileListTree.Wav, "文件数量: 1"),
    (FileListTree.Other, "文件数量: 1")
}), "five root counts are queried and written in source order");
Assert(host.Events.IndexOf("caption:Wzl") < host.Events.IndexOf("root-count:Pak") &&
       host.Events.IndexOf("caption:Other") == host.Events.Count - 1,
    "each root count is read immediately before its caption assignment");

var fallbackFailure = new FakeHost { ThrowOnEmptyPasswordCheck = true };
bool fallbackExceptionPropagated = false;
try { FileListFormCreateHandler.Execute(fallbackFailure); }
catch (InvalidOperationException ex) when (ex.Message == "fallback verify") { fallbackExceptionPropagated = true; }
Assert(fallbackExceptionPropagated, "empty-password verification exception is outside the Delphi catch block");
Assert(!fallbackFailure.Events.Any(e => e.StartsWith("pak-sort:", StringComparison.Ordinal)),
    "fallback verification failure prevents subsequent sorting and count labels");

var enumerationFailure = new FakeHost { ThrowOnGetFileNameAt = 2 };
bool fileListExceptionPropagated = false;
try { FileListFormCreateHandler.Execute(enumerationFailure); }
catch (InvalidOperationException ex) when (ex.Message == "file index") { fileListExceptionPropagated = true; }
Assert(fileListExceptionPropagated, "shared file list access errors propagate");
Assert(enumerationFailure.FileTreeRows.SequenceEqual(new[] { (FileListTree.Wzl, (nint)1) }),
    "file tree rows added before the failing shared-list access remain present");
Assert(!enumerationFailure.Events.Any(e => e.StartsWith("pak-size:", StringComparison.Ordinal)) ||
       enumerationFailure.Events.IndexOf("pak-size:32") < enumerationFailure.Events.IndexOf("file-index:2"),
    "initialization operations and partial file-list updates keep source order");

Console.WriteLine("Wave7 FileList FormCreate compatibility checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

sealed class PasswordRow
{
    public string FileName { get; set; } = string.Empty;
    public string Plain { get; set; } = string.Empty;
    public string Cipher { get; set; } = string.Empty;
    public byte CheckFlag { get; set; }
}

sealed class FakeHost : IFileListFormCreateHost
{
    private FileListPage _page = FileListPage.Pak;
    private readonly Dictionary<string, string> _passwords = new(StringComparer.Ordinal)
    {
        ["encrypted-good"] = "cipher-good",
        ["encrypted-fail"] = "cipher-fail",
        ["empty-default"] = string.Empty
    };
    private int _nextRow;

    public List<string> Events { get; } = new();
    public List<(FileListTree Tree, nint UserData)> FileTreeRows { get; } = new();
    public List<(FileListTree Tree, string Caption)> CountCaptions { get; } = new();
    public Dictionary<int, PasswordRow> PasswordRows { get; } = new();
    public int? ThrowOnGetFileNameAt { get; init; }
    public bool ThrowOnEmptyPasswordCheck { get; init; }

    public void SetActivePage(FileListPage page) { _page = page; Events.Add($"page:{page}"); }
    public FileListPage GetActivePage() { Events.Add($"get-page:{_page}"); return _page; }
    public void SetSaveVisible(bool visible) => Events.Add($"save-visible:{visible}");
    public void SetLoadPasswordVisible(bool visible) => Events.Add($"password-visible:{visible}");
    public void SetSaveEnabled(bool enabled) => Events.Add($"save-enabled:{enabled}");
    public void SetPakNodeDataSize(int size) => Events.Add($"pak-size:{size}");

    public int SharedFileNameCount => 5;
    public SharedFileNameEntry GetSharedFileName(int index)
    {
        Events.Add($"file-index:{index}");
        if (ThrowOnGetFileNameAt == index) throw new InvalidOperationException("file index");
        nint kind = index switch { 0 => (nint)0, 1 => (nint)257, 2 => (nint)2, 3 => (nint)3, _ => (nint)260 };
        return new SharedFileNameEntry($"file-{index}", kind);
    }

    public void AddFileTreeChild(FileListTree tree, nint userData)
    {
        FileTreeRows.Add((tree, userData));
        Events.Add($"add-file:{tree}:{userData}");
    }

    public IEnumerable<string> EnumeratePakPasswordKeys()
    {
        Events.Add("enumerate-keys");
        return _passwords.Keys;
    }

    public object AddPakPasswordChild()
    {
        int row = ++_nextRow;
        PasswordRows.Add(row, new PasswordRow());
        Events.Add($"add-password-node:{row}");
        return row;
    }

    private PasswordRow Row(object node) => PasswordRows[(int)node];
    public void SetPakPasswordFileName(object node, string fileName)
    { Row(node).FileName = fileName; Events.Add($"filename:{node}:{fileName}"); }
    public void SetPakPasswordPlainText(object node, string plainText)
    { Row(node).Plain = plainText; Events.Add($"plain:{node}:{plainText}"); }
    public string GetPakPasswordCipher(string fileName)
    { Events.Add($"cipher-read:{fileName}"); return _passwords[fileName]; }
    public void SetPakPasswordCipher(object node, string cipherText)
    { Row(node).Cipher = cipherText; Events.Add($"cipher:{node}:{cipherText}"); }
    public string DecryptPassword(string cipherText, string key)
    {
        Events.Add($"decrypt:{cipherText}:{key}");
        if (cipherText == "cipher-fail") throw new InvalidOperationException("decrypt");
        return "plain-good";
    }
    public bool CheckPakPassword(string fileName, string plainTextPassword)
    {
        Events.Add($"check:{fileName}:{plainTextPassword}");
        if (ThrowOnEmptyPasswordCheck && plainTextPassword == "GEEM2")
            throw new InvalidOperationException("fallback verify");
        return fileName == "encrypted-good";
    }
    public void SetPakPasswordCheckFlag(object node, byte flag)
    { Row(node).CheckFlag = flag; Events.Add($"check-flag:{node}:{flag}"); }

    public void SetPakSortColumn(int column) => Events.Add($"pak-sort-column:{column}");
    public void SetPakSortAscending(bool ascending) => Events.Add($"pak-sort-direction:{ascending}");
    public void SortPakTree(int column, bool ascending, bool checkParents) =>
        Events.Add($"pak-sort:{column}:{ascending}:{checkParents}");
    public int GetRootNodeCount(FileListTree tree)
    {
        Events.Add($"root-count:{tree}");
        return tree switch
        {
            FileListTree.Wzl => 1,
            FileListTree.Pak => 3,
            FileListTree.Map => 1,
            FileListTree.Wav => 1,
            FileListTree.Other => 1,
            _ => throw new ArgumentOutOfRangeException(nameof(tree))
        };
    }
    public void SetCountCaption(FileListTree tree, string caption)
    { CountCaptions.Add((tree, caption)); Events.Add($"caption:{tree}"); }
}



