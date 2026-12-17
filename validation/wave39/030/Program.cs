using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private const int UserShopItemType = 71;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private static void CheckValues(RecordedCommand command, string message, params object?[] expected)
    {
        Check(command.Parameters.SequenceEqual(expected),
            message + " (actual: " + string.Join(", ", command.Parameters.Select(value => value?.ToString() ?? "<null>")) + ")");
    }

    private static void Main()
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MySqlUserShopDB.pas"));
        string statementSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MySqlDataBase.pas"));
        CheckSourceAnchors(source, statementSource);
        TestShopQueriesAndNullMapping();
        TestItemQueriesAndMapping();
        TestAddItemAndStepSemantics();
        TestTransactionRollbackAndLookupParity();
        TestDeleteTransactions();
        TestMoneyTotalsAndExpiry();
        Console.WriteLine("MySqlUserShopDB Wave39/030 fake-ADO.NET compatibility checks passed.");
    }

    private static void CheckSourceAnchors(string source, string statementSource)
    {
        Check(source.Contains("SGetAllShopQueryField =", StringComparison.Ordinal) &&
              source.Contains("(A.IsBusiness >= ?) and (A.IsBusiness <= ?)", StringComparison.Ordinal),
            "Delphi prepared shop queries enforce IsBusiness 0..1");
        Check(source.Contains("SGetShopItemWhere =", StringComparison.Ordinal) &&
              source.Contains("(B.IsBusiness >= ?) and (B.IsBusiness <= ?)", StringComparison.Ordinal),
            "Delphi prepared item queries enforce shop IsBusiness 0..1");
        Check(source.Contains("if FStatementInsertUserShopItem.Step then", StringComparison.Ordinal) &&
              source.Contains("Owner.SaveItemToDB(@ShopItem.UserItem, ShopID, USERSHOP_ITEM_TYPE, ItemID);", StringComparison.Ordinal),
            "Delphi saves payload whenever the insert statement executes successfully");

        string step = Slice(statementSource,
            "function TMySqlStatement.Step: Boolean;",
            "function TMySqlStatement.GetAffectedRows: Integer;");
        Check(step.Contains("Result := True;", StringComparison.Ordinal) &&
              statementSource.Contains("function TMySqlStatement.GetAffectedRows: Integer;", StringComparison.Ordinal),
            "Delphi Step success is independent from affected rows");
        string getBool = Slice(statementSource,
            "function TMySqlStatement.GetColumnValueBool",
            "function TMySqlStatement.GetColumnValueDateTime");
        Check(getBool.Contains("Result := PBoolean(BindValue.Buf)^;", StringComparison.Ordinal),
            "Delphi Boolean accessor reads the low byte of the bound field");
        string getDate = Slice(statementSource,
            "function TMySqlStatement.GetColumnValueDateTime",
            "function TMySqlStatement.GetColumnValueDouble");
        Check(getDate.Contains("Result := 0;", StringComparison.Ordinal) &&
              getDate.Contains("not FFieldNullValues[Index]", StringComparison.Ordinal),
            "Delphi NULL date returns TDateTime zero");
        string bindText = Slice(statementSource,
            "function TMySqlStatement.BindParamText",
            "function TMySqlStatement.OrderBindParamBool");
        Check(bindText.Contains("IsNull^ := nil;", StringComparison.Ordinal) &&
              bindText.Contains("BufLen^ := Length(S);", StringComparison.Ordinal),
            "Delphi BindParamText binds an empty/nil AnsiString as non-NULL length zero");
    }

    private static string Slice(string text, string startMarker, string endMarker)
    {
        int start = text.IndexOf(startMarker, StringComparison.Ordinal);
        if (start < 0) return string.Empty;
        int end = text.IndexOf(endMarker, start, StringComparison.Ordinal);
        return end < 0 ? text[start..] : text[start..end];
    }

    private static void TestShopQueriesAndNullMapping()
    {
        string[] columns = ["ShopID", "HumanName", "ShopName", "IsBusiness", "CreateDate", "CareValue", "Sell", "Sold", "Storage"];

        var initDb = new FakeDatabase();
        var initHost = new TestHost();
        using (var db = new MySqlUserShopDB(initDb.Connect, initHost, UserShopItemType))
        {
            db.Initialize();
            Check(initDb.Commands.Count == 1 &&
                  initDb.Commands[0].CommandText == "UPDATE UserShop SET IsBusiness = 0",
                "default initialization closes every shop");
        }

        var database = new FakeDatabase();
        var host = new TestHost();
        using var shopDb = new MySqlUserShopDB(database.Connect, host, UserShopItemType);
        shopDb.Initialize(closeAllShops: false);
        Check(database.Commands.Count == 0, "Initialize(false) is the explicit test-host no-reset path");

        database.Reader = _ => Table(columns, new object?[9]);
        IReadOnlyList<UserShopRecord> rows = shopDb.GetAllShops(0);
        Check(rows.Count == 1, "shop query returns the fake NULL row");
        Check(rows[0] is { ShopId: 0, MasterName: "", ShopName: "", IsBusiness: false, CareValue: 0,
                SellItemCount: 0, SoldItemCount: 0, StorageItemCount: 0 } &&
              rows[0].CreateDate == DateTime.FromOADate(0),
            "shop NULL columns map to Delphi zero, false, and empty strings");
        RecordedCommand query = database.Commands[^1];
        Check(query.CommandText.Contains("AND A.IsBusiness>=0 AND A.IsBusiness<=1", StringComparison.Ordinal) &&
              query.CommandText.Contains("ORDER BY SellItemCount DESC LIMIT 8 OFFSET 0", StringComparison.Ordinal),
            "no-keyword offline-open shop query applies the prepared IsBusiness 0..1 range");
        CheckValues(query, "shop range parameters");

        database.Commands.Clear();
        host.OfflineCloseMyShop = true;
        _ = shopDb.GetAllShops(0);
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND A.IsBusiness=1", StringComparison.Ordinal) &&
              query.Parameters.Length == 0,
            "offline-closed shop query restricts business to 1");

        database.Commands.Clear();
        host.OfflineCloseMyShop = false;
        _ = shopDb.GetAllShops(8, "shop", searchHumanName: false, sortType: 2);
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND A.ShopName LIKE @p0", StringComparison.Ordinal) &&
              !query.CommandText.Contains("AND A.IsBusiness", StringComparison.Ordinal) &&
              query.CommandText.Contains("ORDER BY SelledItemCount DESC LIMIT 8 OFFSET 8", StringComparison.Ordinal),
            "dynamic keyword shop query does not add an offline-open business range");
        CheckValues(query, "keyword shop parameter", "%shop%");

        database.Commands.Clear();
        host.OfflineCloseMyShop = true;
        _ = shopDb.GetAllShops(0, "owner", searchHumanName: true, sortType: 4);
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND A.HumanName LIKE @p0", StringComparison.Ordinal) &&
              query.CommandText.Contains("AND A.IsBusiness=1", StringComparison.Ordinal) &&
              query.CommandText.Contains("ORDER BY CareValue DESC", StringComparison.Ordinal),
            "keyword shop query combines human-name search and offline-closed restriction");

        database.Commands.Clear();
        host.OfflineCloseMyShop = false;
        Check(shopDb.GetAllShops(0, sortType: 99).Count == 0 && database.Commands.Count == 0,
            "unknown no-keyword sort exits before executing a statement");
        _ = shopDb.GetAllShops(0, keyword: "shop", sortType: 99);
        Check(!database.Commands[^1].CommandText.Contains(" ORDER BY ", StringComparison.Ordinal),
            "dynamic keyword query leaves unsupported sort values unordered");

        database.Commands.Clear();
        database.Scalar = _ => 4L;
        Check(shopDb.GetAllShopCount() == 4, "shop count returns the scalar result");
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND IsBusiness>=0 AND IsBusiness<=1", StringComparison.Ordinal),
            "no-keyword shop count enforces IsBusiness 0..1");
        CheckValues(query, "shop count range parameters");
        database.Scalar = _ => 0xFFFF_FFFFUL;
        Check(shopDb.GetAllShopCount() == -1,
            "shop count scalar preserves Delphi low-32-bit integer conversion");

        database.Commands.Clear();
        host.OfflineCloseMyShop = true;
        _ = shopDb.GetAllShopCount();
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND IsBusiness=1", StringComparison.Ordinal) &&
              query.Parameters.Length == 0,
            "offline-closed shop count restricts business to 1");

        database.Commands.Clear();
        host.OfflineCloseMyShop = false;
        _ = shopDb.GetAllShopCount("shop");
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND ShopName LIKE @p0", StringComparison.Ordinal) &&
              !query.CommandText.Contains("IsBusiness", StringComparison.Ordinal),
            "dynamic keyword shop count follows Delphi and omits offline-open range");
        CheckValues(query, "keyword shop count parameter", "%shop%");

        database.Commands.Clear();
        database.Reader = _ => Table(
            ["ShopID", "HumanName", "ShopName", "IsBusiness", "CreateDate", "CareValue"],
            [4294967295U, "owner", "shop", 256, DBNull.Value, 9]);
        IReadOnlyList<UserShopRecord> extended = shopDb.GetAllShopsEx();
        Check(extended.Count == 1 && extended[0] is { ShopId: -1, MasterName: "owner", IsBusiness: false, CareValue: 9 } &&
              extended[0].CreateDate == DateTime.FromOADate(0),
            "low-width integer and Boolean mappings preserve Delphi bit semantics");

        var lookupDb = new FakeDatabase
        {
            FailOnReadCall = 2,
            Reader = _ => Table(columns,
                [1, "owner", "first", 1, new DateTime(2025, 1, 2), 3, 4, 5, 6],
                [2, "owner", "second", 0, new DateTime(2025, 1, 3), 7, 8, 9, 10])
        };
        using var lookupShop = new MySqlUserShopDB(lookupDb.Connect, new TestHost(), UserShopItemType);
        lookupShop.Initialize(closeAllShops: false);
        UserShopRecord? firstShop = lookupShop.GetShopInfo("owner");
        Check(firstShop is { ShopId: 1, ShopName: "first" },
            "single-shop lookup fetches only the first row and disposes the reader");
        CheckValues(lookupDb.Commands[^1], "shop info lookup parameter", "owner");
    }

    private static void TestItemQueriesAndMapping()
    {
        string[] itemColumns =
        [
            "ShopID", "ItemID", "MoneyType", "ItemType", "IsAllowSell", "ItemPrice",
            "CreateDate", "IsGetMoney", "BuyerName", "ShopName", "HumanName"
        ];
        var database = new FakeDatabase();
        var host = new TestHost { LoadedItem = new object() };
        host.Loader = (connection, _, _, _, _) =>
        {
            Check(connection is FakeConnection fake && fake.ActiveReaders == 0,
                "host payload load runs after the metadata reader is disposed");
            return host.LoadedItem;
        };
        using var shopDb = new MySqlUserShopDB(database.Connect, host, UserShopItemType);
        shopDb.Initialize(closeAllShops: false);

        database.Reader = _ => Table(itemColumns, new object?[11]);
        IReadOnlyList<UserShopItemRecord> items = shopDb.GetSellItems(false, 0, humanName: "owner");
        Check(items.Count == 1 && items[0] is
              {
                  ShopId: 0, ItemId: 0, MoneyType: 0, ItemType: 0, AllowSell: 0, Price: 0,
                  GetMoney: false, BuyerName: "", ShopName: "", MasterName: ""
              } &&
              items[0].CreateDate == DateTime.FromOADate(0) &&
              ReferenceEquals(items[0].UserItem, host.LoadedItem),
            "item NULL fields map to defaults and payload loads from the supplied connection");
        RecordedCommand query = database.Commands[^1];
        Check(query.CommandText.Contains("A.IsAllowSell=1", StringComparison.Ordinal) &&
              query.CommandText.Contains("B.IsBusiness>=0 AND B.IsBusiness<=1", StringComparison.Ordinal) &&
              query.CommandText.Contains("ORDER BY A.ItemPrice LIMIT 5 OFFSET 0", StringComparison.Ordinal),
            "prepared public selling query contains status and IsBusiness 0..1 filters");
        CheckValues(query, "prepared selling page parameters", 0, (byte)255, 0, 6, 0, int.MaxValue, "owner");
        Check(host.LoadCalls is [{ ActiveReaders: 0, ShopId: 0, ItemType: UserShopItemType, ItemId: 0 }],
            "payload loader receives configured item type after reader disposal");

        database.Commands.Clear();
        _ = shopDb.GetSellItems(true, 0);
        Check(database.Commands[^1].CommandText.Contains("(A.IsAllowSell>=1 AND A.IsAllowSell<=2)",
                StringComparison.Ordinal),
            "owner selling page includes statuses 1 and 2");

        database.Commands.Clear();
        _ = shopDb.GetSellItems(false, 0, shopItemType: ShopItemType.Sold);
        Check(database.Commands[^1].CommandText.Contains("LENGTH(IFNULL(A.BuyerName,''))>0", StringComparison.Ordinal) &&
              !database.Commands[^1].CommandText.Contains("A.IsAllowSell=", StringComparison.Ordinal),
            "sold query filters only by a recorded buyer");

        database.Commands.Clear();
        _ = shopDb.GetSellItems(false, 0, shopItemType: ShopItemType.Storage);
        Check(database.Commands[^1].CommandText.Contains("A.IsAllowSell=0", StringComparison.Ordinal) &&
              database.Commands[^1].CommandText.Contains("LENGTH(IFNULL(A.BuyerName,''))=0", StringComparison.Ordinal),
            "storage query selects unsold storage rows");

        database.Commands.Clear();
        _ = shopDb.GetSellItems(false, 0, shopItemType: ShopItemType.SellingAndStorage);
        Check(!database.Commands[^1].CommandText.Contains("A.IsAllowSell=", StringComparison.Ordinal) &&
              database.Commands[^1].CommandText.Contains("LENGTH(IFNULL(A.BuyerName,''))=0", StringComparison.Ordinal),
            "selling-and-storage query only requires an empty buyer");

        database.Commands.Clear();
        _ = shopDb.GetSellItems(false, 7, "owner", "blade", 2, 3, 100, 500, 1);
        query = database.Commands[^1];
        Check(query.CommandText.Contains("A.ItemType=@p0", StringComparison.Ordinal) &&
              query.CommandText.Contains("A.MoneyType=@p1", StringComparison.Ordinal) &&
              query.CommandText.Contains("(A.ItemDBName LIKE @p4 OR A.ItemName LIKE @p4)", StringComparison.Ordinal) &&
              !query.CommandText.Contains("IsBusiness", StringComparison.Ordinal) &&
              query.CommandText.Contains("ORDER BY A.ItemPrice DESC LIMIT 5 OFFSET 7", StringComparison.Ordinal),
            "dynamic keyword page applies filters, descending price sort, and signed offset");
        CheckValues(query, "keyword page parameters", 2, 3, 100, 500, "%blade%", "owner");

        database.Commands.Clear();
        host.OfflineCloseMyShop = true;
        _ = shopDb.GetSellItems(false, 0, keyword: "blade");
        query = database.Commands[^1];
        Check(query.CommandText.Contains("AND B.IsBusiness=1", StringComparison.Ordinal),
            "offline-closed keyword page restricts business to 1");
        CheckValues(query, "offline keyword parameter", "%blade%");

        database.Commands.Clear();
        host.OfflineCloseMyShop = false;
        _ = shopDb.GetSellItems(false, 0, keyword: "blade", sortType: 2);
        Check(!database.Commands[^1].CommandText.Contains(" ORDER BY ", StringComparison.Ordinal),
            "dynamic keyword page leaves unsupported sort values unordered");

        database.Commands.Clear();
        _ = shopDb.GetSellItems(false, 0, sortType: 9);
        Check(database.Commands[^1].CommandText.Contains("ORDER BY A.ItemPrice DESC LIMIT 5 OFFSET 0", StringComparison.Ordinal),
            "prepared page treats every non-zero sort value as descending");

        database.Commands.Clear();
        host.LoadCalls.Clear();
        database.Reader = _ => Table(itemColumns);
        Check(shopDb.GetSellItems(false, 0).Count == 0 && host.LoadCalls.Count == 0,
            "empty item result returns empty without loading payloads");

        var countDb = new FakeDatabase { Scalar = _ => 7L };
        var countHost = new TestHost();
        using var countShop = new MySqlUserShopDB(countDb.Connect, countHost, UserShopItemType);
        countShop.Initialize(closeAllShops: false);
        Check(countShop.GetSellItemsCount(false) == 7, "prepared count scalar is returned");
        query = countDb.Commands[^1];
        Check(query.CommandText.Contains("(A.IsAllowSell>=1 AND A.IsAllowSell<=2)", StringComparison.Ordinal) &&
              query.CommandText.Contains("B.IsBusiness>=0 AND B.IsBusiness<=1", StringComparison.Ordinal),
            "prepared public count includes statuses 1..2 and IsBusiness 0..1 exactly as Delphi");
        CheckValues(query, "prepared count parameters", 0, (byte)255, 0, 6, 0, int.MaxValue);
        countDb.Scalar = _ => 0x1_0000_0000UL;
        Check(countShop.GetSellItemsCount(false) == 0,
            "item count scalar preserves Delphi low-32-bit integer conversion");

        countDb.Commands.Clear();
        _ = countShop.GetSellItemsCount(false, keyword: "blade");
        query = countDb.Commands[^1];
        Check(query.CommandText.Contains("A.IsAllowSell=1", StringComparison.Ordinal) &&
              !query.CommandText.Contains("A.ItemType>=", StringComparison.Ordinal) &&
              !query.CommandText.Contains("IsBusiness", StringComparison.Ordinal),
            "dynamic public count uses status 1 without prepared range defaults");
        CheckValues(query, "keyword count parameter", "%blade%");

        countDb.Commands.Clear();
        countHost.OfflineCloseMyShop = true;
        _ = countShop.GetSellItemsCount(false);
        query = countDb.Commands[^1];
        Check(query.CommandText.Contains("AND B.IsBusiness=1", StringComparison.Ordinal) &&
              query.Parameters.Length == 6,
            "offline-closed prepared count restricts business to 1");

        countDb.Commands.Clear();
        _ = countShop.GetSellItemsCount(true, keyword: "blade");
        Check(countDb.Commands[^1].CommandText.Contains("(A.IsAllowSell>=1 AND A.IsAllowSell<=2)",
                StringComparison.Ordinal),
            "owner dynamic count accepts statuses 1 and 2");

        string[] makeColumns =
        [
            "ShopID", "ItemID", "MoneyType", "ItemType", "IsAllowSell", "ItemPrice", "CreateDate",
            "IsGetMoney", "BuyerName", "ShopName", "HumanName", "MakeIndex", "DBIndex", "IsBind",
            "BindOption", "Dura"
        ];
        var makeDb = new FakeDatabase
        {
            FailOnReadCall = 2,
            Reader = _ => Table(makeColumns,
                [21, 22, 3, 4, 1, 555, DBNull.Value, true, "buyer", "shop", "owner", 123, 700, 256, 6, 321],
                [99, 99, 0, 0, 0, 0, DBNull.Value, false, "", "", "", 123, 0, 0, 0, 0])
        };
        using var makeShop = new MySqlUserShopDB(makeDb.Connect, new TestHost(), UserShopItemType);
        makeShop.Initialize(closeAllShops: false);
        bool found = makeShop.GetHumanItemWithMakeIndex(false, "", ShopItemType.Selling, 123, out var result);
        Check(found && result is
              {
                  ShopId: 21, ItemId: 22, MoneyType: 3, ItemType: 4, Price: 555,
                  GetMoney: true, BuyerName: "buyer", ShopName: "shop", MasterName: "owner",
                  MakeIndex: 123, ItemIndex: 700, IsBind: false, BindOption: 6, Durability: 321
              } && result.CreateDate == DateTime.FromOADate(0),
            "make-index lookup fetches only the first row and maps Delphi bit/date defaults");
        query = makeDb.Commands[^1];
        Check(query.CommandText.Contains("A.IsAllowSell>=@p0 AND A.IsAllowSell<=@p1", StringComparison.Ordinal) &&
              query.CommandText.Contains("B.IsBusiness>=@p2 AND B.IsBusiness<=@p3", StringComparison.Ordinal) &&
              query.CommandText.Contains("C.MakeIndex=@p4", StringComparison.Ordinal),
            "make-index selling query applies status, business, and make-index filters");
        CheckValues(query, "make-index selling parameters", 1, 1, 0, 1, 123);

        var emptyMakeDb = new FakeDatabase { Reader = _ => Table(makeColumns) };
        using var emptyMakeShop = new MySqlUserShopDB(emptyMakeDb.Connect, new TestHost(), UserShopItemType);
        emptyMakeShop.Initialize(closeAllShops: false);
        Check(!emptyMakeShop.GetHumanItemWithMakeIndex(false, "owner", ShopItemType.Selling, 999, out var missing) &&
              missing is null,
            "empty make-index result returns false and null");
    }

    private static void TestAddItemAndStepSemantics()
    {
        var updateDb = new FakeDatabase { NonQuery = _ => 0 };
        var updateHost = new TestHost();
        using var updateShop = new MySqlUserShopDB(updateDb.Connect, updateHost, UserShopItemType);
        updateShop.Initialize(closeAllShops: false);
        Check(updateShop.RenameShop(7, null!) &&
              updateShop.SetHumanBusiness("owner", true) &&
              updateShop.UpdateItem(8, 9, 2, 1, 3, 500) &&
              updateShop.BuyItem(8, 9, "buyer") &&
              updateShop.GetMoneyItem(8, 9),
            "conditional statements report Step success even with zero matched rows");
        CheckValues(updateDb.Commands[0], "nil shop name binds empty string", "", 7);
        CheckValues(updateDb.Commands[1], "business update parameter order", true, "owner");
        CheckValues(updateDb.Commands[2], "item update parameter order", 2, 1, 3, 500, 8, 9);
        CheckValues(updateDb.Commands[3], "purchase parameter order", "buyer", 8, 9);
        CheckValues(updateDb.Commands[4], "payout parameter order", 8, 9);
        Check(updateDb.Commands[2].CommandText.Contains("WHERE LENGTH(IFNULL(BuyerName,''))=0 AND ShopID=@p4 AND ItemID=@p5",
                  StringComparison.Ordinal) &&
              updateDb.Commands[3].CommandText.Contains("SET CreateDate=CURRENT_TIMESTAMP,BuyerName=@p0", StringComparison.Ordinal) &&
              updateDb.Commands[3].CommandText.Contains("WHERE LENGTH(IFNULL(BuyerName,''))=0", StringComparison.Ordinal) &&
              updateDb.Commands[4].CommandText.Contains("SET IsGetMoney=1 WHERE LENGTH(IFNULL(BuyerName,''))>0", StringComparison.Ordinal),
            "ownership and payout updates preserve the source conditional SQL");
        Check(updateDb.Transactions.Count == 0, "single statements do not open transactions");

        var addDb = new FakeDatabase { Scalar = _ => 42L, NonQuery = _ => 0 };
        var addHost = new TestHost
        {
            CustomNameValue = "custom",
            ProcessedName = "processed"
        };
        using var addShop = new MySqlUserShopDB(addDb.Connect, addHost, UserShopItemType);
        addShop.Initialize(closeAllShops: false);
        DateTime created = new(2025, 2, 3, 4, 5, 6);
        object payload = new();
        var item = new UserShopItemRecord
        {
            ItemType = 2,
            CreateDate = created,
            AllowSell = 1,
            MoneyType = 3,
            Price = 900,
            GetMoney = true,
            BuyerName = null!,
            UserItem = payload
        };
        Check(addShop.AddItem(8, item, null!), "insert Step success still saves payload and commits");
        Check(item.ShopId == 8 && item.ItemId == 42, "committed add assigns generated IDs to the item");
        RecordedCommand insert = addDb.Commands.Single(command => command.CommandText.StartsWith("INSERT INTO UserShopItem", StringComparison.Ordinal));
        CheckValues(insert, "insert maps columns and normalizes nil strings",
            8, 42, (byte)2, created, (byte)1, (byte)3, 900, true, "", "", "processed");
        Check(insert.Transaction is not null &&
              addHost.SaveCalls is [{ ActiveReaders: 0, ShopId: 8, ItemType: UserShopItemType, ItemId: 42 } save] &&
              ReferenceEquals(save.Connection, insert.Connection) &&
              ReferenceEquals(save.Transaction, insert.Transaction) &&
              save.UserItem == payload,
            "payload save shares the insert connection and transaction");
        FakeTransaction addTx = addDb.Transactions.Single();
        Check(addTx.Committed && addTx.RollbackAttempts == 0 && addTx.Disposed,
            "successful insert commits and disposes its transaction");

        var saveFailDb = new FakeDatabase { Scalar = _ => 43L, NonQuery = _ => 0 };
        var saveFailHost = new TestHost { ThrowOnSaveItem = true };
        using var saveFailShop = new MySqlUserShopDB(saveFailDb.Connect, saveFailHost, UserShopItemType);
        saveFailShop.Initialize(closeAllShops: false);
        var failedItem = new UserShopItemRecord { UserItem = new object() };
        Check(!saveFailShop.AddItem(9, failedItem, "failed") &&
              failedItem.ShopId == 0 && failedItem.ItemId == 0,
            "payload failure rolls back and leaves caller IDs untouched");
        FakeTransaction failedAddTx = saveFailDb.Transactions.Single();
        Check(!failedAddTx.Committed && failedAddTx.RolledBack && failedAddTx.Disposed &&
              saveFailHost.Errors.SequenceEqual(["simulated payload failure"]),
            "payload failure reports the original error after rollback");

        var insertFailDb = new FakeDatabase
        {
            Scalar = _ => 44L,
            NonQuery = _ => throw new InvalidOperationException("duplicate key")
        };
        var insertFailHost = new TestHost();
        using var insertFailShop = new MySqlUserShopDB(insertFailDb.Connect, insertFailHost, UserShopItemType);
        insertFailShop.Initialize(closeAllShops: false);
        Check(!insertFailShop.AddItem(10, new UserShopItemRecord(), "duplicate") &&
              insertFailHost.SaveCalls.Count == 0 &&
              insertFailDb.Transactions.Single().RolledBack,
            "concurrent duplicate-key insert rolls back before saving payload");

        var commitFailDb = new FakeDatabase { Scalar = _ => 45L, NonQuery = _ => 0, ThrowOnCommit = true };
        var commitFailHost = new TestHost();
        using var commitFailShop = new MySqlUserShopDB(commitFailDb.Connect, commitFailHost, UserShopItemType);
        commitFailShop.Initialize(closeAllShops: false);
        Check(!commitFailShop.AddItem(11, new UserShopItemRecord(), "commit-fail") &&
              commitFailDb.Transactions.Single().RollbackAttempts == 1,
            "commit failure attempts rollback and reports failure");

        var beginFailDb = new FakeDatabase { BeginTransactionException = new InvalidOperationException("begin failed") };
        var beginFailHost = new TestHost();
        using var beginFailShop = new MySqlUserShopDB(beginFailDb.Connect, beginFailHost, UserShopItemType);
        beginFailShop.Initialize(closeAllShops: false);
        Check(!beginFailShop.AddItem(12, new UserShopItemRecord(), "begin-fail") &&
              beginFailDb.BeginAttempts == 1 && beginFailHost.Errors.Count == 1,
            "AddItem handles transaction-begin failure without throwing");

        var wrappedIdDb = new FakeDatabase { Scalar = _ => ulong.MaxValue, NonQuery = _ => 0 };
        using var wrappedIdShop = new MySqlUserShopDB(wrappedIdDb.Connect, new TestHost(), UserShopItemType);
        wrappedIdShop.Initialize(closeAllShops: false);
        var wrappedItem = new UserShopItemRecord();
        Check(wrappedIdShop.AddItem(13, wrappedItem, "wrapped") && wrappedItem.ItemId == -1,
            "AddItem scalar preserves Delphi low-32-bit integer conversion");
    }

    private static void TestTransactionRollbackAndLookupParity()
    {
        var renameDb = new FakeDatabase { NonQuery = _ => 0 };
        var renameHost = new TestHost();
        using var renameShop = new MySqlUserShopDB(renameDb.Connect, renameHost, UserShopItemType);
        renameShop.Initialize(closeAllShops: false);
        Check(renameShop.RenameHuman("old", "new"), "human rename commits both conditional updates");
        Check(renameDb.Commands.Count == 2 &&
              renameDb.Commands.All(command => command.Transaction is not null &&
                  ReferenceEquals(command.Transaction, renameDb.Commands[0].Transaction)),
            "human rename uses one transaction for shop owner and buyer names");
        CheckValues(renameDb.Commands[0], "shop owner rename parameters", "new", "old");
        CheckValues(renameDb.Commands[1], "buyer rename parameters", "new", "old");
        Check(renameDb.Transactions.Single() is { Committed: true, RollbackAttempts: 0, Disposed: true },
            "human rename transaction commits");

        var renameFailDb = new FakeDatabase
        {
            NonQuery = command => command.CommandText.StartsWith("UPDATE UserShopItem", StringComparison.Ordinal)
                ? throw new InvalidOperationException("buyer rename failed")
                : 0
        };
        var renameFailHost = new TestHost();
        using var renameFailShop = new MySqlUserShopDB(renameFailDb.Connect, renameFailHost, UserShopItemType);
        renameFailShop.Initialize(closeAllShops: false);
        Check(!renameFailShop.RenameHuman("old", "new") &&
              renameFailDb.Transactions.Single().RolledBack &&
              renameFailHost.Errors.SequenceEqual(["buyer rename failed"]),
            "second rename failure rolls back owner update");

        var renameBeginDb = new FakeDatabase { BeginTransactionException = new InvalidOperationException("begin failed") };
        var renameBeginHost = new TestHost();
        using var renameBeginShop = new MySqlUserShopDB(renameBeginDb.Connect, renameBeginHost, UserShopItemType);
        renameBeginShop.Initialize(closeAllShops: false);
        Check(!renameBeginShop.RenameHuman("old", "new") &&
              renameBeginDb.Commands.Count == 0 && renameBeginHost.Errors.SequenceEqual(["begin failed"]),
            "human rename catches transaction-begin failure and reports false");
    }

    private static void TestDeleteTransactions()
    {
        string[] detailTables =
        [
            "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
            "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items"
        ];

        var deleteItemDb = new FakeDatabase { NonQuery = _ => 0 };
        var deleteItemHost = new TestHost();
        using var deleteItemShop = new MySqlUserShopDB(deleteItemDb.Connect, deleteItemHost, UserShopItemType);
        deleteItemShop.Initialize(closeAllShops: false);
        Check(deleteItemShop.DeleteItem(8, 43), "zero-row delete statements still complete Step success");
        Check(deleteItemDb.Commands.Count == 10, "item delete executes nine detail deletes plus metadata");
        for (int index = 0; index < detailTables.Length; index++)
        {
            RecordedCommand command = deleteItemDb.Commands[index];
            Check(command.CommandText.StartsWith("DELETE FROM " + detailTables[index] + " ", StringComparison.Ordinal),
                "detail delete table order matches Delphi");
            CheckValues(command, "detail delete item parameters", UserShopItemType, 8, 43);
            Check(command.Transaction is not null, "detail delete participates in transaction");
        }
        RecordedCommand metadataDelete = deleteItemDb.Commands[^1];
        Check(metadataDelete.CommandText == "DELETE FROM UserShopItem WHERE ShopID=@p0 AND ItemID=@p1",
            "item delete removes only the matching metadata row");
        CheckValues(metadataDelete, "metadata delete parameters", 8, 43);
        Check(deleteItemDb.Transactions.Single() is { Committed: true, RollbackAttempts: 0, Disposed: true },
            "item delete commits one shared transaction");

        var deleteShopDb = new FakeDatabase
        {
            NonQuery = command => command.CommandText.StartsWith("DELETE FROM UserShop WHERE", StringComparison.Ordinal)
                ? throw new InvalidOperationException("shop delete failed")
                : 0
        };
        var deleteShopHost = new TestHost();
        using var deleteShop = new MySqlUserShopDB(deleteShopDb.Connect, deleteShopHost, UserShopItemType);
        deleteShop.Initialize(closeAllShops: false);
        Check(!deleteShop.DeleteShop(8) &&
              deleteShopDb.Commands.Count == 11 &&
              deleteShopDb.Transactions.Single().RolledBack &&
              deleteShopHost.Errors.SequenceEqual(["shop delete failed"]),
            "shop delete failure after metadata deletion rolls back the entire transaction");
        CheckValues(deleteShopDb.Commands.Single(command =>
                command.CommandText == "DELETE FROM UserShopItem WHERE ShopID=@p0"),
            "shop item bulk-delete parameters", 8);
        CheckValues(deleteShopDb.Commands[^1], "shop bulk-delete parameters", 8);

        var deleteBeginDb = new FakeDatabase { BeginTransactionException = new InvalidOperationException("begin failed") };
        var deleteBeginHost = new TestHost();
        using var deleteBeginShop = new MySqlUserShopDB(deleteBeginDb.Connect, deleteBeginHost, UserShopItemType);
        deleteBeginShop.Initialize(closeAllShops: false);
        Check(!deleteBeginShop.DeleteItem(8, 43) &&
              deleteBeginDb.Commands.Count == 0 &&
              deleteBeginHost.Errors.SequenceEqual(["begin failed"]),
            "item delete catches transaction-begin failure and reports false");

        var rollbackFailDb = new FakeDatabase
        {
            NonQuery = _ => throw new InvalidOperationException("delete failed"),
            ThrowOnRollback = true
        };
        var rollbackFailHost = new TestHost();
        using var rollbackFailShop = new MySqlUserShopDB(rollbackFailDb.Connect, rollbackFailHost, UserShopItemType);
        rollbackFailShop.Initialize(closeAllShops: false);
        Check(!rollbackFailShop.DeleteShop(8) &&
              rollbackFailDb.Transactions.Single().RollbackAttempts == 1 &&
              rollbackFailHost.Errors.SequenceEqual(["delete failed"]),
            "rollback failure preserves the original database error");
    }

    private static void TestMoneyTotalsAndExpiry()
    {
        var totalsDb = new FakeDatabase
        {
            Reader = _ => Table(
                ["HumanName", "MoneyType", "SumPrice"],
                [DBNull.Value, DBNull.Value, 4_500_000_000L],
                ["owner", 2, 900L],
                ["unsigned", 1, ulong.MaxValue])
        };
        using var totalsShop = new MySqlUserShopDB(totalsDb.Connect, new TestHost(), UserShopItemType);
        totalsShop.Initialize(closeAllShops: false);
        IReadOnlyList<SoldAndUnclaimedTotal> totals = totalsShop.GetSoldAndUnclaimedTotals();
        Check(totals.Count == 3 &&
              totals[0] == new SoldAndUnclaimedTotal("", 0, 4_500_000_000L) &&
              totals[1] == new SoldAndUnclaimedTotal("owner", 2, 900L) &&
              totals[2].SumPrice == -1L,
            "sold/unclaimed aggregation maps NULL defaults and 64-bit sums");
        RecordedCommand totalsQuery = totalsDb.Commands[^1];
        Check(totalsQuery.CommandText.Contains("LENGTH(IFNULL(A.BuyerName,''))>0 AND A.IsGetMoney=0", StringComparison.Ordinal) &&
              totalsQuery.CommandText.Contains("GROUP BY B.HumanName,A.MoneyType ORDER BY B.HumanName", StringComparison.Ordinal),
            "money total query selects only sold, unclaimed rows grouped by master and currency");

        var disabledDb = new FakeDatabase();
        using var disabledShop = new MySqlUserShopDB(disabledDb.Connect, new TestHost(), UserShopItemType);
        disabledShop.Initialize(closeAllShops: false);
        disabledShop.RunExpiryPass();
        Check(disabledDb.Commands.Count == 0, "disabled expiry sweep exits without opening a query");

        string[] expiryColumns =
        [
            "ShopID", "ItemID", "MoneyType", "ItemType", "IsAllowSell", "ItemPrice", "CreateDate",
            "IsGetMoney", "BuyerName", "ShopName", "HumanName", "MakeIndex", "DBIndex", "IsBind",
            "BindOption", "Dura"
        ];
        DateTime created = new(2025, 1, 1, 12, 0, 0);
        var expiryDb = new FakeDatabase
        {
            Reader = _ => Table(expiryColumns,
                [1, 10, 1, 2, 1, 100, created, false, "", "shop", "normal", 101, 500, false, 0, 3],
                [2, 20, 2, 3, 1, 200, created, false, "", "shop", "normal", 102, 501, true, 4, 4],
                [3, 30, 3, 4, 1, 300, created, false, "", "shop", "forbidden", 103, 502, false, 0, 5],
                [4, 40, 4, 5, 1, 400, created, false, "", "shop", "full", 104, 503, false, 0, 6],
                [5, 50, 5, 6, 1, 500, created, false, "", "shop", "normal", 105, 599, false, 0, 7]),
            Scalar = command => command.Parameters.OfType<string>().Contains("full") ? 3 : 0,
            NonQuery = _ => 0
        };
        var expiryHost = new TestHost
        {
            SellItemExpiryEnabled = true,
            SellItemExpiryMinutes = 2,
            MaxStorageItemCount = 3,
            NoStorageBind = option => option == 4,
            StorageForbidden = itemIndex => itemIndex == 502,
            ValidStandardItem = itemIndex => itemIndex != 599,
            NeedsId = itemIndex => itemIndex == 500
        };
        using var expiryShop = new MySqlUserShopDB(expiryDb.Connect, expiryHost, UserShopItemType);
        expiryShop.Initialize(closeAllShops: false);
        expiryDb.Commands.Clear();
        expiryShop.RunExpiryPass();

        RecordedCommand expiryQuery = expiryDb.Commands.Single(command =>
            command.CommandText.StartsWith("SELECT A.ShopID,A.ItemID", StringComparison.Ordinal));
        Check(expiryQuery.CommandText.Contains("A.IsAllowSell=1 AND LENGTH(IFNULL(A.BuyerName,''))=0", StringComparison.Ordinal) &&
              expiryQuery.CommandText.Contains("C.ParentID=A.ShopID AND C.ItemType=1", StringComparison.Ordinal) &&
              expiryQuery.CommandText.Contains("TIMESTAMPDIFF(SECOND,A.CreateDate,CURRENT_TIMESTAMP)>@p0", StringComparison.Ordinal),
            "expiry query selects unsold timed listings with matching payload rows");
        CheckValues(expiryQuery, "expiry age converted from minutes to seconds", 120);

        RecordedCommand[] updates = expiryDb.Commands.Where(command =>
            command.CommandText.StartsWith("UPDATE UserShopItem SET CreateDate=CURRENT_TIMESTAMP,ItemType=", StringComparison.Ordinal)).ToArray();
        Check(updates.Length == 4 && updates.All(command => command.ActiveReaders == 0),
            "expiry sweep closes query reader before updating and skips invalid item");
        Dictionary<int, RecordedCommand> byShop = updates.ToDictionary(command => Convert.ToInt32(command.Parameters[4]));
        CheckValues(byShop[1], "stored expiry status", 2, 0, 1, 100, 1, 10);
        CheckValues(byShop[2], "no-storage bind expires to status 2", 3, 2, 2, 200, 2, 20);
        CheckValues(byShop[3], "storage-forbidden item expires to status 2", 4, 2, 3, 300, 3, 30);
        CheckValues(byShop[4], "full storage expires to status 2", 5, 2, 4, 400, 4, 40);

        RecordedCommand[] capacityCounts = expiryDb.Commands.Where(command =>
            command.CommandText.StartsWith("SELECT COUNT(A.ShopID)", StringComparison.Ordinal)).ToArray();
        Check(capacityCounts.Length == 2 &&
              capacityCounts.All(command => command.CommandText.Contains("A.IsAllowSell=0", StringComparison.Ordinal) &&
                  command.CommandText.Contains("B.IsBusiness>=0 AND B.IsBusiness<=1", StringComparison.Ordinal)),
            "expiry storage capacity uses corrected no-keyword business range and short-circuits earlier rules");
        Check(capacityCounts.Any(command => command.Parameters.OfType<string>().Contains("normal")) &&
              capacityCounts.Any(command => command.Parameters.OfType<string>().Contains("full")),
            "capacity queries run only for rows not already expired by other rules");
        Check(expiryHost.ExpiryLogs is [{ ItemName: "item-500", MakeIndex: 101, MasterName: "normal" }],
            "only identified items stored with zero-row Step success emit the move log");

        expiryHost.SellItemExpiryMinutes = 35_791_395;
        expiryDb.Reader = _ => Table(expiryColumns);
        expiryDb.Commands.Clear();
        expiryShop.RunExpiryPass();
        CheckValues(expiryDb.Commands.Single(),
            "expiry age keeps Delphi's unchecked 32-bit multiplication",
            unchecked(35_791_395 * 60));
    }

    private static DataTable Table(string[] names, params object?[][] rows)
    {
        var table = new DataTable { Locale = CultureInfo.InvariantCulture };
        foreach (string name in names) table.Columns.Add(name, typeof(object));
        foreach (object?[] row in rows)
        {
            DataRow dataRow = table.NewRow();
            for (int index = 0; index < names.Length; index++)
                dataRow[index] = index < row.Length ? row[index] ?? DBNull.Value : DBNull.Value;
            table.Rows.Add(dataRow);
        }
        return table;
    }
}

