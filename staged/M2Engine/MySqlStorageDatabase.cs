using System.Data;
using System.Data.Common;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Host-side bridge for the item records owned by M2DataDB. Implementations must use the
/// supplied connection and transaction when saving, so an inventory rewrite stays atomic.
/// </summary>
public interface IMySqlStorageItemHost
{
    void LoadItems(DbConnection connection, int parentId, int itemType, bool sort, IList<object> items);
    void SaveItem(DbConnection connection, DbTransaction? transaction, object? item,
        int parentId, int itemType, int itemIndex);
    void ReportItemError(string context, Exception exception) { }
}

public sealed record StorageHuman(string HumanName, int StorageId);

/// <summary>
/// ADO.NET port of the storage portion of Delphi TMySqlStorageDB. The DB connection factory
/// should return connections to the same configured MySQL database used by the M2DataDB host.
/// </summary>
public sealed class MySqlStorageDatabase : IDisposable, IStorageDbProvider
{
    public const int StorageExItemType = 0;

    private static readonly string[] ChildTables =
    [
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd"
    ];

    private static readonly string[] StorageTables =
    [
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items"
    ];

    private readonly Func<DbConnection> _connectionFactory;
    private readonly IMySqlStorageItemHost _itemHost;
    private readonly object _sync = new();
    private bool _initialized;

