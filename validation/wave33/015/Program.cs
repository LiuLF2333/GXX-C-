using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;
using System.Data.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MySqlUserShopDB.pas"));
string statementSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MySqlDataBase.pas"));
int stepStart = statementSource.IndexOf("function TMySqlStatement.Step: Boolean;", StringComparison.Ordinal);
int stepEnd = statementSource.IndexOf("function TMySqlStatement.GetAffectedRows", stepStart, StringComparison.Ordinal);
string stepSource = stepStart >= 0 && stepEnd > stepStart ? statementSource[stepStart..stepEnd] : "";
Check(stepSource.Contains("Result := True;", StringComparison.Ordinal) &&
      statementSource.Contains("function TMySqlStatement.GetAffectedRows: Integer;", StringComparison.Ordinal),
    "source separates successful execution from affected-row count");
Check(source.Contains("case SortType of", StringComparison.Ordinal) &&
      source.Contains("IntToStr(StartIndex)", StringComparison.Ordinal),
    "source uses bounded no-keyword sort dispatch and passes the signed page offset to MySQL");

var host = new TestHost();
var store = new MemoryShopStore();
using var database = new MySqlUserShopDB(store.Open, host, userShopItemType: 71);
database.Initialize(closeAllShops: false);
Check(database.UpdateItem(99, 101, 2, 1, 3, 500),
    "successful UPDATE with zero matched rows still returns Step success");
Check(database.BuyItem(99, 101, "buyer") && database.GetMoneyItem(99, 101),
    "successful conditional updates report statement execution even when no rows match");
Check(database.AddShop("new-shop", "new-owner"), "successful INSERT reports Step success");
Check(!database.AddShop("new-shop", "another-owner"), "existing shop name remains rejected before INSERT");

var item = new UserShopItemRecord { ItemType = 2, AllowSell = 1, MoneyType = 1, Price = 50 };
host.ThrowOnSaveItem = true;
Check(!database.AddItem(1, item, "test-item") && store.CountShopItems() == 0,
    "item metadata rolls back when host payload persistence fails");
host.ThrowOnSaveItem = false;
Check(database.AddItem(1, item, "test-item") && store.CountShopItems() == 1,
    "metadata and host payload callback share a successful transaction");

IReadOnlyList<UserShopRecord> unknownSort = database.GetAllShops(0, sortType: 99);
Check(unknownSort.Count == 0, "no-keyword unrecognized sort value follows Delphi's nil-statement early exit");
IReadOnlyList<UserShopRecord> dynamicUnknownSort = database.GetAllShops(0, keyword: "shop", sortType: 99);
Check(dynamicUnknownSort.Count == 2, "keyword path accepts an unrecognized sort without an ORDER BY");
IReadOnlyList<UserShopRecord> sqliteNegativeOffset = database.GetAllShops(-4, sortType: 1);
Check(sqliteNegativeOffset.Count == 2,
    "the local SQLite provider treats negative OFFSET as zero; the candidate preserves the signed SQL for the configured MySQL provider");

store.DropShopTable = true;
int errorsBeforeRead = host.Errors.Count;
Check(database.GetAllShopCount() == 0 && host.Errors.Count == errorsBeforeRead + 1,
    "read failure is reported and count returns Delphi's initialized zero");

Console.WriteLine("MySqlUserShopDB Step-result, sorting, and read-failure checks passed.");

sealed class MemoryShopStore
{
    private readonly SqliteConnection _anchor = new("Data Source=shopcheck;Mode=Memory;Cache=Shared");

    public bool DropShopTable { get; set; }

    public int CountShopItems()
    {
        using var command = _anchor.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM UserShopItem";
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public MemoryShopStore()
    {
        _anchor.Open();
        using var command = _anchor.CreateCommand();
        command.CommandText = """
            CREATE TABLE UserShop(ShopID INTEGER PRIMARY KEY AUTOINCREMENT, HumanName TEXT, ShopName TEXT, IsBusiness INTEGER, CreateDate TEXT DEFAULT CURRENT_TIMESTAMP, CareValue INTEGER DEFAULT 0);
            CREATE TABLE UserShopItem(ShopID INTEGER, ItemID INTEGER, ItemType INTEGER, IsAllowSell INTEGER, MoneyType INTEGER, ItemPrice INTEGER, CreateDate TEXT, IsGetMoney INTEGER, BuyerName TEXT, ItemDBName TEXT, ItemName TEXT);
            INSERT INTO UserShop(HumanName,ShopName,IsBusiness) VALUES('owner','shop',1);
            """;
        command.ExecuteNonQuery();
    }

    public DbConnection Open()
    {
        if (DropShopTable)
        {
            using var command = _anchor.CreateCommand();
            command.CommandText = "DROP TABLE IF EXISTS UserShop";
            command.ExecuteNonQuery();
            DropShopTable = false;
        }
        return new SqliteConnection("Data Source=shopcheck;Mode=Memory;Cache=Shared");
    }
}

sealed class TestHost : IUserShopDbHost
{
    public List<string> Errors { get; } = [];
    public bool ThrowOnSaveItem { get; set; }
    public bool OfflineCloseMyShop => false;
    public bool SellItemExpiryEnabled => false;
    public int SellItemExpiryMinutes => 0;
    public int MaxStorageItemCount => 100;
    public bool IsNoStorageBindOption(byte bindOption) => false;
    public bool IsItemStorageForbidden(ushort itemIndex) => false;
    public bool IsValidStandardItem(ushort itemIndex) => true;
    public bool NeedsIdentification(ushort itemIndex) => false;
    public string? GetCustomItemName(object? userItem) => null;
    public string GetStandardItemName(ushort itemIndex) => string.Empty;
    public object? LoadItemFromDb(DbConnection connection, DbTransaction? transaction, int shopId, int itemType, int itemId) => null;
    public void SaveItemToDb(DbConnection connection, DbTransaction transaction, object? userItem, int shopId, int itemType, int itemId)
    {
        if (ThrowOnSaveItem) throw new InvalidOperationException("simulated payload-store failure");
    }
    public (bool IsBind, byte BindOption)? GetItemBind(DbConnection connection, int shopId, int itemType, int itemId) => null;
    public void LogExpiredItemMoved(string itemName, int makeIndex, string masterName) { }
    public string ProcessItemName(string name) => name;
    public void ReportDatabaseError(string message) => Errors.Add(message);
}
