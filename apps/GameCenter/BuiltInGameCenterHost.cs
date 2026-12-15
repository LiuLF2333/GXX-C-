using System.Diagnostics;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;
using Microsoft.Data.Sqlite;

namespace GameOfGeeM2.CSharp.GameCenter.App;

/// <summary>Concrete local console services. Process existence never means protocol readiness.</summary>
internal sealed class BuiltInGameCenterHost : IGameCenterMainHost, IDisposable
{
    private readonly Action _closeForm;
    private readonly GameCenterWindowsIniFile _ini;
    private readonly GameCenterBackupComposition _backup;
    private readonly List<(string Name, Process Process)> _children = new();
    private readonly bool _interactive;
    private bool _disposed;

    public BuiltInGameCenterHost(string configPath, Action closeForm, bool interactive = true)
    {
        ConfigPath = Path.GetFullPath(configPath);
        ExecutableDirectory = Path.GetDirectoryName(ConfigPath)!;
        _ini = new GameCenterWindowsIniFile(ConfigPath);
        _closeForm = closeForm;
        _interactive = interactive;
        _backup = new GameCenterBackupComposition(BackupTasks, new Clock(), new SystemActiveDataBackupOperations());
    }

    public string ConfigPath { get; }
    public GameCenterConfig Config { get; } = new();
    public IGShareIniReader MainConfigReader => _ini;
    public string ExecutableDirectory { get; }
    public string VersionText => "C# local console / " + typeof(BuiltInGameCenterHost).Assembly.GetName().Version;
    public IList<GameCenterBackupTask> BackupTasks { get; } = new List<GameCenterBackupTask>();
    public GameCenterClearServerPathLists ClearPaths { get; private set; } = new();
    public List<string> LogEntries { get; } = new();
    public event Action? Changed;
    public int RunningProcessCount => _children.Count(child => !child.Process.HasExited);
    public bool BackupsStarted => _backup.Started;
    public string DatabaseBackupDirectory => Path.Combine(ExecutableDirectory, "数据备份");
    public string DatabaseSourceDirectory => UnderGame(Config.DbServerDirectory, Config.DbServerConfigDirectory);
    public string LoginIdSourceDirectory => UnderGame(Config.LoginServerDirectory, Config.LoginServerIdDirectory);

