using System.Data.Common;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

var shared = new SqliteConnection("Data Source=:memory:");
shared.Open();
using (var command = shared.CreateCommand())
{
    command.CommandText = """
        CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY AUTOINCREMENT, HumanName TEXT UNIQUE);
        CREATE TABLE Items(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER, MakeIndex INTEGER, DBIndex INTEGER, Item TEXT);
        CREATE TABLE ItemElementAdd(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemAddDataByte(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemAddDataInt(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemAddDataText(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemFlute(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemProgress(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemProperty(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemValueAdd(ItemType INTEGER, ParentID INTEGER, ItemIndex INTEGER);
        INSERT INTO StorageEx(HumanName) VALUES ('alice'), ('empty');
        INSERT INTO Items(ParentID, ItemType, ItemIndex, MakeIndex, DBIndex, Item) VALUES
          (1, 0, 0, 0, 0, 'container'), (1, 0, 4, 10, 20, 'old-a'), (1, 0, 9, 11, 21, 'old-b');
        INSERT INTO ItemProperty VALUES (0, 1, 4), (0, 1, 9);
        """;
    command.ExecuteNonQuery();
}

var host = new ItemHost();
using var db = new MySqlStorageDatabase(() => new SharedConnection(shared), host);
db.Initialize();

int storageId = 0;
var loaded = new List<object>();
db.LoadStorageItems("alice", loaded, ref storageId);
Assert(storageId == 1, "storage ID lookup");
Assert(loaded.Count == 2 && Equals(loaded[0], "old-a") && Equals(loaded[1], "old-b"), "load delegates sorted storage items");

Assert(db.AddStorageItem(storageId, "alice", "new"), "add result");
Assert(ReadInt(shared, "SELECT MAX(ItemIndex) FROM Items WHERE ParentID=1 AND ItemType=0") == 10, "add uses max index plus one");

Assert(db.DeleteStorageItem(storageId, "alice", 10, 20), "delete by make/db index");
Assert(ReadInt(shared, "SELECT COUNT(*) FROM ItemProperty WHERE ParentID=1 AND ItemIndex=4") == 0, "delete removes item property rows");
Assert(ReadInt(shared, "SELECT COUNT(*) FROM Items WHERE ParentID=1 AND ItemIndex=9") == 1, "delete preserves other items");
Assert(!db.DeleteStorageItem(storageId, "alice", 99, 99), "missing item delete false");

db.SaveStorageItems("alice", new object[] { "save-a", "save-b" }, storageId);
Assert(ReadInt(shared, "SELECT COUNT(*) FROM Items WHERE ParentID=1 AND ItemType=0") == 2, "save delegates two storage items");
Assert(ReadText(shared, "SELECT Item FROM Items WHERE ParentID=1 AND ItemIndex=0") == "save-a", "save passes zero-based index");
Assert(ReadInt(shared, "SELECT COUNT(*) FROM ItemProperty WHERE ParentID=1") == 0, "save clears extension tables");

using (var command = shared.CreateCommand())
{
    command.CommandText = "CREATE TRIGGER RejectItemDelete BEFORE DELETE ON Items BEGIN SELECT RAISE(ABORT, 'forced failure'); END";
    command.ExecuteNonQuery();
}
db.SaveStorageItems("alice", new object[] { "replacement" }, storageId);
Assert(ReadInt(shared, "SELECT COUNT(*) FROM Items WHERE ParentID=1 AND ItemType=0") == 2, "failed save rolls back old items");
using (var command = shared.CreateCommand()) { command.CommandText = "DROP TRIGGER RejectItemDelete"; command.ExecuteNonQuery(); }

host.ThrowOnSave = true;
Assert(db.AddStorageItem(storageId, "alice", "failed-host-save"), "host item save failure is swallowed like TM2DataDB.SaveItemToDB");
host.ThrowOnSave = false;

Assert(db.ClearStorageItems(storageId, "alice"), "clear result");
Assert(ReadInt(shared, "SELECT COUNT(*) FROM Items WHERE ParentID=1 AND ItemType=0") == 0, "clear deletes all storage items");
var humans = new List<StorageHuman>();
db.GetAllHumans(humans);
Assert(humans.Count == 0, "get all humans filters storages with no items");

Assert(db.AddStorageItem(0, "new-human", "first"), "add creates storage");
var newHumanId = ReadInt(shared, "SELECT StorageID FROM StorageEx WHERE HumanName='new-human'");
Assert(newHumanId > 0, "created storage ID is visible");
Assert(db.ClearStorageItems(newHumanId, "new-human"), "clear existing storage succeeds");

