using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static async Task<int> Execute(SqliteConnection connection, AuctionSqlQuery query)
{
    await using var command = connection.CreateCommand();
    command.CommandText = query.CommandText;
    foreach (var item in query.Parameters)
        command.Parameters.AddWithValue(item.Name, item.Value);
    return await command.ExecuteNonQueryAsync();
}

static async Task<long> Scalar(SqliteConnection connection, AuctionSqlQuery query)
{
    await using var command = connection.CreateCommand();
    command.CommandText = query.CommandText;
    foreach (var item in query.Parameters)
        command.Parameters.AddWithValue(item.Name, item.Value);
    return Convert.ToInt64(await command.ExecuteScalarAsync());
}

await using var db = new SqliteConnection("Data Source=:memory:");
await db.OpenAsync();
await using (var schema = db.CreateCommand())
{
    schema.CommandText = """
        CREATE TABLE AuctionData(
          AuctionID INTEGER PRIMARY KEY, HumanName TEXT, AddDateTime INTEGER, AuctionTime INTEGER,
          StartingPrice INTEGER, SellingPrice INTEGER, CurrencyType INTEGER, LastBidPrice INTEGER,
          LastBidder TEXT, TradingStatus INTEGER, IsItemGive INTEGER, ItemGroup INTEGER, ItemColor INTEGER,
          ItemDBName TEXT, ItemName TEXT, LastBidTime INTEGER);
        CREATE TABLE AuctionAttention(
          HumanName TEXT NOT NULL, AuctionID INTEGER NOT NULL,
          Time INTEGER DEFAULT (strftime('%s', 'now')),
          PRIMARY KEY (HumanName, AuctionID));
        """;
    await schema.ExecuteNonQueryAsync();
}

long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
await using (var insert = db.CreateCommand())
{
    insert.CommandText = """
        INSERT INTO AuctionData
          (AuctionID, HumanName, AddDateTime, AuctionTime, StartingPrice, SellingPrice, CurrencyType,
           LastBidPrice, LastBidder, TradingStatus, IsItemGive, ItemGroup, ItemColor, ItemDBName, ItemName)
        VALUES (@id, @seller, @date, @hours, 100, 500, 0, @bid, @bidder, @status, @given, 1, 0, 'sword', '');
        """;
    foreach (var row in new[]
    {
        (Id: 1, Seller: "seller", Date: now - 60, Hours: 2, Bid: 0, Bidder: "", Status: 0, Given: 0),
        (Id: 2, Seller: "seller", Date: now - 7200, Hours: 1, Bid: 0, Bidder: "", Status: 0, Given: 0),
        (Id: 3, Seller: "seller", Date: now - 60, Hours: 2, Bid: 0, Bidder: "", Status: 1, Given: 0),
        (Id: 4, Seller: "other", Date: now - 60, Hours: 2, Bid: 450, Bidder: "buyer", Status: 2, Given: 0),
        (Id: 5, Seller: "seller", Date: now - 60, Hours: 2, Bid: 120, Bidder: "buyer", Status: 0, Given: 0)
    })
    {
        insert.Parameters.Clear();
        insert.Parameters.AddWithValue("@id", row.Id);
        insert.Parameters.AddWithValue("@seller", row.Seller);
        insert.Parameters.AddWithValue("@date", row.Date);
        insert.Parameters.AddWithValue("@hours", row.Hours);
        insert.Parameters.AddWithValue("@bid", row.Bid);
        insert.Parameters.AddWithValue("@bidder", row.Bidder);
        insert.Parameters.AddWithValue("@status", row.Status);
        insert.Parameters.AddWithValue("@given", row.Given);
        await insert.ExecuteNonQueryAsync();
    }
}

Check(await Scalar(db, SqliteAuctionDB.BuildAuctioningCountQuery("seller")) == 2,
    "active auction count excludes expired and closed rows");
Check(await Scalar(db, SqliteAuctionDB.BuildSellFailNotRetrievedCountQuery("seller")) == 2,
    "seller retrieval count includes expired unbid and canceled items");
Check(await Scalar(db, SqliteAuctionDB.BuildWonNotRetrievedCountQuery("buyer")) == 1,
    "buyer retrieval count is limited to completed, undelivered wins");