internal sealed record RecordedCommand(
    string CommandText,
    object?[] Parameters,
    FakeConnection Connection,
    FakeTransaction? Transaction,
    int ActiveReaders);

internal sealed class FakeDatabase
{
    public List<RecordedCommand> Commands { get; } = [];
    public List<FakeTransaction> Transactions { get; } = [];
    public Func<RecordedCommand, int> NonQuery { get; set; } = _ => 0;
    public Func<RecordedCommand, object?> Scalar { get; set; } = _ => null;
    public Func<RecordedCommand, DataTable> Reader { get; set; } = _ => new DataTable();
    public Exception? BeginTransactionException { get; set; }
    public bool ThrowOnCommit { get; set; }
    public bool ThrowOnRollback { get; set; }
    public int? FailOnReadCall { get; set; }
    public int BeginAttempts { get; private set; }

    public DbConnection Connect() => new FakeConnection(this);

    public int ExecuteNonQuery(RecordedCommand command)
    {
        Commands.Add(command);
        return NonQuery(command);
    }

    public object? ExecuteScalar(RecordedCommand command)
    {
        Commands.Add(command);
        return Scalar(command);
    }

    public DbDataReader ExecuteReader(RecordedCommand command)
    {
        Commands.Add(command);
        DataTable table = Reader(command);
        command.Connection.ReaderOpened();
        return new TrackingDataReader(table.CreateDataReader(), command.Connection, FailOnReadCall);
    }

