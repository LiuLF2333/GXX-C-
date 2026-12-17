using System.Data.Common;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

const string connectionString = "Data Source=usershop-check;Mode=Memory;Cache=Shared";
using var anchor = new SqliteConnection(connectionString);
anchor.Open();
CreateSchema(anchor);

var repository = new ItemRepository();
var options = new ShopOptions { OfflineCloseShops = true };
var database = new SqliteUserShopDatabase(() => new SqliteConnection(connectionString), repository, options, userShopItemType: 1);

Check(database.AddShop("Alice shop", "Alice"), "shop insertion succeeds");
Check(!database.AddShop("Another shop", "Alice"), "duplicate owner is rejected");
Check(!database.AddShop("Alice shop", "Bob"), "duplicate shop name is rejected");
Check(database.AddShop("Bob shop", "Bob"), "second shop insertion succeeds");
Check(database.HumanNameExists("Alice") && database.ShopNameExists("Bob shop"), "name existence queries find inserted shops");

var aliceShop = database.GetUserShopInfo("Alice");
Check(aliceShop is { ShopId: 1, IsBusiness: true }, "shop info maps the inserted header");
database.Initialize();
Check(database.GetUserShopInfo("Alice") is { IsBusiness: false }, "initialization closes every shop");
Check(database.GetAllShopCount() == 0, "offline-close option hides closed shops from counts");
Check(!database.UpdateHumanBusiness("Alice", true),
    "business update reports false when SQLite UPDATE finishes with SQLITE_DONE");
Check(database.GetUserShopInfo("Alice") is { IsBusiness: true },
    "business update still mutates the row despite returning false");

var firstItem = NewItem(itemType: 3, allowSell: 1, price: 40, name: "Silver Ring");
var secondItem = NewItem(itemType: 4, allowSell: 2, price: 90, name: "Golden Ring");
Check(database.AddItem(1, firstItem), "item insertion saves metadata");
Check(database.AddItem(1, secondItem), "second item insertion succeeds");
Check(repository.SavedPayloads.Count == 2 && repository.SavedPayloads[0].SequenceEqual(new byte[] { 1, 2, 3 }),
    "item payload is forwarded to the repository");

var publicSelling = database.GetSellItems(false, 0, humanName: "Alice", category: ShopItemCategory.Selling);
Check(publicSelling.Count == 1 && publicSelling[0].ItemId == 1 && publicSelling[0].Price == 40,
    "public selling list includes only public listings");
Check(database.GetSellItemsCount(false, "Alice", category: ShopItemCategory.Selling) == 2,
    "selling count preserves the legacy 1-through-2 allow-sell range");
Check(database.GetSellItemsCount(false, "Alice", keyword: "Ring", category: ShopItemCategory.Selling) == 1,
    "public keyword selling count includes only public listings");
Check(database.GetSellItemsCount(true, "Alice", keyword: "Ring", category: ShopItemCategory.Selling) == 2,
    "owner keyword selling count includes reserved listings");
var ownerSelling = database.GetSellItems(true, 0, humanName: "Alice", category: ShopItemCategory.Selling);
Check(ownerSelling.Count == 2, "owner listing includes reserved allow-sell entries");
Check(database.GetAllShop(0).Single().SellingItemCount == 1, "shop summary counts active listings");
var exactItem = database.GetHumanItemWithMakeIndex(true, "Alice", ShopItemCategory.Selling, makeIndex: 101);
Check(exactItem is { ItemId: 1, MakeIndex: 101, ItemIndex: 1, Durability: 900 },
    "make-index lookup joins and maps the item detail row");
Check(!database.UpdateHumanBusiness("Alice", false),
    "closing business update reports the source SQLITE_ROW comparison result");
Check(database.GetUserShopInfo("Alice") is { IsBusiness: false },
    "shop closes before owner item lookup");
Check(database.GetHumanItemWithMakeIndex(true, "Alice", ShopItemCategory.Selling, makeIndex: 101) is not null,
    "owner make-index lookup sees own listing in closed shop");
