using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task Exec(SqliteConnection db, string sql)
{
    await using var command = db.CreateCommand();
    command.CommandText = sql;
    await command.ExecuteNonQueryAsync();
}

static void CheckGroup(AuctionItemDescriptor item, AuctionItemGroup expected) =>
    Check(AuctionItemClassifier.Classify(item) == expected,
        $"category for mode={item.StdMode}, shape={item.Shape}, overlap={item.Overlap}: expected {expected}");

CheckGroup(new(5, 0, 0), AuctionItemGroup.Weapon);
CheckGroup(new(10, 0, 0), AuctionItemGroup.Dress);
CheckGroup(new(19, 0, 0), AuctionItemGroup.Necklace);
CheckGroup(new(19, 0, 4), AuctionItemGroup.Special);
CheckGroup(new(15, 0, 2), AuctionItemGroup.Special);
CheckGroup(new(78, 0, 2), AuctionItemGroup.Helmet);
CheckGroup(new(26, 0, 0), AuctionItemGroup.ArmRing);
CheckGroup(new(23, 0, 6), AuctionItemGroup.Special);
CheckGroup(new(54, 0, 0), AuctionItemGroup.Belt);
CheckGroup(new(62, 0, 0), AuctionItemGroup.Boots);
CheckGroup(new(88, 0, 0), AuctionItemGroup.Fashion);
CheckGroup(new(3, 12, 0), AuctionItemGroup.Drug);
CheckGroup(new(3, 11, 0), AuctionItemGroup.Other);
CheckGroup(new(4, 0, 0), AuctionItemGroup.Special);

var options = new AuctionSearchOptions
{
    ItemName = "blade%' OR 1=1 --",
    ItemGroup = AuctionItemGroup.Weapon,
    HumanName = "玩家",
    Page = 2,
    ExcludedAuctionId = 12,
    ItemColorMask = 0b001001,
    ConfiguredColors = new[] { 3, 4, 5, 6, 7, 8 },
    SortField = 2,
    SortAscending = false,
    MoneyType = 2,
    MinPrice = 100,
    MaxPrice = 999,
    PageSize = 7
};
var built = SqliteAuctionDB.BuildActiveListingsQuery(options);
Check(built.CommandText.Contains("A.AuctionID <> @excludedAuctionId", StringComparison.Ordinal), "excluded id filter");
Check(built.CommandText.Contains("A.ItemColor IN (@color0, @color3)", StringComparison.Ordinal), "color bit mapping");
Check(built.CommandText.Contains("ORDER BY A.SellingPrice DESC", StringComparison.Ordinal), "sort order");
Check(built.CommandText.Contains("LIMIT @limit OFFSET @offset", StringComparison.Ordinal), "paging SQL");
Check(built.Parameters.Single(p => p.Name == "@offset").Value.Equals(7), "page offset");
Check(built.Parameters.Single(p => p.Name == "@currencyType").Value.Equals(1), "UI currency type maps to zero-based value");
Check(built.Parameters.Single(p => p.Name == "@itemName").Value.Equals("%blade%' OR 1=1 --%"), "keyword is parameterized");
Check(!built.CommandText.Contains("blade%' OR 1=1", StringComparison.Ordinal), "keyword not interpolated into SQL");
var reversedPriceRange = SqliteAuctionDB.BuildActiveListingsQuery(new AuctionSearchOptions
{
    MinPrice = 900,
    MaxPrice = 200
});
Check(reversedPriceRange.Parameters.Single(p => p.Name == "@minPrice").Value.Equals(200u) &&
      reversedPriceRange.Parameters.Single(p => p.Name == "@maxPrice").Value.Equals(900u),
    "reversed nonzero price bounds are swapped by Delphi TAuctionDB before SQLite query construction");
var reversedPriceCount = SqliteAuctionDB.BuildActiveCountQuery(new AuctionSearchOptions
{
    MinPrice = 900,
    MaxPrice = 200
});
Check(reversedPriceCount.Parameters.Single(p => p.Name == "@minPrice").Value.Equals(200u) &&
      reversedPriceCount.Parameters.Single(p => p.Name == "@maxPrice").Value.Equals(900u),
    "active page count uses the same normalized price bounds");
var mine = SqliteAuctionDB.BuildMyListingsQuery("玩家", 3);
Check(mine.CommandText.Contains("ORDER BY AuctionID DESC LIMIT @limit OFFSET @offset", StringComparison.Ordinal), "my listings ordering");
Check(mine.Parameters.Single(p => p.Name == "@offset").Value.Equals(14), "my listing offset");
Check(SqliteAuctionDB.BuildMyAttentionQuery("玩家", 2).CommandText.Contains("ORDER BY Time DESC", StringComparison.Ordinal),
    "attention order");
Check(SqliteAuctionDB.BuildBidQuery("买家", 500, 42, buyNow: true).CommandText.Contains("TradingStatus = 2", StringComparison.Ordinal),
    "buy-now terminal status");
Check(!SqliteAuctionDB.BuildBidQuery("买家", 500, 42, buyNow: false).CommandText.Contains("TradingStatus = 2", StringComparison.Ordinal),
    "normal bid keeps active status");
Check(SqliteAuctionDB.BuildAddAttentionQuery("玩家", 1).CommandText.Contains("NOT EXISTS", StringComparison.Ordinal),
    "attention duplicate check");
Check(SqliteAuctionDB.BuildSellFailNotRetrievedCountQuery("玩家").CommandText.Contains("IsItemGive = 0", StringComparison.Ordinal),
    "seller retrieval count");