    public DbTransaction BeginTransaction(FakeConnection connection, IsolationLevel isolationLevel)
    {
        BeginAttempts++;
        if (BeginTransactionException is not null) throw BeginTransactionException;
        var transaction = new FakeTransaction(connection, this, isolationLevel);
        Transactions.Add(transaction);
        return transaction;
    }
}

internal sealed class FakeConnection(FakeDatabase database) : DbConnection
{
    private ConnectionState _state = ConnectionState.Closed;
    [AllowNull]
    public override string ConnectionString { get; set; } = "fake";
    public override string Database => "fake";
    public override string DataSource => "fake";
    public override string ServerVersion => "1";
    public override ConnectionState State => _state;
    public int ActiveReaders { get; private set; }

    public override void ChangeDatabase(string databaseName) { }
    public override void Close() => _state = ConnectionState.Closed;
    public override void Open() => _state = ConnectionState.Open;

    public void ReaderOpened() => ActiveReaders++;
    public void ReaderClosed() => ActiveReaders--;

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) =>
        database.BeginTransaction(this, isolationLevel);

    protected override DbCommand CreateDbCommand() => new FakeCommand(database, this);
}

internal sealed class FakeTransaction(FakeConnection connection, FakeDatabase database, IsolationLevel isolationLevel)
    : DbTransaction
{
    public bool Committed { get; private set; }
    public bool RolledBack { get; private set; }
    public bool Disposed { get; private set; }
    public int RollbackAttempts { get; private set; }
    public override IsolationLevel IsolationLevel => isolationLevel;
    protected override DbConnection DbConnection => connection;

    public override void Commit()
    {
        if (Committed || RolledBack) throw new InvalidOperationException("transaction already completed");
        if (database.ThrowOnCommit) throw new InvalidOperationException("simulated commit failure");
        Committed = true;
    }

    public override void Rollback()
    {
        RollbackAttempts++;
        if (database.ThrowOnRollback) throw new InvalidOperationException("simulated rollback failure");
        if (Committed || RolledBack) throw new InvalidOperationException("transaction already completed");
        RolledBack = true;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) Disposed = true;
        base.Dispose(disposing);
    }
}

