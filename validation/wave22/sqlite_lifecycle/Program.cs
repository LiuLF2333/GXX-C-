using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.DBServer;
using Microsoft.Data.Sqlite;

var root = Path.Combine(Path.GetTempPath(), "SqliteRoleLifecycle-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
var path = Path.Combine(root, "role.db");
var initCalls = 0;
var finalCalls = 0;
var errors = new List<Exception>();
try
{
    using (var database = new SqliteRoleDatabase(path, new SqliteRoleDatabaseOptions
    {
        ConnectionFactory = file => new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, ForeignKeys = true, Pooling = false
        }.ToString()),
        InitializeRoleStores = _ => initCalls++,
        FinalizeRoleStores = _ => finalCalls++,
        LogMessage = message => errors.Add(new InvalidOperationException(message))
    }))
    {
        database.Initialize();
        database.Initialize();
        Check(initCalls == 1, "Initialize is idempotent and invokes the role-store hook once");

        using (var command = database.Connection.CreateCommand())
        {
            command.CommandText = "INSERT INTO Human(Account, HumanName, Level, IsDelete) VALUES ('acct', 'role', 77, 0);";
            command.ExecuteNonQuery();
        }
        var export = new SqliteHumanExportDataSource(database, errors.Add);
        Check(export.SearchByLevel(10, 70).Single().RoleName == "role", "export reads through initialized connection");

        database.BeginTransaction();
        CheckThrows<InvalidOperationException>(() => database.BeginTransaction(), "nested transactions are rejected");
        database.RollBack();
        CheckThrows<InvalidOperationException>(() => database.Commit(), "commit without an active transaction is rejected");

        database.BeginTransaction();
        database.Final();
        Check(finalCalls == 1 && !database.IsInitialized, "Final invokes the hook and closes the connection");
        CheckThrows<InvalidOperationException>(() => database.BeginTransaction(), "transaction after Final requires reinitialization");
    }
    Check(finalCalls == 1, "Dispose after Final does not invoke final hook twice");
    Check(errors.Count == 0, "lifecycle smoke produced no diagnostics");

    var pascal = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
        "..", "..", "..", "..", "..", "..", "..", "DBServer", "SqliteRoleDB.pas")));
    Check(pascal.Contains("FDB.Connected := False", StringComparison.Ordinal), "Delphi closes FDB during DoFainal");
    Check(pascal.Contains("FDB.BeginTransaction", StringComparison.Ordinal), "Delphi owns transactions on the role DB");
    Console.WriteLine("SQLite role lifecycle checks passed.");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckThrows<T>(Action operation, string message) where T : Exception
{
    try { operation(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}
