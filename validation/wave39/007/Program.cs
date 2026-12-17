using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static int FindEvent(IReadOnlyList<string> events, string fragment, int start = 0)
{
    for (int i = start; i < events.Count; i++)
    {
        if (events[i].Contains(fragment, StringComparison.Ordinal)) return i;
    }
    throw new InvalidOperationException(
        "Missing trace fragment '" + fragment + "':\n" + string.Join("\n", events));
}

static void CheckOrder(IReadOnlyList<string> events, params string[] fragments)
{
    int cursor = 0;
    foreach (string fragment in fragments)
    {
        int found = FindEvent(events, fragment, cursor);
        cursor = found + 1;
    }
}

static async Task<TException> ExpectExceptionAsync<TException>(Func<Task> action, string message)
    where TException : Exception
{
    try
    {
        await action();
    }
    catch (TException exception)
    {
        return exception;
    }
    throw new InvalidOperationException(message);
}

static Task SeedAuctionAsync(
    RecordingDbConnection db,
    int auctionId,
    string seller,
    long addDateTime,
    int auctionTime,
    int startingPrice,
    int sellingPrice,
    int currencyType,
    string bidder = "",
    int lastBidPrice = 0,
    int tradingStatus = 0,
    int isItemGive = 0,
    int itemGroup = (int)AuctionItemGroup.Weapon)
{
    return ValidatorDb.ExecAsync(
        db,
        """
        INSERT INTO AuctionData(
          AuctionID, HumanName, AddDateTime, AuctionTime, StartingPrice, SellingPrice,
          CurrencyType, LastBidder, LastBidPrice, TradingStatus, IsItemGive, ItemGroup,
          ItemColor, ItemDBName)
        VALUES(
          @id, @seller, @added, @hours, @start, @sell, @currency, @bidder, @bid,
          @status, @given, @group, 0, 'seed');
        """,
        ("@id", auctionId),
        ("@seller", seller),
        ("@added", addDateTime),
        ("@hours", auctionTime),
        ("@start", startingPrice),
        ("@sell", sellingPrice),
        ("@currency", currencyType),
        ("@bidder", bidder),
        ("@bid", lastBidPrice),
        ("@status", tradingStatus),
        ("@given", isItemGive),
        ("@group", itemGroup));
}

static Task SeedItemAsync(
    RecordingDbConnection db,
    int parentId,
    int itemType,
    int itemIndex,
    int makeIndex,
    int dbIndex,
    string name)
{
    return ValidatorDb.ExecAsync(
        db,
        """
        INSERT INTO Items(ParentID, ItemType, ItemIndex, MakeIndex, DBIndex, Name)
        VALUES(@parent, @type, @index, @make, @db, @name);
        """,
        ("@parent", parentId),
        ("@type", itemType),
        ("@index", itemIndex),
        ("@make", makeIndex),
        ("@db", dbIndex),
        ("@name", name));
}

static async Task SeedItemPayloadRowsAsync(
    RecordingDbConnection db,
    int parentId,
    int itemType,
    int itemIndex,
    int makeIndex,
    int dbIndex,
    string name)
{
    await SeedItemAsync(db, parentId, itemType, itemIndex, makeIndex, dbIndex, name);
    foreach (string table in ValidatorDb.ChildItemTables)
    {
        await ValidatorDb.ExecAsync(
            db,
            "INSERT INTO " + table + "(ParentID, ItemType, ItemIndex, ValueIndex, Value) " +
            "VALUES(@parent, @type, @index, 1, @value);",
            ("@parent", parentId),
            ("@type", itemType),
            ("@index", itemIndex),
            ("@value", makeIndex));
    }
}

static async Task<long> CountAsync(
    RecordingDbConnection db,
    string sql,
    params (string Name, object? Value)[] parameters)
{
    object? value = await ValidatorDb.ScalarAsync(db, sql, parameters);
    return Convert.ToInt64(value, CultureInfo.InvariantCulture);
}

static async Task<int> StatusAsync(RecordingDbConnection db, int auctionId)
{
    object? value = await ValidatorDb.ScalarAsync(
        db,
        "SELECT TradingStatus FROM AuctionData WHERE AuctionID = @id;",
        ("@id", auctionId));
    return Convert.ToInt32(value, CultureInfo.InvariantCulture);
}

static async Task<string> ScalarTextAsync(
    RecordingDbConnection db,
    string sql,
    params (string Name, object? Value)[] parameters)
{
    object? value = await ValidatorDb.ScalarAsync(db, sql, parameters);
    return value is null or DBNull
        ? string.Empty
        : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
}

// 1. Add item lifecycle, ID allocation, classification, custom-name mapping, and rollback.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 9, "seed", now - 10, 1, 100, 200, 0);

    var persistence = new FakeItemPersistence();
    var processedNames = new List<string>();
    db.Trace.Clear();

    int firstId = await SqliteAuctionDB.AddAuctionItemAsync(
        db,
        new AuctionAddItemRequest(
            "seller'one",
            8,
            100,
            500,
            0,
            new AuctionItemDescriptor(5, 0, 0),
            "sword",
            3,
            7,
            UseCustomName: true,
            CustomItemName: "{Hero|250}"),
        new FakeItem(101, 7001, "Hero"),
        persistence,
        value =>
        {
            processedNames.Add(value);
            return "Hero Renamed";
        });
    string[] addTrace = db.Trace.ToArray();
    db.Trace.Clear();

    Check(firstId == 10, "AddAuctionItem must allocate Max(AuctionID) + 1 inside the transaction.");
    Check(processedNames.SequenceEqual(new[] { "{Hero|250}" }), "ProcessItemName mapper must run for custom names.");
    CheckOrder(
        addTrace,
        "TX BEGIN",
        "SQL SELECT ifnull(Max(AuctionID), 0) + 1 FROM AuctionData",
        "SQL INSERT INTO AuctionData(",
        "SQL INSERT INTO Items(",
        "SQL INSERT INTO ItemElementAdd",
        "SQL INSERT INTO ItemAddDataByte",
        "SQL INSERT INTO ItemAddDataInt",
        "SQL INSERT INTO ItemAddDataText",
        "SQL INSERT INTO ItemFlute",
        "SQL INSERT INTO ItemProgress",
        "SQL INSERT INTO ItemProperty",
        "SQL INSERT INTO ItemValueAdd",
        "TX COMMIT");

    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 10;") == 1,
        "Added auction header must exist.");
    Check(
        await CountAsync(db, "SELECT ItemGroup FROM AuctionData WHERE AuctionID = 10;") ==
            (int)AuctionItemGroup.Weapon,
        "Added auction must use the Delphi item classification.");
    Check(
        await CountAsync(db, "SELECT ItemColor FROM AuctionData WHERE AuctionID = 10;") == 7,
        "Positive UserItem color must override StandardItem color.");
    Check(
        await ScalarTextAsync(db, "SELECT ItemName FROM AuctionData WHERE AuctionID = 10;") == "Hero Renamed",
        "Custom name must be stored after ProcessItemName mapping.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = 10 AND ItemType = 5 AND ItemIndex = 0;") == 1,
        "Item mapper must persist Items with ParentID=AuctionID, ItemType=5, ItemIndex=0.");
    foreach (string table in ValidatorDb.ChildItemTables)
    {
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table +
                " WHERE ParentID = 10 AND ItemType = 5 AND ItemIndex = 0;") == 1,
            "Added item payload must persist " + table + " inside the header transaction.");
    }

    processedNames.Clear();
    int secondId = await SqliteAuctionDB.AddAuctionItemAsync(
        db,
        new AuctionAddItemRequest(
            "seller-two",
            24,
            250,
            750,
            2,
            new AuctionItemDescriptor(88, 3, 0),
            "fashion",
            10,
            UseCustomName: true,
            CustomItemName: string.Empty),
        new FakeItem(102, 7002, "Fashion"),
        persistence,
        value =>
        {
            processedNames.Add(value);
            return value;
        });
    Check(secondId == 11, "Second add must use the next AuctionID.");
    Check(processedNames.Count == 0, "Empty custom item names must skip the ProcessItemName mapper.");
    Check(
        await CountAsync(db, "SELECT ItemGroup FROM AuctionData WHERE AuctionID = 11;") ==
            (int)AuctionItemGroup.Fashion,
        "Fashion classification must be stored.");
    Check(
        await CountAsync(db, "SELECT ItemColor FROM AuctionData WHERE AuctionID = 11;") == 10,
        "Zero UserItem color must fall back to StandardItem color.");
    Check(
        await ScalarTextAsync(db, "SELECT ItemName FROM AuctionData WHERE AuctionID = 11;") == string.Empty,
        "No custom name must store an empty ItemName.");

    persistence.FailAfterItems = true;
    db.Trace.Clear();
    await ExpectExceptionAsync<InjectedFailureException>(
        () => SqliteAuctionDB.AddAuctionItemAsync(
            db,
            new AuctionAddItemRequest(
                "rollback-seller",
                1,
                100,
                200,
                0,
                new AuctionItemDescriptor(5, 0, 0),
                "rollback_blade",
                1),
            new FakeItem(103, 7003, "Rollback"),
            persistence,
            value => value),
        "A mapper failure must escape AddAuctionItemAsync.");
    string[] failedAddTrace = db.Trace.ToArray();
    db.Trace.Clear();
    Check(failedAddTrace.Contains("TX ROLLBACK", StringComparer.Ordinal), "Failed add must roll back its transaction.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 12;") == 0,
        "Failed mapper must roll back the AuctionData header.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = 12;") == 0,
        "Failed mapper must roll back its Items inserts.");
    persistence.FailAfterItems = false;
}

