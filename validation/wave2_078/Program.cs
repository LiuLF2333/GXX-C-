using System.Data.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var cs = new SqliteConnectionStringBuilder
{
    DataSource = "mysql-storage-check",
    Mode = SqliteOpenMode.Memory,
    Cache = SqliteCacheMode.Shared,
    ForeignKeys = true
}.ToString();
using var anchor = new SqliteConnection(cs);
anchor.Open();
Func<DbConnection> factory = () => new SqliteConnection(cs);
using (var command = anchor.CreateCommand())
{
    command.CommandText = """
        CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY AUTOINCREMENT, HumanName TEXT NOT NULL UNIQUE);
        CREATE TABLE Items(ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL, MakeIndex INTEGER NOT NULL, DBIndex INTEGER NOT NULL, Name TEXT NOT NULL DEFAULT '', PRIMARY KEY(ParentID,ItemType,ItemIndex));
        CREATE TABLE ItemElementAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemAddDataByte(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemAddDataInt(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemAddDataText(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemFlute(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemProgress(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemProperty(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        CREATE TABLE ItemValueAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
        INSERT INTO StorageEx(HumanName) VALUES ('O''Brien');
        INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) VALUES (1,0,0,101,201,'old');
        INSERT INTO ItemProperty(ParentID,ItemType,ItemIndex) VALUES (1,0,0);
        """;
    command.ExecuteNonQuery();
}

var adapter = new Items();
var diagnostics = new Diagnostics();
var storage = new MySqlStorageDB(factory, adapter, diagnostics);
storage.Initialize();

var id = -5;
var loaded = new List<object>();
storage.LoadStorageItems("O'Brien", loaded, ref id);
Check(id == 1 && loaded.Count == 1 && Equals(loaded[0], "old"), "load resolves existing id and passes item list through adapter");
Check(adapter.LastLoadSort && adapter.LastLoadType == 0, "load passes Delphi's ItemType 0 and sorted flag");

var newId = 0;
storage.LoadStorageItems("new'name", new List<object>(), ref newId);
Check(newId == 2, "missing storage is inserted using a parameter, including quote characters");
Check(Count(anchor, "select count(*) from StorageEx where HumanName = @name", ("@name", "new'name")) == 1, "hostile-looking name remains literal data");

int beforeMissingDelete = Count(anchor, "select count(*) from StorageEx");
Check(!storage.DeleteStorageItem(0, "does-not-exist", 1, 1), "delete does not create a missing storage");
Check(!storage.ClearStorageItem(0, "does-not-exist"), "clear does not create a missing storage");
Check(Count(anchor, "select count(*) from StorageEx") == beforeMissingDelete, "missing delete/clear leave StorageEx unchanged");

storage.SaveStorageItems("O'Brien", new object[] { "one", "two" }, id);
Check(Names(anchor, id).SequenceEqual(new[] { "one", "two" }), "bulk save replaces entries in source order");
Check(Count(anchor, "select count(*) from ItemProperty where ParentID=1") == 0, "bulk save deletes extension child rows");

Check(storage.AddStorageItem(id, "ignored", "three"), "add succeeds for an existing storage id");
Check(Names(anchor, id).SequenceEqual(new[] { "one", "two", "three" }), "add chooses next item index");
Check(storage.DeleteStorageItem(id, "ignored", 102, 202), "delete resolves item by make/db indexes");
Check(!storage.DeleteStorageItem(id, "ignored", -1, -1), "delete returns false for an absent item");
Check(storage.ClearStorageItem(id, "ignored"), "clear succeeds for existing storage");
Check(Count(anchor, "select count(*) from Items where ParentID=1") == 0, "clear removes items");

storage.SaveStorageItems("O'Brien", new object[] { "again" }, id);
storage.RenameHumanName("O'Brien", "Renamed");
Check(storage.GetAllHumans().Single().HumanName == "Renamed", "rename and GetAllHumans work");
storage.RenameHumanName("Renamed", "new'name");
Check(storage.GetAllHumans().Single().HumanName == "Renamed", "rename retains duplicate-name guard");

var typed = new MySqlStorageDB(factory, adapter, diagnostics, storageItemType: 4);
typed.SaveStorageItems("typed", new object[] { "typed-item" }, 0);
Check(storage.GetAllHumans().All(x => x.HumanName != "typed"), "GetAllHumans preserves the source's hard-coded ItemType=0 filter");

