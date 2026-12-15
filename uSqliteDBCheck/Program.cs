using GameOfGeeM2.CSharp.GameCenter;
using Microsoft.Data.Sqlite;
using System.Data.Common;

var root = Path.Combine(Path.GetTempPath(), "gxx-sqlite-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var runtime = new TestRuntime();
    var missing = Path.Combine(root, "missing.db");
    Check(!USqliteDB.ProcessSqliteDB(missing, runtime), "missing file returns false");
    Check(runtime.Messages.Single() == "Sqlite数据库: " + missing + " 不存在", "missing-file message");

    var noStd = Path.Combine(root, "no-std.db");
    Create(noStd, "CREATE TABLE Other(Id INTEGER);");
    runtime.Messages.Clear();
    Check(!USqliteDB.ProcessSqliteDB(noStd, runtime), "missing StdItems returns false");
    Check(runtime.Messages.Single() == "数据库中的表: StdItems 不存在", "StdItems message");

    var noMonster = Path.Combine(root, "no-monster.db");
    Create(noMonster, "CREATE TABLE StdItems(Id INTEGER, element21 INTEGER);");
    runtime.Messages.Clear();
    Check(!USqliteDB.ProcessSqliteDB(noMonster, runtime), "missing Monster returns false");
    var stdColumns = Columns(noMonster, "StdItems");
    Check(stdColumns.Contains("element21", StringComparer.OrdinalIgnoreCase), "existing column casing is preserved");
    Check(stdColumns.Contains("Element22") && stdColumns.Contains("Element23") && stdColumns.Contains("Element24"), "four Element columns are ensured before Monster check");
    Check(runtime.Messages.Single() == "数据库中的表: Monster 不存在", "Monster message");

    var noMagic = Path.Combine(root, "no-magic.db");
    Create(noMagic, "CREATE TABLE StdItems(Id INTEGER); CREATE TABLE Monster(Id INTEGER);");
    runtime.Messages.Clear();
    Check(!USqliteDB.ProcessSqliteDB(noMagic, runtime), "missing Magic returns false");
    var monsterColumns = Columns(noMagic, "Monster");
    Check(monsterColumns.Contains("ExploreItem") && monsterColumns.Contains("DisableSimpleActor"), "Monster columns are migrated before Magic check");
    Check(runtime.Messages.Single() == "数据库中的表: Magic 不存在", "Magic message");

    var valid = Path.Combine(root, "valid.db");
    Create(valid, "CREATE TABLE StdItems(Id INTEGER); CREATE TABLE Monster(Id INTEGER); CREATE TABLE Magic(Id INTEGER);");
    runtime.Messages.Clear();
    Check(USqliteDB.ProcessSqliteDB(valid, runtime), "complete schema returns true");
    Check(runtime.Messages.Count == 0, "valid schema has no messages");
    Check(USqliteDB.ProcessSqliteDB(valid, runtime), "second pass is idempotent");
    Console.WriteLine("uSqliteDB SQLite boundary checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static void Create(string path, string sql)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadWriteCreate, Pooling = false }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static string[] Columns(string path, string table)
{
    using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = $"SELECT * FROM {table} LIMIT 0";
    using var reader = command.ExecuteReader();
    return Enumerable.Range(0, reader.FieldCount).Select(reader.GetName).ToArray();
}

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
}

sealed class TestRuntime : ISqliteDbRuntime
{
    public List<string> Messages { get; } = new();
    public bool FileExists(string fileName) => File.Exists(fileName);
    public DbConnection OpenExistingDatabase(string fileName)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = fileName, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }
    public void ShowMessage(string message) => Messages.Add(message);
}