// 2. Attention, guarded bids, cancellation, and retrieval state/time guards.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 20, "seller", now - 10, 2, 100, 500, 0);
    await SeedAuctionAsync(db, 21, "seller", now - 3600, 1, 100, 500, 0);
    await SeedAuctionAsync(db, 22, "seller", now - 10, 2, 100, 500, 0);
    await SeedAuctionAsync(db, 23, "seller", now - 10, 2, 100, 500, 0);

    db.Trace.Clear();
    Check(await SqliteAuctionDB.AddAttentionItemAsync(db, "watcher", 20), "New attention must be inserted.");
    string[] addAttentionTrace = db.Trace.ToArray();
    db.Trace.Clear();
    CheckOrder(
        addAttentionTrace,
        "TX BEGIN",
        "SQL SELECT 1 FROM AuctionAttention",
        "SQL INSERT INTO AuctionAttention",
        "TX COMMIT");
    Check(!await SqliteAuctionDB.AddAttentionItemAsync(db, "watcher", 20), "Duplicate attention must return false.");
    string[] duplicateAttentionTrace = db.Trace.ToArray();
    db.Trace.Clear();
    Check(
        duplicateAttentionTrace.Any(item => item.Contains("SQL SELECT 1 FROM AuctionAttention", StringComparison.Ordinal)) &&
        !duplicateAttentionTrace.Any(item => item.Contains("SQL INSERT INTO AuctionAttention", StringComparison.Ordinal)),
        "Duplicate attention must check then skip INSERT.");

    Check(!await SqliteAuctionDB.DeleteAttentionItemAsync(db, "nobody", 20), "Missing attention delete must return false.");
    db.Trace.Clear();
    Check(await SqliteAuctionDB.DeleteAttentionItemAsync(db, "watcher", 20), "Existing attention must be deleted.");
    string[] deleteAttentionTrace = db.Trace.ToArray();
    db.Trace.Clear();
    CheckOrder(
        deleteAttentionTrace,
        "TX BEGIN",
        "SQL SELECT 1 FROM AuctionAttention",
        "SQL DELETE FROM AuctionAttention",
        "TX COMMIT");

    db.Trace.Clear();
    Check(await SqliteAuctionDB.JoinItemBidAsync(db, "bidder", 20, 150, buyNow: false), "Valid bid must succeed.");
    string[] bidTrace = db.Trace.ToArray();
    db.Trace.Clear();
    CheckOrder(
        bidTrace,
        "TX BEGIN",
        "SQL SELECT CAST(strftime('%s','now') AS INTEGER)",
        "SQL SELECT 1 FROM AuctionAttention",
        "SQL INSERT INTO AuctionAttention",
        "SQL UPDATE AuctionData SET LastBidder = @humanName",
        "TX COMMIT");
    Check(
        await ScalarTextAsync(db, "SELECT LastBidder FROM AuctionData WHERE AuctionID = 20;") == "bidder",
        "Bid must set LastBidder.");
    Check(
        await CountAsync(db, "SELECT LastBidPrice FROM AuctionData WHERE AuctionID = 20;") == 150,
        "Bid must set LastBidPrice.");
    Check(await StatusAsync(db, 20) == 0, "Normal bid must keep active status.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = 'bidder' AND AuctionID = 20;") == 1,
        "Successful bid must retain attention.");

    db.Trace.Clear();
    Check(!await SqliteAuctionDB.JoinItemBidAsync(db, "lowball", 20, 150, buyNow: false), "Non-increasing bid must fail.");
    string[] failedBidTrace = db.Trace.ToArray();
    db.Trace.Clear();
    Check(failedBidTrace.Contains("TX ROLLBACK", StringComparer.Ordinal), "Rejected bid must roll back.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = 'lowball' AND AuctionID = 20;") == 0,
        "Rejected bid must roll back its newly inserted attention.");
    Check(!await SqliteAuctionDB.JoinItemBidAsync(db, "cheap", 23, 90, buyNow: false), "Bid below StartingPrice must fail.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = 'cheap' AND AuctionID = 23;") == 0,
        "Below-start bid must not leave attention.");
    Check(!await SqliteAuctionDB.JoinItemBidAsync(db, "wrongbuy", 23, 499, buyNow: true), "Wrong buy-now price must fail.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = 'wrongbuy' AND AuctionID = 23;") == 0,
        "Failed buy-now must not leave attention.");
    Check(await SqliteAuctionDB.JoinItemBidAsync(db, "buyer2", 23, 500, buyNow: true), "Exact buy-now price must succeed.");
    Check(await StatusAsync(db, 23) == 2, "Buy-now must transition directly to Sold.");
    Check(!await SqliteAuctionDB.JoinItemBidAsync(db, "seller", 22, 200, buyNow: false), "Seller cannot bid on own listing.");
    Check(!await SqliteAuctionDB.JoinItemBidAsync(db, "late", 21, 200, buyNow: false), "Expired auction cannot accept bids.");
    Check(!await SqliteAuctionDB.JoinItemBidAsync(db, "late2", 23, 600, buyNow: false), "Sold auction cannot accept bids.");

    await SeedAuctionAsync(db, 30, "seller", now - 10, 2, 100, 500, 0);
    await SeedAuctionAsync(db, 31, "seller", now - 10, 2, 100, 500, 0);
    await SeedAuctionAsync(db, 32, "seller", now - 3600, 1, 100, 500, 0);
    await SeedAuctionAsync(db, 34, "seller", now - 3600, 1, 100, 500, 0);
    await SeedAuctionAsync(
        db, 33, "seller", now - 10, 2, 100, 500, 0,
        bidder: "winner", lastBidPrice: 300, tradingStatus: 2);

    Check(!await SqliteAuctionDB.CancelAuctionItemAsync(db, "wrong", 30), "Cancel must be owner scoped.");
    Check(await SqliteAuctionDB.CancelAuctionItemAsync(db, "seller", 30), "Owner may cancel an active unbid listing.");
    Check(await StatusAsync(db, 30) == 1, "Cancel must transition Active to ClosedWithoutSale.");
    Check(!await SqliteAuctionDB.CancelAuctionItemAsync(db, "seller", 30), "Cancelled listing cannot be cancelled again.");
    Check(!await SqliteAuctionDB.CancelAuctionItemAsync(db, "seller", 34),
        "An unbid listing at its exact expiration boundary cannot be cancelled.");
    Check(!await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Seller, "seller", 31),
        "Seller cannot retrieve an active unexpired listing.");
    Check(await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Seller, "seller", 30),
        "Seller may retrieve a cancelled listing.");
    Check(!await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Seller, "seller", 30),
        "Retrieved seller item cannot be marked twice.");
    Check(await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Seller, "seller", 32),
        "Seller may retrieve an expired unbid listing before the sweep.");
    Check(!await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Buyer, "wrong", 33),
        "Buyer retrieval must be winner scoped.");
    Check(await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Buyer, "winner", 33),
        "Winning buyer may retrieve a sold listing.");
    Check(!await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Buyer, "winner", 33),
        "Buyer retrieval is one-way.");
    Check(!await SqliteAuctionDB.RetrieveAuctionItemAsync(db, AuctionRetrievalRole.Seller, "seller", 33),
        "Seller cannot retrieve a sold item.");
}

