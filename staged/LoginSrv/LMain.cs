namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Configuration used by the account database factories selected in LMain.StartTimerTimer.</summary>
public sealed record LoginSrvDatabaseOptions(
    int ProviderType,
    string SqliteFile,
    string Server,
    ushort Port,
    string User,
    string Password,
    string Database);

public enum LoginSrvStartupNotice
{
    FormHandle,
    Starting,
    Started
}

/// <summary>Account database hooks used by the main-form startup and timer path.</summary>
public interface ILoginSrvAccountDatabase : IDisposable
{
    void Initialize();
    void Run();
}

/// <summary>
/// Host boundary for LMain's startup slice. Implementations bind these calls to LSShare,
/// VCL timers/sockets, ParseList, FrmMonSoc, FrmMasSoc, and the selected account DB provider.
/// </summary>
public interface ILoginSrvMainHost
{
    string ServerName { get; }
    string GateAddress { get; }
    int GatePort { get; }
    int ControlPort { get; }
    LoginSrvDatabaseOptions DatabaseOptions { get; }

    void DisableStartTimer();
    nint GetMainWindowHandle();
    void SendGameCenterNotice(LoginSrvStartupNotice notice, string text);
    void InitializeConfig();
    void LoadConfig();
    void UninitializeConfig();
    ILoginSrvAccountDatabase CreateSqliteAccountDatabase(string databaseFile);
    ILoginSrvAccountDatabase CreateMySqlAccountDatabase(LoginSrvDatabaseOptions options);
    void StartParseWorker();
    void StartMonitorService();
    void StartMasService();
    bool CheckReadyServers();
    void ProcessUiMessages();
    bool ApplicationTerminated { get; }
    void SleepOneMillisecond();

    void SetCaption(string caption);
    void AppendLog(string line);
    void SetLoginListenerActive(bool active);
    void SetLoginListenerEndpoint(string address, int port);
    void SetControlListenerActive(bool active);
    void SetControlListenerEndpoint(string address, int port);
    void ClearControlSessions();
    void EnableExecutionTimer();
}

public enum LoginSrvStartupResult
{
    Started,
    TerminatedWhileWaitingForServers
}

/// <summary>
/// Verified behavior slice from LMain.pas: startup ordering, database selection, readiness wait,
/// listener activation, and the account DB's periodic Run call. The account/network implementations
/// remain host-owned, as they depend on the Delphi application's globals and components.
/// </summary>
public sealed class LoginSrvMainLifecycle : IDisposable
{
    private readonly ILoginSrvMainHost _host;
    private ILoginSrvAccountDatabase? _accountDatabase;
    private bool _configInitialized;
    private bool _shutdown;

    public LoginSrvMainLifecycle(ILoginSrvMainHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public ILoginSrvAccountDatabase? AccountDatabase => _accountDatabase;
    public bool IsStarted { get; private set; }

    /// <summary>
    /// Mirrors StartTimerTimer, including pumping UI messages while waiting for MAS servers and
    /// returning early if the application is asked to terminate during that wait.
    /// </summary>
    public LoginSrvStartupResult Start()
    {
        if (_shutdown) throw new ObjectDisposedException(nameof(LoginSrvMainLifecycle));

        _host.DisableStartTimer();
        _host.SendGameCenterNotice(LoginSrvStartupNotice.FormHandle,
            _host.GetMainWindowHandle().ToInt64().ToString(System.Globalization.CultureInfo.InvariantCulture));

        _host.InitializeConfig();
        _configInitialized = true;
        _host.LoadConfig();

        _host.SetCaption(string.IsNullOrEmpty(_host.ServerName)
            ? "LoginSrv"
            : $"LoginSrv - [{_host.ServerName}]");
        _host.SendGameCenterNotice(LoginSrvStartupNotice.Starting, "正在启动登录服务器...");
        _host.AppendLog("1) 正在启动服务器...");

        LoginSrvDatabaseOptions options = _host.DatabaseOptions;
        _accountDatabase = options.ProviderType == 0
            ? _host.CreateSqliteAccountDatabase(options.SqliteFile)
            : _host.CreateMySqlAccountDatabase(options);
        _accountDatabase.Initialize();

        _host.StartParseWorker();
        _host.AppendLog("2) 正在等待服务器连接...");
        _host.StartMonitorService();
        _host.StartMasService();

        while (true)
        {
            _host.ProcessUiMessages();
            if (_host.ApplicationTerminated)
                return LoginSrvStartupResult.TerminatedWhileWaitingForServers;
            if (_host.CheckReadyServers())
                break;
            _host.SleepOneMillisecond();
        }

        _host.SetLoginListenerActive(false);
        _host.SetLoginListenerEndpoint(_host.GateAddress, _host.GatePort);
        _host.SetLoginListenerActive(true);
        _host.AppendLog("3) 服务器启动完成...");

        if (_host.ControlPort > 0)
        {
            _host.SetControlListenerActive(false);
            _host.SetControlListenerEndpoint("0.0.0.0", _host.ControlPort);
            _host.SetControlListenerActive(true);
            _host.ClearControlSessions();
            _host.AppendLog($"4) 远程控制端口[{_host.ControlPort}]监视成功...");
        }

        _host.EnableExecutionTimer();
        _host.SendGameCenterNotice(LoginSrvStartupNotice.Started, "登录服务器启动完成...");
        IsStarted = true;
        return LoginSrvStartupResult.Started;
    }

    /// <summary>
    /// Matches Timer1Timer's account database maintenance. The separate
    /// data-database readiness flag does not gate this call in the Delphi source.
    /// </summary>
    public void RunAccountDatabaseTick(bool dataDatabaseReady)
    {
        _ = dataDatabaseReady; // Retained for compatibility; this flag is not a Run gate.
        _accountDatabase?.Run();
    }

    /// <summary>
    /// Mirrors the resources released from FormDestroy: StopService first closes configuration,
    /// then the account DB is freed. Parse/UI/socket owners remain with the application host.
    /// </summary>
    public void Dispose()
    {
        if (_shutdown) return;
        _shutdown = true;
        try
        {
            if (_configInitialized)
            {
                _host.UninitializeConfig();
                _configInitialized = false;
            }
        }
        finally
        {
            _accountDatabase?.Dispose();
            _accountDatabase = null;
            IsStarted = false;
        }
    }
}