Check(await Execute(db, SqliteAuctionDB.BuildMarkRetrievedQuery(4)) == 1,
    "item retrieval marker update succeeds");
Check(await Scalar(db, SqliteAuctionDB.BuildWonNotRetrievedCountQuery("buyer")) == 0,
    "retrieved wins no longer count as pending");
Check(await Scalar(db, SqliteAuctionDB.BuildMyListingsCountQuery("seller")) == 4,
    "my listing count includes the seller's records across states");

Check(await Execute(db, SqliteAuctionDB.BuildAddAttentionQuery("buyer", 1)) == 1,
    "new attention row is inserted");
Check(await Execute(db, SqliteAuctionDB.BuildAddAttentionQuery("buyer", 1)) == 0,
    "duplicate attention insertion is idempotent");
Check(await Scalar(db, SqliteAuctionDB.BuildAttentionExistsQuery("buyer", 1)) == 1,
    "attention lookup finds the inserted row");
Check(await Execute(db, SqliteAuctionDB.BuildDeleteAttentionQuery("buyer", 1)) == 1,
    "attention removal deletes the matching row");

int normalBidRows = await Execute(db, SqliteAuctionDB.BuildBidQuery("bidder'quoted", 250, 1, buyNow: false));
Check(normalBidRows >= 1,
    $"parameterized bid and attention write succeeds for a quoted player name (affected rows={normalBidRows})");
Check(await Scalar(db, new AuctionSqlQuery(
        "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = @human AND AuctionID = @auctionId;",
        new[] { new AuctionSqlParameter("@human", "bidder'quoted"), new AuctionSqlParameter("@auctionId", 1) })) == 1,
    "normal bid records attention for the bidder before updating the listing");
await using (var verifyBid = db.CreateCommand())
{
    verifyBid.CommandText = "SELECT LastBidder, LastBidPrice, TradingStatus FROM AuctionData WHERE AuctionID = 1;";
    await using var reader = await verifyBid.ExecuteReaderAsync();
    Check(await reader.ReadAsync() && reader.GetString(0) == "bidder'quoted" && reader.GetInt32(1) == 250 && reader.GetInt32(2) == 0,
        "normal bid updates bidder and amount without closing the listing");
}
int buyNowRows = await Execute(db, SqliteAuctionDB.BuildBidQuery("buyer", 500, 1, buyNow: true));
Check(buyNowRows >= 1,
    $"buy-now and attention write succeeds (affected rows={buyNowRows})");
Check(await Scalar(db, new AuctionSqlQuery(
        "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = @human AND AuctionID = @auctionId;",
        new[] { new AuctionSqlParameter("@human", "buyer"), new AuctionSqlParameter("@auctionId", 1) })) == 1,
    "buy-now records attention for the buyer before closing the listing");
await using (var verifyBuy = db.CreateCommand())
{
    verifyBuy.CommandText = "SELECT LastBidder, LastBidPrice, TradingStatus FROM AuctionData WHERE AuctionID = 1;";
    await using var reader = await verifyBuy.ExecuteReaderAsync();
    Check(await reader.ReadAsync() && reader.GetString(0) == "buyer" && reader.GetInt32(1) == 500 && reader.GetInt32(2) == 2,
        "buy-now sets the buyer, buyout price, and completed status");
}
Check(await Scalar(db, SqliteAuctionDB.BuildMyListingsCountQuery("seller")) == 4,
    "bid transitions preserve listing counts");
Check(await Execute(db, SqliteAuctionDB.BuildCancelAuctionQuery("wrong-owner", 5)) == 0,
    "cancel is owner-scoped");
Check(await Execute(db, SqliteAuctionDB.BuildCancelAuctionQuery("seller", 5)) == 1,
    "owner can mark their auction canceled");
Check(await Execute(db, new AuctionSqlQuery(SqliteAuctionDB.ExpireUnbidItemsSql, Array.Empty<AuctionSqlParameter>())) == 1,
    "expiry sweep closes only the expired unbid active row");
Check(await Scalar(db, SqliteAuctionDB.BuildWonNotRetrievedCountQuery("buyer")) == 1,
    "a separate newly completed purchase remains pending retrieval");

Console.WriteLine("SQLite auction query and update semantics passed against an in-memory database.");