// 3. Delete lifecycle across all 11 tables, decoy preservation, and forced SQL rollback.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 40, "owner", now - 10, 1, 100, 200, 0, tradingStatus: 1, isItemGive: 1);
    await SeedAuctionAsync(db, 41, "other", now - 10, 1, 100, 200, 0, tradingStatus: 1, isItemGive: 1);
    await SeedAuctionAsync(db, 42, "owner", now - 10, 1, 100, 200, 0, tradingStatus: 1, isItemGive: 0);
    await SeedAuctionAsync(db, 43, "owner", now - 10, 1, 100, 200, 0, tradingStatus: 1, isItemGive: 1);

    await SeedItemPayloadRowsAsync(db, 40, 5, 0, 400, 7000, "Target");
    await SeedItemPayloadRowsAsync(db, 40, 5, 1, 401, 7001, "WrongIndex");
    await SeedItemPayloadRowsAsync(db, 40, 4, 0, 402, 7002, "WrongType");
    await SeedItemPayloadRowsAsync(db, 41, 5, 0, 403, 7003, "OtherParent");
    await SeedItemPayloadRowsAsync(db, 42, 5, 0, 404, 7004, "NotGiven");
    await SeedItemPayloadRowsAsync(db, 43, 5, 0, 405, 7005, "Rollback");
    await ValidatorDb.ExecAsync(
        db,
        """
        INSERT INTO AuctionAttention(HumanName, AuctionID) VALUES
          ('a', 40), ('b', 40), ('other-watcher', 41), ('watcher-43', 43);
        """);

    Check(!await SqliteAuctionDB.DeleteAuctionItemAsync(db, "owner", 42),
        "Delete must require IsItemGive=1.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 42;") == 1 &&
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = 42;") == 1,
        "Rejected delete must leave the auction and item intact.");
    Check(!await SqliteAuctionDB.DeleteAuctionItemAsync(db, "other", 40),
        "Delete must be owner scoped.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = 40 AND ItemType = 5 AND ItemIndex = 0;") == 1,
        "Wrong-owner delete must not touch item rows.");

    db.Trace.Clear();
    Check(await SqliteAuctionDB.DeleteAuctionItemAsync(db, "owner", 40), "Retrieved owner must delete the auction.");
    string[] deleteTrace = db.Trace.ToArray();
    db.Trace.Clear();
    CheckOrder(
        deleteTrace,
        "TX BEGIN",
        "SQL SELECT 1 FROM AuctionData WHERE AuctionID = @auctionId AND HumanName = @humanName",
        "SQL DELETE FROM ItemElementAdd WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemAddDataByte WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemAddDataInt WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemAddDataText WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemFlute WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemProgress WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemProperty WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM ItemValueAdd WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM Items WHERE ParentID = @parentId AND ItemType = @itemType AND ItemIndex = @itemIndex",
        "SQL DELETE FROM AuctionAttention WHERE AuctionID = @auctionId",
        "SQL DELETE FROM AuctionData WHERE AuctionID = @auctionId",
        "TX COMMIT");

    foreach (string table in ValidatorDb.AllItemTables)
    {
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table +
                " WHERE ParentID = 40 AND ItemType = 5 AND ItemIndex = 0;") == 0,
            table + " target row must be deleted.");
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table +
                " WHERE ParentID = 40 AND ItemType = 5 AND ItemIndex = 1;") == 1,
            table + " wrong-index decoy must remain.");
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table +
                " WHERE ParentID = 40 AND ItemType = 4 AND ItemIndex = 0;") == 1,
            table + " wrong-type decoy must remain.");
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table +
                " WHERE ParentID = 41 AND ItemType = 5 AND ItemIndex = 0;") == 1,
            table + " other-parent decoy must remain.");
    }
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE AuctionID = 40;") == 0 &&
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE AuctionID = 41;") == 1,
        "Delete must remove only target attention.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 40;") == 0 &&
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 41;") == 1,
        "Delete must remove only the target AuctionData row.");

    await ValidatorDb.ExecAsync(
        db,
        """
        CREATE TEMP TRIGGER wave39_fail_auction_delete
        BEFORE DELETE ON AuctionData
        WHEN OLD.AuctionID = 43
        BEGIN
          SELECT RAISE(ABORT, 'forced auction delete failure');
        END;
        """);
    db.Trace.Clear();
    await ExpectExceptionAsync<SqliteException>(
        () => SqliteAuctionDB.DeleteAuctionItemAsync(db, "owner", 43),
        "Injected final delete failure must escape.");
    string[] failedDeleteTrace = db.Trace.ToArray();
    db.Trace.Clear();
    Check(failedDeleteTrace.Contains("TX ROLLBACK", StringComparer.Ordinal),
        "Failed delete must roll back all earlier table deletes.");
    foreach (string table in ValidatorDb.AllItemTables)
    {
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table +
                " WHERE ParentID = 43 AND ItemType = 5 AND ItemIndex = 0;") == 1,
            table + " must survive a failed auction delete transaction.");
    }
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE AuctionID = 43;") == 1 &&
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 43;") == 1,
        "Attention and AuctionData must survive a failed delete transaction.");
    await ValidatorDb.ExecAsync(db, "DROP TRIGGER wave39_fail_auction_delete;");
}

// 4. Rename transaction order and rollback when attention rename violates its primary key.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 50, "oldName", now - 10, 1, 100, 200, 0, bidder: "other", lastBidPrice: 110);
    await SeedAuctionAsync(db, 51, "other", now - 10, 1, 100, 200, 0, bidder: "oldName", lastBidPrice: 110);
    await ValidatorDb.ExecAsync(
        db,
        """
        INSERT INTO AuctionAttention(HumanName, AuctionID)
        VALUES('oldName', 50), ('newName', 50);
        """);

    db.Trace.Clear();
    await ExpectExceptionAsync<SqliteException>(
        () => SqliteAuctionDB.RenameHumanAsync(db, "oldName", "newName"),
        "Conflicting attention rename must fail.");
    string[] failedRenameTrace = db.Trace.ToArray();
    db.Trace.Clear();
    CheckOrder(
        failedRenameTrace,
        "SQL UPDATE AuctionData SET HumanName",
        "SQL UPDATE AuctionData SET LastBidder",
        "SQL UPDATE AuctionAttention SET HumanName",
        "TX ROLLBACK");
    Check(
        await ScalarTextAsync(db, "SELECT HumanName FROM AuctionData WHERE AuctionID = 50;") == "oldName" &&
        await ScalarTextAsync(db, "SELECT LastBidder FROM AuctionData WHERE AuctionID = 51;") == "oldName",
        "Failed rename must roll back AuctionData updates.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = 'oldName' AND AuctionID = 50;") == 1,
        "Failed rename must roll back attention.");

    await ValidatorDb.ExecAsync(
        db, "DELETE FROM AuctionAttention WHERE HumanName = 'newName' AND AuctionID = 50;");
    db.Trace.Clear();
    Check(await SqliteAuctionDB.RenameHumanAsync(db, "oldName", "newName"), "Unconflicted rename must succeed.");
    string[] renameTrace = db.Trace.ToArray();
    db.Trace.Clear();
    CheckOrder(
        renameTrace,
        "TX BEGIN",
        "SQL UPDATE AuctionData SET HumanName",
        "SQL UPDATE AuctionData SET LastBidder",
        "SQL UPDATE AuctionAttention SET HumanName",
        "TX COMMIT");
    Check(
        await ScalarTextAsync(db, "SELECT HumanName FROM AuctionData WHERE AuctionID = 50;") == "newName" &&
        await ScalarTextAsync(db, "SELECT LastBidder FROM AuctionData WHERE AuctionID = 51;") == "newName" &&
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE HumanName = 'newName' AND AuctionID = 50;") == 1,
        "Successful rename must update all three columns.");
}

