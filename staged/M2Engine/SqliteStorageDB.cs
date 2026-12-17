using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text.RegularExpressions;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>A character name and the SQLite StorageEx key returned by the source query.</summary>
public sealed record SqliteStorageHuman(int StorageId, string HumanName);

/// <summary>
/// Bridges the application-specific packed TUserItem implementation. Load must preserve the
/// Delphi call LoadItemsFromDB(storageId, 0, true, list); Save is called on the same database
/// connection/transaction as a bulk-storage save when one is active.
/// </summary>
public interface ISqliteStorageItemAdapter
{
    IReadOnlyList<object> LoadItems(DbConnection connection, int parentId, int itemType, bool sortByDbIndex);
    void SaveItem(DbConnection connection, DbTransaction? transaction, object item,
        int parentId, int itemType, int itemIndex);
}

/// <summary>Receives the errors which the Delphi TM2DataDB wrapper reports and then swallows.</summary>
public interface ISqliteStorageDiagnostics
{
    void Report(string operation, Exception exception);
}

/// <summary>
/// Provider-neutral C# port of GameOfGeeM2/M2Engine/SqliteStorageDB.pas. It retains the
/// StorageEx row creation, item-index rules, transaction boundaries, child-table cleanup, and
/// the original ItemType=0 bulk-load/bulk-delete queries. Packed TUserItem persistence remains
/// delegated to ISqliteStorageItemAdapter because its layout is compiler/project-specific.
/// </summary>
public sealed class SqliteStorageDB : IStorageDbProvider
{
    private static readonly string[] ChildTables =
    {
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
        "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd"
    };

    private readonly Func<DbConnection> connectionFactory;
    private readonly ISqliteStorageItemAdapter items;
    private readonly ISqliteStorageDiagnostics diagnostics;
    private readonly int storageItemType;
    private readonly object sync = new();

    public SqliteStorageDB(Func<DbConnection> connectionFactory, ISqliteStorageItemAdapter items,
        ISqliteStorageDiagnostics diagnostics, int storageItemType = 0)
    {
        this.connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        this.items = items ?? throw new ArgumentNullException(nameof(items));
        this.diagnostics = diagnostics ?? throw new ArgumentNullException(nameof(diagnostics));
        this.storageItemType = storageItemType;
    }

