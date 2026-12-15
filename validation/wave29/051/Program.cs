using System.Globalization;
using GameOfGeeM2.CSharp.GameCenter;
using GameOfGeeM2.CSharp.GameCenter.App;

var config = new GameCenterConfig
{
    GameDirectory = @"D:\Old\",
    SqliteDbName = @"D:\Old\Mud2\DB\server.db"
};
var main = new ProbeIni();
main.SetSection("ClearServer", "MyGetTxt", "MyGetFile");
main.WriteString("ClearServer", "MyGetTxt", @"D:\Old\Logs");
main.WriteString("ClearServer", "MyGetFile", @"D:\Elsewhere\Keep.txt");

var opened = new Dictionary<string, ProbeIni>(StringComparer.OrdinalIgnoreCase);
var fileChecks = new List<string>();
var messages = new List<(string Message, string Caption)>();
var errors = new List<(string Message, string Caption)>();
bool accept = true;
string? confirmationText = null;
string? confirmationCaption = null;
ProbeIni Open(string path)
{
    if (!opened.TryGetValue(path, out ProbeIni? ini))
    {
        ini = new ProbeIni();
        opened.Add(path, ini);
        if (path.Equals(@"C:\Game\BackList.txt", StringComparison.OrdinalIgnoreCase))
        {
            ini.WriteString("0", "Source", @"D:\Old\DBServer\DB");
            ini.WriteString("0", "Save", @"D:\Old\Backup");
        }
    }
    return ini;
}

var controller = new GameCenterPathSetupController(
    config,
    main,
    @"C:\Game",
    path => { fileChecks.Add(path); return true; },
    Open,
    (message, caption) =>
    {
        confirmationText = message;
        confirmationCaption = caption;
        return accept;
    },
    (message, caption) => errors.Add((message, caption)),
    (message, caption) => messages.Add((message, caption)));

Check(controller.Execute(), "accepted path setup completes");
Check(confirmationText == "是否要将服务器目录设置为 C:\\Game\\ ?" && confirmationCaption == "确认信息",
    "confirmation text and caption match Delphi");
Check(config.SqliteDbName == @"C:\Game\Mud2\DB\server.db", "SQLite path is rebased in memory");
Check(main.ReadString("GameConf", "GameDirectory", "") == @"C:\Game\", "main game root is persisted");
Check(main.ReadString("ClearServer", "MyGetTxt", "") == @"C:\Game\Logs", "ClearServer value is rebased");
Check(main.ReadString("ClearServer", "MyGetFile", "") == @"D:\Elsewhere\Keep.txt", "unrelated ClearServer value is retained");
ProbeIni backup = opened[@"C:\Game\BackList.txt"];
Check(backup.ReadString("0", "Source", "") == @"C:\Game\DBServer\DB", "BackList Source is rebased");
Check(backup.ReadString("0", "Save", "") == @"C:\Game\Backup", "BackList Save is rebased");
Check(fileChecks.Count == 5, "all optional server files are checked in source order");
Check(errors.Count == 0 && messages.Count == 1 && messages[0].Caption == "成功",
    "success is reported once and no error is reported");
Check(messages[0].Message == "已成功将服务器目录设置为 C:\\Game\\" + Environment.NewLine + Environment.NewLine + "请重新启动引擎控制台生效",
    "success message matches Delphi");

int checksBeforeCancel = fileChecks.Count;
accept = false;
Check(!controller.Execute(), "declined operation is cancelled");
Check(fileChecks.Count == checksBeforeCancel && messages.Count == 1,
    "declined operation performs no persistence and shows no success message");

string iniPath = Path.Combine(Path.GetTempPath(), "gamecenter-key-enum-" + Guid.NewGuid().ToString("N") + ".ini");
try
{
    File.WriteAllText(iniPath, "[ClearServer]" + Environment.NewLine + "MyGetTxt=C:\\Logs" + Environment.NewLine + "MyGetFile=C:\\Files" + Environment.NewLine);
    var windowsIni = new GameCenterWindowsIniFile(iniPath);
    Check(windowsIni is IGameCenterSectionKeyReader, "production profile INI adapter implements key enumeration");
    var keys = ((IGameCenterSectionKeyReader)windowsIni).ReadSectionKeys("ClearServer");
    Check(keys.SequenceEqual(new[] { "MyGetTxt", "MyGetFile" }),
        "production Win32 adapter returns key names without their values");
}
finally
{
    File.Delete(iniPath);
}

Console.WriteLine("GameCenter path setup controller and profile-INI key enumeration checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class ProbeIni : IGameCenterMainIni, IGameCenterSectionKeyReader
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    private readonly Dictionary<string, string[]> _sections = new(StringComparer.OrdinalIgnoreCase);

    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, string.Empty), CultureInfo.InvariantCulture, out int value) ? value : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) => ReadInteger(section, key, defaultValue ? 1 : 0) != 0;
    public string ReadString(string section, string key, string defaultValue) =>
        _values.TryGetValue((section, key), out string? value) ? value : defaultValue;
    public IReadOnlyList<string> ReadSections() => _values.Keys.Select(item => item.Section).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString(CultureInfo.InvariantCulture));
    public void WriteBool(string section, string key, bool value) => WriteInteger(section, key, value ? 1 : 0);
    public void WriteString(string section, string key, string value) => _values[(section, key)] = value;
    public IReadOnlyList<string> ReadSectionKeys(string section) =>
        _sections.TryGetValue(section, out string[]? keys) ? keys : Array.Empty<string>();
    public void SetSection(string section, params string[] keys) => _sections[section] = keys;
}