// 5. Full DoRun settlement: expiry, exact boundaries, statuses, tax, caps, logs, scripts, and item filter.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 101, "unbidSeller", now - 4000, 1, 100, 200, 0);
    await SeedAuctionAsync(db, 102, "unbidSeller", now - 1000, 1, 100, 200, 0);
    await SeedAuctionAsync(db, 114, "unbidSeller", now - 3600, 1, 100, 200, 0);
    await SeedAuctionAsync(
        db, 115, "capSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerCap", lastBidPrice: 300);
    await SeedItemAsync(db, 115, 5, 0, 8115, 7003, "Cap Item");

    await SeedAuctionAsync(
        db, 103, "offlineSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerA", lastBidPrice: 101);
    await SeedItemAsync(db, 103, 5, 0, 8103, 7001, "Dragon Blade");

    await SeedAuctionAsync(
        db, 104, "onlineSeller", now - 7200, 1, 100, 500, 2,
        bidder: "buyerB", lastBidPrice: 101);
    await SeedItemAsync(db, 104, 5, 0, 8104, 7002, "Gold Ring");

    await SeedAuctionAsync(
        db, 105, "activeSeller", now - 1000, 1, 100, 500, 0,
        bidder: "buyerC", lastBidPrice: 150);
    await SeedItemAsync(db, 105, 5, 0, 8105, 7001, "Active");

    await SeedAuctionAsync(
        db, 106, "cancelSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerD", lastBidPrice: 150, tradingStatus: 1);
    await SeedItemAsync(db, 106, 5, 0, 8106, 7001, "Cancelled");

    await SeedAuctionAsync(
        db, 107, "soldSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerE", lastBidPrice: 150, tradingStatus: 2);
    await SeedItemAsync(db, 107, 5, 0, 8107, 7001, "AlreadySold");

    await SeedAuctionAsync(
        db, 108, "wrongItemSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerF", lastBidPrice: 150);
    await SeedItemAsync(db, 108, 4, 0, 8108, 7001, "WrongItemType");

    await SeedAuctionAsync(
        db, 109, "whaleSeller", now - 7200, 1, 100, 500, 4,
        bidder: "buyerG", lastBidPrice: 300);
    await SeedItemAsync(db, 109, 5, 0, 8109, 7003, "Gird Charm");
    await SeedItemAsync(db, 109, 5, 1, 8199, 7099, "DecoyIndex");
    await SeedItemAsync(db, 109, 4, 0, 8198, 7098, "DecoyType");

    await SeedAuctionAsync(
        db, 110, "onlineSeller", now - 3600, 1, 100, 500, 3,
        bidder: "buyerH", lastBidPrice: 120);
    await SeedItemAsync(db, 110, 5, 0, 8110, 7003, "ExactBoundary");

    await SeedAuctionAsync(
        db, 111, "activeSeller", now - 3599, 1, 100, 500, 0,
        bidder: "buyerI", lastBidPrice: 150);
    await SeedItemAsync(db, 111, 5, 0, 8111, 7001, "OneSecondActive");

    await SeedAuctionAsync(
        db, 112, "wrongIndexSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerJ", lastBidPrice: 150);
    await SeedItemAsync(db, 112, 5, 1, 8112, 7001, "WrongOnlyIndex");

    await SeedAuctionAsync(
        db, 113, "missingItemSeller", now - 7200, 1, 100, 500, 0,
        bidder: "buyerK", lastBidPrice: 150);

    var host = new FakeSettlementHost(db.Trace);
    host.TaxRates[0] = 10;
    host.TaxRates[1] = 20;
    host.TaxRates[2] = 50;
    host.TaxRates[3] = 5;
    host.TaxRates[4] = 7;
    host.StandardItems[7001] = new AuctionStandardItemInfo("Dragon Blade", NeedIdentify: true);
    host.StandardItems[7002] = new AuctionStandardItemInfo("Gold Ring", NeedIdentify: false);
    host.StandardItems[7003] = new AuctionStandardItemInfo("Gird Charm", NeedIdentify: false);
    FakeOnlineAccount onlineSeller = host.AddOnline("onlineSeller", gameGold: 0, gold: 4960, gameDiamond: 5);
    FakeOnlineAccount whaleSeller = host.AddOnline("whaleSeller");
    FakeOnlineAccount capSeller = host.AddOnline("capSeller", gameGold: uint.MaxValue - 2);
    host.AddOnline("buyerA");

    db.Trace.Clear();
    AuctionRunResult result = await SqliteAuctionDB.DoRunAtAsync(db, host, now);
    string[] runTrace = db.Trace.ToArray();
    db.Trace.Clear();

    Check(result.ExpiredUnbidCount == 2, "DoRun must expire only expired active unbid listings, including the exact boundary.");
    Check(
        result.Settlements.Select(item => item.AuctionId).SequenceEqual(new[] { 103, 104, 109, 110, 115 }),
        "DoRun must settle only canonical, expired, active listings with a bidder and Items(ItemType=5, ItemIndex=0).");

    AuctionSettlementRecord settlement103 = result.Settlements[0];
    AuctionSettlementRecord settlement104 = result.Settlements[1];
    AuctionSettlementRecord settlement109 = result.Settlements[2];
    AuctionSettlementRecord settlement110 = result.Settlements[3];
    AuctionSettlementRecord settlement115 = result.Settlements[4];
    Check(
        settlement103.TaxRatePercent == 10 && settlement103.SellerProceeds == 91 &&
        settlement104.TaxRatePercent == 50 && settlement104.SellerProceeds == 51 &&
        settlement109.TaxRatePercent == 7 && settlement109.SellerProceeds == 279 &&
        settlement110.TaxRatePercent == 5 && settlement110.SellerProceeds == 114 &&
        settlement115.TaxRatePercent == 10 && settlement115.SellerProceeds == 270,
        "Tax rates and seller proceeds must use the Delphi currency mapping and Win32 rounding.");
    Check(
        settlement103.ItemName == "Dragon Blade" && settlement103.MakeIndex == 8103 &&
        settlement104.ItemName == "Gold Ring" && settlement109.MakeIndex == 8109,
        "Settlement records must carry the canonical Items metadata.");

    CheckOrder(
        runTrace,
        "TX BEGIN",
        "SQL UPDATE AuctionData SET TradingStatus = 1",
        "SQL SELECT A.AuctionID, A.HumanName, A.CurrencyType",
        "HOST CREDIT offlineSeller|0|91|Dragon Blade",
        "HOST ITEMLOG Sell|Dragon Blade|8103|offlineSeller|buyerA|offlineSeller",
        "HOST ITEMLOG Buy|Dragon Blade|8103|offlineSeller|buyerA|buyerA",
        "HOST SCRIPT offlineSeller|@AuctionSellItem|online=False",
        "HOST SCRIPT buyerA|@AuctionBuyItem|online=True",
        "SQL UPDATE AuctionData SET TradingStatus = 2");
    int commitIndex = FindEvent(runTrace, "TX COMMIT");
    int hostCommitIndex = FindEvent(runTrace, "HOST COMMIT", commitIndex + 1);
    Check(hostCommitIndex > commitIndex, "Host effects must commit only after the SQLite transaction commits.");
    int soldUpdate1 = FindEvent(runTrace, "SQL UPDATE AuctionData SET TradingStatus = 2");
    int soldUpdate2 = FindEvent(runTrace, "SQL UPDATE AuctionData SET TradingStatus = 2", soldUpdate1 + 1);
    int soldUpdate3 = FindEvent(runTrace, "SQL UPDATE AuctionData SET TradingStatus = 2", soldUpdate2 + 1);
    int soldUpdate4 = FindEvent(runTrace, "SQL UPDATE AuctionData SET TradingStatus = 2", soldUpdate3 + 1);
    Check(soldUpdate4 < commitIndex, "All sold transitions must execute before commit.");
    CheckOrder(
        runTrace,
        "HOST CREDIT onlineSeller|2|51|Gold Ring",
        "SQL UPDATE AuctionData SET TradingStatus = 2",
        "HOST CREDIT whaleSeller|4|279|Gird Charm",
        "SQL UPDATE AuctionData SET TradingStatus = 2",
        "HOST CREDIT onlineSeller|3|114|Gird Charm",
        "SQL UPDATE AuctionData SET TradingStatus = 2",
        "TX COMMIT",
        "HOST COMMIT");

    var expectedStatuses = new Dictionary<int, int>
    {
        [101] = 1, [102] = 0, [114] = 1,
        [103] = 2, [104] = 2, [105] = 0, [106] = 1, [107] = 2,
        [108] = 0, [109] = 2, [110] = 2, [111] = 0, [112] = 0, [113] = 0,
        [115] = 2
    };
    foreach (KeyValuePair<int, int> expected in expectedStatuses)
    {
        Check(
            await StatusAsync(db, expected.Key) == expected.Value,
            "Auction " + expected.Key + " status must be " + expected.Value + ".");
    }

    Check(onlineSeller.Gold == 5000 && onlineSeller.GameDiamond == 119,
        "Online seller credits must respect HumanMaxGold and update diamond balance.");
    Check(whaleSeller.GameGird == 279 && whaleSeller.GameGold == 0,
        "Currency 4 credits must update GameGird with the net amount.");
    Check(capSeller.GameGold == uint.MaxValue,
        "Online GameGold credit must cap at uint.MaxValue.");
    Check(
        host.OfflineBalances.TryGetValue(("offlineSeller", 0), out long offlineCredit) && offlineCredit == 91,
        "Offline seller must receive the net auction proceeds.");
    Check(host.CommittedItemLogs.Count == 2, "Only NeedIdentify items emit Sell/Buy logs.");
    Check(
        host.CommittedItemLogs[0] is
        {
            Kind: AuctionItemTransferLogKind.Sell,
            ItemName: "Dragon Blade",
            MakeIndex: 8103,
            SellerName: "offlineSeller",
            BuyerName: "buyerA",
            PlayerName: "offlineSeller"
        } &&
        host.CommittedItemLogs[1] is
        {
            Kind: AuctionItemTransferLogKind.Buy,
            SellerName: "offlineSeller",
            BuyerName: "buyerA",
            PlayerName: "buyerA"
        },
        "Sell/Buy identification logs must carry exact participants and make index.");
    Check(host.CommittedScripts.Count == 5, "Only online settlement participants execute NPC scripts.");
    Check(
        host.CommittedScripts.Any(script =>
            script.PlayerName == "onlineSeller" &&
            script.Label == SqliteAuctionDB.SellerSettlementScript &&
            script.Context is
            {
                ItemName: "Gold Ring",
                SellerName: "onlineSeller",
                BuyerName: "buyerB",
                StartingPrice: 100,
                SellingPrice: 500,
                FinalPrice: 101,
                InvalidPrice: 0,
                CurrencyType: 2,
                Sold: true
            }),
        "Seller NPC script must receive the completed auction context.");
    Check(
        runTrace.Contains("CALLBACK onlineSeller|GoldChanged", StringComparer.Ordinal) &&
        runTrace.Contains("CALLBACK onlineSeller|NewGamePointChanged", StringComparer.Ordinal),
        "Online balance changes must fire Delphi-compatible callbacks.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = 103 AND ItemIndex = 0;") == 1 &&
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = 109 AND ItemIndex = 1;") == 1 &&
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = 103 AND IsItemGive = 0;") == 1,
        "Settlement must preserve Items and retrieval flags for later item pickup.");
}

