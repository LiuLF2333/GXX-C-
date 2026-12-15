using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var ini = new ProbeIni();
ini.Set("ClearServer", "MyGetTxtNum", "2");
ini.Set("ClearServer", "MyGetTxt0", @"d:\MirServer\Logs\clear.txt");
ini.Set("ClearServer", "MyGetTxt1", @"C:\outside\clear.txt");
ini.Set("ClearServer", "MyGetFileNum", "1");
ini.Set("ClearServer", "MyGetFile0", @"D:\MIRSERVER\Cache\old.dat");
ini.Set("ClearServer", "MyGetDirNum", "1");
// Missing value must use Delphi's fallback text.

var lists = GameCenterClearServerConfigAdapter.RebaseAndPersist(
    ini, @"D:\MirServer\", @"E:\Game\");
Check(lists.TextFiles.Count == 2, "text list count");
Check(lists.TextFiles[0] == @"E:\Game\Logs\clear.txt", "text prefix is rebased");
Check(lists.TextFiles[1] == @"C:\outside\clear.txt", "non-root text path is preserved");
Check(lists.Files[0] == @"E:\Game\Cache\old.dat", "file prefix comparison ignores case");
Check(lists.Directories[0] == GameCenterClearServerConfigAdapter.MissingEntryText,
    "missing directory entry uses Delphi fallback");
Check(ini.Get("ClearServer", "MyGetTxt0") == @"E:\Game\Logs\clear.txt",
    "rebased text path is persisted");
Check(ini.Get("ClearServer", "MyGetTxt1") == @"C:\outside\clear.txt",
    "preserved text path is persisted");
Check(ini.Get("ClearServer", "MyGetFile0") == @"E:\Game\Cache\old.dat",
    "rebased file path is persisted");
Check(ini.Get("ClearServer", "MyGetDir0") == GameCenterClearServerConfigAdapter.MissingEntryText,
    "fallback directory path is persisted");

var emptyOld = new ProbeIni();
emptyOld.Set("ClearServer", "MyGetTxtNum", "1");
emptyOld.Set("ClearServer", "MyGetTxt0", "relative.txt");
var emptyOldLists = GameCenterClearServerConfigAdapter.RebaseAndPersist(
    emptyOld, string.Empty, @"E:\Game\");
Check(emptyOldLists.TextFiles[0] == @"E:\Game\relative.txt",
    "empty old root prepends new root for ClearServer entries");
Check(emptyOld.Get("ClearServer", "MyGetTxt0") == @"E:\Game\relative.txt",
    "empty old root result is persisted");

var empty = new ProbeIni();
var emptyLists = GameCenterClearServerConfigAdapter.Read(empty);
Check(emptyLists.TextFiles.Count == 0 && emptyLists.Files.Count == 0 && emptyLists.Directories.Count == 0,
    "zero counts yield empty lists");
Check(empty.Writes.Count == 0, "zero counts produce no writes");

var saveIni = new ProbeIni();
var saveLists = new GameCenterClearServerPathLists();
saveLists.TextFiles.Add("a.txt");
saveLists.TextFiles.Add("b.txt");
saveLists.Files.Add("cache.dat");
GameCenterClearServerConfigAdapter.Save(saveIni, saveLists);
Check(saveIni.Get("ClearServer", "MyGetTxtNum") == "2", "save writes text count first");
Check(saveIni.Get("ClearServer", "MyGetTxt0") == "a.txt" && saveIni.Get("ClearServer", "MyGetTxt1") == "b.txt",
    "save writes text entries in order");
Check(saveIni.Get("ClearServer", "MyGetFileNum") == "1" && saveIni.Get("ClearServer", "MyGetFile0") == "cache.dat",
    "save writes file count and entry");
Check(saveIni.Get("ClearServer", "MyGetDirNum") == "0", "save writes zero directory count");
Check(saveIni.Writes[0].Key == "MyGetTxtNum" && saveIni.Writes[1].Key == "MyGetTxt0",
    "save preserves Delphi count-before-items order");

Console.WriteLine("GameCenter ClearServer config checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ProbeIni : IGameCenterMainIni
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public List<(string Section, string Key, string Value)> Writes { get; } = new();

    public void Set(string section, string key, string value) => _values[(section, key)] = value;
    public string Get(string section, string key) => _values[(section, key)];
    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) =>
        bool.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
    public string ReadString(string section, string key, string defaultValue) =>
        _values.TryGetValue((section, key), out var value) ? value : defaultValue;
    public IReadOnlyList<string> ReadSections() => Array.Empty<string>();
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString());
    public void WriteBool(string section, string key, bool value) => WriteString(section, key, value.ToString());
    public void WriteString(string section, string key, string value)
    {
        _values[(section, key)] = value;
        Writes.Add((section, key, value));
    }
}
