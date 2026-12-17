using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>The Delphi TShopItemType ordinal values in M2DataCommon.pas.</summary>
public enum ShopItemCategory { Selling = 0, Sold = 1, Storage = 2, SellingAndStorage = 3 }

/// <summary>
/// Managed TUserShop header. Delphi's source record is packed and uses ShortString(14);
/// this DTO is intentionally not a wire/file record. Use the database result mapper in
/// the host when a packed record is required.
/// </summary>
public sealed class SqliteUserShop
{
    public int ShopId { get; init; }
    public string HumanName { get; init; } = string.Empty;
    public string ShopName { get; init; } = string.Empty;
    public bool IsBusiness { get; init; }
    public DateTime CreateDate { get; init; }
    public int CareValue { get; init; }
    public int SellingItemCount { get; init; }
    public int SoldItemCount { get; init; }
    public int StorageItemCount { get; init; }
}

/// <summary>
/// Shop item metadata. ItemPayload belongs to the original packed Grobal2.TUserItem and
/// is read/written only by IShopItemRepository; its layout depends on the Delphi compiler.
/// </summary>
public sealed class SqliteUserShopItem
{
    public int ShopId { get; init; }
    public int ItemId { get; init; }
    public byte MoneyType { get; init; }
    public byte ItemType { get; init; }
    public byte AllowSell { get; set; }
    public int Price { get; init; }
    public DateTime CreateDate { get; init; }
    public bool MoneyCollected { get; init; }
    public string BuyerName { get; init; } = string.Empty;
    public string ShopName { get; init; } = string.Empty;
    public string HumanName { get; init; } = string.Empty;
    public int MakeIndex { get; init; }
    public ushort ItemIndex { get; init; }
    public bool IsBound { get; init; }
    public byte BindOption { get; init; }
    public ushort Durability { get; init; }
    public byte[] ItemPayload { get; init; } = Array.Empty<byte>();
    public string ItemDbName { get; init; } = string.Empty;
    public string ItemName { get; init; } = string.Empty;
}

public sealed record SoldShopMoneyTotal(string HumanName, byte MoneyType, long SumPrice);

/// <summary>
/// Adapter for the auxiliary Items/TUserItem records stored alongside UserShopItem.
/// Implementations must use the supplied connection and transaction so deleting a shop
/// item and persisting its full packed item payload remain atomic.
/// </summary>
public interface IShopItemRepository
{
    void Save(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId,
        ReadOnlyMemory<byte> itemPayload);
    void Delete(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId);
    SqliteUserShopItem Attach(DbConnection connection, SqliteUserShopItem metadata);
}

/// <summary>Configuration values consumed by the Delphi shop database unit.</summary>
public interface ISqliteUserShopOptions
{
    bool OfflineCloseShops { get; }
    bool TimedListingEnabled { get; }
    int TimedListingMinutes { get; }
    int MaxStorageItems { get; }
    bool CanStoreExpiredItem(SqliteUserShopItem item);
    void OnExpiredItemMoved(SqliteUserShopItem item);
    void LogDatabaseError(Exception exception);
}

/// <summary>
/// C# port of M2Engine/SqliteUserShopDB.pas. It expects the legacy UserShop,
/// UserShopItem and item-detail tables to have already been created by
/// Common/SqliteCreateTableSql.pas. SQLite access uses an injected ADO.NET connection
/// factory so callers can select Microsoft.Data.Sqlite, System.Data.SQLite, or another
/// provider. SQL values are parameterized; table/column names and the old query filters
/// follow the Delphi source.
/// </summary>
public sealed class SqliteUserShopDatabase
{
    private readonly Func<DbConnection> _connectionFactory;
    private readonly IShopItemRepository _items;
    private readonly ISqliteUserShopOptions _options;
    private readonly int _userShopItemType;