// 6. DoRun rollback when the external settlement host throws mid-run.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 201, "rollbackSeller", now - 7200, 1, 100, 500, 0);
    await SeedAuctionAsync(
        db, 202, "sellerFail1", now - 7200, 1, 100, 500, 0,
        bidder: "buyerFail1", lastBidPrice: 200);
    await SeedItemAsync(db, 202, 5, 0, 8202, 7010, "Fail One");
    await SeedAuctionAsync(
        db, 203, "sellerFail2", now - 7200, 1, 100, 500, 0,
        bidder: "buyerFail2", lastBidPrice: 210);
    await SeedItemAsync(db, 203, 5, 0, 8203, 7010, "Fail Two");

    var host = new FakeSettlementHost(db.Trace);
    host.TaxRates[0] = 10;
    host.StandardItems[7010] = new AuctionStandardItemInfo("Fail Item", NeedIdentify: false);
    host.FailOperation = (_, operation) =>
        operation.StartsWith("HOST CREDIT sellerFail2|", StringComparison.Ordinal);

    db.Trace.Clear();
    await ExpectExceptionAsync<InjectedFailureException>(
        () => SqliteAuctionDB.DoRunAtAsync(db, host, now),
        "Injected host failure must escape DoRunAsync.");
    string[] failureTrace = db.Trace.ToArray();
    db.Trace.Clear();
    Check(
        failureTrace.Contains("TX ROLLBACK", StringComparer.Ordinal) &&
        failureTrace.Contains("HOST ROLLBACK", StringComparer.Ordinal) &&
        !failureTrace.Contains("HOST COMMIT", StringComparer.Ordinal),
        "Host failure must roll back SQLite and the settlement session.");
    Check(
        await StatusAsync(db, 201) == 0 &&
        await StatusAsync(db, 202) == 0 &&
        await StatusAsync(db, 203) == 0,
        "Host failure must roll back expiry and every sold transition.");
    Check(
        host.OfflineBalances.Count == 0 &&
        host.CommittedCredits.Count == 0 &&
        host.CommittedItemLogs.Count == 0 &&
        host.CommittedScripts.Count == 0 &&
        host.SessionsCommitted == 0 &&
        host.SessionsRolledBack == 1,
        "Rolled-back settlement must leave no funds, logs, or scripts committed.");
}

// 7. DoRun rollback when a later SQLite sold update fails after earlier item credits were staged.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    await SeedAuctionAsync(db, 301, "rollbackSeller", now - 7200, 1, 100, 500, 0);
    await SeedAuctionAsync(
        db, 302, "sellerSql1", now - 7200, 1, 100, 500, 0,
        bidder: "buyerSql1", lastBidPrice: 200);
    await SeedItemAsync(db, 302, 5, 0, 8302, 7020, "SQL One");
    await SeedAuctionAsync(
        db, 303, "sellerSql2", now - 7200, 1, 100, 500, 0,
        bidder: "buyerSql2", lastBidPrice: 210);
    await SeedItemAsync(db, 303, 5, 0, 8303, 7020, "SQL Two");

    var host = new FakeSettlementHost(db.Trace);
    host.TaxRates[0] = 10;
    host.StandardItems[7020] = new AuctionStandardItemInfo("SQL Item", NeedIdentify: false);
    await ValidatorDb.ExecAsync(
        db,
        """
        CREATE TEMP TRIGGER wave39_fail_sold_update
        BEFORE UPDATE OF TradingStatus ON AuctionData
        WHEN OLD.AuctionID = 303 AND NEW.TradingStatus = 2
        BEGIN
          SELECT RAISE(ABORT, 'forced sold update failure');
        END;
        """);

    db.Trace.Clear();
    await ExpectExceptionAsync<SqliteException>(
        () => SqliteAuctionDB.DoRunAtAsync(db, host, now),
        "Injected sold-update failure must escape DoRunAsync.");
    string[] sqlFailureTrace = db.Trace.ToArray();
    db.Trace.Clear();
    Check(
        sqlFailureTrace.Contains("TX ROLLBACK", StringComparer.Ordinal) &&
        sqlFailureTrace.Contains("HOST ROLLBACK", StringComparer.Ordinal),
        "SQLite sold-update failure must roll back SQLite and host staging.");
    Check(
        await StatusAsync(db, 301) == 0 &&
        await StatusAsync(db, 302) == 0 &&
        await StatusAsync(db, 303) == 0,
        "SQLite failure must roll back the earlier candidate's status update.");
    Check(
        host.OfflineBalances.Count == 0 &&
        host.SessionsCommitted == 0 &&
        host.SessionsRolledBack == 1,
        "SQLite failure must roll back earlier staged seller funds.");
    await ValidatorDb.ExecAsync(db, "DROP TRIGGER wave39_fail_sold_update;");
}

