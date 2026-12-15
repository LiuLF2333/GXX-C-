using System.Data;
using System.Data.Common;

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
public sealed class MySqlStorageDatabase : IDisposable
{
    public const int StorageExItemType = 0;

    private readonly Func<DbConnection> _connectionFactory;
    private readonly IMySqlStorageItemHost _itemHost;
    private bool _initialized;

    public MySqlStorageDatabase(Func<DbConnection> connectionFactory, IMySqlStorageItemHost itemHost)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _itemHost = itemHost ?? throw new ArgumentNullException(nameof(itemHost));
    }

    /// <summary>Equivalent to preparing the six named statements in DoInit.</summary>
    public void Initialize()
    {
        using var connection = OpenConnection();
        _initialized = true;
    }

    public void FinalizeDatabase() => _initialized = false;
    public void Dispose() => FinalizeDatabase();

    public void LoadStorageItems(string humanName, IList<object> items, ref int storageId)
    {
        EnsureInitialized();
        using var connection = OpenConnection();
        storageId = EnsureStorageId(connection, humanName);
        if (storageId != 0)
        {
            try { _itemHost.LoadItems(connection, storageId, StorageExItemType, sort: true, items); }
            catch (Exception error) { _itemHost.ReportItemError("TM2DataDB:LoadItemsFromDB", error); }
        }
    }

    public void SaveStorageItems(string humanName, IList<object> items, int storageId)
    {
        EnsureInitialized();
        using var connection = OpenConnection();
        if (storageId == 0)
            storageId = EnsureStorageId(connection, humanName);
        if (storageId == 0)
            return;

        using var transaction = connection.BeginTransaction();
        try
        {
            DeleteStorageRows(connection, transaction,
                "ItemType = @p0 AND ParentID = @p1", StorageExItemType, storageId, includeContainerItems: true);
            for (int index = 0; index < items.Count; index++)
                SaveItemSafely(connection, transaction, items[index], storageId, index);
            transaction.Commit();
        }
        catch
        {
            TryRollback(transaction);
            // Delphi's DoSaveStorageItems catches the transactional exception after rollback.
        }
    }

    public bool AddStorageItem(int storageId, string humanName, object? item)
    {
        EnsureInitialized();
        using var connection = OpenConnection();
        if (storageId == 0)
            storageId = EnsureStorageId(connection, humanName);
        if (storageId == 0)
            return false;

        object? maxIndexValue = Scalar(connection, null,
            $"SELECT IFNULL(MAX(ItemIndex), 0) + 1 FROM Items WHERE ParentID = @p0 AND ItemType = {StorageExItemType}", storageId);
        int itemIndex = maxIndexValue is null or DBNull ? 1 : Convert.ToInt32(maxIndexValue);
        // Source calls Owner.SaveItemToDB outside a transaction and reports success once an
        // owning storage row exists, even if the host's item serializer catches its own error.
        SaveItemSafely(connection, null, item, storageId, itemIndex);
        return true;
    }

    public bool DeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex)
    {
        EnsureInitialized();
        using var connection = OpenConnection();
        if (storageId == 0)
            storageId = FindStorageId(connection, humanName);
        if (storageId <= 0)
            return false;

        object? value = Scalar(connection, null,
            $"SELECT ItemIndex FROM Items WHERE ParentID = @p0 AND MakeIndex = @p1 AND DBIndex = @p2 AND ItemType = {StorageExItemType}",
            storageId, makeIndex, dbIndex);
        if (value is null || value is DBNull)
            return false;

        int itemIndex = Convert.ToInt32(value);
        using var transaction = connection.BeginTransaction();
        try
        {
            DeleteStorageRows(connection, transaction,
                "ItemType = @p0 AND ParentID = @p1 AND ItemIndex = @p2",
                StorageExItemType, storageId, includeContainerItems: false, itemIndex);
            transaction.Commit();
            return true;
        }
        catch
        {
            TryRollback(transaction);
            return false;
        }
    }

    public bool ClearStorageItems(int storageId, string humanName)
    {
        EnsureInitialized();
        using var connection = OpenConnection();
        if (storageId == 0)
            storageId = FindStorageId(connection, humanName);
        if (storageId <= 0)
            return false;

        using var transaction = connection.BeginTransaction();
        try
        {
            DeleteStorageRows(connection, transaction,
                "ItemType = @p0 AND ParentID = @p1", StorageExItemType, storageId,
                includeContainerItems: false);
            transaction.Commit();
            return true;
        }
        catch
        {
            TryRollback(transaction);
            return false;
        }
    }

    public void RenameHumanName(string oldName, string newName)
    {
        EnsureInitialized();
        using var connection = OpenConnection();
        Execute(connection, null,
            "UPDATE StorageEx SET HumanName = @p0 WHERE HumanName = @p1 AND NOT EXISTS " +
            "(SELECT 1 FROM ((SELECT HumanName FROM StorageEx) t2) WHERE t2.HumanName = @p2)",
            newName, oldName, newName);
    }

    public void GetAllHumans(IList<StorageHuman> humans)
    {
        EnsureInitialized();
        humans.Clear();
        using var connection = OpenConnection();
        using var command = CreateCommand(connection, null,
            "SELECT A.StorageID, A.HumanName FROM StorageEx A WHERE A.StorageID IN " +
            "(SELECT ParentID FROM Items WHERE ItemType = 0 AND ParentID = A.StorageID)");
        using var reader = command.ExecuteReader();
        while (reader.Read())
            humans.Add(new StorageHuman(Text(reader, 1), Int(reader, 0)));
    }

    private int EnsureStorageId(DbConnection connection, string humanName)
    {
        int storageId = FindStorageId(connection, humanName);
        if (storageId != 0)
            return storageId;
        Execute(connection, null, "INSERT INTO StorageEx(HumanName) VALUES (@p0)", humanName);
        return FindStorageId(connection, humanName);
    }

    private static int FindStorageId(DbConnection connection, string humanName) =>
        Convert.ToInt32(Scalar(connection, null,
            "SELECT StorageID FROM StorageEx WHERE HumanName = @p0", humanName) ?? 0);

    private static void DeleteStorageRows(DbConnection connection, DbTransaction transaction,
        string predicate, int itemType, int parentId, bool includeContainerItems, int? itemIndex = null)
    {
        string[] tables =
        [
            "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
            "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items"
        ];
        string childPredicate = predicate;
        if (itemIndex is not null)
            childPredicate += " AND ItemIndex = @p2";

        foreach (string table in tables)
        {
            string where = childPredicate;
            if (table == "Items" && includeContainerItems)
                where = "ItemType = 0 AND ParentID = @p1";
            if (itemIndex is null)
                Execute(connection, transaction, $"DELETE FROM {table} WHERE {where}", itemType, parentId);
            else
                Execute(connection, transaction, $"DELETE FROM {table} WHERE {where}", itemType, parentId, itemIndex);
        }
    }

    private DbConnection OpenConnection()
    {
        DbConnection connection = _connectionFactory();
        if (connection.State != ConnectionState.Open)
            connection.Open();
        return connection;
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

    private static int Int(DbDataReader reader, int column) =>
        reader.IsDBNull(column) ? 0 : Convert.ToInt32(reader.GetValue(column));

    private static string Text(DbDataReader reader, int column) =>
        reader.IsDBNull(column) ? string.Empty : Convert.ToString(reader.GetValue(column)) ?? string.Empty;

    private static void TryRollback(DbTransaction transaction)
    {
        try { transaction.Rollback(); } catch { /* Preserve the source's best-effort rollback. */ }
    }
}
