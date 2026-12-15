using GameOfGeeM2.CSharp.GameCenter;
using System.Windows.Forms;

ApplicationConfiguration.Initialize();
var ini = new RecordingIni();
var host = new Host(ini);
using var form = new GameCenterMainForm(host);
Check(!form.AutoStartChecked, "auto-start defaults to unchecked before initialization");
form.SetAutoStart(true);
Check(form.AutoStartChecked, "SetAutoStart updates the form state");
Check(ini.LastPath == @"C:\GameCenter\BackConfig.txt", "SetAutoStart opens BackConfig.txt beside the executable");
Check(ini.Writes.Count == 1 && ini.Writes[0] == ("Setup", "AutoStart", true),
    "SetAutoStart writes Setup/AutoStart immediately");
form.SetAutoStart(false);
Check(!form.AutoStartChecked && ini.Writes[^1] == ("Setup", "AutoStart", false),
    "disabling auto-start persists false immediately");
Console.WriteLine("GameCenter auto-start persistence checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class Host(RecordingIni ini) : IGameCenterMainHost
{
    public GameCenterConfig Config { get; } = new();
    public IGShareIniReader MainConfigReader { get; } = ini;
    public IGameCenterMainIni OpenIni(string path) { ini.LastPath = path; return ini; }
    public void DeleteFile(string path) { }
    public string ExecutableDirectory => @"C:\GameCenter";
    public string VersionText => "test";
    public IList<GameCenterBackupTask> BackupTasks { get; } = new List<GameCenterBackupTask>();
    public uint GetTickCount() => 0;
    public void AddLog(string message) { }
    public void RefreshConsole() { }
    public void LoadClearConfiguration() { }
    public void ToggleGameServer() { }
    public bool Confirm(string message, string caption) => true;
    public void ClearBackupTasks() { BackupTasks.Clear(); }
    public void CloseForm() { }
    public void DisposeBackupManager() { }
    public string DatabaseBackupDirectory => @"C:\Backup";
    public string DatabaseSourceDirectory => @"C:\DB";
    public string LoginIdSourceDirectory => @"C:\IDs";
    public DatabasePreparationResult PrepareDatabase() => DatabasePreparationResult.Ready;
    public void ShowError(string message, string caption) { }
    public void StartBackupTasks() { }
}

sealed class RecordingIni : IGShareIniReader, IGameCenterMainIni
{
    private readonly Dictionary<(string Section, string Key), string> _values = new();
    public string? LastPath { get; set; }
    public List<(string Section, string Key, bool Value)> Writes { get; } = new();
    public string ReadString(string section, string key, string defaultValue) => _values.GetValueOrDefault((section, key), defaultValue);
    public int ReadInteger(string section, string key, int defaultValue) => int.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) => bool.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
    public IReadOnlyList<string> ReadSections() => Array.Empty<string>();
    public void WriteInteger(string section, string key, int value) => _values[(section, key)] = value.ToString();
    public void WriteBool(string section, string key, bool value) { _values[(section, key)] = value.ToString(); Writes.Add((section, key, value)); }
    public void WriteString(string section, string key, string value) => _values[(section, key)] = value;
}
