using System.Globalization;
using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var fs = new FakeFileSystem();
fs.Add("C:\\Mir\\Data\\", Files(("Hero.WIL", false), ("Hero.WZL", false), ("root.PAK", false), ("only.TXT", false)));
fs.Add("C:\\Mir\\MyRes\\Graphics\\", Files(("gfx.wil", false), ("packs", true), ("sprite.png", false)));
fs.Add("C:\\Mir\\MyRes\\Graphics\\packs\\", Files(("inside.WZL", false), ("pak1.PAK", false), ("deep", true)));
fs.Add("C:\\Mir\\MyRes\\Graphics\\packs\\deep\\", Files(("deep.PAK", false), ("readme.wil", false)));
fs.Add("C:\\Mir\\MyRes\\Data\\", Files(("direct.PAK", false), ("single.dat", false), ("node", true)));
fs.Add("C:\\Mir\\MyRes\\Data\\node\\", Files(("nested.wil", false), ("nested.wix", false), ("nested.xml", false)));
fs.Add("C:\\Mir\\MyRes\\Map\\", Files(("map.PAK", false), ("map.map", false), ("tiles", true)));
fs.Add("C:\\Mir\\MyRes\\Map\\tiles\\", Files(("tile.wzx", false), ("tile.idx", false)));
fs.Add("C:\\Mir\\MyRes\\Wav\\", Files(("music.WAV", false), ("sound.WIS", false), ("tone.wav", false)));

var controls = new FakeControls(selectsDirectory: true, selectedDirectory: "C:\\Mir");
var host = new FakeHost("MyRes", fs, controls);
host.ClientFileList(0).Add("stale.wil");
host.ClientFileList(1).Add("stale.wzl");
host.ClientFileList(2).Add("stale.pak");
host.ClientFileList(3).Add("stale.data");
host.ClientFileList(4).Add("stale.map");
host.ClientFileList(5).Add("stale.wav");

TFrmFilesDlg_ButtonLoadFileClick.Execute(host);

Check(controls.DialogCalls.SequenceEqual(new[]
{
    (TFrmFilesDlg_ButtonLoadFileClick.DirectoryDialogCaption, "", TFrmFilesDlg_ButtonLoadFileClick.BrowseDialogOptions, new IntPtr(1234))
}), "directory dialog caption, empty initial directory, 0x51 options and owner HWND");
Check(fs.EnumerationCalls.SequenceEqual(new[]
{
    "C:\\Mir\\Data\\", "C:\\Mir\\MyRes\\Graphics\\", "C:\\Mir\\MyRes\\Graphics\\packs\\",
    "C:\\Mir\\MyRes\\Graphics\\packs\\deep\\", "C:\\Mir\\MyRes\\Graphics\\",
    "C:\\Mir\\MyRes\\Graphics\\packs\\", "C:\\Mir\\MyRes\\Graphics\\packs\\deep\\",
    "C:\\Mir\\Data\\", "C:\\Mir\\MyRes\\Data\\", "C:\\Mir\\MyRes\\Data\\", "C:\\Mir\\MyRes\\Data\\node\\",
    "C:\\Mir\\MyRes\\Map\\", "C:\\Mir\\MyRes\\Map\\tiles\\", "C:\\Mir\\MyRes\\Wav\\"
}), "eight scans preserve traversal and call order; recursive scans enumerate children depth-first: " + string.Join(" | ", fs.EnumerationCalls));
Check(host.ClientFileList(0).SequenceEqual(new[] { "C:\\Mir\\Data\\Hero.WIL", "C:\\Mir\\MyRes\\Graphics\\gfx.wil", "C:\\Mir\\MyRes\\Graphics\\packs\\deep\\readme.wil" }),
    "WIL list contains only matching files from kind 1 searches");
Check(host.ClientFileList(1).SequenceEqual(new[] { "C:\\Mir\\Data\\Hero.WZL", "C:\\Mir\\MyRes\\Graphics\\packs\\inside.WZL" }),
    "WZL list contains only matching files from kind 1 searches");
