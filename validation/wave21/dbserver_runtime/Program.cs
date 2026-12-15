using System.Data;
using System.Data.Common;
using System.Net;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var source = new FakeExportSource();
var menu = new HumanExportMenuAdapter(source, _ => new FakeExportHost());
var calls = new List<string>();
using var runtime = new DbServerRuntimeComposition(
    menu,
    new DbServerRuntimeOptions { ProgramName = "DBServer.Test", UseActiveRunGate = true },
    new DbServerRuntimeHooks
    {
        LoadConfiguration = () => calls.Add("config"),
        LoadDataSaveDatabaseConfiguration = () => calls.Add("data-config"),
        InitializeRoleDatabase = () => calls.Add("init"),
        IsAuthorizedServerAddress = _ => false
    });
Check(runtime.ProgramName == "DBServer.Test", "options flow into runtime");
Check(runtime.UseActiveRunGate, "active gate capability flows into runtime");
runtime.LoadConfiguration();
runtime.LoadDataSaveDatabaseConfiguration();
runtime.InitializeRoleDatabase();
Check(runtime.DataDatabaseReady, "data database readiness is published only after the configured load hook succeeds");
Check(runtime.HumanDatabaseReady, "database readiness is raised after initialization");
Check(calls.SequenceEqual(["config", "data-config", "init"]), "lifecycle hooks preserve order");
Check(!runtime.IsAuthorizedServerAddress(IPAddress.Loopback), "authorization hook is delegated");
Check(ReferenceEquals(menu.DataSource, source), "menu adapter retains provider-backed source");

using var unconfiguredRuntime = new DbServerRuntimeComposition(
    new HumanExportMenuAdapter(source, _ => new FakeExportHost()));
unconfiguredRuntime.LoadDataSaveDatabaseConfiguration();
unconfiguredRuntime.InitializeRoleDatabase();
Check(!unconfiguredRuntime.DataDatabaseReady, "missing data-database loader does not publish a false ready state");
Check(!unconfiguredRuntime.HumanDatabaseReady, "missing role-database initializer does not publish a false ready state");

using var failedLoadRuntime = new DbServerRuntimeComposition(
    new HumanExportMenuAdapter(source, _ => new FakeExportHost()),
    hooks: new DbServerRuntimeHooks { LoadDataSaveDatabaseConfiguration = () => throw new IOException("config failure") });
try { failedLoadRuntime.LoadDataSaveDatabaseConfiguration(); } catch (IOException) { }
Check(!failedLoadRuntime.DataDatabaseReady, "failed config load leaves the data database unavailable");

using var mysqlRuntime = DbServerRuntimeComposition.CreateMySql(
    new MySqlRoleDatabaseOptions("localhost", "user", "password", "role", 3306),
    _ => new FakeConnection());
Check(mysqlRuntime.GetModules().Count == 0, "default module hook is empty and safe");
Check(mysqlRuntime.IsAuthorizedServerAddress(IPAddress.Loopback), "provider-neutral runtime defaults to allowing server addresses");
mysqlRuntime.Dispose();

var overrideCalls = 0;
using var overrideRuntime = DbServerRuntimeComposition.CreateMySql(
    new MySqlRoleDatabaseOptions("localhost", "user", "password", "role", 3306),
    _ => new FakeConnection(),
    runtimeOptions: new DbServerRuntimeOptions { ProgramName = "Override" },
    hooks: new DbServerRuntimeHooks { InitializeRoleDatabase = () => overrideCalls++ });
overrideRuntime.InitializeRoleDatabase();
Check(overrideCalls == 1 && overrideRuntime.HumanDatabaseReady, "explicit initialization hook overrides provider default");

var nullFactoryThrown = false;
try
{
    _ = DbServerRuntimeComposition.CreateMySql(
        new MySqlRoleDatabaseOptions("localhost", "user", "password", "role", 3306),
        null!);
}
catch (ArgumentNullException)
{
    nullFactoryThrown = true;
}
Check(nullFactoryThrown, "provider factory is required at composition boundary");
Console.WriteLine("DBServer runtime composition checks passed.");

sealed class FakeExportSource : IHumanExportDataSource
{
    public IReadOnlyList<HumanExportRole> SearchByLevel(int limitCount, int minimumLevel) =>
        [new HumanExportRole("Hero", "Account")];
    public IReadOnlyList<string> GetMobileNumbers(bool onlyBoundMobile) => ["13800138000"];
}

sealed class FakeExportHost : IHumanExportHost
{
    public string? SelectSaveFile(HumanExportSaveDialogOptions options) => null;
    public void SaveLines(string path, IReadOnlyList<string> lines) { }
    public void ShowMessage(string message, string caption, HumanExportMessageKind kind) { }
    public DialogResult ShowModal(Form form) => DialogResult.Cancel;
}

sealed class FakeConnection : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;
    [System.Diagnostics.CodeAnalysis.AllowNull]
    public override string ConnectionString { get; set; } = string.Empty;
    public override string Database => "role";
    public override string DataSource => "test";
    public override string ServerVersion => "0";
    public override ConnectionState State => _state;
    public override void Open() => _state = ConnectionState.Open;
    public override void Close() => _state = ConnectionState.Closed;
    public override void ChangeDatabase(string databaseName) { }
    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        throw new NotSupportedException();
    protected override DbCommand CreateDbCommand() => throw new NotSupportedException();
}
