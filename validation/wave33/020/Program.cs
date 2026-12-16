using Microsoft.Data.Sqlite;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteM2DataDB.pas"));
int createStart = source.IndexOf("FDB.BeginTransaction;", source.IndexOf("if FileExists(FileName) then", StringComparison.Ordinal), StringComparison.Ordinal);
Check(createStart >= 0, "Delphi first-time schema creation begins a transaction");
int execute = source.IndexOf("FDB.Execute(SQLITE_CREATE_M2DATA_TABLES)", createStart, StringComparison.Ordinal);
int commit = source.IndexOf("FDB.Commit", execute, StringComparison.Ordinal);
Check(execute > createStart && commit > execute, "Delphi schema creation commits only after the full script succeeds");
string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteM2DataDB.candidate.cs"));
Check(port.Contains("NormalizeVersionLiteral(statement)", StringComparison.Ordinal) &&
      port.Contains("values ('version',", StringComparison.OrdinalIgnoreCase),
    "the C# schema executor normalizes the known historical VALUES literal before execution");

string path = Path.Combine(Path.GetTempPath(), "wave33-sqlite-m2-schema-tx-" + Guid.NewGuid().ToString("N") + ".db");
var logged = new List<string>();
var host = new SqliteM2DataHost
{
    DatabasePath = path,
    ConnectionFactory = p => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = p }.ToString()),
    CreateSchemaSql = "create table Items (id integer); create table SchemaMarker (id integer); this is invalid sql;",
    Log = message => logged.Add(message)
};

try
{
    using var db = new SqliteM2DataDB(host);
    bool initializationFailed = false;
    try { db.Init(); }
    catch (SqliteException) { initializationFailed = true; }
    Check(initializationFailed, "invalid schema statement surfaces the initialization failure");
    Check(logged.Count > 0, "failed schema creation reports its database error");

    using var verify = db.DataBase!.CreateCommand();
    verify.CommandText = "select count(*) from sqlite_master where type='table' and name in ('Items','SchemaMarker')";
    Check(Convert.ToInt32(verify.ExecuteScalar()) == 0,
        "failed first-time schema creation rolls back every preceding DDL statement");
}
finally
{
    DeleteDatabaseFiles(path);
}

string compatiblePath = Path.Combine(Path.GetTempPath(), "wave33-sqlite-m2-schema-literals-" + Guid.NewGuid().ToString("N") + ".db");
try
{
    var compatibleHost = new SqliteM2DataHost
    {
        DatabasePath = compatiblePath,
        ConnectionFactory = p => new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = p }.ToString()),
        CreateSchemaSql = "create table db_constant (ConstName text, ConstValue integer); insert into db_constant(ConstName, ConstValue) values (\"version\",20200916); " +
                          "create table Items (ParentID integer, ItemType integer, ItemIndex integer, DBIndex integer, Name text); " +
                          "create table UserShopItem (ShopID integer, ItemID integer, ItemDBName text, ItemName text); " +
                          "create table AuctionData (AuctionID integer, ItemDBName text, ItemName text);"
    };

    using var db = new SqliteM2DataDB(compatibleHost);
    db.Init();
    using var verify = db.DataBase!.CreateCommand();
    verify.CommandText = "select ConstValue from db_constant where ConstName='version'";
    Check(Convert.ToInt32(verify.ExecuteScalar()) == 20200916,
        "the historical double-quoted version-literal input is normalized and inserted by the C# schema path");
}
finally
{
    DeleteDatabaseFiles(compatiblePath);
}

static void DeleteDatabaseFiles(string basePath)
{
    foreach (string suffix in new[] { string.Empty, "-shm", "-wal" })
        try { File.Delete(basePath + suffix); } catch { }
}

Console.WriteLine("SQLite M2 schema transaction parity checks passed.");
