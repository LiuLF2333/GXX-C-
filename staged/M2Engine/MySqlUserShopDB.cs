using System.Data;
using System.Data.Common;
using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Equivalent to the Delphi TShopItemType values.</summary>
public enum ShopItemType
{
    Selling = 0,
    Sold = 1,
    Storage = 2,
    SellingAndStorage = 3
}

public sealed class UserShopRecord
{
    public int ShopId { get; set; }
    public bool IsBusiness { get; set; }
    public string ShopName { get; set; } = "";
    public string MasterName { get; set; } = "";
    public DateTime CreateDate { get; set; }
    public int CareValue { get; set; }
    public int SellItemCount { get; set; }
    public int SoldItemCount { get; set; }
    public int StorageItemCount { get; set; }
}

/// <summary>
/// Database-facing projection of TUserShopItem. The Delphi TUserItem payload is intentionally
/// opaque here: its packed layout and all ItemAddData tables are owned by the M2DataDB layer.
/// </summary>
public sealed class UserShopItemRecord
{
    public int ShopId { get; set; }
    public int ItemId { get; set; }
    public byte AllowSell { get; set; }
    public bool GetMoney { get; set; }
    public byte ItemType { get; set; }
    public byte MoneyType { get; set; }
    public int Price { get; set; }
    public DateTime CreateDate { get; set; }
    public string BuyerName { get; set; } = "";
    public string ShopName { get; set; } = "";
    public string MasterName { get; set; } = "";
    public object? UserItem { get; set; }
}

public sealed class SimpleUserShopItemRecord
{
    public int ShopId { get; set; }
    public int ItemId { get; set; }
    public byte AllowSell { get; set; }
    public bool GetMoney { get; set; }
    public byte ItemType { get; set; }
    public byte MoneyType { get; set; }
    public int Price { get; set; }
    public DateTime CreateDate { get; set; }
    public string BuyerName { get; set; } = "";
    public string ShopName { get; set; } = "";
    public string MasterName { get; set; } = "";
    public int MakeIndex { get; set; }
    public ushort ItemIndex { get; set; }
    public bool IsBind { get; set; }
    public byte BindOption { get; set; }
    public ushort Durability { get; set; }
}

public sealed record SoldAndUnclaimedTotal(string MasterName, byte MoneyType, long SumPrice);

/// <summary>
/// Adapter for Delphi-owned M2DataDB item persistence, g_Config, UserEngine, g_ItemRules,
/// bind-option rules, and game-data logging. SaveItemToDb must use the supplied connection and
/// transaction so item metadata and UserShopItem remain atomic.
/// </summary>
public interface IUserShopDbHost
{
    bool OfflineCloseMyShop { get; }
    bool SellItemExpiryEnabled { get; }
    int SellItemExpiryMinutes { get; }
    int MaxStorageItemCount { get; }
    bool IsNoStorageBindOption(byte bindOption);
    bool IsItemStorageForbidden(ushort itemIndex);
    bool IsValidStandardItem(ushort itemIndex);
    bool NeedsIdentification(ushort itemIndex);
    /// <summary>Return the customized name only when the source btValue[13] flag is set.</summary>
    string? GetCustomItemName(object? userItem);
    string GetStandardItemName(ushort itemIndex);
    object? LoadItemFromDb(DbConnection connection, DbTransaction? transaction,
        int shopId, int itemType, int itemId);
    void SaveItemToDb(DbConnection connection, DbTransaction transaction,
        object? userItem, int shopId, int itemType, int itemId);
    (bool IsBind, byte BindOption)? GetItemBind(DbConnection connection, int shopId,
        int itemType, int itemId);
    void LogExpiredItemMoved(string itemName, int makeIndex, string masterName);
    string ProcessItemName(string name);
    void ReportDatabaseError(string message);
}

/// <summary>
/// ADO.NET port of TMySqlUserShopDB. It retains the source schema/query semantics while
/// parameterizing values to avoid the original dynamic-SQL quoting/injection hazards.
/// </summary>
public sealed class MySqlUserShopDB : IDisposable
{
    // This numeric value is supplied by Grobal2 in the Delphi program. Configure the host with
    // the actual USERSHOP_ITEM_TYPE used by the target executable.
    private readonly int _userShopItemType;
    private readonly Func<DbConnection> _connectionFactory;
    private readonly IUserShopDbHost _host;
    private bool _initialized;

