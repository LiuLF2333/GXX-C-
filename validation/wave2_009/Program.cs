using GameOfGeeM2.CSharp.GameCenter;

Application.EnableVisualStyles();
var host = new Host();
using var form = new GameCenterMainForm(host);
Check(form.Initialize(), "initialization succeeds");
Check(form.IsOpen && form.StartTimerEnabled, "form opens and startup check is scheduled");
Check(form.MainPageIndex == 0 && form.SetupPageIndex == 0 && form.StartStatus == 0, "initial page and status reset");
Check(form.ClearServerOptionsChecked.Length == 15 && form.ClearServerOptionsChecked.All(x => x), "all clear options default checked");
Check(form.Text == "引擎控制台 - [D:\\Game]", "caption reflects configured game directory");
Check(host.BackupTasks.Count == 1 && host.BackupTasks[0].Mode == 2 && !host.BackupTasks[0].IsCompress, "BackList settings restored");

host.Sections = [];
form.SaveBackList();
Check(host.DeletedPath == "X:\\GameCenter\\BackList.txt" && host.Writes.Count == 7, "BackList rewrite and keys");
Check(host.Writes.Any(x => x == "0|BackMode|2"), "backup mode saved");

host.DatabaseResult = DatabasePreparationResult.Ready;
host.BackupTasks.Clear();
Check(form.OnStartupTimer(), "startup timer succeeds");
Check(host.BackupTasks.Count == 2, "default backup sources added when empty");
Check(host.BackupTasks.All(x => x.Hour == 6 && x.Start && x.IsCompress), "default backup policy");

host.BackupTasks.Clear();
form.StartStatus = 2;
host.ConfirmResult = true;
Check(!form.CanClose() && host.ToggleCalls == 1, "running game asks to stop and prevents close");
form.StartStatus = 0;
host.Config.HeroDatabaseOk = true;
host.ConfirmResult = false;
Check(!form.CanClose(), "cancel close confirmation");
host.ConfirmResult = true;
Check(form.CanClose(), "close when database is ready and user confirms with no backups");

host.DatabaseResult = DatabasePreparationResult.FailedSilently;
Check(!form.OnStartupTimer() && host.CloseCalls == 0, "silent database abort does not close form");
host.DatabaseResult = DatabasePreparationResult.FailedWithError;
Check(!form.OnStartupTimer() && host.CloseCalls == 1, "database error reports and closes form");

form.ReloadConfig();
Check(form.Text.Contains(host.Config.GameDirectory, StringComparison.Ordinal), "reload refreshes caption and config");
Console.WriteLine("GameCenter GMain lifecycle checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class Ini : IGameCenterMainIni
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Dictionary<string, string>> _writes = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Sections { get; set; } = [];
    public List<string> WriteEvents { get; } = [];
    public void Set(string section, string key, string value) => _values[$"{section}|{key}"] = value;
    public int ReadInteger(string section, string key, int defaultValue) => int.TryParse(Get(section, key, string.Empty), out int value) ? value : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) => bool.TryParse(Get(section, key, string.Empty), out bool value) ? value : defaultValue;
    public string ReadString(string section, string key, string defaultValue) => Get(section, key, defaultValue);
    public IReadOnlyList<string> ReadSections() => Sections;
    public void WriteInteger(string section, string key, int value) { WriteEvents.Add($"{section}|{key}|{value}"); Set(section, key, value.ToString()); }
    public void WriteBool(string section, string key, bool value) { WriteEvents.Add($"{section}|{key}|{value}"); Set(section, key, value.ToString()); }
    public void WriteString(string section, string key, string value) { WriteEvents.Add($"{section}|{key}|{value}"); Set(section, key, value); }
    private string Get(string section, string key, string fallback) => _values.GetValueOrDefault($"{section}|{key}", fallback);
}

sealed class Host : IGameCenterMainHost
{
    private readonly Ini _main = new();
    private readonly Ini _backup = new();
    private readonly Ini _backList = new();
    public GameCenterConfig Config { get; } = new() { GameDirectory = "D:\\Game" };
    public IGShareIniReader MainConfigReader { get; }
    public string ExecutableDirectory => "X:\\GameCenter";
    public string VersionText => "版本测试";
    public IList<GameCenterBackupTask> BackupTasks { get; } = new List<GameCenterBackupTask>();
    public string DatabaseBackupDirectory => "X:\\GameCenter\\数据备份\\";
    public string DatabaseSourceDirectory => "D:\\Game\\DBServer\\FDB\\";
    public string LoginIdSourceDirectory => "D:\\Game\\LoginSrv\\IDDB\\";
    public uint Tick { get; set; } = 1234;
    public uint GetTickCount() => Tick;
    public int ToggleCalls { get; private set; }
    public int CloseCalls { get; private set; }
    public int DisposeCalls { get; private set; }
    public bool ConfirmResult { get; set; } = true;
    public DatabasePreparationResult DatabaseResult { get; set; } = DatabasePreparationResult.Ready;
    public string? DeletedPath { get; private set; }
    public List<string> Writes => _backList.WriteEvents;
    public List<string> Sections { get => _backList.Sections; set => _backList.Sections = value; }
    public List<string> Logs { get; } = [];
    public Host()
    {
        MainConfigReader = new Reader();
        _backup.Set("Setup", "AutoStart", "true");
        _backList.Sections = ["0", "1"];
        _backList.Set("0", "Source", "D:\\one"); _backList.Set("0", "Save", "E:\\backups");
        _backList.Set("0", "Hour", "5"); _backList.Set("0", "Min", "15"); _backList.Set("0", "BackMode", "2");
        _backList.Set("0", "GetBack", "false"); _backList.Set("0", "IsCompress", "false");
        _backList.Set("1", "Source", string.Empty); _backList.Set("1", "Save", "E:\\ignore");
    }
    public IGameCenterMainIni OpenIni(string path) => path.EndsWith("BackConfig.txt") ? _backup : path.EndsWith("BackList.txt") ? _backList : _main;
    public void DeleteFile(string path) => DeletedPath = path;
    public void AddLog(string message) => Logs.Add(message);
    public void RefreshConsole() { }
    public void LoadClearConfiguration() { }
    public void ToggleGameServer() => ToggleCalls++;
    public bool Confirm(string message, string caption) => ConfirmResult;
    public void ClearBackupTasks() => BackupTasks.Clear();
    public void CloseForm() => CloseCalls++;
    public void DisposeBackupManager() => DisposeCalls++;
    public DatabasePreparationResult PrepareDatabase() => DatabaseResult;
    public void ShowError(string message, string caption) { }
    public void StartBackupTasks() { }
}

sealed class Reader : IGShareIniReader
{
    public string ReadString(string section, string key, string defaultValue) => defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) => defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) => defaultValue;
}
