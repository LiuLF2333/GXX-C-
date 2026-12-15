using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Drawing;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Runtime values that are normally read by DBServer's VCL startup code.
/// Keeping them in a small options object makes the composition root usable by
/// a service host as well as by the WinForms executable.
/// </summary>
public sealed record DbServerRuntimeOptions
{
    public string ExecutableDirectory { get; init; } = AppContext.BaseDirectory;
    public string ProgramName { get; init; } = "DBServer";
    public string ProductName { get; init; } = "GameOfGeeM2";
    public string ProgramDescription { get; init; } = "GameOfGeeM2 database server";
    public string Website { get; init; } = string.Empty;
    public ushort FormHandleMessageId { get; init; }
    public ushort StartNowMessageId { get; init; }
    public ushort StartOkMessageId { get; init; }
    public ushort QuitMessageIdentifier { get; init; }
    public int PacketBufferSize { get; init; } = 64 * 1024;
    public int ServerPort { get; init; }
    public int GatePort { get; init; }
    public bool ShowBlockedIpLog { get; init; }
    public bool ShowLogMessages { get; set; } = true;
    public bool ShowCharacterQueryLog { get; set; }
    public bool UsesSqliteDatabase { get; init; }
    public string DataDatabaseFilePath { get; init; } = string.Empty;
    public RankingSchedule Ranking { get; init; } = new();
    public IReadOnlyList<GateRoute> Routes { get; init; } = Array.Empty<GateRoute>();
    public bool UseActiveRunGate { get; init; }
}

/// <summary>Optional callbacks supplied by the real DBServer host.</summary>
public sealed class DbServerRuntimeHooks
{
    public Action? LoadConfiguration { get; init; }
    public Action? LoadDataSaveDatabaseConfiguration { get; init; }
    public Action<string>? ExtractEmbeddedRoleDatabase { get; init; }
    public Action? InitializeRoleDatabase { get; init; }
    public Action? RunRoleDatabase { get; init; }
    public Action? OpenGameCenterConnection { get; init; }
    public Action? CloseGameCenterConnection { get; init; }
    public Func<IPAddress, bool>? IsAuthorizedServerAddress { get; init; }
    public Action<TcpClient, ReadOnlyMemory<byte>>? ProcessServerPacket { get; init; }
    public Action<TcpClient, ReadOnlyMemory<byte>>? ProcessGateBuffer { get; init; }
    public Action? RefreshRankings { get; init; }
    public Action? LoadGateIds { get; init; }
    public Action? LoadIpTable { get; init; }
    public Action<string>? LoadCharacterFilter { get; init; }
    public Func<IWin32Window, bool>? ShowGeneralSettings { get; init; }
    public Action<IWin32Window>? ShowRouteManager { get; init; }
    public Action<IWin32Window, Point>? ShowRanking { get; init; }
    public Action<IWin32Window>? ShowDataManager { get; init; }
    /// <summary>Optional modal select-gate dialog composition.</summary>
    public Action<IWin32Window>? ShowSelectGateTest { get; init; }
    public Action<ushort, string>? SendGameCenterMessage { get; init; }
    public Func<IReadOnlyList<ModuleRow>>? GetModules { get; init; }
    public Func<int>? GetOnlineSelectCharacterCount { get; init; }
    public Func<string>? CurrentWorkStatus { get; init; }
    public Func<ServerCounters>? Counters { get; init; }
    public Action? Shutdown { get; init; }
}

/// <summary>
/// Concrete DBServer composition root for the staged WinForms port.
///
/// The role database and export dialog are owned here, so the main form's
/// <c>MENU_OUTDATA</c> command reaches a live provider-backed data source.
/// Remaining Delphi services are explicit hooks; no provider or socket is
/// created implicitly when a hook is absent.
/// </summary>
public sealed class DbServerRuntimeComposition : IDbServerRuntime, IDbServerGateSettings, IDisposable
{
    private readonly DbServerRuntimeOptions _options;
    private readonly DbServerRuntimeHooks _hooks;
    private readonly HumanExportMenuAdapter _humanExport;
    private readonly IDisposable? _ownedRoleDatabase;
    private readonly Action? _defaultInitializeRoleDatabase;
    private bool _disposed;

