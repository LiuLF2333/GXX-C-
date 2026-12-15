namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// Configuration seam owned by the LoginSrv application host.  Keeping this boundary
/// separate from the lifecycle makes the migrated startup code usable with either an
/// INI/VCL-compatible configuration store or a managed configuration implementation.
/// </summary>
public interface ILoginSrvConfigHost
{
    string ServerName { get; }
    string GateAddress { get; }
    int GatePort { get; }
    int ControlPort { get; }
    LoginSrvDatabaseOptions DatabaseOptions { get; }

    void InitializeConfig();
    void LoadConfig();
    void UninitializeConfig();
}

/// <summary>Parser-thread seam corresponding to LoginSrv's TThreadParseList.</summary>
public interface ILoginSrvParserHost
{
    void StartParseWorker();
}

/// <summary>
/// Socket/MAS seam corresponding to GSocket, ServerSocketControl, FrmMonSoc and FrmMasSoc.
/// Listener state changes are deliberately exposed as operations so the adapter preserves
/// Delphi's deactivate → rebind → activate ordering.
/// </summary>
public interface ILoginSrvSocketHost
{
    void StartMonitorService();
    void StartMasService();
    bool CheckReadyServers();

    void SetLoginListenerActive(bool active);
    void SetLoginListenerEndpoint(string address, int port);
    void SetControlListenerActive(bool active);
    void SetControlListenerEndpoint(string address, int port);
    void ClearControlSessions();
}

/// <summary>UI/timer/message seam corresponding to the VCL main form.</summary>
public interface ILoginSrvUiHost
{
    void DisableStartTimer();
    nint GetMainWindowHandle();
    void SendGameCenterNotice(LoginSrvStartupNotice notice, string text);
    void ProcessUiMessages();
    bool ApplicationTerminated { get; }
    void SleepOneMillisecond();
    void SetCaption(string caption);
    void AppendLog(string line);
    void EnableExecutionTimer();
}

/// <summary>
/// Concrete composition root for <see cref="LoginSrvMainLifecycle"/>.  The adapter wires
/// the migrated lifecycle to independently owned configuration, parser, socket/MAS and UI
/// services while retaining the existing provider-neutral account database factory.
/// </summary>
public sealed class LoginSrvMainHostComposition : ILoginSrvMainHost
{
    private readonly ILoginSrvConfigHost _config;
    private readonly ILoginSrvParserHost _parser;
    private readonly ILoginSrvSocketHost _sockets;
    private readonly ILoginSrvUiHost _ui;
    private readonly Func<LoginSrvDatabaseOptions, ILoginSrvAccountDatabase> _createDatabase;

    /// <summary>Injects a provider-neutral database creator for hosts that own the stores.</summary>
    public LoginSrvMainHostComposition(
        ILoginSrvConfigHost config,
        ILoginSrvParserHost parser,
        ILoginSrvSocketHost sockets,
        ILoginSrvUiHost ui,
        Func<LoginSrvDatabaseOptions, ILoginSrvAccountDatabase> createDatabase)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _parser = parser ?? throw new ArgumentNullException(nameof(parser));
        _sockets = sockets ?? throw new ArgumentNullException(nameof(sockets));
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _createDatabase = createDatabase ?? throw new ArgumentNullException(nameof(createDatabase));
    }

    /// <summary>
    /// Composes the host with the provider-neutral account factory already used by
    /// <see cref="LoginSrvMainLifecycle"/>.  This overload keeps the application
    /// composition root from having to duplicate the provider-selection lambda and
    /// preserves the Delphi rule that zero selects SQLite while any non-zero value
    /// selects MySQL.
    /// </summary>
    public LoginSrvMainHostComposition(
        ILoginSrvConfigHost config,
        ILoginSrvParserHost parser,
        ILoginSrvSocketHost sockets,
        ILoginSrvUiHost ui,
        LoginSrvAccountDatabaseFactory databaseFactory)
        : this(config, parser, sockets, ui, CreateDatabaseDelegate(databaseFactory))
    {
    }

    private static Func<LoginSrvDatabaseOptions, ILoginSrvAccountDatabase> CreateDatabaseDelegate(
        LoginSrvAccountDatabaseFactory databaseFactory)
    {
        ArgumentNullException.ThrowIfNull(databaseFactory);
        return databaseFactory.Create;
    }

    public string ServerName => _config.ServerName;
    public string GateAddress => _config.GateAddress;
    public int GatePort => _config.GatePort;
    public int ControlPort => _config.ControlPort;
    public LoginSrvDatabaseOptions DatabaseOptions => _config.DatabaseOptions;

    public void DisableStartTimer() => _ui.DisableStartTimer();
    public nint GetMainWindowHandle() => _ui.GetMainWindowHandle();
    public void SendGameCenterNotice(LoginSrvStartupNotice notice, string text) => _ui.SendGameCenterNotice(notice, text);
    public void InitializeConfig() => _config.InitializeConfig();
    public void LoadConfig() => _config.LoadConfig();
    public void UninitializeConfig() => _config.UninitializeConfig();

    public ILoginSrvAccountDatabase CreateSqliteAccountDatabase(string databaseFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(databaseFile);
        LoginSrvDatabaseOptions options = DatabaseOptions with { ProviderType = 0, SqliteFile = databaseFile };
        return _createDatabase(options);
    }

    public ILoginSrvAccountDatabase CreateMySqlAccountDatabase(LoginSrvDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return _createDatabase(options with { ProviderType = options.ProviderType == 0 ? 1 : options.ProviderType });
    }

    public void StartParseWorker() => _parser.StartParseWorker();
    public void StartMonitorService() => _sockets.StartMonitorService();
    public void StartMasService() => _sockets.StartMasService();
    public bool CheckReadyServers() => _sockets.CheckReadyServers();
    public void ProcessUiMessages() => _ui.ProcessUiMessages();
    public bool ApplicationTerminated => _ui.ApplicationTerminated;
    public void SleepOneMillisecond() => _ui.SleepOneMillisecond();
    public void SetCaption(string caption) => _ui.SetCaption(caption);
    public void AppendLog(string line) => _ui.AppendLog(line);
    public void SetLoginListenerActive(bool active) => _sockets.SetLoginListenerActive(active);
    public void SetLoginListenerEndpoint(string address, int port) => _sockets.SetLoginListenerEndpoint(address, port);
    public void SetControlListenerActive(bool active) => _sockets.SetControlListenerActive(active);
    public void SetControlListenerEndpoint(string address, int port) => _sockets.SetControlListenerEndpoint(address, port);
    public void ClearControlSessions() => _sockets.ClearControlSessions();
    public void EnableExecutionTimer() => _ui.EnableExecutionTimer();
}