internal sealed class FakeCommand(FakeDatabase database, FakeConnection connection) : DbCommand
{
    private readonly FakeParameterCollection _parameters = new();
    private FakeTransaction? _transaction;
    [AllowNull]
    public override string CommandText { get; set; } = "";
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; }
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }
    [AllowNull]
    protected override DbConnection DbConnection { get => connection; set => throw new NotSupportedException(); }
    protected override DbParameterCollection DbParameterCollection => _parameters;
    protected override DbTransaction? DbTransaction { get => _transaction; set => _transaction = (FakeTransaction?)value; }

    public override void Cancel() { }
    public override int ExecuteNonQuery() => database.ExecuteNonQuery(Snapshot());
    public override object? ExecuteScalar() => database.ExecuteScalar(Snapshot());
    public override void Prepare() { }
    protected override DbParameter CreateDbParameter() => new FakeParameter();
    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
        database.ExecuteReader(Snapshot());

    private RecordedCommand Snapshot() => new(
        CommandText,
        _parameters.Cast<DbParameter>().Select(parameter => parameter.Value).ToArray(),
        connection,
        _transaction,
        connection.ActiveReaders);
}

internal sealed class TrackingDataReader : DbDataReader
{
    private readonly DataTableReader _inner;
    private readonly FakeConnection _connection;
    private readonly int? _failOnReadCall;
    private int _readCalls;
    private bool _disposed;