    /// <summary>Equivalent to the prepared statements installed by Delphi DoInit.</summary>
    public void Initialize()
    {
        lock (sync)
        {
            using var db = Open();
            // Prepare/check each query shape without changing data. Providers that eagerly
            // validate SQL therefore fail here as they did while TSQLStatement.Prepare ran.
            ValidateQuery(db, "select StorageID from StorageEx where HumanName = @p0");
            ValidateQuery(db, "insert into StorageEx(HumanName) values (@p0)");
            ValidateQuery(db, "select ifnull(Max(ItemIndex), 0) + 1 from Items where ParentID = @p0 and ItemType = " + storageItemType.ToString(CultureInfo.InvariantCulture));
            ValidateQuery(db, "select ItemIndex from Items where ParentID = @p0 and MakeIndex = @p1 and DBIndex = @p2 and ItemType = " + storageItemType.ToString(CultureInfo.InvariantCulture));
            ValidateQuery(db, "select A.StorageID, A.HumanName from StorageEx A WHERE A.StorageID in (select ParentID FROM items where ItemType = 0 and ParentID = A.StorageID)");
            ValidateQuery(db, "update StorageEx set humanname = @p0 where humanname = @p1 and not exists (select * from StorageEx t2 where t2.HumanName = @p2)");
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
                        // The Delphi call crosses TM2DataDB.LoadItemsFromDB, which
                        // catches and logs item-load failures before returning here.
                        // Keep items already appended and the resolved StorageID intact.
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
                    // The original bulk save deletes Items with ItemType=0, even though child
                    // tables and subsequent inserts use STORAGEEX_ITEM_TYPE.
                    Execute(db, transaction, "delete from Items where ItemType = 0 and ParentID = @p0", storageId);
                    for (int index = 0; index < source.Count; index++)
                    {
                        try { items.SaveItem(db, transaction, source[index], storageId, storageItemType, index); }
                        catch (Exception ex) { diagnostics.Report("TM2DataDB:SaveItemToDB", ex); }
                    }
                    transaction.Commit();
                }
                catch { transaction.Rollback(); }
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
                int itemIndex = TryReadInt(db,
                    "select ifnull(Max(ItemIndex), 0) + 1 from Items where ParentID = @p0 and ItemType = @p1",
                    out int maxItemIndex, storageId, storageItemType) ? maxItemIndex : 1;
                // Delphi calls Owner.SaveItemToDB here without an enclosing transaction.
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
            try
            {
                using var db = Open();
                if (storageId == 0) storageId = ResolveExistingStorageId(db, humanName);
                if (storageId <= 0) return false;
                if (!TryReadInt(db,
                    "select ItemIndex from Items where ParentID = @p0 and MakeIndex = @p1 and DBIndex = @p2 and ItemType = @p3",
                    out int itemIndex, storageId, makeIndex, dbIndex, storageItemType)) return false;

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
                    "update StorageEx set humanname = @p0 where humanname = @p1 and not exists (select * from StorageEx t2 where t2.HumanName = @p2)",
                    BindText(newName), BindText(oldName), BindText(newName));
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:RenameHumanName", ex); }
        }
    }

    public IReadOnlyList<SqliteStorageHuman> GetAllHumans()
    {
        var result = new List<SqliteStorageHuman>();
        lock (sync)
        {
            try
            {
                using var db = Open();
                using var command = Command(db,
                    "select A.StorageID, A.HumanName from StorageEx A WHERE A.StorageID in (select ParentID FROM items where ItemType = 0 and ParentID = A.StorageID)");
                using var reader = command.ExecuteReader();
                while (reader.Read()) result.Add(new SqliteStorageHuman(ReadInt(reader, 0), ReadText(reader, 1)));
            }
            catch (Exception ex) { diagnostics.Report("TStorageDB:GetAllHumans", ex); }
        }
        return result;
    }

    public void GetAllHumans(IList<TStorageHuman> destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Clear();
        foreach (SqliteStorageHuman human in GetAllHumans())
            destination.Add(new TStorageHuman(human.StorageId, human.HumanName));
    }

    private static int ResolveStorageId(DbConnection db, string? humanName)
    {
        humanName = BindText(humanName);
        if (TryReadInt(db, "select StorageID from StorageEx where HumanName = @p0", out int storageId, humanName))
            return storageId;
        Execute(db, null, "insert into StorageEx(HumanName) values (@p0)", humanName);
        return TryReadInt(db, "select StorageID from StorageEx where HumanName = @p0", out storageId, humanName)
            ? storageId : 0;
    }

    private static int ResolveExistingStorageId(DbConnection db, string? humanName)
    {
        return TryReadInt(db, "select StorageID from StorageEx where HumanName = @p0",
            out int storageId, BindText(humanName)) ? storageId : 0;
    }

    private void DeleteChildren(DbConnection db, DbTransaction transaction, int parentId, int itemType)
    {
        foreach (string table in ChildTables)
            Execute(db, transaction, $"delete from {table} where ItemType = @p0 and ParentID = @p1", itemType, parentId);
    }

    private void DeleteOneItem(DbConnection db, DbTransaction transaction, int parentId, int itemIndex, int itemType)
    {
        foreach (string table in ChildTables)
            Execute(db, transaction, $"delete from {table} where ItemType = @p0 and ParentID = @p1 and ItemIndex = @p2", itemType, parentId, itemIndex);
        Execute(db, transaction, "delete from Items where ItemType = @p0 and ParentID = @p1 and ItemIndex = @p2", itemType, parentId, itemIndex);
    }

    private DbConnection Open()
    {
        var db = connectionFactory() ?? throw new InvalidOperationException("The SQLite connection factory returned null.");
        try { if (db.State != ConnectionState.Open) db.Open(); return db; }
        catch { db.Dispose(); throw; }
    }

    private static void ValidateQuery(DbConnection db, string sql)
    {
        // EXPLAIN forces SQLite to parse/resolve the statement but does not run its mutation.
        using var command = db.CreateCommand();
        command.CommandText = "EXPLAIN " + sql;
        foreach (Match match in Regex.Matches(sql, "@p[0-9]+"))
        {
            string name = match.Value;
            if (command.Parameters.Contains(name)) continue;
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = DBNull.Value;
            command.Parameters.Add(parameter);
        }
        using var reader = command.ExecuteReader();
    }

    private static DbCommand Command(DbConnection db, string sql, params object?[] values)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        for (int i = 0; i < values.Length; i++)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@p" + i.ToString(CultureInfo.InvariantCulture);
            parameter.Value = values[i] ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private static bool TryReadInt(DbConnection db, string sql, out int value, params object?[] values)
    {
        using var command = Command(db, sql, values);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
        {
            value = 0;
            return false;
        }
        value = ReadInt(reader, 0);
        return true;
    }

    private static int Execute(DbConnection db, DbTransaction? transaction, string sql, params object?[] values)
    {
        using var command = Command(db, sql, values);
        command.Transaction = transaction;
        return command.ExecuteNonQuery();
    }

    // sqlite3_column_int maps SQL NULL to zero; a returned row remains distinct from no row.
    private static int ReadInt(DbDataReader reader, int column) =>
        reader.IsDBNull(column) ? 0 : Convert.ToInt32(reader.GetValue(column), CultureInfo.InvariantCulture);

    private static string ReadText(DbDataReader reader, int column) =>
        reader.IsDBNull(column)
            ? string.Empty
            : Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture) ?? string.Empty;

    // Delphi's string parameters bind nil/empty as empty TEXT, never as SQL NULL.
    private static string BindText(string? value) => value ?? string.Empty;
}
