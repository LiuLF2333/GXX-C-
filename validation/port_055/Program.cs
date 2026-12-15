using GameOfGeeM2.CSharp.M2Engine;

var host = new FakeHost();
using var engine = new TAccessEngine("shop.mdb", host);
Check(host.CreatedDatabase && !host.Overwrite, "CreateAccessDB called with overwrite false");
Check(host.CreatedTable == TAccessEngine.ShopItemTable, "missing shop table is created");
Check(host.Index == ("iFLD_ITEMNAME", "FLD_ITEMNAME", true, true), "unique primary index created");
Check(host.Runtime.ConnectionString == "Provider=Microsoft.Jet.OLEDB.4.0;Data Source=shop.mdb;Persist Security Info=False", "Jet connection string");
Check(!host.Runtime.LoginPrompt && host.Runtime.KeepConnection && engine.Connect(), "connection defaults and connect");
Check(engine.LoadTable("TBL_SHOPITEM") && !engine.LoadTable("tbl_shopitem"), "table existence and exact names");
Check(engine.GetTable("TBL_SHOPITEM") is not null && engine.GetTable("tbl_shopitem") is null, "table lookup is ordinal");

var shop = engine.GetTable("TBL_SHOPITEM")!;
var other = engine.GetTable("Audit")!;
shop.AddSQL("select * from items");
Check(ReferenceEquals(shop.ADOQuery, other.ADOQuery), "table wrappers share the global query");
shop.OpenSQL();
Check(shop.Count == 3 && ReferenceEquals(shop["Name"], host.Query.FieldValue), "query forwarding");
shop.NextSQL();
shop.CloseSQL();
shop.ClearSQL();
shop.AddSQL("delete from items");
shop.ExecSQL();
Check(host.Query.Sql.SequenceEqual(new[] { "delete from items" }) && host.Query.NextCount == 1 && host.Query.OpenCount == 1 && !host.Query.Opened && host.Query.Executed,
    "SQL operations forward to shared query");

shop.Lock();
other.Lock();
other.Unlock();
shop.Unlock();
Check(true, "critical section is recursive");

engine.SetTable("Audit", null);
Check(engine.GetTable("Audit") is null, "nil assignment frees wrapper but preserves the table entry");
var replacement = new TAccessTable(engine, "Audit");
engine.SetTable("Audit", replacement);
Check(ReferenceEquals(engine.GetTable("Audit"), replacement), "nil table entry can be assigned a wrapper again");

var firstApartment = new FakeApartment();
var secondApartment = new FakeApartment();
var firstHost = new FakeHost();
var secondHost = new FakeHost();
using (var firstEngine = new TAccessEngine("first.mdb", firstHost, firstApartment))
using (var secondEngine = new TAccessEngine("second.mdb", secondHost, secondApartment))
{
    TAccessTable firstTable = firstEngine.GetTable("Audit")!;
    TAccessTable secondTable = secondEngine.GetTable("Audit")!;
    Check(ReferenceEquals(firstTable.ADOQuery, secondTable.ADOQuery) &&
        ReferenceEquals(firstTable.ADOQuery, secondHost.Query),
        "tables from multiple engines use the current unit-global query");
    Check(ReferenceEquals(firstEngine.ADOQuery, secondEngine.ADOQuery),
        "engine query access follows the unit-global query");
    Check(firstApartment.InitializeCount == 1 && secondApartment.InitializeCount == 1,
        "each constructor initializes its COM apartment");

    firstEngine.Disconnect();
    Check(!secondHost.Runtime.Connected && !secondHost.Query.Prepared,
        "operations from the first engine target the current global connection/query");

    secondEngine.Dispose();
    Check(ReferenceEquals(firstTable.ADOQuery, firstHost.Query),
        "disposing the newest engine restores the remaining shared state safely");
    Check(secondApartment.UninitializeCount == 1 && firstApartment.UninitializeCount == 0,
        "disposing an engine pairs its COM apartment lifetime");
}
Check(firstApartment.UninitializeCount == 1 && secondApartment.UninitializeCount == 1,
    "all engine COM apartment initializations are paired");

engine.Disconnect();
Check(!host.Runtime.KeepConnection && !host.Query.Prepared && !host.Runtime.Connected, "disconnect state");
host.Runtime.FailConnect = true;
Check(!engine.Connect(), "Connect returns false on exception");

var failedHost = new FakeHost { FailInitialConnect = true };
using var failedEngine = new TAccessEngine("offline.mdb", failedHost);
Check(failedHost.Logged == "[Exception] TAccessEngine ADOConnection:Connected" && !failedEngine.Connect(),
    "constructor logs initial connection failure and later Connect reports failure");

Console.WriteLine("DataManage compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IAccessDatabaseHost
{
    public bool CreatedDatabase;
    public bool Overwrite;
    public string? CreatedTable;
    public (string Index, string Field, bool Unique, bool Primary) Index;
    public string? Logged;
    public bool FailInitialConnect;
    public List<string> Tables = ["Audit"];
    public FakeRuntime Runtime = null!;
    public FakeQuery Query = null!;

    public bool CreateAccessDatabase(string fileName, bool overwrite) { CreatedDatabase = true; Overwrite = overwrite; return false; }
    public bool TableExists(string fileName, string tableName) => Tables.Contains(tableName, StringComparer.Ordinal);
    public void CreateTable(string fileName, string tableName, string fieldDefinition)
    {
        CreatedTable = tableName;
        if (fieldDefinition != TAccessEngine.ShopItemFields) throw new InvalidOperationException("shop schema definition");
        Tables.Add(tableName);
    }
    public void CreateIndex(string fileName, string tableName, string indexName, string fieldName, bool unique, bool primary) => Index = (indexName, fieldName, unique, primary);
    public IReadOnlyList<string> GetTableList(string fileName) => Tables;
    public IAccessDatabaseRuntime CreateRuntime(string connectionString)
    {
        Runtime = new FakeRuntime { FailConnect = FailInitialConnect };
        Query = new FakeQuery();
        Runtime.Query = Query;
        return Runtime;
    }
    public void Log(string message) => Logged = message;
}

sealed class FakeApartment : GameOfGeeM2.CSharp.M2Engine.RecoveredSlices.IDataManageComApartment
{
    public int InitializeCount;
    public int UninitializeCount;
    public void Initialize() => InitializeCount++;
    public void Uninitialize() => UninitializeCount++;
}

sealed class FakeRuntime : IAccessDatabaseRuntime
{
    public string ConnectionString { get; set; } = "";
    public bool LoginPrompt { get; set; }
    public bool KeepConnection { get; set; }
    public bool Connected { get; private set; }
    public bool FailConnect;
    public FakeQuery Query = null!;
    public void Connect() { if (FailConnect) throw new InvalidOperationException(); Connected = true; }
    public void Disconnect() => Connected = false;
    public IAccessQuery CreateQuery() => Query;
    public void Dispose() { }
}

sealed class FakeQuery : IAccessQuery
{
    public bool Prepared { get; set; }
    public int RecordCount => 3;
    public object? NativeQuery => this;
    public object? Parameters => "parameters";
    public object FieldValue = new();
    public List<string> Sql = [];
    public int NextCount;
    public int OpenCount;
    public bool Opened;
    public bool Executed;
    public object? GetField(string name) => FieldValue;
    public void ClearSql() => Sql.Clear();
    public void AddSql(string sql) => Sql.Add(sql);
    public void Open() { OpenCount++; Opened = true; }
    public void Next() => NextCount++;
    public void Close() => Opened = false;
    public void Execute() => Executed = true;
    public void Dispose() { }
}
