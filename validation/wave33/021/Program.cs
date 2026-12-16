using System.Data.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteUserShopDB.pas"));
int shopMethod = source.IndexOf("function TSqliteUserShopDB.DoGetAllShop(", StringComparison.Ordinal);
int shopNext = source.IndexOf("function TSqliteUserShopDB.DoGetAllShopCount(", shopMethod, StringComparison.Ordinal);
Check(shopMethod >= 0 && shopNext > shopMethod, "Delphi shop-list source range exists");
string shopSource = source[shopMethod..shopNext];
Check(shopSource.Contains("if sm = nil then\n        Exit", StringComparison.Ordinal) ||
      shopSource.Contains("if sm = nil then\r\n        Exit", StringComparison.Ordinal),
    "empty-keyword path exits when an unsupported sort has no prepared statement");
int itemMethod = source.IndexOf("function TSqliteUserShopDB.DoGetSellItems(", StringComparison.Ordinal);
int countMethod = source.IndexOf("function TSqliteUserShopDB.DoGetSellItemsCount(", itemMethod, StringComparison.Ordinal);
Check(itemMethod >= 0 && countMethod > itemMethod, "Delphi sell-item source range exists");
string itemSource = source[itemMethod..countMethod];
Check(itemSource.Contains("case SortType of", StringComparison.Ordinal) &&
      itemSource.Contains("order by A.ItemPrice desc", StringComparison.Ordinal),
    "keyword path appends order only for the two declared sort values");
string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SqliteUserShopDB.candidate.cs"));
Check(port.Contains("_ => string.Empty", StringComparison.Ordinal),
    "candidate retains the unsupported keyword-sort no-order branch");
Check(port.Contains("0 => \" ORDER BY A.ItemPrice ASC\"", StringComparison.Ordinal) &&
      port.Contains("1 => \" ORDER BY A.ItemPrice DESC\"", StringComparison.Ordinal),
    "candidate maps the two supported keyword sort values to their declared order clauses");

const string connectionString = "Data Source=wave33-user-shop-sort;Mode=Memory;Cache=Shared";
using var anchor = new SqliteConnection(connectionString);
anchor.Open();
Exec(anchor, """
    CREATE TABLE UserShop(
      ShopID INTEGER PRIMARY KEY, HumanName TEXT, ShopName TEXT, IsBusiness INTEGER,
      CreateDate INTEGER DEFAULT 0, CareValue INTEGER DEFAULT 0);
    CREATE TABLE UserShopItem(
      ShopID INTEGER, ItemID INTEGER, ItemType INTEGER, CreateDate INTEGER,
      IsAllowSell INTEGER, MoneyType INTEGER, ItemPrice INTEGER, IsGetMoney INTEGER,
      BuyerName TEXT, ItemDBName TEXT, ItemName TEXT,
      PRIMARY KEY(ShopID, ItemID));
    CREATE TABLE Items(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
    INSERT INTO UserShop VALUES(1, 'Alice', 'Alice Shop', 1, 0, 0);
    INSERT INTO UserShopItem VALUES(1, 1, 0, 0, 1, 0, 10, 0, '', 'needle-one', 'one');
    INSERT INTO UserShopItem VALUES(1, 2, 0, 0, 1, 0, 100, 0, '', 'needle-two', 'two');
    """);

var errors = new List<Exception>();
var database = new SqliteUserShopDatabase(() => new SqliteConnection(connectionString),
    new ItemRepository(), new ShopOptions(errors), userShopItemType: 1);

Check(database.GetAllShop(0, sortType: -1).Count == 0 && database.GetAllShop(0, sortType: 6).Count == 0,
    "empty-keyword shop listing returns no rows for unsupported prepared sort types");
Check(database.GetAllShop(0, keyword: "Alice", sortType: 6).Count == 1,
    "keyword-built shop listing still runs without ordering for unsupported sort type");

var defaultPrepared = database.GetSellItems(isMyShop: true, startIndex: 0, sortType: 2);
Check(defaultPrepared.Count == 2 && defaultPrepared[0].ItemId == 2,
    "empty-keyword prepared query maps any nonzero sort to descending price");

var dynamicAscending = database.GetSellItems(isMyShop: true, startIndex: 0, keyword: "needle", sortType: 0);
Check(dynamicAscending.Count == 2 && dynamicAscending.Select(item => item.ItemId).SequenceEqual([1, 2]),
    "keyword-built sort type zero orders item prices ascending");
var dynamicDescending = database.GetSellItems(isMyShop: true, startIndex: 0, keyword: "needle", sortType: 1);
Check(dynamicDescending.Count == 2 && dynamicDescending.Select(item => item.ItemId).SequenceEqual([2, 1]),
    "keyword-built sort type one orders item prices descending");
var invalidDynamic = database.GetSellItems(isMyShop: true, startIndex: 0, keyword: "needle", sortType: 2);
Check(invalidDynamic.Count == 2 && invalidDynamic.Select(item => item.ItemId).ToHashSet().SetEquals([1, 2]),
    "keyword-built unsupported sort still returns the full matching page");
Check(errors.Count == 0, "test paths produced no database errors");

Console.WriteLine("SqliteUserShop sort-type Delphi parity checks passed.");

static void Exec(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    command.ExecuteNonQuery();
}

sealed class ItemRepository : IShopItemRepository
{
    public void Save(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId,
        ReadOnlyMemory<byte> itemPayload) { }
    public void Delete(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId) { }
    public SqliteUserShopItem Attach(DbConnection connection, SqliteUserShopItem metadata) => metadata;
}

sealed class ShopOptions(List<Exception> errors) : ISqliteUserShopOptions
{
    public bool OfflineCloseShops => false;
    public bool TimedListingEnabled => false;
    public int TimedListingMinutes => 10;
    public int MaxStorageItems => 10;
    public bool CanStoreExpiredItem(SqliteUserShopItem item) => true;
    public void OnExpiredItemMoved(SqliteUserShopItem item) { }
    public void LogDatabaseError(Exception exception) => errors.Add(exception);
}
