using System.Data;
using System.Data.Common;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

public sealed record MySqlStorageHuman(int StorageId, string HumanName);

/// <summary>Bridges the engine-specific packed TUserItem mapping and persistence.</summary>
public interface IMySqlStorageItemAdapter
{
    IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex);
    void SaveItem(DbConnection connection, DbTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex);
}

public interface IMySqlStorageDiagnostics
{
    void Report(string operation, Exception exception);
}

/// <summary>
/// Provider-neutral ADO.NET migration of MySqlStorageDB.pas. It preserves StorageEx
/// creation, item index lookup, child row cleanup, transaction boundaries and the legacy
/// ItemType=0 filters used by bulk loading and GetAllHumans. Item blobs/packed records are
/// delegated to IMySqlStorageItemAdapter because their layout belongs to M2DataCommon.
/// </summary>
public sealed class MySqlStorageDB : IStorageDbProvider
{
    private static readonly string[] ChildTables =
    [
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd"
    ];

    private readonly Func<DbConnection> connectionFactory;
    private readonly IMySqlStorageItemAdapter items;
    private readonly IMySqlStorageDiagnostics diagnostics;
    private readonly int storageItemType;
    private readonly object sync = new();

    public MySqlStorageDB(Func<DbConnection> connectionFactory, IMySqlStorageItemAdapter items,
        IMySqlStorageDiagnostics diagnostics, int storageItemType = 0)
    {
        this.connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        this.items = items ?? throw new ArgumentNullException(nameof(items));
        this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        this.storageItemType = storageItemType;
    }

    /// <summary>Validates that the tables/columns referenced by the source prepared statements exist.</summary>
    public void Initialize()
    {
        lock (sync)
        {
            using var db = Open();
            Validate(db, "select StorageID from StorageEx where HumanName = @p0", "name");
            Validate(db, "insert into StorageEx(HumanName) values (@p0)", "name");
            Validate(db, "select ifnull(Max(ItemIndex), 0) + 1 from Items where ParentID = @p0 and ItemType = @p1", 0, storageItemType);
            Validate(db, "select ItemIndex from Items where ParentID = @p0 and MakeIndex = @p1 and DBIndex = @p2 and ItemType = @p3", 0, 0, 0, storageItemType);
            Validate(db, "select A.StorageID, A.HumanName from StorageEx A WHERE A.StorageID in (select ParentID FROM Items where ItemType = 0 and ParentID = A.StorageID)");
            Validate(db, "update StorageEx set humanname = @p0 where humanname = @p1 and not exists (select 1 from (select HumanName from StorageEx) t2 where t2.HumanName = @p2)", "new", "old", "new");
        }
    }

    /// <summary>Operations open and close their own connections, so no persistent provider state remains.</summary>
    public void Shutdown() { }