    public SqliteUserShopDatabase(Func<DbConnection> connectionFactory, IShopItemRepository items,
        ISqliteUserShopOptions options, int userShopItemType)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
        _items = items ?? throw new ArgumentNullException(nameof(items));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _userShopItemType = userShopItemType;
    }

    /// <summary>Matches DoInit: all shops start closed when the DB engine initializes.</summary>
    public void Initialize()
    {
        using var db = Open();
        Execute(db, null, "UPDATE UserShop SET IsBusiness = 0");
    }

    public bool HumanNameExists(string humanName) => Exists("SELECT 1 FROM UserShop WHERE HumanName = @name LIMIT 1", humanName);
    public bool ShopNameExists(string shopName) => Exists("SELECT 1 FROM UserShop WHERE ShopName = @name LIMIT 1", shopName);

    public bool AddShop(string shopName, string humanName)
    {
        if (HumanNameExists(humanName) || ShopNameExists(shopName)) return false;
        try
        {
            using var db = Open();
            return Execute(db, null,
                "INSERT INTO UserShop(HumanName, ShopName, IsBusiness) VALUES(@human, @shop, 1)",
                ("@human", humanName), ("@shop", shopName)) >= 0;
        }
        catch (Exception ex) { Log(ex); return false; }
    }

    public IReadOnlyList<SqliteUserShop> GetAllShop(int startIndex, string keyword = "",
        bool keywordIsHumanName = false, int sortType = 0)
    {
        var rows = new List<SqliteUserShop>();
        var hasKeyword = !string.IsNullOrEmpty(keyword);
        // Without a keyword Delphi selects one of six pre-prepared sort statements.
        // An unsupported sort type leaves that statement nil and returns no rows.
        // The keyword-built SQL path has no such guard and remains unsorted.
        if (!hasKeyword && sortType is < 0 or > 5) return rows;
        try
        {
            using var db = Open();
            var sql = ShopSelect(includeCounts: true) + " WHERE 1 = 1";
            var args = new List<(string, object?)>();
            if (hasKeyword)
            {
                sql += keywordIsHumanName ? " AND A.HumanName LIKE @keyword" : " AND A.ShopName LIKE @keyword";
                args.Add(("@keyword", "%" + keyword + "%"));
            }
            if (!hasKeyword)
            {
                sql += _options.OfflineCloseShops
                    ? " AND A.IsBusiness BETWEEN 1 AND 1"
                    : " AND A.IsBusiness BETWEEN 0 AND 1";
            }
            else if (_options.OfflineCloseShops)
            {
                sql += " AND A.IsBusiness = 1";
            }
            sql += ShopOrder(sortType) + " LIMIT 8 OFFSET @offset";
            args.Add(("@offset", Math.Max(0, startIndex)));
            using var cmd = CreateCommand(db, null, sql, args.ToArray());
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(ReadShop(reader, includeCounts: true));
        }
        catch (Exception ex) { Log(ex); }
        return rows;
    }

    public int GetAllShopCount(string keyword = "", bool keywordIsHumanName = false)
    {
        try
        {
            using var db = Open();
            var hasKeyword = !string.IsNullOrEmpty(keyword);
            var sql = "SELECT COUNT(*) FROM UserShop WHERE 1 = 1";
            var args = new List<(string, object?)>();
            if (hasKeyword)
            {
                sql += keywordIsHumanName ? " AND HumanName LIKE @keyword" : " AND ShopName LIKE @keyword";
                args.Add(("@keyword", "%" + keyword + "%"));
            }
            if (!hasKeyword)
            {
                sql += _options.OfflineCloseShops
                    ? " AND IsBusiness BETWEEN 1 AND 1"
                    : " AND IsBusiness BETWEEN 0 AND 1";
            }
            else if (_options.OfflineCloseShops)
            {
                sql += " AND IsBusiness = 1";
            }
            using var cmd = CreateCommand(db, null, sql, args.ToArray());
            return ToSqliteInt32(cmd.ExecuteScalar());
        }
        catch (Exception ex) { Log(ex); return 0; }
    }

    public IReadOnlyList<SqliteUserShop> GetAllShopEx()
    {
        var rows = new List<SqliteUserShop>();
        try
        {
            using var db = Open();
            using var cmd = CreateCommand(db, null, ShopSelect(includeCounts: false));
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(ReadShop(reader, includeCounts: false));
        }
        catch (Exception ex) { Log(ex); }
        return rows;
    }

    public SqliteUserShop? GetUserShopInfo(string humanName)
    {
        try
        {
            using var db = Open();
            using var cmd = CreateCommand(db, null, ShopSelect(includeCounts: true) + " WHERE A.HumanName = @human",
                ("@human", humanName));
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? ReadShop(reader, includeCounts: true) : null;
        }
        catch (Exception ex) { Log(ex); return null; }
    }

    public void IncrementCareValue(string humanName)
    {
        try { using var db = Open(); Execute(db, null, "UPDATE UserShop SET CareValue = CareValue + 1 WHERE HumanName = @human", ("@human", humanName)); }
        catch (Exception ex) { Log(ex); }
    }

    public bool UpdateHumanBusiness(string humanName, bool isBusiness)
    {
        try
        {
            using var db = Open();
            using var cmd = CreateCommand(db, null, "UPDATE UserShop SET IsBusiness = @business WHERE HumanName = @human",
                ("@business", isBusiness ? 1 : 0), ("@human", humanName));
            cmd.ExecuteNonQuery();
            // Delphi compares the UPDATE step with SQLITE_ROW, while a completed UPDATE
            // returns SQLITE_DONE; the source therefore mutates and still returns false.
            return false;
        }
        catch (Exception ex) { Log(ex); return false; }
    }

    public bool RenameShop(int shopId, string newShopName) =>
        SimpleUpdate("UPDATE UserShop SET ShopName = @name WHERE ShopID = @id", ("@name", newShopName), ("@id", shopId));

    public bool RenameHuman(string oldName, string newName)
    {
        try
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            Execute(db, tx, "UPDATE UserShop SET HumanName = @new WHERE HumanName = @old", ("@new", newName), ("@old", oldName));
            Execute(db, tx, "UPDATE UserShopItem SET BuyerName = @new WHERE BuyerName = @old", ("@new", newName), ("@old", oldName));
            tx.Commit();
            return true;
        }
        catch (Exception ex) { Log(ex); return false; }
    }

    public bool DeleteShop(int shopId)
    {
        try
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            var detailTables = new[] { "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText", "ItemFlute",
                "ItemProgress", "ItemProperty", "ItemValueAdd", "Items" };
            foreach (var table in detailTables)
                Execute(db, tx, $"DELETE FROM {table} WHERE ItemType = @type AND ParentID = @shop", ("@type", _userShopItemType), ("@shop", shopId));
            Execute(db, tx, "DELETE FROM UserShopItem WHERE ShopID = @shop", ("@shop", shopId));
            Execute(db, tx, "DELETE FROM UserShop WHERE ShopID = @shop", ("@shop", shopId));
            tx.Commit();
            return true;
        }
        catch (Exception ex) { Log(ex); return false; }
    }

    public IReadOnlyList<SqliteUserShopItem> GetSellItems(bool isMyShop, int startIndex, string humanName = "",
        string keyword = "", int itemType = -1, int moneyType = -1, int minPrice = 0, int maxPrice = 0,
        int sortType = 0, ShopItemCategory category = ShopItemCategory.Selling)
    {
        var rows = new List<SqliteUserShopItem>();
        try
        {
            using var db = Open();
            var (where, args) = BuildItemFilters(isMyShop, humanName, keyword, itemType, moneyType, minPrice, maxPrice, category);
            // Delphi's dynamic keyword query only appends an ORDER BY for sort 0 or 1.
            // Its prepared no-keyword statements instead select ASC for 0 and DESC for
            // every other value. Preserve that difference for unsupported sort values.
            var order = string.IsNullOrEmpty(keyword)
                ? sortType == 0 ? " ORDER BY A.ItemPrice ASC" : " ORDER BY A.ItemPrice DESC"
                : sortType switch
                {
                    0 => " ORDER BY A.ItemPrice ASC",
                    1 => " ORDER BY A.ItemPrice DESC",
                    _ => string.Empty
                };
            var sql = ItemSelect() + where + order + " LIMIT 5 OFFSET @offset";
            args.Add(("@offset", Math.Max(0, startIndex)));
            using var cmd = CreateCommand(db, null, sql, args.ToArray());
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(_items.Attach(db, ReadItem(reader)));
        }
        catch (Exception ex) { Log(ex); }
        return rows;
    }

    public int GetSellItemsCount(bool isMyShop, string humanName = "", string keyword = "", int itemType = -1,
        int moneyType = -1, int minPrice = 0, int maxPrice = 0, ShopItemCategory category = ShopItemCategory.Selling)
    {
        try
        {
            using var db = Open();
            // The legacy prepared count query includes IsAllowSell=1..2 in both branches,
            // while its keyword-built SQL restricts public searches to IsAllowSell=1.
            var (where, args) = BuildItemFilters(isMyShop, humanName, keyword, itemType, moneyType, minPrice, maxPrice, category,
                countMode: string.IsNullOrEmpty(keyword));
            using var cmd = CreateCommand(db, null, "SELECT COUNT(A.ShopID) FROM UserShopItem A JOIN UserShop B ON A.ShopID = B.ShopID" + where, args.ToArray());
            return ToSqliteInt32(cmd.ExecuteScalar());
        }
        catch (Exception ex) { Log(ex); return 0; }
    }

    public SqliteUserShopItem? GetHumanItemWithMakeIndex(bool isMyShop, string humanName,
        ShopItemCategory category, int makeIndex)
    {
        try
        {
            using var db = Open();
            var where = new List<string> { "C.ParentID = A.ShopID", "C.ItemType = @userItemType", "C.ItemIndex = A.ItemID", "C.MakeIndex = @makeIndex" };
            var args = new List<(string, object?)> { ("@userItemType", _userShopItemType), ("@makeIndex", makeIndex) };
            AddCategoryFilter(where, args, isMyShop, category);
            if (string.IsNullOrEmpty(humanName)) where.Add("1 = 1");
            else { where.Add("B.HumanName = @human"); args.Add(("@human", humanName)); }
            if (category == ShopItemCategory.Selling)
                where.Add(!isMyShop && _options.OfflineCloseShops
                    ? "B.IsBusiness = 1"
                    : "B.IsBusiness BETWEEN 0 AND 1");
            var sql = ItemSelect(withItemFields: true) + " AND " + string.Join(" AND ", where);
            using var cmd = CreateCommand(db, null, sql, args.ToArray());
            using var reader = cmd.ExecuteReader();
            return reader.Read() ? _items.Attach(db, ReadItem(reader, hasItemFields: true)) : null;
        }
        catch (Exception ex) { Log(ex); return null; }
    }

    public IReadOnlyList<SoldShopMoneyTotal> GetSoldAndUncollectedTotals()
    {
        var rows = new List<SoldShopMoneyTotal>();
        try
        {
            using var db = Open();
            const string sql = "SELECT B.HumanName, A.MoneyType, SUM(A.ItemPrice) FROM UserShopItem A JOIN UserShop B ON A.ShopID = B.ShopID " +
                "WHERE length(ifnull(A.BuyerName, '')) > 0 AND A.IsGetMoney = 0 GROUP BY B.HumanName, A.MoneyType ORDER BY B.HumanName";
            using var cmd = CreateCommand(db, null, sql);
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) rows.Add(new SoldShopMoneyTotal(Text(reader, 0), (byte)Int(reader, 1), Long(reader, 2)));
        }
        catch (Exception ex) { Log(ex); }
        return rows;
    }

    public bool AddItem(int shopId, SqliteUserShopItem item)
    {
        try
        {
            using var db = Open();
            var itemId = ScalarInt(db, null, "SELECT ifnull(MAX(ItemID), 0) + 1 FROM UserShopItem WHERE ShopID = @shop", ("@shop", shopId));
            using var tx = db.BeginTransaction();
            var changeName = item.ItemName;
            using (var cmd = CreateCommand(db, tx,
                "INSERT INTO UserShopItem(ShopID, ItemID, ItemType, CreateDate, IsAllowSell, MoneyType, ItemPrice, IsGetMoney, BuyerName, ItemDBName, ItemName) " +
                "VALUES(@shop, @item, @type, @date, @allow, @money, @price, @collected, @buyer, @dbName, @name)",
                ("@shop", shopId), ("@item", itemId), ("@type", item.ItemType), ("@date", ToUnix(item.CreateDate)),
                ("@allow", item.AllowSell), ("@money", item.MoneyType), ("@price", item.Price), ("@collected", item.MoneyCollected ? 1 : 0),
                ("@buyer", item.BuyerName), ("@dbName", item.ItemDbName), ("@name", changeName)))
            {
                if (cmd.ExecuteNonQuery() < 0) { tx.Rollback(); return false; }
            }
            _items.Save(db, tx, shopId, _userShopItemType, itemId, item.ItemPayload);
            tx.Commit();
            return true;
        }
        catch (Exception ex) { Log(ex); return false; }
    }

    public bool UpdateItem(int shopId, int itemId, int itemType, int allowSell, int moneyType, int price) =>
        SimpleUpdate("UPDATE UserShopItem SET CreateDate = CAST(strftime('%s','now') AS INTEGER), ItemType = @type, IsAllowSell = @allow, " +
            "MoneyType = @money, ItemPrice = @price WHERE length(ifnull(BuyerName, '')) = 0 AND ShopID = @shop AND ItemID = @item",
            ("@type", itemType), ("@allow", allowSell), ("@money", moneyType), ("@price", price), ("@shop", shopId), ("@item", itemId));

    public bool BuyItem(int shopId, int itemId, string buyer) =>
        SimpleUpdate("UPDATE UserShopItem SET CreateDate = CAST(strftime('%s','now') AS INTEGER), BuyerName = @buyer " +
            "WHERE length(ifnull(BuyerName, '')) = 0 AND ShopID = @shop AND ItemID = @item", ("@buyer", buyer), ("@shop", shopId), ("@item", itemId));

    public bool GetMoneyItem(int shopId, int itemId) =>
        SimpleUpdate("UPDATE UserShopItem SET IsGetMoney = 1 WHERE length(ifnull(BuyerName, '')) > 0 AND ShopID = @shop AND ItemID = @item",
            ("@shop", shopId), ("@item", itemId));

    public bool DeleteItem(int shopId, int itemId)
    {
        try
        {
            using var db = Open();
            using var tx = db.BeginTransaction();
            _items.Delete(db, tx, shopId, _userShopItemType, itemId);
            Execute(db, tx, "DELETE FROM UserShopItem WHERE ShopID = @shop AND ItemID = @item", ("@shop", shopId), ("@item", itemId));
            tx.Commit();
            return true;
        }
        catch (Exception ex) { Log(ex); return false; }
    }

    /// <summary>
    /// Runs the timed listing sweep from DoRun. The policy adapter supplies rules which
    /// depend on UserEngine, g_ItemRules and server configuration.
    /// </summary>
    public void ProcessExpiredListings()
    {
        if (!_options.TimedListingEnabled) return;
        try
        {
            using var db = Open();
            var ageSeconds = unchecked(_options.TimedListingMinutes * 60);
            const string sql = "SELECT A.ShopID, A.ItemID, A.MoneyType, A.ItemType, A.IsAllowSell, A.ItemPrice, A.CreateDate, A.IsGetMoney, " +
                "A.BuyerName, B.ShopName, B.HumanName, C.MakeIndex, C.DBIndex, C.IsBind, C.BindOption, C.Dura " +
                "FROM UserShopItem A JOIN UserShop B ON A.ShopID = B.ShopID JOIN Items C ON C.ParentID = A.ShopID AND C.ItemType = 1 AND C.ItemIndex = A.ItemID " +
                "WHERE A.IsAllowSell = 1 AND length(ifnull(A.BuyerName, '')) = 0 AND CAST(strftime('%s','now') AS INTEGER) - A.CreateDate > @age";
            var expired = new List<SqliteUserShopItem>();
            using (var cmd = CreateCommand(db, null, sql, ("@age", ageSeconds)))
            using (var reader = cmd.ExecuteReader())
                while (reader.Read()) expired.Add(ReadItem(reader, hasItemFields: true));

            foreach (var item in expired)
            {
                var store = _options.CanStoreExpiredItem(item) && GetSellItemsCount(false, item.HumanName,
                    itemType: -1, moneyType: -1, minPrice: 0, maxPrice: 0, category: ShopItemCategory.Storage) < _options.MaxStorageItems;
                var allowSell = store ? (byte)0 : (byte)2;
                item.AllowSell = allowSell;
                var updated = UpdateItem(item.ShopId, item.ItemId, item.ItemType, allowSell, item.MoneyType, item.Price);
                if (updated && store) _options.OnExpiredItemMoved(item);
            }
        }
        catch (Exception ex) { Log(ex); }
    }

    private (string Where, List<(string, object?)> Args) BuildItemFilters(bool isMyShop, string humanName,
        string keyword, int itemType, int moneyType, int minPrice, int maxPrice, ShopItemCategory category, bool countMode = false)
    {
        var where = new List<string>();
        var args = new List<(string, object?)>();
        var hasKeyword = !string.IsNullOrEmpty(keyword);
        AddCategoryFilter(where, args, isMyShop, category, countMode);
        if (itemType >= 0)
        {
            where.Add("A.ItemType = @itemType");
            args.Add(("@itemType", itemType));
        }
        else if (!hasKeyword)
        {
            where.Add("A.ItemType >= @minItemType AND A.ItemType <= @maxItemType");
            args.Add(("@minItemType", 0));
            args.Add(("@maxItemType", byte.MaxValue));
        }
        if (moneyType >= 0)
        {
            where.Add("A.MoneyType = @moneyType");
            args.Add(("@moneyType", moneyType));
        }
        else if (!hasKeyword)
        {
            where.Add("A.MoneyType >= @minMoneyType AND A.MoneyType <= @maxMoneyType");
            args.Add(("@minMoneyType", 0));
            args.Add(("@maxMoneyType", 6));
        }
        if (minPrice <= maxPrice && maxPrice > 0)
        {
            where.Add("A.ItemPrice >= @minPrice AND A.ItemPrice <= @maxPrice");
            args.Add(("@minPrice", minPrice)); args.Add(("@maxPrice", maxPrice));
        }
        else if (!hasKeyword)
        {
            where.Add("A.ItemPrice >= @minPrice AND A.ItemPrice <= @maxPrice");
            args.Add(("@minPrice", 0));
            args.Add(("@maxPrice", int.MaxValue));
        }
        if (hasKeyword)
        {
            where.Add("(A.ItemDBName LIKE @keyword OR A.ItemName LIKE @keyword)");
            args.Add(("@keyword", "%" + keyword + "%"));
        }
        if (!string.IsNullOrEmpty(humanName)) { where.Add("B.HumanName = @human"); args.Add(("@human", humanName)); }
        if (!hasKeyword)
        {
            where.Add(_options.OfflineCloseShops
                ? "B.IsBusiness BETWEEN 1 AND 1"
                : "B.IsBusiness BETWEEN 0 AND 1");
        }
        else if (_options.OfflineCloseShops)
        {
            where.Add("B.IsBusiness = 1");
        }
        return (where.Count == 0 ? string.Empty : " AND " + string.Join(" AND ", where), args);
    }

    private void AddCategoryFilter(List<string> where, List<(string, object?)> args, bool isMyShop, ShopItemCategory category, bool countMode = false)
    {
        switch (category)
        {
            case ShopItemCategory.Selling:
                where.Add(countMode || isMyShop
                    ? "A.IsAllowSell BETWEEN 1 AND 2 AND length(ifnull(A.BuyerName, '')) = 0"
                    : "A.IsAllowSell = 1 AND length(ifnull(A.BuyerName, '')) = 0");
                break;
            case ShopItemCategory.Sold: where.Add("length(ifnull(A.BuyerName, '')) > 0"); break;
            case ShopItemCategory.Storage: where.Add("A.IsAllowSell = 0 AND length(ifnull(A.BuyerName, '')) = 0"); break;
            default: where.Add("length(ifnull(A.BuyerName, '')) = 0"); break;
        }
    }

    private static string ShopSelect(bool includeCounts) => includeCounts
        ? "SELECT A.ShopID, A.HumanName, A.ShopName, A.IsBusiness, A.CreateDate, A.CareValue, " +
          "(SELECT COUNT(*) FROM UserShopItem WHERE ShopID=A.ShopID AND IsAllowSell=1 AND length(ifnull(BuyerName,''))=0) AS SellingItemCount, " +
          "(SELECT COUNT(*) FROM UserShopItem WHERE ShopID=A.ShopID AND length(ifnull(BuyerName,''))>0) AS SoldItemCount, " +
          "(SELECT COUNT(*) FROM UserShopItem WHERE ShopID=A.ShopID AND IsAllowSell=0 AND length(ifnull(BuyerName,''))=0) AS StorageItemCount FROM UserShop A"
        : "SELECT A.ShopID, A.HumanName, A.ShopName, A.IsBusiness, A.CreateDate, A.CareValue, 0, 0, 0 FROM UserShop A";

    private static string ShopOrder(int sortType) => sortType switch
    {
        0 => " ORDER BY SellingItemCount DESC", 1 => " ORDER BY SellingItemCount", 2 => " ORDER BY SoldItemCount DESC",
        3 => " ORDER BY SoldItemCount", 4 => " ORDER BY CareValue DESC", 5 => " ORDER BY CareValue", _ => string.Empty
    };

    private static string ItemSelect(bool withItemFields = false) => withItemFields
        ? "SELECT A.ShopID, A.ItemID, A.MoneyType, A.ItemType, A.IsAllowSell, A.ItemPrice, A.CreateDate, A.IsGetMoney, A.BuyerName, B.ShopName, B.HumanName, C.MakeIndex, C.DBIndex, C.IsBind, C.BindOption, C.Dura FROM UserShopItem A JOIN UserShop B ON A.ShopID=B.ShopID JOIN Items C ON C.ParentID=A.ShopID AND C.ItemType=1 AND C.ItemIndex=A.ItemID WHERE 1=1"
        : "SELECT A.ShopID, A.ItemID, A.MoneyType, A.ItemType, A.IsAllowSell, A.ItemPrice, A.CreateDate, A.IsGetMoney, A.BuyerName, B.ShopName, B.HumanName FROM UserShopItem A JOIN UserShop B ON A.ShopID=B.ShopID WHERE 1=1";

    private static SqliteUserShop ReadShop(DbDataReader r, bool includeCounts) => new()
    {
        ShopId = Int(r, 0), HumanName = Text(r, 1), ShopName = Text(r, 2), IsBusiness = Bool(r, 3),
        CreateDate = FromUnix(Long(r, 4)), CareValue = Int(r, 5), SellingItemCount = includeCounts ? Int(r, 6) : 0,
        SoldItemCount = includeCounts ? Int(r, 7) : 0, StorageItemCount = includeCounts ? Int(r, 8) : 0
    };

    private static SqliteUserShopItem ReadItem(DbDataReader r, bool hasItemFields = false) => new()
    {
        ShopId = Int(r, 0), ItemId = Int(r, 1), MoneyType = (byte)Int(r, 2), ItemType = (byte)Int(r, 3),
        AllowSell = (byte)Int(r, 4), Price = Int(r, 5), CreateDate = FromUnix(Long(r, 6)), MoneyCollected = Bool(r, 7),
        BuyerName = Text(r, 8), ShopName = Text(r, 9), HumanName = Text(r, 10), MakeIndex = hasItemFields ? Int(r, 11) : 0,
        ItemIndex = hasItemFields ? (ushort)Int(r, 12) : (ushort)0, IsBound = hasItemFields && Bool(r, 13),
        BindOption = hasItemFields ? (byte)Int(r, 14) : (byte)0, Durability = hasItemFields ? (ushort)Int(r, 15) : (ushort)0
    };

    private bool Exists(string sql, string value)
    {
        try { using var db = Open(); using var cmd = CreateCommand(db, null, sql, ("@name", value)); return cmd.ExecuteScalar() is not null; }
        catch (Exception ex) { Log(ex); return false; }
    }

    private bool SimpleUpdate(string sql, params (string Name, object? Value)[] args)
    {
        try { using var db = Open(); return Execute(db, null, sql, args) >= 0; }
        catch (Exception ex) { Log(ex); return false; }
    }

    private DbConnection Open()
    {
        var db = _connectionFactory();
        if (db.State != ConnectionState.Open) db.Open();
        return db;
    }

    private static DbCommand CreateCommand(DbConnection db, DbTransaction? tx, string sql,
        params (string Name, object? Value)[] args)
    {
        var command = db.CreateCommand();
        command.CommandText = sql;
        command.Transaction = tx;
        foreach (var (name, value) in args)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return command;
    }

    private static int Execute(DbConnection db, DbTransaction? tx, string sql, params (string Name, object? Value)[] args)
    { using var cmd = CreateCommand(db, tx, sql, args); return cmd.ExecuteNonQuery(); }

    private static int ScalarInt(DbConnection db, DbTransaction? tx, string sql, params (string Name, object? Value)[] args)
    { using var cmd = CreateCommand(db, tx, sql, args); return ToSqliteInt32(cmd.ExecuteScalar()); }

    private void Log(Exception ex) { try { _options.LogDatabaseError(ex); } catch { /* logging must not hide DB failures */ } }
    private static int Int(DbDataReader r, int i) => r.IsDBNull(i) ? 0 : ToSqliteInt32(r.GetValue(i));
    private static int ToSqliteInt32(object? value) => value is null or DBNull
        ? 0
        : value is long integer ? unchecked((int)integer) : Convert.ToInt32(value, CultureInfo.InvariantCulture);
    private static long Long(DbDataReader r, int i) => r.IsDBNull(i) ? 0 : Convert.ToInt64(r.GetValue(i), CultureInfo.InvariantCulture);
    private static bool Bool(DbDataReader r, int i) => Int(r, i) != 0;
    private static string Text(DbDataReader r, int i) => r.IsDBNull(i) ? string.Empty : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture) ?? string.Empty;
    private static DateTime FromUnix(long seconds) => DateTimeOffset.FromUnixTimeSeconds(seconds).UtcDateTime.AddHours(8);
    private static long ToUnix(DateTime local) => new DateTimeOffset(DateTime.SpecifyKind(local.AddHours(-8), DateTimeKind.Utc)).ToUnixTimeSeconds();
}