    public TrackingDataReader(DataTableReader inner, FakeConnection connection, int? failOnReadCall)
    {
        _inner = inner;
        _connection = connection;
        _failOnReadCall = failOnReadCall;
    }

    public override int Depth => _inner.Depth;
    public override int FieldCount => _inner.FieldCount;
    public override bool HasRows => _inner.HasRows;
    public override bool IsClosed => _inner.IsClosed;
    public override int RecordsAffected => _inner.RecordsAffected;
    public override object this[int ordinal] => _inner[ordinal];
    public override object this[string name] => _inner[name];

    public override bool Read()
    {
        _readCalls++;
        if (_readCalls == _failOnReadCall)
            throw new InvalidOperationException("reader advanced beyond the first row");
        return _inner.Read();
    }

    public override bool NextResult() => _inner.NextResult();
    public override void Close() => CloseCore();
    public override bool GetBoolean(int ordinal) => _inner.GetBoolean(ordinal);
    public override byte GetByte(int ordinal) => _inner.GetByte(ordinal);
    public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) =>
        _inner.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length);
    public override char GetChar(int ordinal) => _inner.GetChar(ordinal);
    public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) =>
        _inner.GetChars(ordinal, dataOffset, buffer, bufferOffset, length);
    public override string GetDataTypeName(int ordinal) => _inner.GetDataTypeName(ordinal);
    public override DateTime GetDateTime(int ordinal) => _inner.GetDateTime(ordinal);
    public override decimal GetDecimal(int ordinal) => _inner.GetDecimal(ordinal);
    public override double GetDouble(int ordinal) => _inner.GetDouble(ordinal);
    public override IEnumerator GetEnumerator() => _inner.GetEnumerator();
    public override Type GetFieldType(int ordinal) => _inner.GetFieldType(ordinal);
    public override float GetFloat(int ordinal) => _inner.GetFloat(ordinal);
    public override Guid GetGuid(int ordinal) => _inner.GetGuid(ordinal);
    public override short GetInt16(int ordinal) => _inner.GetInt16(ordinal);
    public override int GetInt32(int ordinal) => _inner.GetInt32(ordinal);
    public override long GetInt64(int ordinal) => _inner.GetInt64(ordinal);
    public override string GetName(int ordinal) => _inner.GetName(ordinal);
    public override int GetOrdinal(string name) => _inner.GetOrdinal(name);
    public override DataTable? GetSchemaTable() => _inner.GetSchemaTable();
    public override string GetString(int ordinal) => _inner.GetString(ordinal);
    public override object GetValue(int ordinal) => _inner.GetValue(ordinal);
    public override int GetValues(object[] values) => _inner.GetValues(values);
    public override bool IsDBNull(int ordinal) => _inner.IsDBNull(ordinal);

    protected override void Dispose(bool disposing)
    {
        if (disposing) CloseCore();
    }

    private void CloseCore()
    {
        if (_disposed) return;
        _disposed = true;
        _inner.Close();
        _connection.ReaderClosed();
    }
}