    public DbServerRuntimeComposition(
        HumanExportMenuAdapter humanExport,
        DbServerRuntimeOptions? options = null,
        DbServerRuntimeHooks? hooks = null,
        IDisposable? ownedRoleDatabase = null,
        Action? defaultInitializeRoleDatabase = null)
    {
        _humanExport = humanExport ?? throw new ArgumentNullException(nameof(humanExport));
        _options = options ?? new();
        _hooks = hooks ?? new();
        _ownedRoleDatabase = ownedRoleDatabase;
        _defaultInitializeRoleDatabase = defaultInitializeRoleDatabase;
    }

    /// <summary>Builds a provider-neutral MySQL composition.</summary>
    public static DbServerRuntimeComposition CreateMySql(
        MySqlRoleDatabaseOptions databaseOptions,
        Func<MySqlRoleDatabaseOptions, DbConnection> connectionFactory,
        Func<IWin32Window, IHumanExportHost>? hostFactory = null,
        Action<Exception>? reportError = null,
        DbServerRuntimeOptions? runtimeOptions = null,
        DbServerRuntimeHooks? hooks = null)
    {
        ArgumentNullException.ThrowIfNull(databaseOptions);
        ArgumentNullException.ThrowIfNull(connectionFactory);
        var roleDatabase = new MySqlRoleDatabase(databaseOptions, connectionFactory);
        var source = new MySqlHumanExportDataSource(roleDatabase, reportError);
        var menu = hostFactory is null
            ? HumanExportMenuAdapter.CreateWinForms(source)
            : new HumanExportMenuAdapter(source, hostFactory);
        // The Delphi startup calls THumanDB.Init before serving requests.  Keep
        // that responsibility in the composition root while still allowing an
        // application host to replace it with a broader initialization routine.
        return new DbServerRuntimeComposition(menu, runtimeOptions, hooks, roleDatabase, roleDatabase.Initialize);
    }