Check(host.ClientFileList(2).SequenceEqual(new[]
{
    "C:\\Mir\\MyRes\\Graphics\\packs\\pak1.PAK", "C:\\Mir\\MyRes\\Graphics\\packs\\deep\\deep.PAK",
    "C:\\Mir\\Data\\root.PAK", "C:\\Mir\\MyRes\\Data\\direct.PAK"
}), "PAK collection includes Graphics recursive, Data nonrecursive, resource Data nonrecursive; resource directories are not traversed for PAK: " + string.Join(" | ", host.ClientFileList(2)));
Check(host.ClientFileList(3).SequenceEqual(new[] { "C:\\Mir\\MyRes\\Data\\single.dat", "C:\\Mir\\MyRes\\Data\\node\\nested.xml" }),
    "Data kind recursively excludes all six resource extensions");
Check(host.ClientFileList(4).SequenceEqual(new[] { "C:\\Mir\\MyRes\\Map\\map.map", "C:\\Mir\\MyRes\\Map\\tiles\\tile.idx" }),
    "Map kind recursively excludes all six resource extensions");
Check(host.ClientFileList(5).SequenceEqual(new[] { "C:\\Mir\\MyRes\\Wav\\music.WAV", "C:\\Mir\\MyRes\\Wav\\tone.wav" }),
    "Wav kind recursively excludes .WIS but accepts ordinary audio extensions");
Check(controls.MemoRefreshOrder.SequenceEqual(new[]
{
    (ClientFileMemo.Wil, "C:\\Mir\\Data\\Hero.WIL"), (ClientFileMemo.Wil, "C:\\Mir\\MyRes\\Graphics\\gfx.wil"),
    (ClientFileMemo.Wil, "C:\\Mir\\MyRes\\Graphics\\packs\\deep\\readme.wil"),
    (ClientFileMemo.Wzl, "C:\\Mir\\Data\\Hero.WZL"), (ClientFileMemo.Wzl, "C:\\Mir\\MyRes\\Graphics\\packs\\inside.WZL"),
    (ClientFileMemo.ResourcesData, "C:\\Mir\\MyRes\\Data\\single.dat"),
    (ClientFileMemo.ResourcesData, "C:\\Mir\\MyRes\\Data\\node\\nested.xml"),
    (ClientFileMemo.ResourcesMap, "C:\\Mir\\MyRes\\Map\\map.map"), (ClientFileMemo.ResourcesMap, "C:\\Mir\\MyRes\\Map\\tiles\\tile.idx"),
    (ClientFileMemo.ResourcesWav, "C:\\Mir\\MyRes\\Wav\\music.WAV"), (ClientFileMemo.ResourcesWav, "C:\\Mir\\MyRes\\Wav\\tone.wav")
}), "five memos are cleared/refilled in the original order; PAK list has no memo");
Check(controls.ClearedMemos.SequenceEqual(new[] { ClientFileMemo.Wil, ClientFileMemo.Wzl, ClientFileMemo.ResourcesData, ClientFileMemo.ResourcesMap, ClientFileMemo.ResourcesWav }),
    "memo clear order");
Check(controls.SaveExtraConfigCalls == 1, "SaveExtraConfig follows memo refresh exactly once");

var cancelFs = new FakeFileSystem();
var cancelControls = new FakeControls(selectsDirectory: false, selectedDirectory: "ignored");
var cancelHost = new FakeHost("Res", cancelFs, cancelControls);
cancelHost.ClientFileList(0).Add("old.wil");
TFrmFilesDlg_ButtonLoadFileClick.Execute(cancelHost);
Check(cancelFs.EnumerationCalls.Count == 0 && cancelHost.ClientFileList(0).SequenceEqual(new[] { "old.wil" }) &&
      cancelControls.ClearedMemos.Count == 0 && cancelControls.SaveExtraConfigCalls == 0,
    "cancel exits before clearing lists, scanning files, refreshing memos, and saving");

var emptyDirFs = new FakeFileSystem();
var emptyDirControls = new FakeControls(selectsDirectory: true, selectedDirectory: "C:\\Empty");
var emptyDirHost = new FakeHost("Res", emptyDirFs, emptyDirControls);
TFrmFilesDlg_ButtonLoadFileClick.Execute(emptyDirHost);
Check(emptyDirFs.EnumerationCalls.Count == 8 && emptyDirHost.AllClientFileLists.All(list => list.Count == 0),
    "failed FindFirst directories are skipped while all eight collection calls still occur");