// Exercise failures after an earlier statement has already run. These *inner* catches
// roll back and return normally,
// so the Delphi outer wrapper does not emit a diagnostic for them.
var diagnosticCountBeforeTransactionalFailures = diagnostics.Errors.Count;
Exec(anchor, "INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) VALUES (1,0,99,777,888,'rollback')");
Exec(anchor, "INSERT INTO ItemElementAdd(ParentID,ItemType,ItemIndex) VALUES (1,0,99)");
Exec(anchor, "DROP TABLE ItemAddDataByte");
storage.SaveStorageItems("O'Brien", new object[] { "replacement" }, id);
Check(Names(anchor, id).Contains("rollback"), "failed save rolls back the prior item/child deletes");
Check(Count(anchor, "select count(*) from ItemElementAdd where ParentID=1 and ItemIndex=99") == 1,
    "failed save restores earlier child deletes");
Check(diagnostics.Errors.Count == diagnosticCountBeforeTransactionalFailures,
    "failed bulk save is swallowed by its inner transaction handler");
Exec(anchor, "CREATE TABLE ItemAddDataByte(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER)");

Exec(anchor, "DROP TABLE ItemProgress");
Check(!storage.DeleteStorageItem(id, "ignored", 777, 888), "delete reports false after a child-table failure");
Check(Names(anchor, id).Contains("rollback"), "failed delete rolls back item deletion");
Check(Count(anchor, "select count(*) from ItemElementAdd where ParentID=1 and ItemIndex=99") == 1,
    "failed delete restores earlier child deletes");
Check(diagnostics.Errors.Count == diagnosticCountBeforeTransactionalFailures,
    "failed delete is swallowed by its inner transaction handler");
Exec(anchor, "CREATE TABLE ItemProgress(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER)");

Exec(anchor, "DROP TABLE ItemValueAdd");
Check(!storage.ClearStorageItem(id, "ignored"), "clear reports false after a child-table failure");
Check(Names(anchor, id).Contains("rollback"), "failed clear rolls back item deletion");
Check(Count(anchor, "select count(*) from ItemElementAdd where ParentID=1 and ItemIndex=99") == 1,
    "failed clear restores earlier child deletes");
Check(diagnostics.Errors.Count == diagnosticCountBeforeTransactionalFailures,
    "failed clear is swallowed by its inner transaction handler");

Console.WriteLine("MySqlStorageDB compatibility checks passed using SQLite as a local ADO.NET fixture.");

static int Count(SqliteConnection connection, string sql, params (string Name, object Value)[] args)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    foreach (var (name, value) in args) command.Parameters.AddWithValue(name, value);
    return Convert.ToInt32(command.ExecuteScalar());
}

static void Exec(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static string[] Names(SqliteConnection connection, int id)
{
    using var command = connection.CreateCommand();
    command.CommandText = "select Name from Items where ParentID=$id and ItemType=0 order by ItemIndex";
    command.Parameters.AddWithValue("$id", id);
    using var reader = command.ExecuteReader();
    var values = new List<string>();
    while (reader.Read()) values.Add(reader.GetString(0));
    return values.ToArray();
}

sealed class Items : IMySqlStorageItemAdapter
{
    public bool LastLoadSort { get; private set; }
    public int LastLoadType { get; private set; }

    public IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex)
    {
        LastLoadSort = sortByDbIndex;
        LastLoadType = itemType;
        using var command = connection.CreateCommand();
        command.CommandText = "select Name from Items where ParentID=@p0 and ItemType=@p1 order by " + (sortByDbIndex ? "DBIndex" : "ItemIndex");
        Add(command, parentId); Add(command, itemType);
        using var reader = command.ExecuteReader();
        var result = new List<object>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object item, int parentId, int itemType, int itemIndex)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) values(@p0,@p1,@p2,@p3,@p4,@p5)";
        Add(command, parentId); Add(command, itemType); Add(command, itemIndex);
        Add(command, itemIndex + 100); Add(command, itemIndex + 200); Add(command, Convert.ToString(item)!);
        command.ExecuteNonQuery();
    }

    private static void Add(DbCommand command, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@p" + command.Parameters.Count;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

sealed class Diagnostics : IMySqlStorageDiagnostics
{
    public List<string> Errors { get; } = [];
    public void Report(string operation, Exception exception) => Errors.Add(operation + ": " + exception.Message);
}