    /// <summary>
    /// Builds the SQLite composition used by the DBServer FDB role store.
    /// The provider connection and schema callbacks remain injected, while
    /// the runtime owns the role database for the lifetime of the composition.
    /// </summary>
    public static DbServerRuntimeComposition CreateSqlite(
        string databaseFilePath,
        SqliteRoleDatabaseOptions databaseOptions,
        Func<IWin32Window, IHumanExportHost>? hostFactory = null,
        Action<Exception>? reportError = null,
        DbServerRuntimeOptions? runtimeOptions = null,
        DbServerRuntimeHooks? hooks = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseFilePath);
        ArgumentNullException.ThrowIfNull(databaseOptions);
        var roleDatabase = new SqliteRoleDatabase(databaseFilePath, databaseOptions);
        var source = new SqliteHumanExportDataSource(roleDatabase, reportError);
        var menu = hostFactory is null
            ? HumanExportMenuAdapter.CreateWinForms(source)
            : new HumanExportMenuAdapter(source, hostFactory);
        var options = (runtimeOptions ?? new DbServerRuntimeOptions()) with
        {
            UsesSqliteDatabase = true,
            DataDatabaseFilePath = databaseFilePath
        };
        return new DbServerRuntimeComposition(menu, options, hooks, roleDatabase, roleDatabase.Initialize);
    }

    public string ExecutableDirectory => _options.ExecutableDirectory;
    public string ProgramName => _options.ProgramName;
    public string ProductName => _options.ProductName;
    public string ProgramDescription => _options.ProgramDescription;
    public string Website => _options.Website;
    public ushort FormHandleMessageId => _options.FormHandleMessageId;
    public ushort StartNowMessageId => _options.StartNowMessageId;
    public ushort StartOkMessageId => _options.StartOkMessageId;
    public ushort QuitMessageIdentifier => _options.QuitMessageIdentifier;
    public int PacketBufferSize => _options.PacketBufferSize;
    public int ServerPort => _options.ServerPort;
    public int GatePort => _options.GatePort;
    public bool ShowBlockedIpLog => _options.ShowBlockedIpLog;
    public bool ShowLogMessages { get => _options.ShowLogMessages; set => _options.ShowLogMessages = value; }
    public bool ShowCharacterQueryLog { get => _options.ShowCharacterQueryLog; set => _options.ShowCharacterQueryLog = value; }
    public bool DataDatabaseReady { get; private set; }
    public bool HumanDatabaseReady { get; private set; }
    public string DataDatabaseFilePath => _options.DataDatabaseFilePath;
    public RankingSchedule Ranking => _options.Ranking;
    public IReadOnlyList<GateRoute> Routes => _options.Routes;
    public bool UsesSqliteDatabase => _options.UsesSqliteDatabase;
    public bool UseActiveRunGate => _options.UseActiveRunGate;
    public string CurrentWorkStatus => _hooks.CurrentWorkStatus?.Invoke() ?? string.Empty;
    public ServerCounters Counters => _hooks.Counters?.Invoke() ?? new();

    public void LoadConfiguration() => _hooks.LoadConfiguration?.Invoke();
    public void LoadDataSaveDatabaseConfiguration()
    {
        // Delphi marks the data-save database as usable only after the
        // configuration/open step succeeds.  AcceptLoopAsync relies on this
        // readiness gate before admitting SelectGate/GameCenter clients.
        DataDatabaseReady = false;
        if (_hooks.LoadDataSaveDatabaseConfiguration is null) return;
        _hooks.LoadDataSaveDatabaseConfiguration();
        DataDatabaseReady = true;
    }

    /// <summary>Allows a host that loads the data database outside this adapter
    /// to publish the same successful readiness transition explicitly.</summary>
    public void MarkDataDatabaseReady() => DataDatabaseReady = true;
    public void ExtractEmbeddedRoleDatabase(string destinationPath) => _hooks.ExtractEmbeddedRoleDatabase?.Invoke(destinationPath);
    public void InitializeRoleDatabase()
    {
        HumanDatabaseReady = false;
        var initialize = _hooks.InitializeRoleDatabase ?? _defaultInitializeRoleDatabase;
        if (initialize is null) return;
        initialize();
        HumanDatabaseReady = true;
    }
    public void RunRoleDatabase() => _hooks.RunRoleDatabase?.Invoke();
    public void OpenGameCenterConnection() => _hooks.OpenGameCenterConnection?.Invoke();
    public void CloseGameCenterConnection() => _hooks.CloseGameCenterConnection?.Invoke();
    public bool IsAuthorizedServerAddress(IPAddress address) => _hooks.IsAuthorizedServerAddress?.Invoke(address) ?? true;
    public void ProcessServerPacket(TcpClient client, ReadOnlyMemory<byte> packet) => _hooks.ProcessServerPacket?.Invoke(client, packet);
    public void ProcessGateBuffer(TcpClient client, ReadOnlyMemory<byte> data) => _hooks.ProcessGateBuffer?.Invoke(client, data);
    public void RefreshRankings() => _hooks.RefreshRankings?.Invoke();
    public void LoadGateIds() => _hooks.LoadGateIds?.Invoke();
    public void LoadIpTable() => _hooks.LoadIpTable?.Invoke();
    public void LoadCharacterFilter(string fileName) => _hooks.LoadCharacterFilter?.Invoke(fileName);
    public bool ShowGeneralSettings(IWin32Window owner) => _hooks.ShowGeneralSettings?.Invoke(owner) ?? false;
    public void ShowRouteManager(IWin32Window owner) => _hooks.ShowRouteManager?.Invoke(owner);
    public void ShowRanking(IWin32Window owner, Point position) => _hooks.ShowRanking?.Invoke(owner, position);
    public void ShowDataManager(IWin32Window owner) => _hooks.ShowDataManager?.Invoke(owner);
    public void ShowHumanExport(IWin32Window owner) => _humanExport.Show(owner);
    /// <summary>Creates the modal export form for hosts that manage its Show lifecycle.</summary>
    public TFrmHumanExport CreateHumanExportForm(IHumanExportHost host) =>
        new(_humanExport.DataSource, host);
    public void ShowSelectGateTest(IWin32Window owner) => _hooks.ShowSelectGateTest?.Invoke(owner);
    public void SendGameCenterMessage(ushort identifier, string text) => _hooks.SendGameCenterMessage?.Invoke(identifier, text);
    public IReadOnlyList<ModuleRow> GetModules() => _hooks.GetModules?.Invoke() ?? Array.Empty<ModuleRow>();
    public int GetOnlineSelectCharacterCount() => _hooks.GetOnlineSelectCharacterCount?.Invoke() ?? 0;
    public void Shutdown() => _hooks.Shutdown?.Invoke();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _ownedRoleDatabase?.Dispose();
    }

}