    public void LoadStorageItems(string humanName, IList<object> destination, ref int storageId)
    {
        ArgumentNullException.ThrowIfNull(destination);
        storageId = 0;
        lock (sync)
        {
            try
            {
                using var db = Open();
                storageId = ResolveStorageId(db, humanName);
                if (storageId != 0)
                {
                    try
                    {
                        foreach (var item in items.LoadItems(db, storageId, 0, sortByDbIndex: true)) destination.Add(item);
                    }
                    catch (Exception ex)
                    {
                        // Delphi calls Owner.LoadItemsFromDB here, whose wrapper catches
                        // and reports item-load failures before returning to TStorageDB.
                        diagnostics.Report("TM2DataDB:LoadItemsFromDB", ex);
                    }
                }
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:LoadStorageItems", ex); }
        }
    }

    public void SaveStorageItems(string humanName, IList<object> source, int storageId)
    {
        ArgumentNullException.ThrowIfNull(source);
        lock (sync)
        {
            try
            {
                using var db = Open();
                if (storageId == 0) storageId = ResolveStorageId(db, humanName);
                if (storageId == 0) return;

                using var transaction = db.BeginTransaction();
                try
                {
                    DeleteChildren(db, transaction, storageId, storageItemType);
                    // Source explicitly uses ItemType=0 for the Items bulk delete.
                    Execute(db, transaction, "delete from Items where ItemType = 0 and ParentID = @p0", storageId);
                    for (var index = 0; index < source.Count; index++)
                    {
                        try { items.SaveItem(db, transaction, source[index], storageId, storageItemType, index); }
                        catch (Exception ex) { diagnostics.Report("TM2DataDB:SaveItemToDB", ex); }
                    }
                    transaction.Commit();
                }
                catch
                {
                    transaction.Rollback();
                }
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:SaveStorageItems", ex); }
        }
    }

    public bool AddStorageItem(int storageId, string humanName, object userItem)
    {
        ArgumentNullException.ThrowIfNull(userItem);
        lock (sync)
        {
            try
            {
                using var db = Open();
                if (storageId == 0) storageId = ResolveStorageId(db, humanName);
                if (storageId == 0) return false;
                var next = Scalar(db,
                    "select ifnull(Max(ItemIndex), 0) + 1 from Items where ParentID = @p0 and ItemType = @p1",
                    storageId, storageItemType);
                var itemIndex = next is null or DBNull ? 1 : Convert.ToInt32(next, CultureInfo.InvariantCulture);
                // Delphi adds one item outside a transaction and reports success if storage exists,
                // even when TM2DataDB.SaveItemToDB catches an item-write exception.
                try { items.SaveItem(db, null, userItem, storageId, storageItemType, itemIndex); }
                catch (Exception ex) { diagnostics.Report("TM2DataDB:SaveItemToDB", ex); }
                return true;
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:AddStorageItem", ex); return false; }
        }
    }

    public bool DeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex)
    {
        lock (sync)
        {
            if (storageId < 0) return false;
            try
            {
                using var db = Open();
                if (storageId == 0) storageId = ResolveExistingStorageId(db, humanName);
                if (storageId <= 0) return false;
                var value = Scalar(db,
                    "select ItemIndex from Items where ParentID = @p0 and MakeIndex = @p1 and DBIndex = @p2 and ItemType = @p3",
                    storageId, makeIndex, dbIndex, storageItemType);
                if (value is null or DBNull) return false;
                var itemIndex = Convert.ToInt32(value, CultureInfo.InvariantCulture);

                using var transaction = db.BeginTransaction();
                try
                {
                    DeleteOneItem(db, transaction, storageId, itemIndex, storageItemType);
                    transaction.Commit();
                    return true;
                }
                catch { transaction.Rollback(); return false; }
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:DeleteStorageItem", ex); return false; }
        }
    }

    public bool ClearStorageItem(int storageId, string humanName)
    {
        lock (sync)
        {
            if (storageId < 0) return false;
            try
            {
                using var db = Open();
                if (storageId == 0) storageId = ResolveExistingStorageId(db, humanName);
                if (storageId <= 0) return false;
                using var transaction = db.BeginTransaction();
                try
                {
                    DeleteChildren(db, transaction, storageId, storageItemType);
                    Execute(db, transaction,
                        "delete from Items where ItemType = @p0 and ParentID = @p1", storageItemType, storageId);
                    transaction.Commit();
                    return true;
                }
                catch { transaction.Rollback(); return false; }
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:ClearStorageItem", ex); return false; }
        }
    }

    public void RenameHumanName(string oldName, string newName)
    {
        lock (sync)
        {
            try
            {
                using var db = Open();
                Execute(db, null,
                    // Keep the source's derived-table wrapper. MySQL rejects a direct
                    // subquery against the table being updated (error 1093), while the
                    // derived table preserves the duplicate-name guard.
                    "update StorageEx set humanname = @p0 where humanname = @p1 and not exists (select 1 from (select HumanName from StorageEx) t2 where t2.HumanName = @p2)",
                    newName, oldName, newName);
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:RenameHumanName", ex); }
        }
    }

    public IReadOnlyList<MySqlStorageHuman> GetAllHumans()
    {
        var result = new List<MySqlStorageHuman>();
        lock (sync)
        {
            try
            {
                using var db = Open();
                using var command = db.CreateCommand();
                command.CommandText = "select A.StorageID, A.HumanName from StorageEx A WHERE A.StorageID in (select ParentID FROM Items where ItemType = 0 and ParentID = A.StorageID)";
                using var reader = command.ExecuteReader();
                while (reader.Read())
                    result.Add(new MySqlStorageHuman(Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture),
                        Convert.ToString(reader.GetValue(1), CultureInfo.InvariantCulture) ?? string.Empty));
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:GetAllHumans", ex); }
        }
        return result;
    }

    public void GetAllHumans(IList<TStorageHuman> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        foreach (MySqlStorageHuman human in GetAllHumans())
            destination.Add(new TStorageHuman(human.StorageId, human.HumanName));
    }

    private int ResolveStorageId(DbConnection db, string humanName)
    {
        var existing = Scalar(db, "select StorageID from StorageEx where HumanName = @p0", humanName);
        if (existing is not null and not DBNull) return Convert.ToInt32(existing, CultureInfo.InvariantCulture);
        Execute(db, null, "insert into StorageEx(HumanName) values (@p0)", humanName);
        var created = Scalar(db, "select StorageID from StorageEx where HumanName = @p0", humanName);
        return created is null or DBNull ? 0 : Convert.ToInt32(created, CultureInfo.InvariantCulture);
    }

    private static int ResolveExistingStorageId(DbConnection db, string humanName)
    {
        object? existing = Scalar(db, "select StorageID from StorageEx where HumanName = @p0", humanName);
        return existing is null or DBNull ? 0 : Convert.ToInt32(existing, CultureInfo.InvariantCulture);
    }

    private void DeleteChildren(DbConnection db, DbTransaction transaction, int parentId, int itemType)
    {
        foreach (var table in ChildTables)
            Execute(db, transaction, $"delete from {table} where ItemType = @p0 and ParentID = @p1", itemType, parentId);
    }

    private void DeleteOneItem(DbConnection db, DbTransaction transaction, int parentId, int itemIndex, int itemType)
    {
        foreach (var table in ChildTables)
            Execute(db, transaction, $"delete from {table} where ItemType = @p0 and ParentID = @p1 and ItemIndex = @p2", itemType, parentId, itemIndex);
        Execute(db, transaction, "delete from Items where ItemType = @p0 and ParentID = @p1 and ItemIndex = @p2", itemType, parentId, itemIndex);
    }

    private DbConnection Open()
    {
        var db = connectionFactory() ?? throw new InvalidOperationException("The MySQL connection factory returned null.");
        try { if (db.State != ConnectionState.Open) db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    private static void Validate(DbConnection db, string sql, params object?[] values)
    {
        using var command = Command(db, sql, values);
        command.Prepare();
    }

    private static DbCommand Command(DbConnection db, string sql, params object?[] values)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        for (var index = 0; index < values.Length; index++)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@p" + index.ToString(CultureInfo.InvariantCulture);
            parameter.Value = values[index] ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private static object? Scalar(DbConnection db, string sql, params object?[] values)
    {
        using var command = Command(db, sql, values);
        return command.ExecuteScalar();
    }

    private static int Execute(DbConnection db, DbTransaction? transaction, string sql, params object?[] values)
    {
        using var command = Command(db, sql, values);
        command.Transaction = transaction;
        return command.ExecuteNonQuery();
    }
}
