using System.Data.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var connectionString = new SqliteConnectionStringBuilder { DataSource = "storage-check", Mode = SqliteOpenMode.Memory, Cache = SqliteCacheMode.Shared, ForeignKeys = true }.ToString();
using var keepAlive = new SqliteConnection(connectionString);
keepAlive.Open();
var factory = new Func<DbConnection>(() =>
{
    var c = new SqliteConnection(connectionString);
    c.Open();
    return c;
});
using (var cmd = keepAlive.CreateCommand())
{
    cmd.CommandText = """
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
        INSERT INTO StorageEx(HumanName) VALUES ('Bob');
        INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) VALUES (1,0,0,101,201,'old');
        INSERT INTO ItemProperty(ParentID,ItemType,ItemIndex) VALUES (1,0,0);
        """;
    cmd.ExecuteNonQuery();
}

var adapter = new SqliteItems();
var diagnostics = new Diagnostics();
var db = new SqliteStorageDB(factory, adapter, diagnostics);
db.Initialize();

int storageId = -9;
var loaded = new List<object>();
db.LoadStorageItems("Bob", loaded, ref storageId);
Check(storageId == 1 && loaded.Count == 1 && Equals(loaded[0], "old"), "existing storage should load sorted item data");
Check(adapter.LastLoadSortByDbIndex && adapter.LastLoadItemType == 0, "bulk-load adapter arguments must match Delphi");

int newId = 0;
var missing = new List<object>();
db.LoadStorageItems("Alice", missing, ref newId);
Check(newId == 2 && missing.Count == 0, "missing character storage should be created");

int beforeMissingDelete = Count(keepAlive, "select count(*) from StorageEx");
Check(!db.DeleteStorageItem(0, "does-not-exist", 1, 1), "delete should not create missing storage");
Check(!db.ClearStorageItem(0, "does-not-exist"), "clear should not create missing storage");
Check(Count(keepAlive, "select count(*) from StorageEx") == beforeMissingDelete, "missing delete/clear leave StorageEx unchanged");

db.SaveStorageItems("Bob", new object[] { "first", "second" }, storageId);
Check(ReadNames(keepAlive, 1).SequenceEqual(new[] { "first", "second" }), "bulk save should replace items in list order");
Check(Count(keepAlive, "select count(*) from ItemProperty where ParentID=1") == 0, "bulk save should remove child rows");

Check(db.AddStorageItem(1, "Bob", "third"), "add item should succeed");
Check(ReadNames(keepAlive, 1).SequenceEqual(new[] { "first", "second", "third" }), "add item should append after max index");
Check(db.DeleteStorageItem(1, "Bob", 102, 202), "delete should find item by make/db index");
Check(!db.DeleteStorageItem(1, "Bob", 999, 999), "delete of missing item should return false");
Check(db.ClearStorageItem(1, "Bob"), "clear should return true for existing storage");
Check(Count(keepAlive, "select count(*) from Items where ParentID=1") == 0, "clear should remove item rows");

db.SaveStorageItems("Bob", new object[] { "again" }, 1);
db.RenameHumanName("Bob", "Robert");
Check(db.GetAllHumans().Single().HumanName == "Robert", "rename should affect matching storage");
db.RenameHumanName("Robert", "Alice");
Check(db.GetAllHumans().Single().HumanName == "Robert", "rename should preserve duplicate-name guard");

// ItemType=0 is hard-coded in the Delphi GetAllHumans query even if another storage item type is supplied.
var typedDb = new SqliteStorageDB(factory, adapter, diagnostics, storageItemType: 4);
typedDb.SaveStorageItems("Typed", new object[] { "typed" }, storageId: 0);
Check(db.GetAllHumans().All(h => h.HumanName != "Typed"), "GetAllHumans source filter stays ItemType=0");

Check(diagnostics.Errors.Count == 0, "valid operations should not report errors");
Console.WriteLine("SqliteStorageDB compatibility checks passed.");

static int Count(SqliteConnection c, string sql)
{
    using var cmd = c.CreateCommand(); cmd.CommandText = sql; return Convert.ToInt32(cmd.ExecuteScalar());
}

static string[] ReadNames(SqliteConnection c, int id)
{
    using var cmd = c.CreateCommand(); cmd.CommandText = "select Name from Items where ParentID=$id and ItemType=0 order by ItemIndex"; cmd.Parameters.AddWithValue("$id", id);
    using var reader = cmd.ExecuteReader(); var names = new List<string>(); while (reader.Read()) names.Add(reader.GetString(0)); return names.ToArray();
}

sealed class SqliteItems : ISqliteStorageItemAdapter
{
    public bool LastLoadSortByDbIndex { get; private set; }
    public int LastLoadItemType { get; private set; }
    public IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex)
    {
        LastLoadSortByDbIndex = sortByDbIndex; LastLoadItemType = itemType;
        using var cmd = connection.CreateCommand(); cmd.CommandText = "select Name from Items where ParentID=@p0 and ItemType=@p1 order by " + (sortByDbIndex ? "DBIndex" : "ItemIndex");
        Add(cmd, parentId); Add(cmd, itemType); using var reader = cmd.ExecuteReader(); var result = new List<object>(); while (reader.Read()) result.Add(reader.GetString(0)); return result;
    }
    public void SaveItem(DbConnection connection, DbTransaction? transaction, object item, int parentId, int itemType, int itemIndex)
    {
        using var cmd = connection.CreateCommand(); cmd.Transaction = transaction; cmd.CommandText = "insert into Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) values(@p0,@p1,@p2,@p3,@p4,@p5)";
        Add(cmd, parentId); Add(cmd, itemType); Add(cmd, itemIndex); Add(cmd, itemIndex + 100); Add(cmd, itemIndex + 200); Add(cmd, Convert.ToString(item)!); cmd.ExecuteNonQuery();
    }
    private static void Add(DbCommand cmd, object value) { var p = cmd.CreateParameter(); p.ParameterName = "@p" + cmd.Parameters.Count; p.Value = value; cmd.Parameters.Add(p); }
}

sealed class Diagnostics : ISqliteStorageDiagnostics
{
    public List<string> Errors { get; } = new();
    public void Report(string operation, Exception exception) => Errors.Add(operation + ": " + exception.Message);
}
