using System.Data.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2DataCommon.pas"));
string storageSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MySqlStorageDB.pas"));
int saveItemStart = source.IndexOf("procedure TM2DataDB.SaveItemToDB(", StringComparison.Ordinal);
int saveItemEnd = source.IndexOf("procedure TM2DataDB.LoadItemsFromDB(", saveItemStart, StringComparison.Ordinal);
Check(saveItemStart >= 0 && saveItemEnd > saveItemStart, "Delphi SaveItemToDB wrapper exists");
string saveItemWrapper = source[saveItemStart..saveItemEnd];
Check(saveItemWrapper.Contains("try", StringComparison.Ordinal) &&
      saveItemWrapper.Contains("DoSaveItemToDB(UserItem, ParentID, ItemType, ItemIndex);", StringComparison.Ordinal) &&
      saveItemWrapper.Contains("except", StringComparison.Ordinal),
    "Delphi SaveItemToDB catches an individual item-write exception");
Check(storageSource.Contains("Owner.SaveItemToDB(UserItem, StorageID, STORAGEEX_ITEM_TYPE, I);", StringComparison.Ordinal) &&
      storageSource.Contains("FDB.Commit;", StringComparison.Ordinal),
    "Delphi bulk save catches each item error in the owner wrapper and reaches transaction commit");
Check(storageSource.Contains("Owner.SaveItemToDB(UserItem, StorageID, STORAGEEX_ITEM_TYPE, ItemIndex);", StringComparison.Ordinal) &&
      storageSource.Contains("Result := True;", StringComparison.Ordinal),
    "Delphi single-item add reports success after the owner wrapper returns");

string cs = new SqliteConnectionStringBuilder
{
    DataSource = "wave33-mysql-storage-failure-check",
    Mode = SqliteOpenMode.Memory,
    Cache = SqliteCacheMode.Shared
}.ToString();
using var anchor = new SqliteConnection(cs);
anchor.Open();
Exec(anchor, """
    CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY AUTOINCREMENT, HumanName TEXT NOT NULL UNIQUE);
    CREATE TABLE Items(ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
        MakeIndex INTEGER NOT NULL, DBIndex INTEGER NOT NULL, Name TEXT NOT NULL DEFAULT '',
        PRIMARY KEY(ParentID,ItemType,ItemIndex));
    CREATE TABLE ItemElementAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemAddDataByte(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemAddDataInt(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemAddDataText(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemFlute(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemProgress(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemProperty(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    CREATE TABLE ItemValueAdd(ParentID INTEGER,ItemType INTEGER,ItemIndex INTEGER);
    INSERT INTO StorageEx(StorageID,HumanName) VALUES (1,'human');
    INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,Name) VALUES (1,0,0,100,200,'old');
    INSERT INTO ItemProperty(ParentID,ItemType,ItemIndex) VALUES (1,0,0);
    """);

var adapter = new ThrowingItemAdapter();
var diagnostics = new TestDiagnostics();
var storage = new MySqlStorageDB(() => new SqliteConnection(cs), adapter, diagnostics);

storage.SaveStorageItems("human", new object[] { "first", "second" }, storageId: 1);
Check(Count(anchor, "select count(*) from Items where ParentID=1 and ItemType=0") == 0,
    "bulk save commits deletion even though each item adapter call fails");
Check(diagnostics.Operations.SequenceEqual(new[]
    { "TM2DataDB:SaveItemToDB", "TM2DataDB:SaveItemToDB" }),
    "bulk save reports each swallowed item-write failure through the source-compatible operation name");

Check(storage.AddStorageItem(1, "ignored", new object()),
    "single-item add reports success when its item write fails after storage resolution");
Check(diagnostics.Operations.Count == 3 && diagnostics.Operations[^1] == "TM2DataDB:SaveItemToDB",
    "single-item add catches and reports the individual item-write failure");

Console.WriteLine("MySqlStorageDB per-item failure compatibility checks passed.");

static void Exec(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

static int Count(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt32(command.ExecuteScalar());
}

sealed class ThrowingItemAdapter : IMySqlStorageItemAdapter
{
    public IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex)
        => [];

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex)
        => throw new IOException("synthetic item-write failure");
}

sealed class TestDiagnostics : IMySqlStorageDiagnostics
{
    public List<string> Operations { get; } = [];
    public void Report(string operation, Exception exception) => Operations.Add(operation);
}
