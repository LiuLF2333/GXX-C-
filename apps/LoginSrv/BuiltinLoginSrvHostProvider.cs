using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Text;
using GameOfGeeM2.CSharp.LoginSrv;
using Microsoft.Data.Sqlite;

namespace GameOfGeeM2.CSharp.LoginSrv.App;

/// <summary>
/// In-process LoginSrv composition for a real deployment directory or the explicitly
/// requested loopback test profile. It owns the INI, SQLite account database, MAS listener,
/// feed parser and the migrated Gate login/session/route listener.
/// </summary>
public sealed class BuiltinLoginSrvHostProvider : ILoginSrvApplicationHostProvider
{
    private readonly bool _localTest;
    private readonly string _root;
    private readonly string? _seedAccount;
    private readonly string? _seedPassword;
    private LoginSrvRuntimeHost? _runtime;

    public BuiltinLoginSrvHostProvider(string root, bool localTest, string? seedAccount = null, string? seedPassword = null)
    {
        _root = Path.GetFullPath(root);
        _localTest = localTest;
        _seedAccount = seedAccount;
        _seedPassword = seedPassword;
        if ((_seedAccount is null) != (_seedPassword is null))
            throw new ArgumentException("Both seed account and password are required.");
    }

    public ILoginSrvMainHost CreateHost(ILoginSrvUiHost uiHost)
    {
        if (_runtime is not null) throw new InvalidOperationException("LoginSrv host provider can only create one host.");
        Directory.CreateDirectory(_root);
        _runtime = new LoginSrvRuntimeHost(_root, _localTest, uiHost);
        if (_seedAccount is not null) _runtime.SeedLocalAccount(_seedAccount, _seedPassword!);
        return _runtime.Composition;
    }

    public void Dispose()
    {
        _runtime?.Dispose();
        _runtime = null;
    }
}