internal sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull]
    public override string ParameterName { get; set; } = "";
    [AllowNull]
    public override string SourceColumn { get; set; } = "";
    public override object? Value { get; set; }
    public override bool SourceColumnNullMapping { get; set; }
    public override int Size { get; set; }
    public override void ResetDbType() { }
}

internal sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> _items = [];
    public override int Count => _items.Count;
    public override object SyncRoot => ((ICollection)_items).SyncRoot;
    public override int Add(object value) { _items.Add((DbParameter)value); return _items.Count - 1; }
    public override void AddRange(Array values) { foreach (object? value in values) Add(value!); }
    public override void Clear() => _items.Clear();
    public override bool Contains(object value) => _items.Contains((DbParameter)value);
    public override bool Contains(string value) => IndexOf(value) >= 0;
    public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);
    public override IEnumerator GetEnumerator() => _items.GetEnumerator();
    public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);
    public override int IndexOf(string parameterName) => _items.FindIndex(parameter => parameter.ParameterName == parameterName);
    public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);
    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    protected override DbParameter GetParameter(int index) => _items[index];
    protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];
    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;
    protected override void SetParameter(string parameterName, DbParameter value)
    {
        int index = IndexOf(parameterName);
        if (index < 0) _items.Add(value); else _items[index] = value;
    }
}

