using System.Net.Sockets;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Operations exposed by a Delphi-compatible INI file adapter.</summary>
public interface IGameCenterMainIni
{
    int ReadInteger(string section, string key, int defaultValue);
    bool ReadBool(string section, string key, bool defaultValue);
    string ReadString(string section, string key, string defaultValue);
    IReadOnlyList<string> ReadSections();
    void WriteInteger(string section, string key, int value);
    void WriteBool(string section, string key, bool value);
    void WriteString(string section, string key, string value);
}

public sealed class GameCenterBackupTask
{
    private string _sourceDirectory = string.Empty;
    private string _destDirectory = string.Empty;

    /// <summary>
    /// Delphi TBackUpTask.SetSourceDirectory stores a non-empty value through
    /// IncludeTrailingPathDelimiter.  Keeping the normalization in the model
    /// is important because rows are also edited directly by WinForms hosts,
    /// bypassing GMain's persistence helpers.
    /// </summary>
    public string SourceDirectory
    {
        get => _sourceDirectory;
        set => _sourceDirectory = IncludeTrailingPathDelimiter(value);
    }

    /// <summary>Delphi-compatible trailing separator normalization for destinations.</summary>
    public string DestDirectory
    {
        get => _destDirectory;
        set => _destDirectory = IncludeTrailingPathDelimiter(value);
    }
    public int Hour { get; set; }
    public int Minute { get; set; }
    public int Mode { get; set; }
    public bool Start { get; set; } = true;
    public bool IsCompress { get; set; } = true;
    public int BackupCount { get; set; }
    public int FailCount { get; set; }

    private static string IncludeTrailingPathDelimiter(string? value)
    {
        // Delphi ShortString/string assignment treats nil as an empty string;
        // preserving that behavior avoids introducing nullable host failures.
        if (string.IsNullOrEmpty(value)) return string.Empty;
        return value[^1] is '\\' or '/' ? value : value + "\\";
    }
}

/// <summary>
/// Host boundary for the main-form lifecycle. INI path resolution, live service startup,
/// database validation, backup execution, dialogs, and VCL application hooks belong to the host.
/// </summary>
public interface IGameCenterMainHost
{
    GameCenterConfig Config { get; }
    IGShareIniReader MainConfigReader { get; }
    IGameCenterMainIni OpenIni(string path);
    void DeleteFile(string path);
    string ExecutableDirectory { get; }
    string VersionText { get; }
    IList<GameCenterBackupTask> BackupTasks { get; }
    /// <summary>
    /// Refreshes the host's backup-task projection after the persisted list changes.
    /// Delphi calls <c>RefBackListToView</c> immediately after loading and after
    /// creating the default rows.  A default no-op keeps existing lightweight
    /// hosts source-compatible while allowing WinForms hosts to update their list view.
    /// </summary>
    void RefreshBackupTasks() { }
    uint GetTickCount();
    void AddLog(string message);
    void RefreshConsole();
    void LoadClearConfiguration();
    void ToggleGameServer();
    bool Confirm(string message, string caption);
    void ClearBackupTasks();
    void CloseForm();
    void DisposeBackupManager();
    string DatabaseBackupDirectory { get; }
    string DatabaseSourceDirectory { get; }
    string LoginIdSourceDirectory { get; }
    DatabasePreparationResult PrepareDatabase();
    void ShowError(string message, string caption);
    void StartBackupTasks();
}

public enum DatabasePreparationResult
{
    Ready,
    FailedSilently,
    FailedWithError
}