internal sealed class LoginSrvRuntimeHost : IDisposable, ILoginSrvConfigHost, ILoginSrvParserHost, ILoginSrvSocketHost,
    IThreadParseHost, IMasSockHost
{
    private readonly string _root;
    private readonly bool _localTest;
    private readonly ILoginSrvUiHost _ui;
    private readonly LSShare.TConfig _config = new();
    private readonly LoginSrvConfigLoader _configLoader = new();
    private readonly LoginSrvAccountDatabaseFactory _databaseFactory;
    private readonly Encoding _legacyEncoding;
    private readonly object _lifecycleGate = new();
    private readonly List<IPAddress> _allowedAddresses = new();
    private readonly List<ServerUserLimit> _userLimits = new();
    private List<LoginSrvRoute> _routes = new();
    private MasSockService? _mas;
    private LoginSrvGateService? _gate;
    private TThreadParseList? _parser;
    private ILoginSrvAccountDatabase? _accountDatabase;
    private string _sqliteFile = string.Empty;
    private string _gateAddress = string.Empty;
    private int _gatePort;
    private int _controlPort;
    private bool _initialized;
    private bool _disposed;

    public LoginSrvRuntimeHost(string root, bool localTest, ILoginSrvUiHost ui)
    {
        _root = root;
        _localTest = localTest;
        _ui = ui;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        _legacyEncoding = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        _databaseFactory = new LoginSrvAccountDatabaseFactory(
            path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()),
            _ => throw new NotSupportedException("This built-in host supports SQLite. Configure an external ILoginSrvApplicationHostProvider for the MySQL deployment provider."));
        Composition = new LoginSrvMainHostComposition(this, this, this, ui, CreateDatabase);
    }

    public LoginSrvMainHostComposition Composition { get; }
    public string ServerName => _config.sServerName;
    public string GateAddress => _gateAddress;
    public int GatePort => _gatePort;
    public int ControlPort => _controlPort;
    public LoginSrvDatabaseOptions DatabaseOptions => new(_config.nDataSaveDBType, _sqliteFile,
        _config.sDataSaveDBServer, _config.wDataSaveDBPort, _config.sDataSaveDBUser,
        _config.sDataSaveDBPassword, _config.sDataSaveDataBase);

    public void SeedLocalAccount(string accountName, string password)
    {
        if (!_localTest) throw new InvalidOperationException("Demo account seeding is only available in --local-test mode.");
        if (string.IsNullOrWhiteSpace(accountName) || accountName.Length > 10) throw new ArgumentException("Local test account must be 1-10 characters.", nameof(accountName));
        if (string.IsNullOrWhiteSpace(password) || password.Length > 10) throw new ArgumentException("Local test password must be 1-10 characters.", nameof(password));
        string dbPath = Path.Combine(_root, "DB", "Account.DB");
        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
        var database = new SqliteAccountDB(dbPath, path => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()));
        try
        {
            database.Init();
            if (!database.CheckAccountExists(accountName))
            {
                var account = new AccountInfo
                {
                    AccountName = accountName,
                    Password = password,
                    CreateDate = SqliteAccountDB.Date2MyDate(DateTime.Now),
                    UserName = "Local test",
                    Questions1 = "Local test",
                    Answers1 = "Local test",
                    Questions2 = "Local test",
                    Answers2 = "Local test"
                };
                if (!database.AddAccount(account)) throw new InvalidOperationException("Could not create the explicitly requested local test account.");
            }
        }
        finally { database.Dispose(); }
    }

    public void InitializeConfig()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_initialized) throw new InvalidOperationException("LoginSrv configuration is already initialized.");
        _configLoader.Initialize(Path.Combine(_root, "GameOfGeeM2.LoginSrv.exe"));
        _configLoader.Load(_config);
        if (_localTest)
        {
            // Test mode is deliberately isolated from production binds and account data.
            _config.nDataSaveDBType = 0;
            _config.sIdDir = Path.Combine(_root, "DB");
            _config.sGateAddr = "127.0.0.1";
            _config.sServerAddr = "127.0.0.1";
            _config.nGatePort = ReadTestPort("GAMEOFGEE_LOGINSRV_TEST_PORT", 15500);
            _config.nServerPort = ReadTestPort("GAMEOFGEE_LOGINSRV_TEST_MAS_PORT", 15600);
            if (_config.nReadyServers < 0) _config.nReadyServers = 0;
        }
        _gateAddress = _config.sGateAddr;
        _gatePort = _config.nGatePort;
        _controlPort = _config.nControlPort;
        _sqliteFile = Path.GetFullPath(Path.Combine(_root, _config.sIdDir, "Account.DB"));
        Directory.CreateDirectory(Path.GetDirectoryName(_sqliteFile)!);
        _routes = LoadRoutes(Path.Combine(_root, "!addrtable.txt"));
        _config.nRouteCount = _routes.Count;
        _config.ServerNameList.Clear();
        foreach (string serverName in _routes.Select(r => r.ServerName).Distinct(StringComparer.Ordinal))
            _config.ServerNameList.Add(serverName);
        LoadAllowedAddresses();
        LoadUserLimits();
        LoadDisabledPasswordFragments();
        if (_localTest) _allowedAddresses.Add(IPAddress.Loopback);

        if (_config.boRandomCode.Any(enabled => enabled) || _config.boEnabledL2Password || _config.boNewLoginDlg)
            throw new NotSupportedException("The built-in host currently supports the standard ID/password login path only. Disable login-dialog, captcha, and secondary-password enforcement, or use a deployment provider that supplies those migrated handlers.");
        if (_controlPort != 0)
            throw new NotSupportedException("The built-in host does not implement LoginSrv's remote-control socket. Set ControlPort=0 or provide the deployment host.");
        _initialized = true;
    }

    public void LoadConfig()
    {
        if (!_initialized) throw new InvalidOperationException("InitializeConfig must be called before LoadConfig.");
        _ui.AppendLog($"INI: {Path.Combine(_root, LoginSrvConfigLoader.FileName)}");
        _ui.AppendLog($"SQLite account DB: {_sqliteFile}");
        if (_localTest) _ui.AppendLog($"LOCAL TEST profile: Gate 127.0.0.1:{_gatePort}, no remote-control listener.");
    }

    public void UninitializeConfig()
    {
        _configLoader.Uninitialize();
        _initialized = false;
    }

    private ILoginSrvAccountDatabase CreateDatabase(LoginSrvDatabaseOptions options)
    {
        ILoginSrvAccountDatabase database = _databaseFactory.Create(options);
        if (database is SqliteLoginSrvAccountDatabase && _accountDatabase is not null)
        {
            database.Dispose();
            throw new InvalidOperationException("LoginSrv account database was already composed.");
        }
        _accountDatabase = database;
        return database;
    }

    public void StartParseWorker()
    {
        _parser ??= new TThreadParseList(createSuspended: true, this, _legacyEncoding);
        _parser.Start();
    }

    public void StartMonitorService() { /* Matches FrmMonSoc.StartService's unconditional Delphi exit. */ }

    public void StartMasService()
    {
        if (_mas is not null) return;
        var options = new MasSockOptions
        {
            BindAddress = ParseBindAddress(_config.sServerAddr, _localTest),
            Port = _config.nServerPort,
            AllowedServerAddresses = _allowedAddresses.ToHashSet(),
            UserLimits = _userLimits,
            ReadyServerCount = Math.Max(0, _config.nReadyServers),
            TextEncoding = _legacyEncoding,
            UpdateCodec = new Win32AccountInfoUpdateCodec(_legacyEncoding),
            GetSessionId = _ => LSShare.GetSessionID()
        };
        _mas = new MasSockService(options, this);
        _mas.StartAsync().GetAwaiter().GetResult();
        _ui.AppendLog($"MAS TCP listening on {_mas.LocalEndPoint}");
    }

    public bool CheckReadyServers() => _mas?.CheckReadyServers() ?? false;

    public void SetLoginListenerActive(bool active)
    {
        if (active)
        {
            if (_gate is not null) return;
            if (_mas is null) throw new InvalidOperationException("MAS service must be started before the login Gate listener.");
            IPAddress bindAddress = ParseBindAddress(_gateAddress, _localTest);
            var routes = _routes.ToArray();
            _gate = new LoginSrvGateService(bindAddress, _gatePort, _allowedAddresses.ToHashSet(), _database(), _mas,
                _config, routes, _legacyEncoding, _ui.AppendLog);
            _gate.StartAsync().GetAwaiter().GetResult();
            _ui.AppendLog($"Login Gate TCP listening on {_gate.LocalEndPoint}");
        }
        else if (_gate is not null)
        {
            _gate.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _gate = null;
        }
    }

    public void SetLoginListenerEndpoint(string address, int port)
    {
        if (_gate is not null) throw new InvalidOperationException("Stop the Gate listener before changing its endpoint.");
        _gateAddress = address;
        _gatePort = port;
    }

    public void SetControlListenerActive(bool active)
    {
        if (active) throw new NotSupportedException("Remote-control TCP service is not part of the built-in host.");
    }
    public void SetControlListenerEndpoint(string address, int port) => throw new NotSupportedException("Remote-control TCP service is not part of the built-in host.");
    public void ClearControlSessions() { }

    public string AccountFeedPath => ResolveConfiguredPath(_config.sFeedIDList);
    public string IpFeedPath => ResolveConfiguredPath(_config.sFeedIPList);
    public void LoadAccountCostList(IReadOnlyList<FeedCostEntry> entries)
    {
        _config.AccountCostList.Clear();
        foreach (FeedCostEntry entry in entries) _config.AccountCostList.TryAdd(entry.Name, entry.CostValue);
    }
    public void LoadIpAddressCostList(IReadOnlyList<FeedCostEntry> entries)
    {
        _config.IPaddrCostList.Clear();
        foreach (FeedCostEntry entry in entries) _config.IPaddrCostList.TryAdd(entry.Name, entry.CostValue);
    }
    public void MainOutMessage(string message) => _ui.AppendLog(message);

    public IMasSockAccountDatabase AccountDatabase => new MasAccountDatabaseAdapter(_database());
    public bool DisableIdSamePassword => _config.boDisableIDSamePassword;
    public bool DisableQuizSameAnswer => _config.boDisableQuizSameAnswer;
    public bool DisableIdSameL2Password => _config.boDisableIDSameL2Password;
    public bool DisableL2SamePassword => _config.boDisableL2SamePassword;
    public bool DisablePasswordSameCharacter => _config.boDisablePwdSameChr;
    public bool DisablePasswordAllNumbers => _config.boDisablePwdAllNum;
    public bool DisablePasswordAllLetters => _config.boDisablePwdAllLetter;
    public IReadOnlyList<string> DisabledPasswordFragments => LSShare.g_DisablePasswordList;
    public void CloseUser(string serverName, string accountName, int sessionId) => _gate?.CloseAccountSession(serverName, accountName, sessionId);
    public void Log(string message) => _ui.AppendLog(message);

    internal MasSockService? MasService => _mas;
    internal LoginSrvGateService? GateService => _gate;

    private SqliteAccountDB _database()
    {
        if (DatabaseOptions.ProviderType != 0)
            throw new NotSupportedException("Built-in LoginSrv host uses SQLite. MySQL requires an explicitly supplied deployment provider.");
        if (_accountDatabase is SqliteLoginSrvAccountDatabase sqlite) return sqlite.Store;
        if (_accountDatabase is null)
        {
            _accountDatabase = _databaseFactory.Create(DatabaseOptions);
            _accountDatabase.Initialize();
        }
        return ((SqliteLoginSrvAccountDatabase)_accountDatabase).Store;
    }

    private string ResolveConfiguredPath(string path) => Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(_root, path));

    private static IPAddress ParseBindAddress(string address, bool loopbackFallback)
    {
        if (IPAddress.TryParse(address, out IPAddress? parsed)) return parsed;
        if (loopbackFallback) return IPAddress.Loopback;
        throw new FormatException($"Invalid LoginSrv bind address: {address}");
    }

    private static int ReadTestPort(string environmentVariable, int defaultPort)
    {
        string? value = Environment.GetEnvironmentVariable(environmentVariable);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int port) && port is > 0 and <= 65535 ? port : defaultPort;
    }

    private void LoadAllowedAddresses()
    {
        string path = Path.Combine(_root, "!ServerAddr.txt");
        foreach (string line in ReadLegacyLines(path))
        {
            string value = line.Trim();
            if (value.Length == 0 || value.StartsWith(';')) continue;
            if (value.Count(c => c == '.') != 3) continue;
            if (IPAddress.TryParse(value, out IPAddress? ip)) _allowedAddresses.Add(ip.MapToIPv4());
        }
    }

    private void LoadUserLimits()
    {
        foreach (string line in ReadLegacyLines(Path.Combine(_root, "!UserLimit.txt")))
        {
            string[] fields = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length == 0 || fields[0].StartsWith(';')) continue;
            string server = fields[0];
            string display = fields.Length > 1 ? fields[1] : string.Empty;
            int max = fields.Length > 2 && int.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : 3000;
            _userLimits.Add(new ServerUserLimit(server, display, max));
        }
    }

    private void LoadDisabledPasswordFragments()
    {
        LSShare.g_DisablePasswordList.Clear();
        string path = Path.Combine(_root, "DisablePassword.txt");
        if (File.Exists(path)) LSShare.g_DisablePasswordList.AddRange(ReadLegacyLines(path));
    }

    private static List<LoginSrvRoute> LoadRoutes(string path)
    {
        var routes = new List<LoginSrvRoute>();
        foreach (string line in ReadLegacyLines(path))
        {
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith(';')) continue;
            string[] fields = trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 4) continue;
            var gates = new List<LoginSrvGateRoute>();
            foreach (string token0 in fields.Skip(4))
            {
                string token = token0;
                bool enabled = !token.StartsWith('*');
                if (!enabled) token = token[1..];
                int colon = token.LastIndexOf(':');
                if (colon <= 0 || !int.TryParse(token[(colon + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out int port)) continue;
                gates.Add(new LoginSrvGateRoute(token[..colon], port, enabled));
            }
            routes.Add(new LoginSrvRoute(fields[0], fields[1], fields[2], fields[3], gates));
        }
        return routes;
    }

    private static IEnumerable<string> ReadLegacyLines(string path)
    {
        if (!File.Exists(path)) return Array.Empty<string>();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return File.ReadAllLines(path, Encoding.GetEncoding(936));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _parser?.Dispose();
        _parser = null;
        if (_gate is not null) _gate.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _gate = null;
        if (_mas is not null) _mas.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _mas = null;
        _accountDatabase?.Dispose();
        _accountDatabase = null;
        _configLoader.Dispose();
    }

    private sealed class MasAccountDatabaseAdapter(SqliteAccountDB database) : IMasSockAccountDatabase
    {
        public bool GetAccount(string accountName, out AccountInfo accountInfo) => database.GetAccount(accountName, out accountInfo);
        public bool UpdateAccount(AccountInfo accountInfo, AccountUpdateField updateField) => database.UpdateAccount(accountInfo, updateField);
    }
}