internal sealed record LoadCall(
    int ActiveReaders,
    int ShopId,
    int ItemType,
    int ItemId);

internal sealed record SaveCall(
    int ActiveReaders,
    DbConnection Connection,
    DbTransaction Transaction,
    object? UserItem,
    int ShopId,
    int ItemType,
    int ItemId);

internal sealed record ExpiryLog(
    string ItemName,
    int MakeIndex,
    string MasterName);

internal sealed class TestHost : IUserShopDbHost
{
    public bool OfflineCloseMyShop { get; set; }
    public bool SellItemExpiryEnabled { get; set; }
    public int SellItemExpiryMinutes { get; set; }
    public int MaxStorageItemCount { get; set; } = 100;
    public Func<byte, bool> NoStorageBind { get; set; } = _ => false;
    public Func<ushort, bool> StorageForbidden { get; set; } = _ => false;
    public Func<ushort, bool> ValidStandardItem { get; set; } = _ => true;
    public Func<ushort, bool> NeedsId { get; set; } = _ => false;
    public string? CustomNameValue { get; set; }
    public string ProcessedName { get; set; } = "";
    public bool ThrowOnSaveItem { get; set; }
    public object? LoadedItem { get; set; }
    public Func<DbConnection, DbTransaction?, int, int, int, object?>? Loader { get; set; }
    public List<string> Errors { get; } = [];
    public List<LoadCall> LoadCalls { get; } = [];
    public List<SaveCall> SaveCalls { get; } = [];
    public List<ExpiryLog> ExpiryLogs { get; } = [];