Check(database.GetHumanItemWithMakeIndex(false, "Alice", ShopItemCategory.Selling, makeIndex: 101) is null,
    "public make-index lookup hides listing in closed shop");
Check(!database.UpdateHumanBusiness("Alice", true),
    "reopening business update reports false after completing the mutation");
Check(database.GetUserShopInfo("Alice") is { IsBusiness: true },
    "shop reopens after owner item lookup");

Check(database.BuyItem(1, 1, "Buyer"), "unowned listing can be bought");
Check(database.UpdateItem(1, 1, 3, 1, 0, 50), "zero-row item updates keep the legacy successful-step result");
Check(ScalarInt(anchor, "SELECT ItemPrice FROM UserShopItem WHERE ShopID=1 AND ItemID=1") == 40,
    "the bought item remains unchanged by an owner update");
var totals = database.GetSoldAndUncollectedTotals();
Check(totals.Count == 1 && totals[0] is { HumanName: "Alice", MoneyType: 0, SumPrice: 40 },
    "sold and uncollected value is grouped by owner and currency");
Check(database.GetMoneyItem(1, 1), "seller can collect proceeds");
Check(database.GetSoldAndUncollectedTotals().Count == 0, "collected proceeds leave the uncollected totals");
Check(database.RenameHuman("Buyer", "RenamedBuyer"), "human rename transaction succeeds");
Check(ScalarText(anchor, "SELECT BuyerName FROM UserShopItem WHERE ShopID=1 AND ItemID=1") == "RenamedBuyer",
    "human rename updates buyer names transactionally");

Check(database.DeleteItem(1, 2), "item delete transaction succeeds");
Check(repository.DeletedItems.SequenceEqual(new[] { (1, 1, 2) }), "item repository receives the deleted item key");
Check(ScalarInt(anchor, "SELECT COUNT(*) FROM Items WHERE ParentID=1 AND ItemIndex=2") == 0,
    "item detail row is deleted in the same transaction");
Check(database.AddItem(2, NewItem(itemType: 3, allowSell: 1, price: 10, name: "Bob item")), "second shop item insertion succeeds");
Check(database.DeleteShop(2), "shop delete transaction succeeds");
Check(ScalarInt(anchor, "SELECT COUNT(*) FROM UserShop WHERE ShopID=2") == 0,
    "shop header is deleted");
Check(ScalarInt(anchor, "SELECT COUNT(*) FROM Items WHERE ParentID=2 AND ItemType=1") == 0,
    "shop delete clears matching item details");

Console.WriteLine("SqliteUserShopDB direct SQLite checks passed.");

static SqliteUserShopItem NewItem(byte itemType, byte allowSell, int price, string name) => new()
{
    ItemType = itemType,
    AllowSell = allowSell,
    MoneyType = 0,
    Price = price,
    CreateDate = DateTime.UtcNow,
    ItemName = name,
    ItemDbName = name.Replace(" ", string.Empty, StringComparison.Ordinal),
    ItemPayload = new byte[] { 1, 2, 3 }
};

static void CreateSchema(SqliteConnection connection)
{
    using var command = connection.CreateCommand();
    command.CommandText = """
        CREATE TABLE UserShop(
            ShopID INTEGER PRIMARY KEY AUTOINCREMENT,
            HumanName TEXT COLLATE NOCASE UNIQUE,
            ShopName TEXT COLLATE NOCASE,
            IsBusiness INTEGER,
            CreateDate INTEGER DEFAULT 0,
            CareValue INTEGER DEFAULT 0);
        CREATE TABLE UserShopItem(
            ShopID INTEGER NOT NULL,
            ItemID INTEGER NOT NULL,
            ItemType INTEGER,
            CreateDate INTEGER,
            IsAllowSell INTEGER,
            MoneyType INTEGER,
            ItemPrice INTEGER,
            IsGetMoney INTEGER,
            BuyerName TEXT,
            ItemDBName TEXT,
            ItemName TEXT,
            PRIMARY KEY (ShopID, ItemID));
        CREATE TABLE Items(
            ParentID INTEGER NOT NULL,
            ItemType INTEGER NOT NULL,
            ItemIndex INTEGER NOT NULL,
            MakeIndex INTEGER,
            DBIndex INTEGER,
            IsBind INTEGER,
            BindOption INTEGER,
            Dura INTEGER,
            PRIMARY KEY (ParentID, ItemType, ItemIndex));
        CREATE TABLE ItemElementAdd(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemAddDataByte(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemAddDataInt(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemAddDataText(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemFlute(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemProgress(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemProperty(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        CREATE TABLE ItemValueAdd(ParentID INTEGER, ItemType INTEGER, ItemIndex INTEGER);
        """;
    command.ExecuteNonQuery();
}