    public IGameCenterMainIni OpenIni(string path) => new GameCenterWindowsIniFile(
        path == GameCenterConfig.ConfigFile ? ConfigPath : Path.GetFullPath(path, ExecutableDirectory));
    public void DeleteFile(string path) => File.Delete(Path.GetFullPath(path, ExecutableDirectory));
    public uint GetTickCount() => unchecked((uint)Environment.TickCount);
    public void AddLog(string message)
    {
        LogEntries.Add(message);
        Directory.CreateDirectory(ExecutableDirectory);
        File.AppendAllText(Path.Combine(ExecutableDirectory, "GameCenter.log"), message + Environment.NewLine);
        Changed?.Invoke();
    }
    public void RefreshConsole() => Changed?.Invoke();
    public void RefreshBackupTasks() => Changed?.Invoke();
    public void LoadClearConfiguration() => ClearPaths = GameCenterClearServerConfigAdapter.Read(_ini);
    public bool Confirm(string message, string caption) => _interactive &&
        MessageBox.Show(message, caption, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    public void CloseForm() => _closeForm();
    public void ShowError(string message, string caption)
    {
        AddLog($"[{caption}] {message}");
        if (_interactive) MessageBox.Show(message, caption, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    public DatabasePreparationResult PrepareDatabase()
    {
        Config.HeroDatabaseOk = false;
        if (!File.Exists(ConfigPath))
        {
            AddLog("配置文件不存在: " + ConfigPath + "。请用 --config 指定现有 Config.ini。");
            return DatabasePreparationResult.FailedSilently;
        }
        if (!Config.UseSqliteDb)
        {
            AddLog("内置宿主尚不支持 BDE/Paradox。请配置 GameConf/UseSqliteDB=1 和现有 SqliteDBName，或使用外部宿主。");
            return DatabasePreparationResult.FailedSilently;
        }
        try
        {
            string databasePath = Path.GetFullPath(Config.SqliteDbName, ExecutableDirectory);
            var runtime = new AdoSqliteDbRuntime(file => new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = file, Mode = SqliteOpenMode.ReadWrite, Pooling = false
            }.ToString()), message => AddLog(message));
            bool ready = USqliteDB.ProcessSqliteDB(databasePath, runtime);
            Config.HeroDatabaseOk = ready;
            AddLog(ready ? "SQLite 游戏数据 schema 检查完成: " + databasePath : "SQLite 游戏数据 schema 检查失败。");
            return ready ? DatabasePreparationResult.Ready : DatabasePreparationResult.FailedSilently;
        }
        catch (Exception ex)
        {
            AddLog("数据库检查失败: " + ex.Message);
            return DatabasePreparationResult.FailedSilently;
        }
    }

    public void StartBackupTasks()
    {
        if (!Config.HeroDatabaseOk) throw new InvalidOperationException("请先通过游戏数据库检查。");
        foreach (GameCenterBackupTask row in BackupTasks.Where(row => row.Start))
            if (!Directory.Exists(row.SourceDirectory)) throw new DirectoryNotFoundException(row.SourceDirectory);
        _backup.Start();
        AddLog("备份定时器已启动。");
    }
    public void StopBackupTasks() { _backup.Stop(); AddLog("备份定时器已停止。"); }
    public void ClearBackupTasks() { _backup.Clear(); Changed?.Invoke(); }
    public void DisposeBackupManager() => _backup.Dispose();

    public void ToggleGameServer()
    {
        if (RunningProcessCount > 0) StopProcesses();
        else throw new InvalidOperationException("Use the Start configured services button so child services receive the GameCenter window handle.");
    }

    public IReadOnlyList<ProcessDefinition> ReadProcessPlan(ulong mainWindowHandle = 0)
    {
        string manifest = Path.Combine(ExecutableDirectory, "Processes.ini");
        var ini = new GameCenterWindowsIniFile(manifest);
        var plan = new List<ProcessDefinition>();
        Add("DBServer", Config.DbServerGetStart, Config.DbServerGetMinimize, Config.DbServerMainFormX, Config.DbServerMainFormY);
        Add("LoginServer", Config.LoginServerGetStart, Config.LoginServerGetMinimize, Config.LoginServerMainFormX, Config.LoginServerMainFormY);
        Add("LogServer", Config.LogServerGetStart, Config.LogServerGetMinimize, Config.LogServerMainFormX, Config.LogServerMainFormY);
        Add("M2Server", Config.M2ServerGetStart, Config.M2ServerGetMinimize, Config.M2ServerMainFormX, Config.M2ServerMainFormY);
        int count = Config.RunGateMultiThread ? 1 : Math.Clamp(Config.RunGateCount, 0, GameCenterConfig.MaxRunGateCount);
        for (int i = 0; i < count; i++) Add(i == 0 ? "RunGate" : "RunGate" + i,
            Config.RunGateGetStart && Config.RunGates[i].GetStart, Config.RunGateGetMinimize, 0, 0);
        Add("SelGate", Config.SelGateGetStart, Config.SelGateGetMinimize, Config.SelGateMainFormX, Config.SelGateMainFormY);
        Add("SelGate1", Config.SelGateGetStart1, Config.SelGateGetMinimize, Config.SelGateMainFormX, Config.SelGateMainFormY);
        Add("LoginGate", Config.LoginGateGetStart, Config.LoginGateGetMinimize, Config.LoginGateMainFormX, Config.LoginGateMainFormY);
        if (Config.DoubleLineMode) Add("LoginGate1", Config.LoginGateGetStart, Config.LoginGateGetMinimize, Config.LoginGateMainFormX, Config.LoginGateMainFormY);
        return plan;

        void Add(string name, bool enabled, bool minimize, int x, int y)
        {
            if (!enabled) return;
            string file = ini.ReadString(name, "File", string.Empty);
            if (string.IsNullOrWhiteSpace(file)) throw new InvalidDataException($"{manifest} 缺少 [{name}] File。整套启动未执行。");
            string fullPath = Path.GetFullPath(file, ExecutableDirectory);
            if (!File.Exists(fullPath)) throw new FileNotFoundException("找不到配置的程序，整套启动未执行。", fullPath);
            string directory = ini.ReadString(name, "Directory", Path.GetDirectoryName(fullPath)!);
            directory = Path.GetFullPath(directory, ExecutableDirectory);
            if (!Directory.Exists(directory)) throw new DirectoryNotFoundException(directory);
            string arguments = ini.ReadString(name, "Arguments", string.Empty)
                .Replace("{MainWindowHandle}", mainWindowHandle.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{X}", x.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{Y}", y.ToString(System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
                .Replace("{DoubleLine}", Config.DoubleLineMode ? "1" : "0", StringComparison.Ordinal);
            plan.Add(new(name, fullPath, arguments, directory, minimize));
        }
    }

    public void StartProcesses(ulong mainWindowHandle)
    {
        if (!Config.HeroDatabaseOk) throw new InvalidOperationException("游戏数据检查尚未通过，不能启动服务。");
        if (RunningProcessCount > 0) throw new InvalidOperationException("已有控制台所属进程正在运行。");
        IReadOnlyList<ProcessDefinition> plan = ReadProcessPlan(mainWindowHandle); // Validate the entire plan before launching anything.
        if (plan.Count == 0) throw new InvalidOperationException("Config.ini 中没有启用的服务。");
        ReleaseExitedProcesses();
        try
        {
            foreach (ProcessDefinition definition in plan)
            {
                Process process = Process.Start(new ProcessStartInfo(definition.File, definition.Arguments)
                {
                    WorkingDirectory = definition.Directory, UseShellExecute = false,
                    WindowStyle = definition.Minimize ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Normal
                }) ?? throw new InvalidOperationException("无法启动 " + definition.Name);
                _children.Add((definition.Name, process));
                AddLog($"{definition.Name} 已创建进程 PID={process.Id}；协议就绪状态尚未确认。");
            }
        }
        catch
        {
            StopProcesses();
            throw;
        }
    }

    public void PollProcesses()
    {
        foreach (var child in _children.Where(child => child.Process.HasExited).ToArray())
        {
            AddLog($"{child.Name} 已退出，代码 {child.Process.ExitCode}。");
            child.Process.Dispose();
            _children.Remove(child);
        }
    }

    public void StopProcesses()
    {
        foreach (var child in _children.AsEnumerable().Reverse().ToArray())
        {
            try
            {
                if (!child.Process.HasExited)
                {
                    _ = child.Process.CloseMainWindow();
                    if (!child.Process.WaitForExit(Math.Clamp(Config.StopTimeout, 0, 120_000)))
                    {
                        child.Process.Kill(entireProcessTree: true);
                        if (!child.Process.WaitForExit(5000)) throw new TimeoutException(child.Name + " 未能退出。");
                    }
                }
                AddLog(child.Name + " 已停止。");
                child.Process.Dispose();
                _children.Remove(child);
            }
            catch (Exception ex) { AddLog(child.Name + " 停止失败: " + ex.Message); }
        }
        Changed?.Invoke();
    }

    public void WriteMainConfiguration() => GameCenterConfigPersistence.SaveCore(Config, _ini);

    private string UnderGame(params string[] parts) => Path.GetFullPath(Path.Combine(new[] { Config.GameDirectory }.Concat(parts).ToArray()), ExecutableDirectory);
    private void ReleaseExitedProcesses()
    {
        foreach (var child in _children) child.Process.Dispose();
        _children.Clear();
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        StopProcesses();
        _backup.Dispose();
    }
    private sealed class Clock : IActiveDataBackupClock
    {
        public DateTime LocalNow => DateTime.Now;
        public uint GetTickCount() => unchecked((uint)Environment.TickCount);
    }
}

internal sealed record ProcessDefinition(string Name, string File, string Arguments, string Directory, bool Minimize);