    public MySqlUserShopDB(Func<DbConnection> connectionFactory, IUserShopDbHost host,
        int userShopItemType)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _userShopItemType = userShopItemType;
    }

    /// <summary>Source DoInit resets IsBusiness for every shop before preparing statements.</summary>
    public void Initialize(bool closeAllShops = true)
    {
        using var connection = OpenConnection();
        if (closeAllShops)
            Execute(connection, null, "UPDATE UserShop SET IsBusiness = 0");
        _initialized = true;
    }

    public void Dispose() => _initialized = false;

    private DbConnection OpenConnection()
    {
        var connection = _connectionFactory();
        if (connection.State != ConnectionState.Open)
            connection.Open();
        return connection;
    }

    private void EnsureInitialized()
    {
        if (!_initialized)
            throw new InvalidOperationException("Call Initialize() before using the shop database.");
    }

    private static DbCommand Command(DbConnection connection, DbTransaction? transaction,
        string sql, IReadOnlyList<object?> args)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        command.Transaction = transaction;
        for (var i = 0; i < args.Count; i++)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = "@p" + i;
            // The Delphi unit binds every text argument through BindParamText; a nil
            // AnsiString becomes a zero-length non-NULL value rather than SQL NULL.
            parameter.Value = args[i] ?? "";
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private static int Execute(DbConnection c, DbTransaction? tx, string sql,
        params object?[] args)
    {
        using var command = Command(c, tx, sql, args);
        return command.ExecuteNonQuery();
    }

    /// <summary>
    /// Mirrors TMySqlStatement.Step, whose result means execution succeeded rather than
    /// that MySQL reported one or more affected rows.
    /// </summary>
    private static bool ExecuteStep(DbConnection c, DbTransaction? tx, string sql,
        params object?[] args)
    {
        _ = Execute(c, tx, sql, args);
        return true;
    }

    private static object? Scalar(DbConnection c, DbTransaction? tx, string sql,
        params object?[] args)
    {
        using var command = Command(c, tx, sql, args);
        return command.ExecuteScalar();
    }

    private static List<T> Query<T>(DbConnection c, DbTransaction? tx, string sql,
        Func<DbDataReader, T> map, params object?[] args)
    {
        var rows = new List<T>();
        QueryInto(c, tx, sql, map, rows, args);
        return rows;
    }

    private static T? QueryFirst<T>(DbConnection c, DbTransaction? tx, string sql,
        Func<DbDataReader, T> map, params object?[] args) where T : class
    {
        using var command = Command(c, tx, sql, args);
        using var reader = command.ExecuteReader();
        return reader.Read() ? map(reader) : null;
    }

    private static void QueryInto<T>(DbConnection c, DbTransaction? tx, string sql,
        Func<DbDataReader, T> map, ICollection<T> rows, params object?[] args)
    {
        using var command = Command(c, tx, sql, args);
        using var reader = command.ExecuteReader();
        while (reader.Read()) rows.Add(map(reader));
    }

    private static readonly DateTime DelphiDateZero = DateTime.FromOADate(0);

    private static int IntValue(object? value)
    {
        if (value is null or DBNull) return 0;
        return value is ulong unsigned64
            ? unchecked((int)unsigned64)
            : unchecked((int)Convert.ToInt64(value, CultureInfo.InvariantCulture));
    }

    private static int Int(DbDataReader r, int index) =>
        r.IsDBNull(index) ? 0 : IntValue(r.GetValue(index));

    private static long Long(DbDataReader r, int index)
    {
        if (r.IsDBNull(index)) return 0;
        var value = r.GetValue(index);
        return value is ulong unsigned64
            ? unchecked((long)unsigned64)
            : Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    // Delphi's Boolean accessor reads one byte from the bound result buffer.
    private static bool Bool(DbDataReader r, int index) => unchecked((byte)Int(r, index)) != 0;
    private static string Text(DbDataReader r, int index) =>
        r.IsDBNull(index) ? "" : Convert.ToString(r.GetValue(index), CultureInfo.InvariantCulture) ?? "";
    private static DateTime Date(DbDataReader r, int index) =>
        r.IsDBNull(index) ? DelphiDateZero : Convert.ToDateTime(r.GetValue(index), CultureInfo.InvariantCulture);

    private static UserShopRecord MapShop(DbDataReader r, bool withCounts = true) => new()
    {
        ShopId = Int(r, 0), MasterName = Text(r, 1), ShopName = Text(r, 2),
        IsBusiness = Bool(r, 3), CreateDate = Date(r, 4), CareValue = Int(r, 5),
        SellItemCount = withCounts ? Int(r, 6) : 0,
        SoldItemCount = withCounts ? Int(r, 7) : 0,
        StorageItemCount = withCounts ? Int(r, 8) : 0
    };

    private const string ShopProjection = "A.ShopID,A.HumanName,A.ShopName,A.IsBusiness,A.CreateDate,A.CareValue," +
        "(SELECT COUNT(*) FROM UserShopItem WHERE ShopID=A.ShopID AND IsAllowSell=1 AND LENGTH(IFNULL(BuyerName,''))=0) AS SellItemCount," +
        "(SELECT COUNT(*) FROM UserShopItem WHERE ShopID=A.ShopID AND LENGTH(IFNULL(BuyerName,''))>0) AS SelledItemCount," +
        "(SELECT COUNT(*) FROM UserShopItem WHERE ShopID=A.ShopID AND IsAllowSell=0 AND LENGTH(IFNULL(BuyerName,''))=0) AS StorageItemCount";

    public bool HumanNameExists(string humanName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return Scalar(c, null, "SELECT 1 FROM UserShop WHERE HumanName=@p0 LIMIT 1", humanName) is not null;
    }

    public bool ShopNameExists(string shopName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return Scalar(c, null, "SELECT 1 FROM UserShop WHERE ShopName=@p0 LIMIT 1", shopName) is not null;
    }

    public bool AddShop(string shopName, string humanName)
    {
        EnsureInitialized();
        using var c = OpenConnection();
        if (Scalar(c, null, "SELECT 1 FROM UserShop WHERE HumanName=@p0 LIMIT 1", humanName) is not null ||
            Scalar(c, null, "SELECT 1 FROM UserShop WHERE ShopName=@p0 LIMIT 1", shopName) is not null)
            return false;
        return ExecuteStep(c, null, "INSERT INTO UserShop(HumanName,ShopName,IsBusiness) VALUES(@p0,@p1,1)", humanName, shopName);
    }

    public bool RenameShop(int shopId, string newShopName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return ExecuteStep(c, null, "UPDATE UserShop SET ShopName=@p0 WHERE ShopID=@p1", newShopName, shopId);
    }

    public bool RenameHuman(string oldName, string newName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        DbTransaction? tx = null;
        try
        {
            tx = c.BeginTransaction();
            Execute(c, tx, "UPDATE UserShop SET HumanName=@p0 WHERE HumanName=@p1", newName, oldName);
            Execute(c, tx, "UPDATE UserShopItem SET BuyerName=@p0 WHERE BuyerName=@p1", newName, oldName);
            tx.Commit(); return true;
        }
        catch (Exception ex)
        {
            if (tx is not null) TryRollback(tx);
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
        finally
        {
            tx?.Dispose();
        }
    }

    public bool SetHumanBusiness(string humanName, bool isBusiness)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return ExecuteStep(c, null, "UPDATE UserShop SET IsBusiness=@p0 WHERE HumanName=@p1", isBusiness, humanName);
    }

    public void IncrementCareValue(string humanName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        Execute(c, null, "UPDATE UserShop SET CareValue=CareValue+1 WHERE HumanName=@p0", humanName);
    }

    public UserShopRecord? GetShopInfo(string humanName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        const string sql = "SELECT " + ShopProjection + " FROM UserShop A WHERE A.HumanName=@p0";
        return QueryFirst(c, null, sql, r => MapShop(r), humanName);
    }

    public IReadOnlyList<UserShopRecord> GetAllShops(int startIndex, string keyword = "",
        bool searchHumanName = false, int sortType = 0)
    {
        EnsureInitialized();
        // The no-keyword Delphi path selects a pre-prepared statement by sort type and
        // returns immediately when no statement exists. The keyword path is dynamic SQL
        // and permits an unrecognized sort value without adding ORDER BY.
        if (string.IsNullOrEmpty(keyword) && (sortType < 0 || sortType > 5))
            return Array.Empty<UserShopRecord>();

        var rows = new List<UserShopRecord>();
        try
        {
            using var c = OpenConnection();
            var sql = "SELECT " + ShopProjection + " FROM UserShop A WHERE 1=1";
            var args = new List<object?>();
            if (!string.IsNullOrEmpty(keyword))
            {
                sql += searchHumanName ? " AND A.HumanName LIKE @p0" : " AND A.ShopName LIKE @p0";
                args.Add("%" + keyword + "%");
            }
            if (_host.OfflineCloseMyShop)
                sql += " AND A.IsBusiness=1";
            else if (string.IsNullOrEmpty(keyword))
            {
                // The prepared shop statement requires the complete source flag range 0..1.
                sql += " AND A.IsBusiness>=0 AND A.IsBusiness<=1";
            }
            sql += sortType switch
            {
                0 => " ORDER BY SellItemCount DESC", 1 => " ORDER BY SellItemCount",
                2 => " ORDER BY SelledItemCount DESC", 3 => " ORDER BY SelledItemCount",
                4 => " ORDER BY CareValue DESC", 5 => " ORDER BY CareValue", _ => ""
            };
            // Preserve the signed source offset. The underlying MySQL statement decides whether an
            // invalid negative offset fails, after which this source path returns its empty default.
            sql += " LIMIT 8 OFFSET " + startIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            QueryInto(c, null, sql, r => MapShop(r), rows, args.ToArray());
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
        return rows;
    }

    public int GetAllShopCount(string keyword = "", bool searchHumanName = false)
    {
        EnsureInitialized();
        try
        {
            using var c = OpenConnection();
            var sql = "SELECT COUNT(*) FROM UserShop WHERE 1=1";
            var args = new List<object?>();
            if (!string.IsNullOrEmpty(keyword))
            {
                sql += searchHumanName ? " AND HumanName LIKE @p0" : " AND ShopName LIKE @p0";
                args.Add("%" + keyword + "%");
            }
            if (_host.OfflineCloseMyShop)
                sql += " AND IsBusiness=1";
            else if (string.IsNullOrEmpty(keyword))
            {
                sql += " AND IsBusiness>=0 AND IsBusiness<=1";
            }
            return IntValue(Scalar(c, null, sql, args.ToArray()));
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return 0;
        }
    }

    public IReadOnlyList<UserShopRecord> GetAllShopsEx()
    {
        EnsureInitialized();
        var rows = new List<UserShopRecord>();
        try
        {
            using var c = OpenConnection();
            const string sql = "SELECT A.ShopID,A.HumanName,A.ShopName,A.IsBusiness,A.CreateDate,A.CareValue FROM UserShop A";
            QueryInto(c, null, sql, r => MapShop(r, false), rows);
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
        return rows;
    }

    private static string ItemStatusPredicate(ShopItemType type, bool myShop, string alias = "A",
        bool includeMyShopSellingStatuses = false) => type switch
    {
        ShopItemType.Selling => myShop
            || includeMyShopSellingStatuses
            ? $"({alias}.IsAllowSell>=1 AND {alias}.IsAllowSell<=2) AND LENGTH(IFNULL({alias}.BuyerName,''))=0"
            : $"{alias}.IsAllowSell=1 AND LENGTH(IFNULL({alias}.BuyerName,''))=0",
        ShopItemType.Sold => $"LENGTH(IFNULL({alias}.BuyerName,''))>0",
        ShopItemType.Storage => $"{alias}.IsAllowSell=0 AND LENGTH(IFNULL({alias}.BuyerName,''))=0",
        _ => $"LENGTH(IFNULL({alias}.BuyerName,''))=0"
    };

    private (string Sql, List<object?> Args) BuildItemFilter(bool myShop, string humanName,
        string keyword, int itemType, int moneyType, int minPrice, int maxPrice, ShopItemType type,
        bool countQuery = false)
    {
        var includeMyShopSellingStatuses = countQuery && string.IsNullOrEmpty(keyword);
        var sql = " FROM UserShopItem A,UserShop B WHERE A.ShopID=B.ShopID AND " +
            ItemStatusPredicate(type, myShop, includeMyShopSellingStatuses: includeMyShopSellingStatuses);
        var args = new List<object?>();
        if (itemType >= 0)
        {
            sql += " AND A.ItemType=@p" + args.Count;
            args.Add(itemType);
        }
        else if (string.IsNullOrEmpty(keyword))
        {
            // The prepared no-keyword statements bind the complete ItemType byte range.
            sql += " AND A.ItemType>=@p" + args.Count; args.Add(0);
            sql += " AND A.ItemType<=@p" + args.Count; args.Add(byte.MaxValue);
        }
        if (moneyType >= 0)
        {
            sql += " AND A.MoneyType=@p" + args.Count;
            args.Add(moneyType);
        }
        else if (string.IsNullOrEmpty(keyword))
        {
            // The prepared no-keyword statements accept money types 0 through 6.
            sql += " AND A.MoneyType>=@p" + args.Count; args.Add(0);
            sql += " AND A.MoneyType<=@p" + args.Count; args.Add(6);
        }
        if (minPrice <= maxPrice && maxPrice > 0)
        {
            sql += " AND A.ItemPrice>=@p" + args.Count; args.Add(minPrice);
            sql += " AND A.ItemPrice<=@p" + args.Count; args.Add(maxPrice);
        }
        else if (string.IsNullOrEmpty(keyword))
        {
            // The prepared no-keyword statements bind 0..High(Integer) when price is unbounded.
            sql += " AND A.ItemPrice>=@p" + args.Count; args.Add(0);
            sql += " AND A.ItemPrice<=@p" + args.Count; args.Add(int.MaxValue);
        }
        if (!string.IsNullOrEmpty(keyword))
        {
            sql += " AND (A.ItemDBName LIKE @p" + args.Count + " OR A.ItemName LIKE @p" + args.Count + ")";
            args.Add("%" + keyword + "%");
        }
        if (!string.IsNullOrEmpty(humanName)) { sql += " AND B.HumanName=@p" + args.Count; args.Add(humanName); }
        if (_host.OfflineCloseMyShop)
            sql += " AND B.IsBusiness=1";
        else if (string.IsNullOrEmpty(keyword))
        {
            sql += " AND B.IsBusiness>=0 AND B.IsBusiness<=1";
        }
        return (sql, args);
    }

    private const string ItemProjection = "A.ShopID,A.ItemID,A.MoneyType,A.ItemType,A.IsAllowSell,A.ItemPrice,A.CreateDate," +
        "A.IsGetMoney,A.BuyerName,B.ShopName,B.HumanName";

    private static UserShopItemRecord MapItem(DbDataReader r) =>
        new()
        {
            ShopId = Int(r, 0), ItemId = Int(r, 1), MoneyType = (byte)Int(r, 2),
            ItemType = (byte)Int(r, 3), AllowSell = (byte)Int(r, 4), Price = Int(r, 5),
            CreateDate = Date(r, 6), GetMoney = Bool(r, 7), BuyerName = Text(r, 8),
            ShopName = Text(r, 9), MasterName = Text(r, 10)
        };

    public IReadOnlyList<UserShopItemRecord> GetSellItems(bool myShop, int startIndex,
        string humanName = "", string keyword = "", int itemType = -1, int moneyType = -1,
        int minPrice = 0, int maxPrice = 0, int sortType = 0,
        ShopItemType shopItemType = ShopItemType.Selling)
    {
        EnsureInitialized();
        var rows = new List<UserShopItemRecord>();
        try
        {
            using var c = OpenConnection();
            var filter = BuildItemFilter(myShop, humanName, keyword, itemType, moneyType,
                minPrice, maxPrice, shopItemType);
            string orderBy = string.IsNullOrEmpty(keyword)
                ? (sortType == 0 ? " ORDER BY A.ItemPrice" : " ORDER BY A.ItemPrice DESC")
                : sortType switch
                {
                    0 => " ORDER BY A.ItemPrice",
                    1 => " ORDER BY A.ItemPrice DESC",
                    _ => ""
                };
            var sql = "SELECT " + ItemProjection + filter.Sql + orderBy +
                " LIMIT 5 OFFSET " + startIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            // Delphi buffers the metadata result with mysql_stmt_store_result before
            // loading payloads. Finish the ADO.NET reader before invoking the host so
            // hosts using the supplied connection do not nest an active reader.
            var metadata = Query(c, null, sql, MapItem, filter.Args.ToArray());
            foreach (var item in metadata)
            {
                item.UserItem = _host.LoadItemFromDb(c, null,
                    item.ShopId, _userShopItemType, item.ItemId);
                rows.Add(item);
            }
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
        }
        return rows;
    }

    public int GetSellItemsCount(bool myShop, string humanName = "", string keyword = "",
        int itemType = -1, int moneyType = -1, int minPrice = 0, int maxPrice = 0,
        ShopItemType shopItemType = ShopItemType.Selling)
    {
        EnsureInitialized();
        try
        {
            using var c = OpenConnection();
            var filter = BuildItemFilter(myShop, humanName, keyword, itemType, moneyType,
                minPrice, maxPrice, shopItemType, countQuery: true);
            var sql = "SELECT COUNT(A.ShopID)" + filter.Sql;
            return IntValue(Scalar(c, null, sql, filter.Args.ToArray()));
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            return 0;
        }
    }

    public bool GetHumanItemWithMakeIndex(bool myShop, string humanName, ShopItemType itemType,
        int makeIndex, out SimpleUserShopItemRecord? result)
    {
        EnsureInitialized();
        result = null;
        try
        {
            using var c = OpenConnection();
            var sql = "SELECT " + ItemProjection + ",C.MakeIndex,C.DBIndex,C.IsBind,C.BindOption,C.Dura " +
                "FROM UserShopItem A,UserShop B,Items C WHERE A.ShopID=B.ShopID AND C.ParentID=A.ShopID " +
                "AND C.ItemType=1 AND C.ItemIndex=A.ItemID AND " + ItemStatusPredicate(itemType, myShop);
            var args = new List<object?>();
            if (itemType == ShopItemType.Selling)
            {
                sql += " AND A.IsAllowSell>=@p" + args.Count + " AND A.IsAllowSell<=@p" + (args.Count + 1) +
                    " AND B.IsBusiness>=@p" + (args.Count + 2) + " AND B.IsBusiness<=@p" + (args.Count + 3);
                args.Add(1); args.Add(myShop ? 2 : 1);
                args.Add(myShop ? 0 : (_host.OfflineCloseMyShop ? 1 : 0)); args.Add(1);
            }
            if (!string.IsNullOrEmpty(humanName))
            {
                sql += " AND B.HumanName=@p" + args.Count; args.Add(humanName);
            }
            sql += " AND C.MakeIndex=@p" + args.Count; args.Add(makeIndex);
            var row = QueryFirst(c, null, sql, r => new SimpleUserShopItemRecord
            {
                ShopId = Int(r, 0), ItemId = Int(r, 1), MoneyType = (byte)Int(r, 2),
                ItemType = (byte)Int(r, 3), AllowSell = (byte)Int(r, 4), Price = Int(r, 5),
                CreateDate = Date(r, 6), GetMoney = Bool(r, 7), BuyerName = Text(r, 8),
                ShopName = Text(r, 9), MasterName = Text(r, 10), MakeIndex = Int(r, 11),
                ItemIndex = (ushort)Int(r, 12), IsBind = Bool(r, 13), BindOption = (byte)Int(r, 14),
                Durability = (ushort)Int(r, 15)
            }, args.ToArray());
            result = row;
            return row is not null;
        }
        catch (Exception ex)
        {
            _host.ReportDatabaseError(ex.Message);
            result = null;
            return false;
        }
    }

    public IReadOnlyList<SoldAndUnclaimedTotal> GetSoldAndUnclaimedTotals()
    {
        EnsureInitialized(); using var c = OpenConnection();
        const string sql = "SELECT B.HumanName,A.MoneyType,SUM(A.ItemPrice) FROM UserShopItem A,UserShop B " +
            "WHERE A.ShopID=B.ShopID AND LENGTH(IFNULL(A.BuyerName,''))>0 AND A.IsGetMoney=0 " +
            "GROUP BY B.HumanName,A.MoneyType ORDER BY B.HumanName";
        return Query(c, null, sql, r => new SoldAndUnclaimedTotal(Text(r, 0), (byte)Int(r, 1), Long(r, 2)));
    }

    public bool AddItem(int shopId, UserShopItemRecord item, string itemDatabaseName)
    {
        EnsureInitialized(); using var c = OpenConnection();
        try
        {
            var itemId = IntValue(Scalar(c, null,
                "SELECT IFNULL(MAX(ItemID),0)+1 FROM UserShopItem WHERE ShopID=@p0", shopId) ?? 1);
            using var tx = c.BeginTransaction();
            try
            {
                var customName = _host.GetCustomItemName(item.UserItem);
                var changedName = !string.IsNullOrEmpty(customName)
                    ? _host.ProcessItemName(customName) : "";
                // TMySqlStatement.Step succeeds when the statement executes, regardless of
                // its affected-row count. The payload save belongs to the same transaction.
                _ = Execute(c, tx,
                    "INSERT INTO UserShopItem(ShopID,ItemID,ItemType,CreateDate,IsAllowSell,MoneyType,ItemPrice,IsGetMoney,BuyerName,ItemDBName,ItemName) " +
                    "VALUES(@p0,@p1,@p2,@p3,@p4,@p5,@p6,@p7,@p8,@p9,@p10)",
                    shopId, itemId, item.ItemType, item.CreateDate, item.AllowSell, item.MoneyType,
                    item.Price, item.GetMoney, item.BuyerName, itemDatabaseName, changedName);
                _host.SaveItemToDb(c, tx, item.UserItem, shopId, _userShopItemType, itemId);
                tx.Commit();
                item.ShopId = shopId; item.ItemId = itemId;
                return true;
            }
            catch { TryRollback(tx); throw; }
        }
        catch (Exception ex) { _host.ReportDatabaseError(ex.Message); return false; }
    }

    public bool UpdateItem(int shopId, int itemId, int itemType, int allowSell,
        int moneyType, int price)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return ExecuteStep(c, null,
            "UPDATE UserShopItem SET CreateDate=CURRENT_TIMESTAMP,ItemType=@p0,IsAllowSell=@p1,MoneyType=@p2,ItemPrice=@p3 " +
            "WHERE LENGTH(IFNULL(BuyerName,''))=0 AND ShopID=@p4 AND ItemID=@p5",
            itemType, allowSell, moneyType, price, shopId, itemId);
    }

    public bool BuyItem(int shopId, int itemId, string buyer)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return ExecuteStep(c, null,
            "UPDATE UserShopItem SET CreateDate=CURRENT_TIMESTAMP,BuyerName=@p0 " +
            "WHERE LENGTH(IFNULL(BuyerName,''))=0 AND ShopID=@p1 AND ItemID=@p2",
            buyer, shopId, itemId);
    }

    public bool GetMoneyItem(int shopId, int itemId)
    {
        EnsureInitialized(); using var c = OpenConnection();
        return ExecuteStep(c, null,
            "UPDATE UserShopItem SET IsGetMoney=1 WHERE LENGTH(IFNULL(BuyerName,''))>0 AND ShopID=@p0 AND ItemID=@p1",
            shopId, itemId);
    }

    private void DeleteItemRows(DbConnection c, DbTransaction tx, int shopId, int? itemId)
    {
        string[] tables = { "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
            "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items" };
        foreach (var table in tables)
        {
            var sql = $"DELETE FROM {table} WHERE ItemType=@p0 AND ParentID=@p1" +
                (itemId.HasValue ? " AND ItemIndex=@p2" : "");
            if (itemId.HasValue) Execute(c, tx, sql, _userShopItemType, shopId, itemId.Value);
            else Execute(c, tx, sql, _userShopItemType, shopId);
        }
    }

    public bool DeleteItem(int shopId, int itemId)
    {
        EnsureInitialized(); using var c = OpenConnection();
        DbTransaction? tx = null;
        try
        {
            tx = c.BeginTransaction();
            DeleteItemRows(c, tx, shopId, itemId);
            Execute(c, tx, "DELETE FROM UserShopItem WHERE ShopID=@p0 AND ItemID=@p1", shopId, itemId);
            tx.Commit(); return true;
        }
        catch (Exception ex)
        {
            if (tx is not null) TryRollback(tx);
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
        finally
        {
            tx?.Dispose();
        }
    }

    public bool DeleteShop(int shopId)
    {
        EnsureInitialized(); using var c = OpenConnection();
        DbTransaction? tx = null;
        try
        {
            tx = c.BeginTransaction();
            DeleteItemRows(c, tx, shopId, null);
            Execute(c, tx, "DELETE FROM UserShopItem WHERE ShopID=@p0", shopId);
            Execute(c, tx, "DELETE FROM UserShop WHERE ShopID=@p0", shopId);
            tx.Commit(); return true;
        }
        catch (Exception ex)
        {
            if (tx is not null) TryRollback(tx);
            _host.ReportDatabaseError(ex.Message);
            return false;
        }
        finally
        {
            tx?.Dispose();
        }
    }

    /// <summary>Implements the source's periodic expiration/transfer of timed listings.</summary>
    public void RunExpiryPass()
    {
        EnsureInitialized();
        if (!_host.SellItemExpiryEnabled) return;
        using var c = OpenConnection();
        const string sql = "SELECT A.ShopID,A.ItemID,A.MoneyType,A.ItemType,A.IsAllowSell,A.ItemPrice,A.CreateDate,A.IsGetMoney," +
            "A.BuyerName,B.ShopName,B.HumanName,C.MakeIndex,C.DBIndex,C.IsBind,C.BindOption,C.Dura " +
            "FROM UserShopItem A,UserShop B,Items C WHERE A.ShopID=B.ShopID AND C.ParentID=A.ShopID AND C.ItemType=1 " +
            "AND C.ItemIndex=A.ItemID AND A.IsAllowSell=1 AND LENGTH(IFNULL(A.BuyerName,''))=0 " +
            "AND TIMESTAMPDIFF(SECOND,A.CreateDate,CURRENT_TIMESTAMP)>@p0";
        var rows = Query(c, null, sql, r => new
        {
            ShopId = Int(r, 0), ItemId = Int(r, 1), MoneyType = Int(r, 2), ItemType = Int(r, 3),
            Price = Int(r, 5), Master = Text(r, 10), MakeIndex = Int(r, 11), ItemIndex = (ushort)Int(r, 12),
            IsBind = Bool(r, 13), BindOption = (byte)Int(r, 14), Durability = (ushort)Int(r, 15)
        }, unchecked(_host.SellItemExpiryMinutes * 60));
        foreach (var row in rows)
        {
            if (!_host.IsValidStandardItem(row.ItemIndex)) continue;
            var expired = (row.IsBind && _host.IsNoStorageBindOption(row.BindOption)) ||
                _host.IsItemStorageForbidden(row.ItemIndex) ||
                GetSellItemsCount(false, row.Master, "", -1, -1, 0, 0, ShopItemType.Storage) >= _host.MaxStorageItemCount;
            var newStatus = expired ? 2 : 0;
            if (UpdateItem(row.ShopId, row.ItemId, row.ItemType, newStatus, row.MoneyType, row.Price) &&
                !expired && _host.NeedsIdentification(row.ItemIndex))
                _host.LogExpiredItemMoved(_host.GetStandardItemName(row.ItemIndex), row.MakeIndex, row.Master);
        }
    }

    private static void TryRollback(DbTransaction tx)
    {
        try { tx.Rollback(); } catch { /* Preserve the original database error. */ }
    }
}
