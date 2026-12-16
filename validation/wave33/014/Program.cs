using System.Collections;
using System.Data.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string storagePas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteStorageDB.pas"));
string commonPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2DataCommon.pas"));
Check(storagePas.Contains("Owner.LoadItemsFromDB(StorageID, 0, True, List)", StringComparison.Ordinal),
    "SQLite storage delegates item loading to the data DB wrapper");
Check(commonPas.Contains("MainOutMessage('[Exception] TM2DataDB:LoadItemsFromDB;' + E.Message)", StringComparison.Ordinal),
    "the data DB wrapper logs and swallows item-load failures");

string connectionString = new SqliteConnectionStringBuilder
{
    DataSource = "storage-load-failure-check",
    Mode = SqliteOpenMode.Memory,
    Cache = SqliteCacheMode.Shared
}.ToString();
using var keepAlive = new SqliteConnection(connectionString);
keepAlive.Open();
using (var setup = keepAlive.CreateCommand())
{
    setup.CommandText = "CREATE TABLE StorageEx(StorageID INTEGER PRIMARY KEY, HumanName TEXT NOT NULL UNIQUE); " +
                        "CREATE TABLE Items(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER, MakeIndex INTEGER, DBIndex INTEGER); " +
                        "INSERT INTO StorageEx(StorageID, HumanName) VALUES (12, 'Tester');";
    setup.ExecuteNonQuery();
}

var diagnostics = new Diagnostics();
var db = new SqliteStorageDB(() =>
{
    var connection = new SqliteConnection(connectionString);
    connection.Open();
    return connection;
}, new ThrowAfterOneItemAdapter(), diagnostics);
db.Initialize();

IList<object> destination = new List<object> { "already-present" };
int storageId = -7;
db.LoadStorageItems("Tester", destination, ref storageId);
Check(storageId == 12, "resolved storage ID remains available after the delegated item loader fails");
Check(destination.SequenceEqual(new object[] { "already-present", "loaded-before-failure" }),
    "items appended before the delegated loader fails remain in the caller list");
Check(diagnostics.Errors.Count == 1 && diagnostics.Errors[0].Operation == "TM2DataDB:LoadItemsFromDB",
    "delegated load failure is logged with the source TM2DataDB wrapper context");

Console.WriteLine("SqliteStorageDB load-failure compatibility checks passed.");

sealed class ThrowAfterOneItemAdapter : ISqliteStorageItemAdapter
{
    public IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex)
        => new ThrowAfterOneList();

    public void SaveItem(DbConnection connection, DbTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex) => throw new NotSupportedException();
}

sealed class ThrowAfterOneList : IReadOnlyList<object>
{
    public int Count => 2;
    public object this[int index] => index == 0 ? "loaded-before-failure" : throw new IndexOutOfRangeException();
    public IEnumerator<object> GetEnumerator()
    {
        yield return "loaded-before-failure";
        throw new InvalidOperationException("simulated item-load failure");
    }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

sealed class Diagnostics : ISqliteStorageDiagnostics
{
    public List<(string Operation, Exception Exception)> Errors { get; } = [];
    public void Report(string operation, Exception exception) => Errors.Add((operation, exception));
}