// 8. End-to-end add -> bid -> settle -> retrieve -> delete lifecycle.
await using (RecordingDbConnection db = await ValidatorDb.CreateRecordingDatabaseAsync())
{
    long now = await ValidatorDb.GetUnixTimeAsync(db);
    var host = new FakeSettlementHost(db.Trace);
    host.TaxRates[0] = 10;
    host.StandardItems[3001] = new AuctionStandardItemInfo("Life Blade", NeedIdentify: false);

    int auctionId = await SqliteAuctionDB.AddAuctionItemAsync(
        db,
        new AuctionAddItemRequest(
            "lifeSeller",
            1,
            100,
            500,
            0,
            new AuctionItemDescriptor(5, 0, 0),
            "life_blade",
            2),
        new FakeItem(9001, 3001, "Life Blade"),
        new FakeItemPersistence(),
        value => value);
    Check(await SqliteAuctionDB.JoinItemBidAsync(db, "lifeBuyer", auctionId, 250, buyNow: false),
        "End-to-end buyer bid must succeed.");
    await ValidatorDb.ExecAsync(
        db,
        "UPDATE AuctionData SET AddDateTime = @added WHERE AuctionID = @id;",
        ("@added", now - 7200),
        ("@id", auctionId));
    AuctionRunResult run = await SqliteAuctionDB.DoRunAtAsync(db, host, now);
    Check(
        run.Settlements.Count == 1 &&
        run.Settlements[0].AuctionId == auctionId &&
        run.Settlements[0].SellerProceeds == 225,
        "End-to-end expiry settlement must pay net proceeds.");
    Check(
        host.OfflineBalances.TryGetValue(("lifeSeller", 0), out long credited) && credited == 225,
        "End-to-end seller ledger must receive 225.");
    Check(!await SqliteAuctionDB.RetrieveAuctionItemAsync(
            db, AuctionRetrievalRole.Seller, "lifeSeller", auctionId),
        "Seller must not retrieve a sold item.");
    Check(await SqliteAuctionDB.RetrieveAuctionItemAsync(
            db, AuctionRetrievalRole.Buyer, "lifeBuyer", auctionId),
        "Winning buyer must retrieve the sold item.");
    Check(!await SqliteAuctionDB.DeleteAuctionItemAsync(db, "lifeBuyer", auctionId),
        "Buyer cannot delete the seller-owned auction row.");
    Check(await SqliteAuctionDB.DeleteAuctionItemAsync(db, "lifeSeller", auctionId),
        "Seller deletes the auction after buyer retrieval marks IsItemGive.");
    Check(
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionData WHERE AuctionID = @id;", ("@id", auctionId)) == 0 &&
        await CountAsync(db, "SELECT COUNT(*) FROM AuctionAttention WHERE AuctionID = @id;", ("@id", auctionId)) == 0 &&
        await CountAsync(db, "SELECT COUNT(*) FROM Items WHERE ParentID = @id;", ("@id", auctionId)) == 0,
        "End-to-end delete must remove header, attention, and item payload.");
    foreach (string table in ValidatorDb.ChildItemTables)
    {
        Check(
            await CountAsync(
                db,
                "SELECT COUNT(*) FROM " + table + " WHERE ParentID = @id;",
                ("@id", auctionId)) == 0,
            "End-to-end delete must clear " + table + ".");
    }
}

Console.WriteLine(
    "Wave39/007 in-memory SQLite auction lifecycle, settlement, ordering, and rollback validation passed.");

internal sealed record FakeItem(int MakeIndex, int DbIndex, string Name);

internal sealed record FakeCredit(
    string SellerName,
    int MakeIndex,
    int CurrencyType,
    int Amount,
    string ItemName);

internal sealed record FakeScript(
    string PlayerName,
    string Label,
    AuctionSettlementScriptContext Context);

internal sealed class InjectedFailureException : Exception
{
    public InjectedFailureException(string message) : base(message)
    {
    }
}

internal sealed class FakeItemPersistence : IAuctionItemPersistence<FakeItem>
{
    public bool FailAfterItems { get; set; }

    public async Task SaveAsync(
        DbConnection connection,
        DbTransaction transaction,
        int auctionId,
        int itemType,
        int itemIndex,
        FakeItem item,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await ValidatorDb.ExecAsync(
            connection,
            transaction,
            """
            INSERT INTO Items(ParentID, ItemType, ItemIndex, MakeIndex, DBIndex, Name)
            VALUES(@parent, @type, @index, @make, @db, @name);
            """,
            ("@parent", auctionId),
            ("@type", itemType),
            ("@index", itemIndex),
            ("@make", item.MakeIndex),
            ("@db", item.DbIndex),
            ("@name", item.Name)).ConfigureAwait(false);

        foreach (string table in ValidatorDb.ChildItemTables)
        {
            await ValidatorDb.ExecAsync(
                connection,
                transaction,
                "INSERT INTO " + table + "(ParentID, ItemType, ItemIndex, ValueIndex, Value) " +
                "VALUES(@parent, @type, @index, 1, @value);",
                ("@parent", auctionId),
                ("@type", itemType),
                ("@index", itemIndex),
                ("@value", item.MakeIndex)).ConfigureAwait(false);
        }

        if (FailAfterItems)
            throw new InjectedFailureException("Forced item mapper failure after writes.");
    }
}

internal sealed class FakeOnlineAccount
{
    private readonly string _name;
    private readonly List<string> _trace;

    public FakeOnlineAccount(string name, List<string> trace)
    {
        _name = name;
        _trace = trace;
    }

    public uint GameGold { get; set; }
    public uint GamePoint { get; set; }
    public uint Gold { get; set; }
    public uint GameDiamond { get; set; }
    public uint GameGird { get; set; }

    public void GameGoldChanged() => _trace.Add("CALLBACK " + _name + "|GameGoldChanged");
    public void GoldChanged() => _trace.Add("CALLBACK " + _name + "|GoldChanged");
    public void NewGamePointChanged() => _trace.Add("CALLBACK " + _name + "|NewGamePointChanged");
}

internal sealed class FakeSettlementHost : ISqliteAuctionSettlementHost
{
    public FakeSettlementHost(List<string> trace)
    {
        Trace = trace;
    }

    public List<string> Trace { get; }
    public uint HumanMaxGold { get; set; } = 5000;
    public Dictionary<int, int> TaxRates { get; } = new();
    public Dictionary<int, AuctionStandardItemInfo> StandardItems { get; } = new();
    public Dictionary<string, FakeOnlineAccount> OnlineAccounts { get; } =
        new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<(string Name, int CurrencyType), long> OfflineBalances { get; } = new();
    public List<FakeCredit> CommittedCredits { get; } = new();
    public List<AuctionItemTransferLog> CommittedItemLogs { get; } = new();
    public List<FakeScript> CommittedScripts { get; } = new();
    public Func<int, string, bool>? FailOperation { get; set; }
    public int SessionsBegun { get; private set; }
    public int SessionsCommitted { get; private set; }
    public int SessionsRolledBack { get; private set; }

    public FakeOnlineAccount AddOnline(
        string name,
        uint gameGold = 0,
        uint gamePoint = 0,
        uint gold = 0,
        uint gameDiamond = 0,
        uint gameGird = 0)
    {
        var account = new FakeOnlineAccount(name, Trace)
        {
            GameGold = gameGold,
            GamePoint = gamePoint,
            Gold = gold,
            GameDiamond = gameDiamond,
            GameGird = gameGird
        };
        OnlineAccounts.Add(name, account);
        return account;
    }

    public int GetTaxRatePercent(int currencyType) =>
        TaxRates.TryGetValue(currencyType, out int rate)
            ? rate
            : throw new InvalidOperationException("No fake tax rate for currency " + currencyType + ".");

    public AuctionStandardItemInfo? FindStandardItem(int dbIndex) =>
        StandardItems.TryGetValue(dbIndex, out AuctionStandardItemInfo? item) ? item : null;

    public ISqliteAuctionSettlementSession BeginSettlement(DbConnection connection, DbTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);
        SessionsBegun++;
        return new FakeSettlementSession(this);
    }

    internal void ApplyCredit(FakeCredit credit)
    {
        CommittedCredits.Add(credit);
        if (!OnlineAccounts.TryGetValue(credit.SellerName, out FakeOnlineAccount? account))
        {
            (string Name, int CurrencyType) key = (credit.SellerName, credit.CurrencyType);
            OfflineBalances[key] = OfflineBalances.TryGetValue(key, out long current)
                ? current + credit.Amount
                : credit.Amount;
            return;
        }

        switch (credit.CurrencyType)
        {
            case 0:
                account.GameGold = SqliteAuctionDB.AddCurrencyWithCap(
                    account.GameGold, credit.Amount, uint.MaxValue);
                account.GameGoldChanged();
                break;
            case 1:
                account.GamePoint = SqliteAuctionDB.AddCurrencyWithCap(
                    account.GamePoint, credit.Amount, uint.MaxValue);
                account.GameGoldChanged();
                break;
            case 2:
                account.Gold = SqliteAuctionDB.AddCurrencyWithCap(
                    account.Gold, credit.Amount, HumanMaxGold);
                account.GoldChanged();
                break;
            case 3:
                account.GameDiamond = SqliteAuctionDB.AddCurrencyWithCap(
                    account.GameDiamond, credit.Amount, uint.MaxValue);
                account.NewGamePointChanged();
                break;
            case 4:
                account.GameGird = SqliteAuctionDB.AddCurrencyWithCap(
                    account.GameGird, credit.Amount, uint.MaxValue);
                account.NewGamePointChanged();
                break;
            default:
                throw new InvalidOperationException("Fake host does not map custom online currency.");
        }
    }

    internal void CompleteCommit()
    {
        SessionsCommitted++;
        Trace.Add("HOST COMMIT");
    }

    internal void CompleteRollback()
    {
        SessionsRolledBack++;
        Trace.Add("HOST ROLLBACK");
    }
}