/// <summary>
/// Port of the active GameCenter/GMain.pas startup, persisted backup-list, startup timer,
/// service-ready, reload, and close-query lifecycle. The large configuration wizard, process
/// launch coordinator, and server packet/message handlers remain host/application work; they
/// are not represented here as empty stubs.
/// </summary>
[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class GameCenterMainForm : Form
{
    private const string ProgramName = "引擎控制台";
    private readonly IGameCenterMainHost _host;
    private bool _disposed;

    /// <summary>Design-time constructor. It creates only the editable visual tree.</summary>
    public GameCenterMainForm()
    {
        _host = null!;
        InitializeComponent();
    }

    public GameCenterMainForm(IGameCenterMainHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        BindMainServiceSelectionControls();
    }

    public bool EmbeddedWindowEnabled { get; private set; }
    public bool AutoStartChecked { get; private set; }
    public string StartButtonCaption { get; private set; } = string.Empty;
    public string VersionLabel { get; private set; } = string.Empty;
    public string LogText { get; private set; } = string.Empty;
    public bool IsOpen { get; private set; }
    public int StartStatus;
    public int MainPageIndex { get; private set; }
    public int SetupPageIndex { get; private set; }
    public bool StartTimerEnabled { get; private set; }
    public bool CloseTimerEnabled { get; private set; }
    public bool PagesEnabled { get; private set; } = true;
    public uint ShowTick { get; private set; }
    public bool[] ClearServerOptionsChecked { get; } = new bool[15];

    /// <summary>Executes the original FormCreate sequence and returns false when service startup fails.</summary>
    public bool Initialize()
    {
        StartButtonCaption = _host.Config.StartGameButtonText;
        string backConfigPath = Path.Combine(_host.ExecutableDirectory, "BackConfig.txt");
        IGameCenterMainIni backConfig = _host.OpenIni(backConfigPath);
        AutoStartChecked = backConfig.ReadBool("Setup", "AutoStart", false);
        VersionLabel = _host.VersionText;
        IsOpen = false;
        _host.Config.FormIndex = _host.OpenIni(GameCenterConfig.ConfigFile).ReadInteger("Setup", "FormID", _host.Config.FormIndex);
        MainPageIndex = 0;
        SetupPageIndex = 0;
        StartStatus = 0;
        LogText = string.Empty;

        _host.Config.LoadConfig(_host.MainConfigReader);
        SyncMainServiceSelectionControls();
        EmbeddedWindowEnabled = _host.Config.EmbeddedWindow;
        _host.LoadClearConfiguration();
        LoadBackList();
        _host.RefreshBackupTasks();
        Text = $"{ProgramName} - [{_host.Config.GameDirectory}]";

        if (!StartService()) return false;
        _host.RefreshConsole();
        Array.Fill(ClearServerOptionsChecked, true);
        IsOpen = true;
        StartTimerEnabled = true;
        return true;
    }

    public bool StartService()
    {
        Log("正在启动游戏客户端控制器...");
        try
        {
            ShowTick = _host.GetTickCount();
        }
        catch (SocketException e)
        {
            Log(e.Message);
            return false;
        }

        Log("游戏控制台启动完成...");
        return true;
    }

    public void ReloadConfig()
    {
        _host.Config.LoadConfig(_host.MainConfigReader);
        SyncMainServiceSelectionControls();
        // Delphi GShare.LoadConfig updates g_boEmbeddedWindow during reload.
        // Keep the form's projected state in sync with that global setting.
        EmbeddedWindowEnabled = _host.Config.EmbeddedWindow;
        _host.RefreshConsole();
        Text = $"{ProgramName} - [{_host.Config.GameDirectory}]";
    }

    /// <summary>Loads BackList.txt, keeping the Delphi defaults and ignoring incomplete tasks.</summary>
    public void LoadBackList()
    {
        string file = Path.Combine(_host.ExecutableDirectory, "BackList.txt");
        IGameCenterMainIni ini = _host.OpenIni(file);
        foreach (string section in ini.ReadSections())
        {
            string source = ini.ReadString(section, "Source", string.Empty);
            string destination = ini.ReadString(section, "Save", string.Empty);
            if (source.Length == 0 || destination.Length == 0) continue;
            _host.BackupTasks.Add(new GameCenterBackupTask
            {
                SourceDirectory = source,
                DestDirectory = destination,
                Hour = unchecked((ushort)ini.ReadInteger(section, "Hour", 0)),
                Minute = unchecked((ushort)ini.ReadInteger(section, "Min", 0)),
                Mode = unchecked((byte)ini.ReadInteger(section, "BackMode", 0)),
                Start = ini.ReadBool(section, "GetBack", true),
                IsCompress = ini.ReadBool(section, "IsCompress", true)
            });
        }
    }

    /// <summary>Rewrites the task list using the original numeric INI sections and key names.</summary>
    public void SaveBackList()
    {
        string file = Path.Combine(_host.ExecutableDirectory, "BackList.txt");
        _host.DeleteFile(file);
        IGameCenterMainIni ini = _host.OpenIni(file);
        for (int i = 0; i < _host.BackupTasks.Count; i++)
        {
            GameCenterBackupTask task = _host.BackupTasks[i];
            string section = i.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ini.WriteString(section, "Source", task.SourceDirectory);
            ini.WriteString(section, "Save", task.DestDirectory);
            ini.WriteInteger(section, "Hour", task.Hour);
            ini.WriteInteger(section, "Min", task.Minute);
            ini.WriteInteger(section, "BackMode", task.Mode);
            ini.WriteBool(section, "GetBack", task.Start);
            ini.WriteBool(section, "IsCompress", task.IsCompress);
        }
    }

    /// <summary>
    /// Rebuilds BackList.txt after the game directory is changed.  This is the
    /// managed equivalent of Delphi's GenBackupConfig: every task must be
    /// rooted under the previous directory, comparisons ignore case, and a
    /// failure preserves the partial file and task mutations produced before
    /// the failing task (matching Delphi's object order).
    /// </summary>
    public bool GenBackupConfig()
    {
        return GenBackupConfigCore(
            _host.Config.OldGameDirectory,
            _host.Config.GameDirectory,
            clearServerEntries: null);
    }

    /// <summary>
    /// Explicit path form used by setup hosts that have not yet committed the
    /// new directory to <see cref="GameCenterConfig"/>.  ClearServer entries
    /// are supplied by the host because they are persisted in its INI section.
    /// </summary>
    public bool GenBackupConfig(
        string oldGameDirectory,
        string newGameDirectory,
        IList<string>? clearServerEntries = null)
    {
        return GenBackupConfigCore(oldGameDirectory, newGameDirectory, clearServerEntries);
    }

    private bool GenBackupConfigCore(
        string oldGameDirectory,
        string newGameDirectory,
        IList<string>? clearServerEntries)
    {
        // Delphi deletes BackList.txt before iterating and writes each
        // successful task immediately.  Preserve that observable partial-file
        // behavior when a later task fails validation.
        string file = Path.Combine(_host.ExecutableDirectory, "BackList.txt");
        _host.DeleteFile(file);
        IGameCenterMainIni ini = _host.OpenIni(file);
        for (int index = 0; index < _host.BackupTasks.Count; index++)
        {
            GameCenterBackupTask task = _host.BackupTasks[index];
            if (!GameCenterBackupPathRebasePolicy.TryRebasePrefix(
                    task.SourceDirectory, oldGameDirectory, newGameDirectory,
                    out string source))
            {
                _host.ShowError(GameCenterBackupPathRebasePolicy.InvalidPathMessage, "提示信息");
                return false;
            }

            task.SourceDirectory = source;
            if (!GameCenterBackupPathRebasePolicy.TryRebasePrefix(
                    task.DestDirectory, oldGameDirectory, newGameDirectory,
                    out string destination))
            {
                _host.ShowError(GameCenterBackupPathRebasePolicy.InvalidPathMessage, "提示信息");
                return false;
            }

            task.DestDirectory = destination;
            string section = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
            ini.WriteString(section, "Source", task.SourceDirectory);
            ini.WriteString(section, "Save", task.DestDirectory);
            ini.WriteInteger(section, "Hour", task.Hour);
            ini.WriteInteger(section, "Min", task.Minute);
            ini.WriteInteger(section, "BackMode", task.Mode);
            ini.WriteBool(section, "GetBack", task.Start);
            ini.WriteBool(section, "IsCompress", task.IsCompress);
        }

        if (clearServerEntries is not null)
            GameCenterBackupPathRebasePolicy.RebaseClearServerEntries(
                clearServerEntries, oldGameDirectory, newGameDirectory);
        return true;
    }

    /// <summary>
    /// Persists the backup auto-start checkbox exactly as Delphi's
    /// <c>chkAutoStartClick</c> handler does.  The VCL handler writes the
    /// value immediately to <c>BackConfig.txt</c>; keeping this operation on
    /// the form boundary lets a WinForms host call it from its checkbox
    /// change event without reaching into the INI implementation.
    /// </summary>
    public void SetAutoStart(bool enabled)
    {
        AutoStartChecked = enabled;
        string file = Path.Combine(_host.ExecutableDirectory, "BackConfig.txt");
        IGameCenterMainIni ini = _host.OpenIni(file);
        ini.WriteBool("Setup", "AutoStart", enabled);
    }

    /// <summary>Handles the 100 ms delayed startup check once the main UI has initialized.</summary>
    public bool OnStartupTimer()
    {
        StartTimerEnabled = false;
        DatabasePreparationResult databaseResult = _host.PrepareDatabase();
        if (databaseResult != DatabasePreparationResult.Ready)
        {
            _host.Config.HeroDatabaseOk = false;
            if (databaseResult == DatabasePreparationResult.FailedWithError)
            {
                _host.ShowError("数据库异常无法启动！！！", "提示信息");
                _host.CloseForm();
            }
            return false;
        }
        _host.Config.HeroDatabaseOk = true;
        if (_host.BackupTasks.Count == 0)
        {
            _host.BackupTasks.Add(CreateDefaultTask(_host.DatabaseSourceDirectory));
            _host.BackupTasks.Add(CreateDefaultTask(_host.LoginIdSourceDirectory));
            _host.RefreshBackupTasks();
            SaveBackList();
        }
        if (AutoStartChecked) _host.StartBackupTasks();
        return true;
    }

    /// <summary>Implements FormCloseQuery and reports whether the form may close now.</summary>
    public bool CanClose()
    {
        if (!CloseTimerEnabled)
        {
            if (StartStatus == 2)
            {
                if (_host.Confirm("游戏服务器正在运行，是否停止游戏服务器 ?", "确认信息"))
                    _host.ToggleGameServer();
                return false;
            }
            if (_host.Config.HeroDatabaseOk && !_host.Confirm("是否确认关闭控制台 ?", "确认信息")) return false;
            // Delphi starts the backup cleanup timer whenever close is otherwise
            // allowed and tasks remain, even if the database check never succeeded.
            if (_host.BackupTasks.Count > 0)
            {
                PagesEnabled = false;
                CloseTimerEnabled = true;
                return false;
            }
        }
        return true;
    }

    /// <summary>Matches TimerCloseTimer: clear pending backups first, close on a later timer tick.</summary>
    public void OnCloseTimer()
    {
        if (_host.BackupTasks.Count > 0) _host.ClearBackupTasks();
        else _host.CloseForm();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            components?.Dispose();
            if (_host is not null) _host.DisposeBackupManager();
        }
        base.Dispose(disposing);
    }

    private void BindMainServiceSelectionControls()
    {
        Bind(CheckBoxM2Server, () => _host.Config.M2ServerGetStart,
            value => _host.Config.M2ServerGetStart = value);
        Bind(CheckBoxDBServer, () => _host.Config.DbServerGetStart,
            value => _host.Config.DbServerGetStart = value);
        Bind(CheckBoxLoginServer, () => _host.Config.LoginServerGetStart,
            value => _host.Config.LoginServerGetStart = value);
        Bind(CheckBoxLogServer, () => _host.Config.LogServerGetStart,
            value => _host.Config.LogServerGetStart = value);
        Bind(CheckBoxLoginGate, () => _host.Config.LoginGateGetStart,
            value => _host.Config.LoginGateGetStart = value);
        Bind(CheckBoxSelGate, () => _host.Config.SelGateGetStart,
            value => _host.Config.SelGateGetStart = value);
        Bind(CheckBoxSelGate1, () => _host.Config.SelGateGetStart1,
            value => _host.Config.SelGateGetStart1 = value);
    }

    private static void Bind(CheckBox control, Func<bool> read, Action<bool> write)
    {
        control.Checked = read();
        control.CheckedChanged += (_, _) => write(control.Checked);
    }

    private void SyncMainServiceSelectionControls()
    {
        CheckBoxM2Server.Checked = _host.Config.M2ServerGetStart;
        CheckBoxDBServer.Checked = _host.Config.DbServerGetStart;
        CheckBoxLoginServer.Checked = _host.Config.LoginServerGetStart;
        CheckBoxLogServer.Checked = _host.Config.LogServerGetStart;
        CheckBoxLoginGate.Checked = _host.Config.LoginGateGetStart;
        CheckBoxSelGate.Checked = _host.Config.SelGateGetStart;
        CheckBoxSelGate1.Checked = _host.Config.SelGateGetStart1;
    }

    public string? GetDesignToolTip(Control control) => toolTipMainForm.GetToolTip(control);

    private void Log(string message)
    {
        string entry = $"[{DateTime.Now}] {message}";
        LogText = string.IsNullOrEmpty(LogText) ? entry : LogText + Environment.NewLine + entry;
        _host.AddLog(entry);
    }

    private GameCenterBackupTask CreateDefaultTask(string source) => new()
    {
        SourceDirectory = source,
        DestDirectory = _host.DatabaseBackupDirectory,
        Hour = 6,
        Minute = 0,
        Mode = 1,
        Start = true,
        IsCompress = true
    };
}
