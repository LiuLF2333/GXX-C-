using Microsoft.Data.Sqlite;
using GameOfGeeM2.CSharp.DBServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var directory = Path.Combine(Path.GetTempPath(), "wave22-sqlite-humanexport-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
var fileName = Path.Combine(directory, "role.db");
var diagnostics = new List<string>();
RoleDbDiagnostics.MainOutMessage = diagnostics.Add;

try
{
    using var database = new SqliteRoleDatabase(fileName, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = path => new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false
        }.ToString())
    });
    database.Initialize();
    Exec(database, "INSERT INTO Human(Account,HumanName,Level,MobileNumber,IsMobileBind) VALUES ('acct-a','Alice',30,'13800138000',1);");
    Exec(database, "INSERT INTO Human(Account,HumanName,Level,MobileNumber,IsMobileBind) VALUES ('acct-b','Bob',10,'13800138000',0);");
    Exec(database, "INSERT INTO Human(Account,HumanName,Level,MobileNumber,IsMobileBind) VALUES ('acct-c','Cara',40,'13900139000',1);");

    var source = new SqliteHumanExportDataSource(database, error => diagnostics.Add(error.Message));
    var roles = source.SearchByLevel(2, 20);
    Check(roles.Count == 2 && roles[0] == new HumanExportRole("Alice", "acct-a") && roles[1] == new HumanExportRole("Cara", "acct-c"),
        "SQLite role search preserves Delphi SQL order, level predicate, and limit parameter");
    var allMobiles = source.GetMobileNumbers(false);
    Check(allMobiles.SequenceEqual(new[] { "13800138000", "13900139000" }),
        "SQLite mobile export uses DISTINCT and excludes empty values");
    var boundMobiles = source.GetMobileNumbers(true);
    Check(boundMobiles.SequenceEqual(new[] { "13800138000", "13900139000" }),
        "SQLite bound-mobile export applies IsMobileBind = 1");

    Console.WriteLine("SQLite HumanExport adapter checks passed.");
}
finally
{
    RoleDbDiagnostics.MainOutMessage = _ => { };
    Directory.Delete(directory, recursive: true);
}

static void Exec(SqliteRoleDatabase database, string sql)
{
    using var command = database.Connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}