Check(emptyDirControls.SaveExtraConfigCalls == 1, "empty selections still refresh and save after successful dialog");

var pruneFs = new FakeFileSystem();
pruneFs.Add("D:\\Game\\Data\\", Files(("A.PAK", false), ("A.WIL", false), ("Other.WZL", false)));
pruneFs.Add("D:\\Game\\Res\\Graphics\\", Files(("same.PAK", false), ("same.wil", false), ("same.wzl", false)));
var pruneControls = new FakeControls(selectsDirectory: true, selectedDirectory: "D:\\Game");
var pruneHost = new FakeHost("Res", pruneFs, pruneControls);
TFrmFilesDlg_ButtonLoadFileClick.Execute(pruneHost);
Check(pruneHost.ClientFileList(0).SequenceEqual(new[] { "D:\\Game\\Data\\A.WIL", "D:\\Game\\Res\\Graphics\\same.wil" }) &&
      pruneHost.ClientFileList(1).SequenceEqual(new[] { "D:\\Game\\Data\\Other.WZL", "D:\\Game\\Res\\Graphics\\same.wzl" }),
    "legacy ExtractFilePath + ChangeFileExt duplicates the directory, so matching asset rows remain");

Console.WriteLine("MakeGameLogin fragment 011 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException($"Failed: {message}");
}

static IReadOnlyList<ClientFileSystemEntry> Files(params (string Name, bool IsDirectory)[] entries) =>
    entries.Select(entry => new ClientFileSystemEntry(entry.Name, entry.IsDirectory)).ToArray();

sealed class FakeFileSystem : IClientFileSystem
{
    private readonly Dictionary<string, IReadOnlyList<ClientFileSystemEntry>> _directories = new(StringComparer.Ordinal);
    public char DirectorySeparatorChar => '\\';
    public List<string> EnumerationCalls { get; } = new();
    public void Add(string directory, IReadOnlyList<ClientFileSystemEntry> entries) => _directories[directory] = entries;
    public IReadOnlyList<ClientFileSystemEntry>? EnumerateEntries(string directory)
    {
        EnumerationCalls.Add(directory);
        return _directories.GetValueOrDefault(directory);
    }
}

sealed class FakeHost(string resourceDirectory, IClientFileSystem fileSystem, ITFrmFilesDlgLoadControls controls)
    : ITFrmFilesDlgLoadHost
{
    private readonly List<string>[] _lists = Enumerable.Range(0, 6).Select(_ => new List<string>()).ToArray();
    public string ResourcesDirectoryName => resourceDirectory;
    public IClientFileSystem FileSystem => fileSystem;
    public IFilesConfigTextSemantics TextSemantics { get; } = new CurrentCultureFilesConfigTextSemantics(CultureInfo.InvariantCulture);
    public ITFrmFilesDlgLoadControls Controls => controls;
    public IEnumerable<List<string>> AllClientFileLists => _lists;
    public IList<string> ClientFileList(int index)
    {
        if (index is < 0 or > 5) index = 5;
        return _lists[index];
    }
}

sealed class FakeControls(bool selectsDirectory, string selectedDirectory) : ITFrmFilesDlgLoadControls
{
    public IntPtr OwnerWindowHandle => new(1234);
    public List<(string Caption, string InitialDirectory, int Options, IntPtr Owner)> DialogCalls { get; } = new();
    public List<ClientFileMemo> ClearedMemos { get; } = new();
    public List<(ClientFileMemo Memo, string Line)> MemoRefreshOrder { get; } = new();
    public int SaveExtraConfigCalls { get; private set; }
    public bool SelectDirectory(string caption, string initialDirectory, int optionsFlags, IntPtr ownerWindowHandle, out string selected)
    {
        DialogCalls.Add((caption, initialDirectory, optionsFlags, ownerWindowHandle));
        selected = selectedDirectory;
        return selectsDirectory;
    }
    public void ClearMemo(ClientFileMemo memo) => ClearedMemos.Add(memo);
    public void AddMemoLines(ClientFileMemo memo, IReadOnlyList<string> lines)
    {
        foreach (var line in lines) MemoRefreshOrder.Add((memo, line));
    }
    public void SaveExtraConfig() => SaveExtraConfigCalls++;
}