internal sealed class FakeSettlementSession : ISqliteAuctionSettlementSession
{
    private readonly FakeSettlementHost _host;
    private readonly List<Action> _pending = new();
    private int _operationNumber;
    private bool _finished;

    public FakeSettlementSession(FakeSettlementHost host)
    {
        _host = host;
    }

    public void CreditSeller(string sellerName, int makeIndex, int currencyType, int amount, string itemName)
    {
        var credit = new FakeCredit(sellerName, makeIndex, currencyType, amount, itemName);
        string operation = "HOST CREDIT " + sellerName + "|" + currencyType + "|" + amount + "|" + itemName;
        _host.Trace.Add(operation);
        _pending.Add(() => _host.ApplyCredit(credit));
        MaybeFail(operation);
    }

    public void AddItemTransferLog(AuctionItemTransferLog entry)
    {
        string operation =
            "HOST ITEMLOG " + entry.Kind + "|" + entry.ItemName + "|" + entry.MakeIndex + "|" +
            entry.SellerName + "|" + entry.BuyerName + "|" + entry.PlayerName;
        _host.Trace.Add(operation);
        _pending.Add(() => _host.CommittedItemLogs.Add(entry));
        MaybeFail(operation);
    }

    public void RunAuctionScriptIfOnline(
        string playerName,
        string scriptLabel,
        AuctionSettlementScriptContext context)
    {
        bool online = _host.OnlineAccounts.ContainsKey(playerName);
        string operation =
            "HOST SCRIPT " + playerName + "|" + scriptLabel + "|online=" + online + "|" +
            context.ItemName + "|" + context.SellerName + "|" + context.BuyerName + "|" + context.FinalPrice;
        _host.Trace.Add(operation);
        if (online)
            _pending.Add(() => _host.CommittedScripts.Add(new FakeScript(playerName, scriptLabel, context)));
        MaybeFail(operation);
    }

    public void Commit()
    {
        if (_finished) throw new InvalidOperationException("Settlement session is already finished.");
        _finished = true;
        _host.CompleteCommit();
        foreach (Action action in _pending) action();
        _pending.Clear();
    }

    public void Rollback()
    {
        if (_finished) return;
        _finished = true;
        _pending.Clear();
        _host.CompleteRollback();
    }

    public void Dispose()
    {
        if (!_finished) Rollback();
    }

    private void MaybeFail(string operation)
    {
        _operationNumber++;
        if (_host.FailOperation?.Invoke(_operationNumber, operation) == true)
            throw new InjectedFailureException("Forced host failure: " + operation);
    }
}

internal static class ValidatorDb
{
    public static readonly string[] ChildItemTables =
    {
        "ItemElementAdd",
        "ItemAddDataByte",
        "ItemAddDataInt",
        "ItemAddDataText",
        "ItemFlute",
        "ItemProgress",
        "ItemProperty",
        "ItemValueAdd"
    };

    public static readonly string[] AllItemTables =
    {
        "ItemElementAdd",
        "ItemAddDataByte",
        "ItemAddDataInt",
        "ItemAddDataText",
        "ItemFlute",
        "ItemProgress",
        "ItemProperty",
        "ItemValueAdd",
        "Items"
    };

    private const string SchemaSql = """
        CREATE TABLE AuctionAttention(
          HumanName TEXT NOT NULL,
          AuctionID INTEGER NOT NULL,
          Time INTEGER DEFAULT (strftime('%s', 'now')),
          PRIMARY KEY(HumanName, AuctionID));
        CREATE TABLE AuctionData(
          AuctionID INTEGER NOT NULL,
          HumanName TEXT(14) NOT NULL COLLATE NOCASE,
          ItemGroup INTEGER NOT NULL DEFAULT 0,
          ItemColor INTEGER DEFAULT 0,
          AddDateTime INTEGER NOT NULL DEFAULT (strftime('%s', 'now')),
          AuctionTime INTEGER NOT NULL,
          StartingPrice INTEGER DEFAULT 0,
          SellingPrice INTEGER DEFAULT 0,
          CurrencyType INTEGER,
          LastBidder TEXT(14) COLLATE NOCASE,
          LastBidPrice INTEGER,
          LastBidTime INTEGER,
          TradingStatus INTEGER NOT NULL DEFAULT 0,
          IsItemGive INTEGER NOT NULL DEFAULT 0,
          IsTopmost INTEGER NOT NULL DEFAULT 0,
          ItemDBName TEXT(60) COLLATE NOCASE,
          ItemName TEXT(60) COLLATE NOCASE,
          PRIMARY KEY(AuctionID));
        CREATE TABLE ItemElementAdd(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Value INTEGER,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE ItemAddDataByte(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Value INTEGER,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE ItemAddDataInt(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Value INTEGER,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE ItemAddDataText(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Value TEXT,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE ItemFlute(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Value INTEGER,
          OverlapCount INTEGER,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE ItemProgress(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          IsOpen INTEGER,
          NameColor INTEGER,
          Count INTEGER,
          ShowType INTEGER,
          Max INTEGER,
          Value INTEGER,
          Level INTEGER,
          Name TEXT(31),
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE ItemProperty(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Color INTEGER,
          BindType INTEGER,
          ShowFlag INTEGER,
          IsPercent INTEGER,
          HintModule INTEGER,
          Value INTEGER,
          Value2 INTEGER,
          Value3 INTEGER,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        CREATE TABLE Items(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          MakeIndex INTEGER,
          DBIndex INTEGER,
          Name TEXT,
          Dura INTEGER,
          DuraMax INTEGER,
          HeroM2DressEffect INTEGER,
          UpgradeCount INTEGER,
          IsStartTime INTEGER,
          LimitTime INTEGER,
          HeroM2Light INTEGER,
          Color INTEGER,
          IsBind INTEGER,
          BindOption INTEGER,
          Effect INTEGER,
          NewLooks INTEGER,
          NewShape INTEGER,
          FluteCount INTEGER,
          PropertyText TEXT,
          PropertyTextColor INTEGER,
          ItemFrom INTEGER,
          ItemFromMap TEXT,
          ItemFromMon TEXT,
          ItemFromMaker TEXT,
          ItemFromDate REAL,
          InsuranceCount INTEGER,
          NewExpand3 INTEGER DEFAULT 0,
          NewExpand4 INTEGER DEFAULT 0,
          PRIMARY KEY(ParentID, ItemType, ItemIndex));
        CREATE TABLE ItemValueAdd(
          ParentID INTEGER NOT NULL,
          ItemType INTEGER NOT NULL,
          ItemIndex INTEGER NOT NULL,
          ValueIndex INTEGER NOT NULL,
          Value INTEGER,
          PRIMARY KEY(ParentID, ItemType, ItemIndex, ValueIndex));
        """;

    public static async Task<RecordingDbConnection> CreateRecordingDatabaseAsync()
    {
        var connection = new RecordingDbConnection(
            new SqliteConnection("Data Source=:memory:"),
            new List<string>());
        await connection.OpenAsync().ConfigureAwait(false);
        await ExecAsync(connection, SchemaSql).ConfigureAwait(false);
        connection.Trace.Clear();
        return connection;
    }

    public static async Task<long> GetUnixTimeAsync(RecordingDbConnection connection)
    {
        object? value = await ScalarAsync(
            connection,
            "SELECT CAST(strftime('%s','now') AS INTEGER);").ConfigureAwait(false);
        return Convert.ToInt64(value, CultureInfo.InvariantCulture);
    }

    public static Task<int> ExecAsync(
        DbConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters) =>
        ExecAsync(connection, null, sql, parameters);