Check(SqliteAuctionDB.BuildWonNotRetrievedCountQuery("玩家").CommandText.Contains("TradingStatus, 0) = 2", StringComparison.Ordinal),
    "buyer retrieval count");
Check(SqliteAuctionDB.ExpireUnbidItemsSql.Contains("TradingStatus = 1", StringComparison.Ordinal), "expiry status");
Check(SqliteAuctionDB.SellerProceeds(101, 50) == 51, "Delphi banker rounding on tax 50.5");
Check(SqliteAuctionDB.SellerProceeds(99, 50) == 49, "tax rounding below midpoint");
Check(SqliteAuctionDB.AddCurrencyWithCap(uint.MaxValue - 2, 30) == uint.MaxValue, "unsigned currency cap");
Check(SqliteAuctionDB.AddCurrencyWithCap(10, -30) == uint.MaxValue - 19, "unchecked Delphi LongWord underflow");

await using var connection = new SqliteConnection("Data Source=:memory:");
await connection.OpenAsync();
await Exec(connection, """
CREATE TABLE AuctionData(
  AuctionID INTEGER PRIMARY KEY, HumanName TEXT, AddDateTime INTEGER, AuctionTime INTEGER,
  StartingPrice INTEGER, SellingPrice INTEGER, CurrencyType INTEGER, LastBidPrice INTEGER,
  LastBidder TEXT, TradingStatus INTEGER, IsItemGive INTEGER, ItemGroup INTEGER, ItemColor INTEGER,
  ItemDBName TEXT, ItemName TEXT);
CREATE TABLE AuctionAttention(HumanName TEXT, AuctionID INTEGER, Time INTEGER);
""");
long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
await using (var insert = connection.CreateCommand())
{
    insert.CommandText = "INSERT INTO AuctionData VALUES (@id,@human,@date,@hours,@start,@sell,@currency,@bid,@bidder,@status,@give,@group,@color,@dbName,@name);";
    foreach (var item in new[]
    {
        (Id: 1, Price: 200, Name: "Blade A", Color: 3, Status: 0, Hours: 8),
        (Id: 2, Price: 450, Name: "Blade B", Color: 6, Status: 0, Hours: 8),
        (Id: 3, Price: 150, Name: "Blade C", Color: 3, Status: 0, Hours: 8),
        (Id: 4, Price: 999, Name: "Blade D", Color: 3, Status: 1, Hours: 8),
        (Id: 5, Price: 500, Name: "Blade E", Color: 3, Status: 0, Hours: 0),
        (Id: 6, Price: 700, Name: "Sword F", Color: 3, Status: 0, Hours: 8),
        (Id: 7, Price: 320, Name: "Blade G", Color: 3, Status: 0, Hours: 8),
        (Id: 8, Price: 280, Name: "Blade H", Color: 3, Status: 0, Hours: 8)
    })
    {
        insert.Parameters.Clear();
        insert.Parameters.AddWithValue("@id", item.Id);
        insert.Parameters.AddWithValue("@human", "seller");
        insert.Parameters.AddWithValue("@date", item.Hours == 0 ? now - 7200 : now - 30);
        insert.Parameters.AddWithValue("@hours", item.Hours);
        insert.Parameters.AddWithValue("@start", 100);
        insert.Parameters.AddWithValue("@sell", item.Price);
        insert.Parameters.AddWithValue("@currency", 1);
        insert.Parameters.AddWithValue("@bid", item.Price - 10);
        insert.Parameters.AddWithValue("@bidder", item.Id == 1 ? "bidder" : "");
        insert.Parameters.AddWithValue("@status", item.Status);
        insert.Parameters.AddWithValue("@give", 0);
        insert.Parameters.AddWithValue("@group", (int)AuctionItemGroup.Weapon);
        insert.Parameters.AddWithValue("@color", item.Color);
        insert.Parameters.AddWithValue("@dbName", item.Name);
        insert.Parameters.AddWithValue("@name", "");
        await insert.ExecuteNonQueryAsync();
    }
}
await Exec(connection, "INSERT INTO AuctionAttention VALUES ('buyer', 1, 1);");

var active = await SqliteAuctionDB.QueryActiveListingsAsync(connection, new AuctionSearchOptions
{
    Page = 1,
    HumanName = "buyer",
    ItemGroup = AuctionItemGroup.Weapon,
    ItemName = "Blade",
    ItemColorMask = 1,
    ConfiguredColors = new[] { 3, 4, 5, 6, 7, 8 },
    PageSize = 3,
    SortField = 2,
    SortAscending = false
});
Check(active.Count == 3, "active listing excludes expired, closed, wrong color, wrong keyword");
Check(active.Select(x => x.AuctionId).SequenceEqual(new[] { 7, 8, 1 }), "active list sorted and filtered");
Check(active.Single(x => x.AuctionId == 1).IsAttention, "attention subquery uses requesting character");
Check(active.Single(x => x.AuctionId == 1).LastBidder == "bidder" && active.Single(x => x.AuctionId == 1).LastBidPrice == 190,
    "auction data columns map");

int pages = await SqliteAuctionDB.GetActivePageCountAsync(connection, new AuctionSearchOptions
{
    ItemGroup = AuctionItemGroup.Weapon,
    PageSize = 2
});
Check(pages == 3, "active page count uses same active-status/expiry conditions");
int reversedRangePages = await SqliteAuctionDB.GetActivePageCountAsync(connection, new AuctionSearchOptions
{
    MinPrice = 400,
    MaxPrice = 200,
    PageSize = 7
});
Check(reversedRangePages == 1, "reversed bounds return the two listings between normalized 200 and 400 price limits");

Console.WriteLine("SqliteAuctionDB compatibility checks passed.");