    public bool IsNoStorageBindOption(byte bindOption) => NoStorageBind(bindOption);
    public bool IsItemStorageForbidden(ushort itemIndex) => StorageForbidden(itemIndex);
    public bool IsValidStandardItem(ushort itemIndex) => ValidStandardItem(itemIndex);
    public bool NeedsIdentification(ushort itemIndex) => NeedsId(itemIndex);
    public string? GetCustomItemName(object? userItem) => CustomNameValue;
    public string GetStandardItemName(ushort itemIndex) => "item-" + itemIndex.ToString(CultureInfo.InvariantCulture);
    public string ProcessItemName(string name) => ProcessedName;

    public object? LoadItemFromDb(DbConnection connection, DbTransaction? transaction,
        int shopId, int itemType, int itemId)
    {
        int activeReaders = connection is FakeConnection fake ? fake.ActiveReaders : -1;
        LoadCalls.Add(new LoadCall(activeReaders, shopId, itemType, itemId));
        return Loader is null ? LoadedItem : Loader(connection, transaction, shopId, itemType, itemId);
    }

    public void SaveItemToDb(DbConnection connection, DbTransaction transaction,
        object? userItem, int shopId, int itemType, int itemId)
    {
        if (ThrowOnSaveItem) throw new InvalidOperationException("simulated payload failure");
        int activeReaders = connection is FakeConnection fake ? fake.ActiveReaders : -1;
        SaveCalls.Add(new SaveCall(activeReaders, connection, transaction, userItem, shopId, itemType, itemId));
    }

    public void LogExpiredItemMoved(string itemName, int makeIndex, string masterName) =>
        ExpiryLogs.Add(new ExpiryLog(itemName, makeIndex, masterName));
    public void ReportDatabaseError(string message) => Errors.Add(message);
    public (bool IsBind, byte BindOption)? GetItemBind(DbConnection connection, int shopId,
        int itemType, int itemId) => null;
}