db.RenameHumanName("alice", "alice2");
Assert(ReadInt(shared, "SELECT COUNT(*) FROM StorageEx WHERE HumanName='alice2'") == 1, "rename updates name");
db.RenameHumanName("alice2", "empty");
Assert(ReadInt(shared, "SELECT COUNT(*) FROM StorageEx WHERE HumanName='alice2'") == 1, "rename collision keeps old name");

Console.WriteLine("MySqlStorageDatabase compatibility checks passed.");

static int ReadInt(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand(); command.CommandText = sql; return Convert.ToInt32(command.ExecuteScalar());
}
static string ReadText(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand(); command.CommandText = sql; return Convert.ToString(command.ExecuteScalar()) ?? "";
}
static void Assert(bool condition, string name) { if (!condition) throw new Exception("Failed: " + name); }

sealed class ItemHost : IMySqlStorageItemHost
{
    public bool ThrowOnSave { get; set; }
    public int ReportedErrors { get; private set; }
    public void ReportItemError(string context, Exception exception) => ReportedErrors++;

    public void LoadItems(DbConnection connection, int parentId, int itemType, bool sort, IList<object> items)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Item FROM Items WHERE ParentID=@p0 AND ItemType=@p1 ORDER BY ItemIndex";
        Add(command, parentId, itemType);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            string value = reader.GetString(0);
            if (value != "container") items.Add(value);
        }
    }

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object? item,
        int parentId, int itemType, int itemIndex)
    {
        if (ThrowOnSave) throw new InvalidOperationException("forced serializer failure");
        using var command = connection.CreateCommand(); command.Transaction = transaction;
        command.CommandText = "INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Item) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)";
        Add(command, parentId, itemType, itemIndex, 100 + itemIndex, 200 + itemIndex, Convert.ToString(item) ?? "");
        command.ExecuteNonQuery();
    }

    private static void Add(DbCommand command, params object?[] values)
    {
        for (int i = 0; i < values.Length; i++)
        {
            var parameter = command.CreateParameter(); parameter.ParameterName = "@p" + i;
            parameter.Value = values[i] ?? DBNull.Value; command.Parameters.Add(parameter);
        }
    }
}

// The storage adapter closes each factory result. This borrowed-connection wrapper lets an
// in-memory SQLite fixture preserve the same underlying database across individual operations.
sealed class SharedConnection : DbConnection
{
    private readonly SqliteConnection _shared;
    public SharedConnection(SqliteConnection shared) => _shared = shared;
    [AllowNull]
    public override string ConnectionString { get => _shared.ConnectionString; set { } }
    public override string Database => _shared.Database;
    public override string DataSource => _shared.DataSource;
    public override string ServerVersion => _shared.ServerVersion;
    public override ConnectionState State => _shared.State;
    public override void ChangeDatabase(string databaseName) => _shared.ChangeDatabase(databaseName);
    public override void Close() { }
    public override void Open() { }
    protected override DbTransaction BeginDbTransaction(System.Data.IsolationLevel isolationLevel) => _shared.BeginTransaction(isolationLevel);
    protected override DbCommand CreateDbCommand() => new SharedCommand(_shared.CreateCommand());
}

sealed class SharedCommand : DbCommand
{
    private readonly SqliteCommand _command;
    public SharedCommand(SqliteCommand command) => _command = command;
    [AllowNull]
    public override string CommandText { get => _command.CommandText; set => _command.CommandText = value; }
    public override int CommandTimeout { get => _command.CommandTimeout; set => _command.CommandTimeout = value; }
    public override CommandType CommandType { get => _command.CommandType; set => _command.CommandType = value; }
    public override bool DesignTimeVisible { get => _command.DesignTimeVisible; set => _command.DesignTimeVisible = value; }
    public override UpdateRowSource UpdatedRowSource { get => _command.UpdatedRowSource; set => _command.UpdatedRowSource = value; }
    protected override DbConnection? DbConnection { get => _command.Connection; set => _command.Connection = (SqliteConnection?)value; }
    protected override DbParameterCollection DbParameterCollection => _command.Parameters;
    protected override DbTransaction? DbTransaction { get => _command.Transaction; set => _command.Transaction = (SqliteTransaction?)value; }
    public override void Cancel() => _command.Cancel();
    public override int ExecuteNonQuery() => _command.ExecuteNonQuery();
    public override object? ExecuteScalar() => _command.ExecuteScalar();
    public override void Prepare() => _command.Prepare();
    protected override DbParameter CreateDbParameter() => _command.CreateParameter();
    protected override DbDataReader ExecuteDbDataReader(System.Data.CommandBehavior behavior) => _command.ExecuteReader(behavior);
}