    public MySqlStorageDatabase(Func<DbConnection> connectionFactory, IMySqlStorageItemHost itemHost)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _itemHost = itemHost ?? throw new ArgumentNullException(nameof(itemHost));
    }

    /// <summary>Equivalent to preparing the six named statements in DoInit.</summary>
    public void Initialize()
    {
        lock (_sync)
        {
            using (OpenConnection())
            {
            }
            _initialized = true;
        }
    }

    public void FinalizeDatabase()
    {
        lock (_sync)
        {
            _initialized = false;
        }
    }

    public void Shutdown() => FinalizeDatabase();

    public void Dispose() => FinalizeDatabase();

    public void LoadStorageItems(string humanName, IList<object> items, ref int storageId)
    {
        lock (_sync)
        {
            EnsureInitialized();
            storageId = 0;
            try
            {
                using DbConnection connection = OpenConnection();
                storageId = EnsureStorageId(connection, humanName);
                if (storageId != 0)
                {
                    try { _itemHost.LoadItems(connection, storageId, StorageExItemType, sort: true, items); }
                    catch (Exception error) { _itemHost.ReportItemError("TM2DataDB:LoadItemsFromDB", error); }
                }
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:LoadStorageItems", error);
            }
        }
    }

    public void SaveStorageItems(string humanName, IList<object> items, int storageId)
    {
        lock (_sync)
        {
            EnsureInitialized();
            try
            {
                using DbConnection connection = OpenConnection();
                if (storageId == 0)
                    storageId = EnsureStorageId(connection, humanName);
                if (storageId == 0)
                    return;

                using DbTransaction transaction = connection.BeginTransaction();
                try
                {
                    DeleteStorageChildren(connection, transaction, storageId);
                    Execute(connection, transaction,
                        "DELETE FROM Items WHERE ItemType = 0 AND ParentID = @p0", storageId);
                    for (int index = 0; index < items.Count; index++)
                        SaveItemSafely(connection, transaction, items[index], storageId, index);
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                }
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:SaveStorageItems", error);
            }
        }
    }

    public bool AddStorageItem(int storageId, string humanName, object? item)
    {
        lock (_sync)
        {
            EnsureInitialized();
            try
            {
                using DbConnection connection = OpenConnection();
                if (storageId == 0)
                    storageId = EnsureStorageId(connection, humanName);
                if (storageId == 0)
                    return false;

                object? maxIndexValue = Scalar(connection, null,
                    "SELECT IFNULL(MAX(ItemIndex), 0) + 1 FROM Items " +
                    "WHERE ParentID = @p0 AND ItemType = @p1", storageId, StorageExItemType);
                int itemIndex = maxIndexValue is null ? 1 : ToInt32(maxIndexValue);
                // The source calls Owner.SaveItemToDB outside a transaction and reports success
                // after the owner wrapper catches a per-item serialization error.
                SaveItemSafely(connection, null, item, storageId, itemIndex);
                return true;
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:AddStorageItem", error);
                return false;
            }
        }
    }

    public bool DeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex)
    {
        lock (_sync)
        {
            EnsureInitialized();
            try
            {
                using DbConnection connection = OpenConnection();
                if (storageId == 0)
                    storageId = FindStorageId(connection, humanName);
                if (storageId <= 0)
                    return false;

                int itemIndex;
                using (DbCommand lookup = CreateCommand(connection, null,
                    "SELECT ItemIndex FROM Items WHERE ParentID = @p0 AND MakeIndex = @p1 " +
                    "AND DBIndex = @p2 AND ItemType = @p3",
                    storageId, makeIndex, dbIndex, StorageExItemType))
                using (DbDataReader reader = lookup.ExecuteReader())
                {
                    if (!reader.Read())
                        return false;
                    itemIndex = Int(reader, 0);
                }

                using DbTransaction transaction = connection.BeginTransaction();
                try
                {
                    DeleteStorageRow(connection, transaction, storageId, itemIndex);
                    transaction.Commit();
                    return true;
                }
                catch
                {
                    transaction.Rollback();
                    return false;
                }
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:DeleteStorageItem", error);
                return false;
            }
        }
    }

    public bool ClearStorageItems(int storageId, string humanName)
    {
        lock (_sync)
        {
            EnsureInitialized();
            try
            {
                using DbConnection connection = OpenConnection();
                if (storageId == 0)
                    storageId = FindStorageId(connection, humanName);
                if (storageId <= 0)
                    return false;

                using DbTransaction transaction = connection.BeginTransaction();
                try
                {
                    DeleteStorageChildren(connection, transaction, storageId);
                    Execute(connection, transaction,
                        "DELETE FROM Items WHERE ItemType = @p0 AND ParentID = @p1",
                        StorageExItemType, storageId);
                    transaction.Commit();
                    return true;
                }
                catch
                {
                    transaction.Rollback();
                    return false;
                }
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:ClearStorageItem", error);
                return false;
            }
        }
    }

    public bool ClearStorageItem(int storageId, string humanName) => ClearStorageItems(storageId, humanName);

    public void RenameHumanName(string oldName, string newName)
    {
        lock (_sync)
        {
            EnsureInitialized();
            try
            {
                using DbConnection connection = OpenConnection();
                Execute(connection, null,
                    "UPDATE StorageEx SET HumanName = @p0 WHERE HumanName = @p1 AND NOT EXISTS " +
                    "(SELECT 1 FROM ((SELECT HumanName FROM StorageEx) t2) WHERE t2.HumanName = @p2)",
                    newName, oldName, newName);
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:RenameHumanName", error);
            }
        }
    }

    public void GetAllHumans(IList<StorageHuman> humans)
    {
        lock (_sync)
        {
            EnsureInitialized();
            try
            {
                humans.Clear();
                using DbConnection connection = OpenConnection();
                using DbCommand command = CreateCommand(connection, null,
                    "SELECT A.StorageID, A.HumanName FROM StorageEx A WHERE A.StorageID IN " +
                    "(SELECT ParentID FROM Items WHERE ItemType = 0 AND ParentID = A.StorageID)");
                using DbDataReader reader = command.ExecuteReader();
                while (reader.Read())
                    humans.Add(new StorageHuman(Text(reader, 1), Int(reader, 0)));
            }
            catch (Exception error)
            {
                _itemHost.ReportItemError("TStorageDB:GetAllHumans", error);
            }
        }
    }

    public void GetAllHumans(IList<TStorageHuman> humans)
    {
        ArgumentNullException.ThrowIfNull(humans);
        humans.Clear();
        var rows = new List<StorageHuman>();
        GetAllHumans(rows);
        foreach (StorageHuman human in rows)
            humans.Add(new TStorageHuman(human.StorageId, human.HumanName));
    }

    private static int EnsureStorageId(DbConnection connection, string humanName)
    {
        int storageId = ReadStorageId(connection, humanName, out bool found);
        if (found)
            return storageId;
        Execute(connection, null, "INSERT INTO StorageEx(HumanName) VALUES (@p0)", humanName);
        return ReadStorageId(connection, humanName, out _);
    }

    private static int FindStorageId(DbConnection connection, string humanName) =>
        ReadStorageId(connection, humanName, out _);

    private static int ReadStorageId(DbConnection connection, string humanName, out bool found)
    {
        using DbCommand command = CreateCommand(connection, null,
            "SELECT StorageID FROM StorageEx WHERE HumanName = @p0", humanName);
        using DbDataReader reader = command.ExecuteReader();
        found = reader.Read();
        return found ? Int(reader, 0) : 0;
    }

    private static void DeleteStorageChildren(DbConnection connection, DbTransaction transaction,
        int parentId)
    {
        foreach (string table in ChildTables)
        {
            Execute(connection, transaction,
                $"DELETE FROM {table} WHERE ItemType = @p0 AND ParentID = @p1",
                StorageExItemType, parentId);
        }
    }

    private static void DeleteStorageRow(DbConnection connection, DbTransaction transaction,
        int parentId, int itemIndex)
    {
        foreach (string table in StorageTables)
        {
            Execute(connection, transaction,
                $"DELETE FROM {table} WHERE ItemType = @p0 AND ParentID = @p1 AND ItemIndex = @p2",
                StorageExItemType, parentId, itemIndex);
        }
    }

    private DbConnection OpenConnection()
    {
        DbConnection connection = _connectionFactory()
            ?? throw new InvalidOperationException("The MySQL connection factory returned null.");
        try
        {
            if (connection.State != ConnectionState.Open)
                connection.Open();
            return connection;
        }
        catch
        {
            try { connection.Dispose(); } catch { }
            throw;
        }
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
            throw new InvalidOperationException("Call Initialize() before using the storage database.");
    }

    private void SaveItemSafely(DbConnection connection, DbTransaction? transaction, object? item,
        int storageId, int itemIndex)
    {
        try { _itemHost.SaveItem(connection, transaction, item, storageId, StorageExItemType, itemIndex); }
        catch (Exception error) { _itemHost.ReportItemError("TM2DataDB:SaveItemToDB", error); }
    }

    private static DbCommand CreateCommand(DbConnection connection, DbTransaction? transaction,
        string sql, params object?[] values)
    {
        DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        for (int index = 0; index < values.Length; index++)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = "@p" + index;
            parameter.Value = values[index] ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private static int Execute(DbConnection connection, DbTransaction? transaction,
        string sql, params object?[] values)
    {
        using DbCommand command = CreateCommand(connection, transaction, sql, values);
        return command.ExecuteNonQuery();
    }

    private static object? Scalar(DbConnection connection, DbTransaction? transaction,
        string sql, params object?[] values)
    {
        using DbCommand command = CreateCommand(connection, transaction, sql, values);
        return command.ExecuteScalar();
    }

    private static int ToInt32(object? value) =>
        value is null or DBNull ? 0 : Convert.ToInt32(value, CultureInfo.InvariantCulture);

    private static int Int(DbDataReader reader, int column) =>
        reader.IsDBNull(column)
            ? 0
            : Convert.ToInt32(reader.GetValue(column), CultureInfo.InvariantCulture);

    private static string Text(DbDataReader reader, int column) =>
        reader.IsDBNull(column)
            ? string.Empty
            : Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture) ?? string.Empty;
}