    public static async Task<int> ExecAsync(
        DbConnection connection,
        DbTransaction? transaction,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        if (transaction is not null) command.Transaction = transaction;
        foreach ((string name, object? value) in parameters)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    public static async Task<object?> ScalarAsync(
        DbConnection connection,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        await using DbCommand command = connection.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object? value) in parameters)
        {
            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
        return await command.ExecuteScalarAsync().ConfigureAwait(false);
    }
}

internal sealed class RecordingDbConnection : DbConnection
{
    private readonly DbConnection _inner;

    public RecordingDbConnection(DbConnection inner, List<string> trace)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
        Trace = trace ?? throw new ArgumentNullException(nameof(trace));
    }

    internal DbConnection InnerConnection => _inner;
    public List<string> Trace { get; }

    [AllowNull]
    public override string ConnectionString
    {
        get => _inner.ConnectionString;
        set => _inner.ConnectionString = value;
    }

    public override string Database => _inner.Database;
    public override string DataSource => _inner.DataSource;
    public override string ServerVersion => _inner.ServerVersion;
    public override ConnectionState State => _inner.State;

    public override void ChangeDatabase(string databaseName) => _inner.ChangeDatabase(databaseName);
    public override void Close() => _inner.Close();
    public override Task CloseAsync() => _inner.CloseAsync();
    public override void Open() => _inner.Open();
    public override Task OpenAsync(CancellationToken cancellationToken) => _inner.OpenAsync(cancellationToken);

    protected override async ValueTask<DbTransaction> BeginDbTransactionAsync(
        IsolationLevel isolationLevel,
        CancellationToken cancellationToken = default)
    {
        DbTransaction transaction = await _inner.BeginTransactionAsync(
            isolationLevel, cancellationToken).ConfigureAwait(false);
        return WrapTransaction(transaction);
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        WrapTransaction(_inner.BeginTransaction(isolationLevel));

    protected override DbCommand CreateDbCommand() =>
        new RecordingDbCommand(_inner.CreateCommand(), this, Trace);

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        await _inner.DisposeAsync().ConfigureAwait(false);
        GC.SuppressFinalize(this);
    }

    private RecordingDbTransaction WrapTransaction(DbTransaction transaction)
    {
        Trace.Add("TX BEGIN");
        return new RecordingDbTransaction(transaction, this, Trace);
    }
}

internal sealed class RecordingDbTransaction : DbTransaction
{
    private readonly DbTransaction _inner;
    private readonly RecordingDbConnection _connection;
    private readonly List<string> _trace;
    private bool _disposed;

    public RecordingDbTransaction(
        DbTransaction inner,
        RecordingDbConnection connection,
        List<string> trace)
    {
        _inner = inner;
        _connection = connection;
        _trace = trace;
    }

    internal DbTransaction Inner => _inner;
    public override IsolationLevel IsolationLevel => _inner.IsolationLevel;
    protected override DbConnection DbConnection => _connection;

    public override void Commit()
    {
        _inner.Commit();
        _trace.Add("TX COMMIT");
    }

    public override async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        await _inner.CommitAsync(cancellationToken).ConfigureAwait(false);
        _trace.Add("TX COMMIT");
    }

    public override void Rollback()
    {
        _inner.Rollback();
        _trace.Add("TX ROLLBACK");
    }

    public override async Task RollbackAsync(CancellationToken cancellationToken = default)
    {
        await _inner.RollbackAsync(cancellationToken).ConfigureAwait(false);
        _trace.Add("TX ROLLBACK");
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !_disposed)
        {
            _disposed = true;
            _inner.Dispose();
        }
        base.Dispose(disposing);
    }

    public override async ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            await _inner.DisposeAsync().ConfigureAwait(false);
        }
        GC.SuppressFinalize(this);
    }
}

internal sealed class RecordingDbCommand : DbCommand
{
    private readonly DbCommand _inner;
    private readonly RecordingDbConnection _connection;
    private readonly List<string> _trace;
    private readonly RecordingDbParameterCollection _parameters;
    private DbTransaction? _transaction;

    public RecordingDbCommand(
        DbCommand inner,
        RecordingDbConnection connection,
        List<string> trace)
    {
        _inner = inner;
        _connection = connection;
        _trace = trace;
        _parameters = new RecordingDbParameterCollection(inner.Parameters);
    }

    [AllowNull]
    public override string CommandText
    {
        get => _inner.CommandText;
        set => _inner.CommandText = value;
    }

    public override int CommandTimeout
    {
        get => _inner.CommandTimeout;
        set => _inner.CommandTimeout = value;
    }

    public override CommandType CommandType
    {
        get => _inner.CommandType;
        set => _inner.CommandType = value;
    }

    public override bool DesignTimeVisible
    {
        get => _inner.DesignTimeVisible;
        set => _inner.DesignTimeVisible = value;
    }

    public override UpdateRowSource UpdatedRowSource
    {
        get => _inner.UpdatedRowSource;
        set => _inner.UpdatedRowSource = value;
    }

    [AllowNull]
    protected override DbConnection DbConnection
    {
        get => _connection;
        set
        {
            if (value is RecordingDbConnection recording)
                _inner.Connection = recording.InnerConnection;
            else
                _inner.Connection = value;
        }
    }

    protected override DbParameterCollection DbParameterCollection => _parameters;

    protected override DbTransaction? DbTransaction
    {
        get => _transaction;
        set
        {
            _transaction = value;
            _inner.Transaction = value is RecordingDbTransaction recording
                ? recording.Inner
                : value;
        }
    }

    public override void Cancel() => _inner.Cancel();
    public override int ExecuteNonQuery() => ExecuteLogged(_inner.ExecuteNonQuery);

    public override async Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
    {
        Record();
        return await _inner.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    public override object? ExecuteScalar() => ExecuteLogged(_inner.ExecuteScalar);

    public override async Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
    {
        Record();
        return await _inner.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false);
    }

    public override void Prepare() => _inner.Prepare();
    public override Task PrepareAsync(CancellationToken cancellationToken) => _inner.PrepareAsync(cancellationToken);
    protected override DbParameter CreateDbParameter() => _inner.CreateParameter();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
    {
        Record();
        return _inner.ExecuteReader(behavior);
    }

    protected override async Task<DbDataReader> ExecuteDbDataReaderAsync(
        CommandBehavior behavior,
        CancellationToken cancellationToken)
    {
        Record();
        return await _inner.ExecuteReaderAsync(behavior, cancellationToken).ConfigureAwait(false);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }

    private T ExecuteLogged<T>(Func<T> operation)
    {
        Record();
        return operation();
    }

    private void Record()
    {
        string normalized = string.Join(
            " ",
            CommandText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        _trace.Add("SQL " + normalized);
    }
}

internal sealed class RecordingDbParameterCollection : DbParameterCollection
{
    private readonly DbParameterCollection _inner;

    public RecordingDbParameterCollection(DbParameterCollection inner)
    {
        _inner = inner;
    }

    public override int Count => _inner.Count;
    public override object SyncRoot => _inner.SyncRoot;
    public override bool IsFixedSize => _inner.IsFixedSize;
    public override bool IsReadOnly => _inner.IsReadOnly;
    public override bool IsSynchronized => _inner.IsSynchronized;

    public override int Add(object value) => _inner.Add(value);
    public override void AddRange(Array values) => _inner.AddRange(values);
    public override void Clear() => _inner.Clear();
    public override bool Contains(object value) => _inner.Contains(value);
    public override bool Contains(string value) => _inner.Contains(value);
    public override void CopyTo(Array array, int index) => _inner.CopyTo(array, index);
    public override System.Collections.IEnumerator GetEnumerator() => _inner.GetEnumerator();
    public override int IndexOf(object value) => _inner.IndexOf(value);
    public override int IndexOf(string parameterName) => _inner.IndexOf(parameterName);
    public override void Insert(int index, object value) => _inner.Insert(index, value);
    public override void Remove(object value) => _inner.Remove(value);
    public override void RemoveAt(int index) => _inner.RemoveAt(index);
    public override void RemoveAt(string parameterName) => _inner.RemoveAt(parameterName);
    protected override DbParameter GetParameter(int index) => _inner[index];
    protected override DbParameter GetParameter(string parameterName) => _inner[parameterName];
    protected override void SetParameter(int index, DbParameter value) => _inner[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value) => _inner[parameterName] = value;
}