static int ScalarInt(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
}

static string? ScalarText(SqliteConnection connection, string sql)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToString(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
}

static void Check(bool condition, string behavior)
{
    if (!condition) throw new InvalidOperationException($"Check failed: {behavior}");
}

sealed class ItemRepository : IShopItemRepository
{
    public List<byte[]> SavedPayloads { get; } = new();
    public List<(int ShopId, int ItemType, int ItemId)> DeletedItems { get; } = new();

    public void Save(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId,
        ReadOnlyMemory<byte> itemPayload)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO Items(ParentID, ItemType, ItemIndex, MakeIndex, DBIndex, IsBind, BindOption, Dura) VALUES(@shop, @type, @id, @make, 17, 0, 0, 900)";
        Add(command, "@shop", shopId);
        Add(command, "@type", itemType);
        Add(command, "@id", itemId);
        Add(command, "@make", itemId + 100);
        command.ExecuteNonQuery();
        SavedPayloads.Add(itemPayload.ToArray());
    }

    public void Delete(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId)
    {
        DeletedItems.Add((shopId, itemType, itemId));
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM Items WHERE ParentID=@shop AND ItemType=@type AND ItemIndex=@id";
        Add(command, "@shop", shopId);
        Add(command, "@type", itemType);
        Add(command, "@id", itemId);
        command.ExecuteNonQuery();
    }

    public SqliteUserShopItem Attach(DbConnection connection, SqliteUserShopItem metadata)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MakeIndex, ItemIndex, IsBind, BindOption, Dura FROM Items WHERE ParentID=@shop AND ItemType=1 AND ItemIndex=@id";
        Add(command, "@shop", metadata.ShopId);
        Add(command, "@id", metadata.ItemId);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return metadata;
        return new SqliteUserShopItem
        {
            ShopId = metadata.ShopId,
            ItemId = metadata.ItemId,
            MoneyType = metadata.MoneyType,
            ItemType = metadata.ItemType,
            AllowSell = metadata.AllowSell,
            Price = metadata.Price,
            CreateDate = metadata.CreateDate,
            MoneyCollected = metadata.MoneyCollected,
            BuyerName = metadata.BuyerName,
            ShopName = metadata.ShopName,
            HumanName = metadata.HumanName,
            MakeIndex = reader.GetInt32(0),
            ItemIndex = checked((ushort)reader.GetInt32(1)),
            IsBound = reader.GetInt32(2) != 0,
            BindOption = checked((byte)reader.GetInt32(3)),
            Durability = checked((ushort)reader.GetInt32(4))
        };
    }

    private static void Add(DbCommand command, string name, object value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}

sealed class ShopOptions : ISqliteUserShopOptions
{
    public bool OfflineCloseShops { get; init; }
    public bool TimedListingEnabled => false;
    public int TimedListingMinutes => 60;
    public int MaxStorageItems => 10;
    public void OnExpiredItemMoved(SqliteUserShopItem item) { }
    public bool CanStoreExpiredItem(SqliteUserShopItem item) => true;
    public void LogDatabaseError(Exception exception) => throw new InvalidOperationException("Unexpected database error", exception);
}
