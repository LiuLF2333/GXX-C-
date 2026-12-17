using System.Data.Common;
using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;
using Microsoft.Data.Sqlite;

CheckSourceAnchors();
CheckShopDefaults();
CheckSellItemDefaults();
CheckMakeIndexBusinessParity();
CheckPurchaseConflictsAndTotals();
CheckEmptyResults();
CheckUpdateHumanBusinessParity();
CheckAddAndDeleteItemRollbacks();
CheckDeleteShopRollback();
CheckRenameHumanRollback();
CheckExpiredListingRules();
CheckExpiredStorageCapacity();
CheckExpiredDisabled();

Console.WriteLine("Wave 39/049 SqliteUserShopDB parity checks passed (in-memory SQLite).");

static void CheckSourceAnchors()
{
    string root = AppContext.BaseDirectory;
    string delphi = Normalize(File.ReadAllText(Path.Combine(root, "SqliteUserShopDB.pas")));
    string wrapper = Normalize(File.ReadAllText(Path.Combine(root, "SQLite3DataBase.pas")));
    string candidate = Normalize(File.ReadAllText(Path.Combine(root, "SqliteUserShopDB.candidate.cs")));

    Check(delphi.Contains("FStatementGetAllShop_Count.OrderBindInt(0); FStatementGetAllShop_Count.OrderBindInt(1);",
              StringComparison.Ordinal),
        "Delphi no-keyword shop count binds the 0..1 business range");
    Check(delphi.Contains("sm.OrderBindInt(0); sm.OrderBindInt(255);", StringComparison.Ordinal) &&
          delphi.Contains("sm.OrderBindInt(0); sm.OrderBindInt(6);", StringComparison.Ordinal) &&
          delphi.Contains("sm.OrderBindInt(0); sm.OrderBindInt(High(Integer));", StringComparison.Ordinal),
        "Delphi no-keyword item queries bind ItemType, MoneyType, and price defaults");

    int makeIndexStart = delphi.IndexOf("function TSqliteUserShopDB.DoGetHumanItemWithMakeIndex(",
        StringComparison.Ordinal);
    int makeIndexEnd = delphi.IndexOf("function TSqliteUserShopDB.DoGetUserShopInfo(", makeIndexStart,
        StringComparison.Ordinal);
    Check(makeIndexStart >= 0 && makeIndexEnd > makeIndexStart, "Delphi make-index source range exists");
    string makeIndexSource = delphi[makeIndexStart..makeIndexEnd];
    Check(makeIndexSource.Contains(
              "if IsMyShop then begin sm.OrderBindInt(1); sm.OrderBindInt(2); sm.OrderBindInt(0); sm.OrderBindInt(1); end",
              StringComparison.Ordinal),
        "Delphi own-shop selling make-index lookup still binds IsBusiness 0..1");

    int updateStart = delphi.IndexOf("function TSqliteUserShopDB.DoUpdateHumanBusiness(", StringComparison.Ordinal);
    int runStart = delphi.IndexOf("procedure TSqliteUserShopDB.DoRun", updateStart, StringComparison.Ordinal);
    Check(updateStart >= 0 && runStart > updateStart, "Delphi update-human-business source range exists");
    string updateSource = delphi[updateStart..runStart];
    Check(updateSource.Contains("Result := FStatementUpdateHumanBusiness.Step = SQLITE_ROW;",
              StringComparison.Ordinal),
        "Delphi UpdateHumanBusiness checks SQLITE_ROW even though the statement is an UPDATE");
    Check(wrapper.Contains("Result := SQLite3_Step(FHandle);", StringComparison.Ordinal) &&
          wrapper.Contains("if not (Result in [SQLITE_OK, SQLITE_DONE, SQLITE_ROW]) then ShowError(Result);",
              StringComparison.Ordinal),
        "SQLite wrapper exposes the raw step result");

    Check(delphi.Contains("FStatementGetTimeHasArrivedSellItems.OrderBindInt(g_Config.nMySellShopItemTime * 60);",
              StringComparison.Ordinal),
        "Delphi expiration threshold performs native 32-bit multiplication");
    Check(delphi.Contains(
              "if g_M2DataDB.UserShopDB.UpdateItem(ShopItem.ShopID, ShopItem.ItemID, ShopItem.btItemType, " +
              "ShopItem.btAllowSell, ShopItem.btMoneyType, ShopItem.nPrice) then begin " +
              "if (not IsItemTimeExpired) and (StdItem.NeedIdentify = 1) then",
              StringComparison.Ordinal),
        "Delphi only logs after a successful update and only when the item may enter storage");

    Check(candidate.Contains("unchecked(_options.TimedListingMinutes * 60)", StringComparison.Ordinal) &&
          candidate.Contains("if (updated && store) _options.OnExpiredItemMoved(item);", StringComparison.Ordinal) &&
          candidate.Contains("B.IsBusiness BETWEEN 0 AND 1", StringComparison.Ordinal),
        "candidate contains the parity anchors");
}

static void CheckShopDefaults()
{
    using var fixture = new ShopFixture("shop-defaults");
    SqliteConnection c = fixture.Anchor;
    InsertShop(c, 1, "Zero", "Parity Zero", 0);
    InsertShop(c, 2, "One", "Parity One", 1);
    InsertShop(c, 3, "Two", "Parity Two", 2);
    InsertShop(c, 4, "Negative", "Parity Negative", -1);
    InsertShop(c, 5, "Null", "Parity Null", null);

    IReadOnlyList<SqliteUserShop> defaults = fixture.Database.GetAllShop(0);
    CheckIds(defaults.Select(shop => shop.ShopId), [1, 2], "no-keyword shop query keeps IsBusiness 0..1");
    Check(fixture.Database.GetAllShopCount() == 2, "no-keyword shop count keeps IsBusiness 0..1");
    Check(fixture.Database.GetAllShopEx().Count == 5, "GetAllShopEx remains unfiltered");

    IReadOnlyList<SqliteUserShop> keyword = fixture.Database.GetAllShop(0, "Parity", sortType: 99);
    Check(keyword.Count == 5, "keyword shop query bypasses the prepared business range");
    Check(fixture.Database.GetAllShopCount("Parity") == 5,
        "keyword shop count bypasses the prepared business range");
    Check(fixture.Database.GetAllShop(0, "Zero", keywordIsHumanName: true).Count == 1,
        "keyword human-name lookup finds a shop outside 0..1 when offline hiding is disabled");
    Check(fixture.Database.GetAllShop(0, sortType: 6).Count == 0,
        "unsupported no-keyword shop sort still returns no rows");
    Check(fixture.Database.GetAllShop(0, "Parity", sortType: 6).Count == 5,
        "unsupported keyword shop sort still runs without ordering");

    var onlineOptions = new TestOptions { OfflineCloseShops = true };
    SqliteUserShopDatabase online = fixture.NewDatabase(onlineOptions);
    CheckIds(online.GetAllShop(0).Select(shop => shop.ShopId), [2],
        "offline-close shop query keeps only IsBusiness 1");
    Check(online.GetAllShopCount() == 1, "offline-close shop count keeps only IsBusiness 1");
    CheckIds(online.GetAllShop(0, "Parity", sortType: 99).Select(shop => shop.ShopId), [2],
        "offline-close keyword shop query keeps only IsBusiness 1");
    Check(online.GetAllShopCount("Parity") == 1,
        "offline-close keyword shop count keeps only IsBusiness 1");
    Check(online.GetAllShop(0, "Zero", keywordIsHumanName: true).Count == 0,
        "offline-close keyword lookup hides business 0");
    Check(fixture.Options.Errors.Count == 0 && onlineOptions.Errors.Count == 0,
        "shop range queries do not log database errors");
}

static void CheckSellItemDefaults()
{
    using var fixture = new ShopFixture("sell-item-defaults");
    SqliteConnection c = fixture.Anchor;
    InsertShop(c, 1, "Alice", "Open", 1);
    InsertShop(c, 2, "Closed", "Closed", 0);
    InsertShop(c, 3, "BusinessTwo", "BusinessTwo", 2);
    InsertShop(c, 4, "BusinessNull", "BusinessNull", null);

    InsertListing(c, 1, 1, 0, 0, 0, "ValidBaseline", "Valid baseline");
    InsertListing(c, 1, 2, 255, 6, int.MaxValue, "ValidMax", "Valid max");
    InsertListing(c, 2, 3, 1, 1, 10, "ClosedValid", "Closed valid");
    InsertListing(c, 1, 4, 256, 0, 10, "NeedleTypeHigh", "Needle type high");
    InsertListing(c, 1, 5, -1, 0, 10, "NeedleTypeLow", "Needle type low");
    InsertListing(c, 1, 6, 0, 7, 10, "NeedleMoneyHigh", "Needle money high");
    InsertListing(c, 1, 7, 0, -1, 10, "NeedleMoneyLow", "Needle money low");
    InsertListing(c, 1, 8, 0, null, 10, "NeedleMoneyNull", "Needle money null");
    InsertListing(c, 1, 9, 0, 0, -1, "NeedlePriceLow", "Needle price low");
    InsertListing(c, 1, 10, 0, 0, 2147483648L, "NeedlePriceHigh", "Needle price high");
    InsertListing(c, 1, 11, 0, 0, null, "NeedlePriceNull", "Needle price null");
    InsertListing(c, 3, 12, 0, 0, 10, "NeedleBusinessTwo", "Needle business two");
    InsertListing(c, 4, 13, 0, 0, 10, "NeedleBusinessNull", "Needle business null");

    SqliteUserShopDatabase database = fixture.Database;
    Check(database.GetSellItemsCount(isMyShop: false) == 3,
        "no-keyword item count applies ItemType, MoneyType, price, and business defaults");
    IReadOnlyList<SqliteUserShopItem> defaults = database.GetSellItems(isMyShop: false, startIndex: 0);
    CheckIds(defaults.Select(item => item.ItemId), [1, 2, 3],
        "no-keyword item query excludes malformed dimension and business values");

    Check(database.GetSellItemsCount(isMyShop: false, keyword: "Needle") == 10,
        "keyword item count does not apply prepared default ranges");
    IReadOnlyList<SqliteUserShopItem> keywordPage = database.GetSellItems(isMyShop: false, 0, keyword: "Needle");
    Check(keywordPage.Count == 5, "keyword item query still limits a page to five rows");

    IReadOnlyList<SqliteUserShopItem> malformedMapped = database.GetSellItems(isMyShop: false, 0,
        keyword: "Needle", itemType: 0, moneyType: 0);
    Check(malformedMapped.Count == 5, "keyword query returns malformed, negative, and null price rows");
    SqliteUserShopItem priceHigh = malformedMapped.Single(item => item.ItemId == 10);
    SqliteUserShopItem priceNull = malformedMapped.Single(item => item.ItemId == 11);
    Check(priceHigh.Price == int.MinValue,
        "SQLite 64-bit integer columns truncate to 32 bits like sqlite3_column_int");
    Check(priceNull.Price == 0, "SQLite NULL integer columns map to zero");
    SqliteUserShopItem typeHigh = database.GetSellItems(isMyShop: false, 0, keyword: "Needle",
        itemType: 256).Single();
    Check(typeHigh.ItemId == 4 && typeHigh.ItemType == 0,
        "explicit high ItemType bypasses the prepared range and truncates to byte");

    IReadOnlyList<SqliteUserShopItem> explicitType = database.GetSellItems(isMyShop: false, 0, itemType: 256);
    Check(explicitType.Count == 1 && explicitType[0].ItemId == 4,
        "explicit ItemType overrides the no-keyword default");
    IReadOnlyList<SqliteUserShopItem> explicitMoney = database.GetSellItems(isMyShop: false, 0, moneyType: 7);
    Check(explicitMoney.Count == 1 && explicitMoney[0].ItemId == 6,
        "explicit MoneyType overrides the no-keyword default");
    Check(database.GetSellItemsCount(isMyShop: false, moneyType: -1) == 3,
        "negative MoneyType still selects the no-keyword default");

    IReadOnlyList<SqliteUserShopItem> negativeRange = database.GetSellItems(isMyShop: false, 0,
        minPrice: -10, maxPrice: 100);
    CheckIds(negativeRange.Select(item => item.ItemId), [1, 3, 9],
        "valid explicit price bounds include negative prices while other defaults remain");
    Check(database.GetSellItemsCount(isMyShop: false, minPrice: -10, maxPrice: 0) == 3,
        "non-positive max price falls back to the prepared 0..int.MaxValue range");

    var onlineOptions = new TestOptions { OfflineCloseShops = true };
    SqliteUserShopDatabase online = fixture.NewDatabase(onlineOptions);
    Check(online.GetSellItemsCount(isMyShop: false) == 2,
        "offline-close item count keeps only open valid listings");
    Check(online.GetSellItemsCount(isMyShop: false, keyword: "Needle") == 8,
        "offline-close keyword item count still bypasses dimension defaults");
    Check(online.GetSellItems(isMyShop: false, 0, keyword: "Needle").Count == 5 &&
          online.GetSellItems(isMyShop: false, 5, keyword: "Needle").Count == 3,
        "offline-close keyword pages return all malformed open-shop listings");

    InsertListing(c, 1, 14, 0, 0, 20, "NeedleReserved", "Needle reserved", allowSell: 2);
    Check(database.GetSellItems(false, 0).Count == 3 &&
          database.GetSellItems(false, 0).All(item => item.ItemId != 14),
        "public selling page excludes IsAllowSell 2");
    Check(database.GetSellItemsCount(false) == 4,
        "public no-keyword selling count preserves the legacy 1..2 range");
    Check(database.GetSellItemsCount(false, keyword: "NeedleReserved") == 0,
        "public keyword selling count restricts IsAllowSell to 1");
    Check(database.GetSellItemsCount(true, keyword: "NeedleReserved") == 1 &&
          database.GetSellItems(true, 0, keyword: "NeedleReserved").Count == 1,
        "owner keyword listings keep IsAllowSell 1..2");
    Check(fixture.Options.Errors.Count == 0 && onlineOptions.Errors.Count == 0,
        "item range queries do not log database errors");
}

static void CheckMakeIndexBusinessParity()
{
    using var fixture = new ShopFixture("make-index-business");
    SqliteConnection c = fixture.Anchor;
    InsertShop(c, 1, "Alice", "Alice shop", 0);
    InsertShop(c, 2, "Bob", "Bob shop", 2);
    InsertShop(c, 3, "Carol", "Carol shop", null);
    InsertShop(c, 4, "Dave", "Dave shop", 1);

    InsertListing(c, 1, 1, 0, 0, 10, "AliceItem", "Alice item");
    InsertDetail(c, 1, 1, 101);
    InsertListing(c, 2, 2, 0, 0, 10, "BobItem", "Bob item");
    InsertDetail(c, 2, 2, 202);
    InsertListing(c, 2, 3, 0, 0, 10, "BobStorage", "Bob storage", allowSell: 0);
    InsertDetail(c, 2, 3, 203);
    InsertListing(c, 3, 4, 0, 0, 10, "CarolItem", "Carol item");
    InsertDetail(c, 3, 4, 303);
    InsertListing(c, 4, 5, 0, 0, 10, "DaveItem", "Dave item");
    InsertDetail(c, 4, 5, 404);

    SqliteUserShopDatabase openMode = fixture.Database;
    Check(openMode.GetHumanItemWithMakeIndex(true, "Alice", ShopItemCategory.Selling, 101) is not null,
        "own closed shop selling lookup accepts IsBusiness 0");
    Check(openMode.GetHumanItemWithMakeIndex(true, "Bob", ShopItemCategory.Selling, 202) is null,
        "own shop selling lookup excludes IsBusiness 2");
    Check(openMode.GetHumanItemWithMakeIndex(true, "Carol", ShopItemCategory.Selling, 303) is null,
        "own shop selling lookup excludes NULL IsBusiness");
    Check(openMode.GetHumanItemWithMakeIndex(false, "Alice", ShopItemCategory.Selling, 101) is not null,
        "public selling lookup in open mode accepts IsBusiness 0");
    Check(openMode.GetHumanItemWithMakeIndex(false, "Bob", ShopItemCategory.Selling, 202) is null,
        "public selling lookup excludes IsBusiness 2");
    Check(openMode.GetHumanItemWithMakeIndex(false, "Dave", ShopItemCategory.Selling, 404) is not null,
        "public selling lookup accepts IsBusiness 1");

    var onlineOptions = new TestOptions { OfflineCloseShops = true };
    SqliteUserShopDatabase online = fixture.NewDatabase(onlineOptions);
    Check(online.GetHumanItemWithMakeIndex(true, "Alice", ShopItemCategory.Selling, 101) is not null,
        "own selling lookup keeps the 0..1 business range when offline mode is enabled");
    Check(online.GetHumanItemWithMakeIndex(false, "Alice", ShopItemCategory.Selling, 101) is null,
        "public selling lookup in offline mode requires IsBusiness 1");
    Check(online.GetHumanItemWithMakeIndex(false, "Dave", ShopItemCategory.Selling, 404) is not null &&
          online.GetHumanItemWithMakeIndex(false, "", ShopItemCategory.Selling, 404) is not null,
        "public selling lookup accepts open shops with and without a human filter");
    Check(online.GetHumanItemWithMakeIndex(false, "Bob", ShopItemCategory.Storage, 203) is not null &&
          online.GetHumanItemWithMakeIndex(true, "Bob", ShopItemCategory.Storage, 203) is not null &&
          online.GetHumanItemWithMakeIndex(false, "Bob", ShopItemCategory.SellingAndStorage, 203) is not null,
        "non-selling categories do not apply the selling business filter");
    Check(online.GetHumanItemWithMakeIndex(true, "Dave", ShopItemCategory.Selling, 999) is null,
        "unknown make index returns null");
    Check(fixture.Options.Errors.Count == 0 && onlineOptions.Errors.Count == 0,
        "make-index lookups do not log database errors");
}

static void CheckPurchaseConflictsAndTotals()
{
    using var fixture = new ShopFixture("purchase");
    SqliteConnection c = fixture.Anchor;
    SqliteUserShopDatabase database = fixture.Database;

    Check(database.AddShop("Alice Shop", "Alice"), "first shop is inserted");
    Check(!database.AddShop("Other Shop", "alice"), "duplicate owner is rejected case-insensitively");
    Check(!database.AddShop("ALICE SHOP", "Bob"), "duplicate shop name is rejected case-insensitively");
    Check(database.AddShop("Bob Shop", "Bob"), "second owner can create a shop");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop") == 2, "conflicting inserts leave two shops");
    Check(database.HumanNameExists("ALICE") && database.ShopNameExists("alice shop") &&
          !database.HumanNameExists("Missing") && !database.ShopNameExists("Missing"),
        "name existence lookups preserve case-insensitive equality");

    int aliceId = database.GetUserShopInfo("Alice")?.ShopId ??
                  throw new InvalidOperationException("Alice shop is missing");
    int bobId = database.GetUserShopInfo("Bob")?.ShopId ??
                throw new InvalidOperationException("Bob shop is missing");

    Check(database.AddItem(aliceId, NewItem("Ring", 40)), "Alice item 1 inserted");
    Check(database.AddItem(aliceId, NewItem("Max A", int.MaxValue)), "Alice item 2 inserted");
    Check(database.AddItem(aliceId, NewItem("Max B", int.MaxValue)), "Alice item 3 inserted");
    Check(database.AddItem(aliceId, NewItem("Gold", 100, moneyType: 1)), "Alice item 4 inserted");
    Check(database.AddItem(aliceId, NewItem("Withdraw", 25)), "Alice item 5 inserted");
    Check(database.AddItem(aliceId, NewItem("Unsold", 999)), "Alice item 6 inserted");
    Check(database.AddItem(aliceId, NewItem("Reserved", 777)), "Alice item 7 inserted");
    Check(database.AddItem(bobId, NewItem("Bob sale", 50)), "Bob item 1 inserted");
    Check(fixture.Repository.SavedPayloads.Count == 8, "each inserted item saves its payload");
    Check(database.GetSoldAndUncollectedTotals().Count == 0, "no sales produce an empty totals list");

    Check(database.GetMoneyItem(aliceId, 1), "collecting an unsold item still reports SQLite step success");
    Check(ScalarInt(c, "SELECT IsGetMoney FROM UserShopItem WHERE ShopID=@shop AND ItemID=1",
              ("@shop", aliceId)) == 0, "collecting an unsold item does not set IsGetMoney");

    Check(database.BuyItem(aliceId, 1, "BuyerA"), "first buyer purchases the item");
    Check(database.BuyItem(aliceId, 1, "BuyerB"), "second buyer call still reports SQLite step success");
    Check(ScalarText(c, "SELECT BuyerName FROM UserShopItem WHERE ShopID=@shop AND ItemID=1",
              ("@shop", aliceId)) == "BuyerA", "second buyer cannot overwrite the first owner");
    Check(ScalarInt(c, "SELECT ItemPrice FROM UserShopItem WHERE ShopID=@shop AND ItemID=1",
              ("@shop", aliceId)) == 40, "second buyer cannot overwrite the price");

    Check(database.UpdateItem(aliceId, 1, 9, 0, 2, 1),
        "updating a sold item still reports SQLite step success");
    Check(ScalarInt(c, "SELECT ItemType FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", aliceId)) == 0 &&
          ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", aliceId)) == 1 &&
          ScalarInt(c, "SELECT MoneyType FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", aliceId)) == 0 &&
          ScalarInt(c, "SELECT ItemPrice FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", aliceId)) == 40 &&
          ScalarText(c, "SELECT BuyerName FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", aliceId)) == "BuyerA",
        "updating a sold item cannot take it back or change ownership and price");

    Check(database.UpdateItem(aliceId, 5, 7, 0, 3, 25), "owner can withdraw a listing into storage");
    SqliteUserShopItem withdrawn = database.GetSellItems(false, 0, humanName: "Alice",
        category: ShopItemCategory.Storage).Single(item => item.ItemId == 5);
    Check(withdrawn is { AllowSell: 0, ItemType: 7, MoneyType: 3, Price: 25, BuyerName: "" },
        "withdrawn listing appears in storage with updated metadata");
    Check(database.BuyItem(aliceId, 5, "StorageBuyer"),
        "legacy BuyItem does not filter withdrawn or reserved listing status");
    Check(ScalarText(c, "SELECT BuyerName FROM UserShopItem WHERE ShopID=@shop AND ItemID=5",
              ("@shop", aliceId)) == "StorageBuyer", "legacy direct purchase assigns the buyer");
    Check(database.GetMoneyItem(aliceId, 5), "withdrawn sold item can be collected");

    Check(database.UpdateItem(aliceId, 7, 1, 2, 2, 777), "owner can mark a listing reserved");
    Check(database.BuyItem(aliceId, 7, "ReservedBuyer"), "legacy BuyItem accepts a reserved listing");
    Check(database.GetMoneyItem(aliceId, 7), "reserved direct sale can be collected");

    Check(database.BuyItem(aliceId, 2, "BuyerC") && database.BuyItem(aliceId, 3, "BuyerC") &&
          database.BuyItem(aliceId, 4, "BuyerD") && database.BuyItem(bobId, 1, "BuyerE"),
        "remaining sales succeed");
    Check(database.GetMoneyItem(aliceId, 1), "seller collects the first sale");
    Check(database.GetMoneyItem(aliceId, 1) &&
          ScalarInt(c, "SELECT IsGetMoney FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", aliceId)) == 1,
        "repeated collection succeeds without changing the collected flag");

    IReadOnlyList<SoldShopMoneyTotal> totals = database.GetSoldAndUncollectedTotals();
    Check(totals.Count == 3, "totals group by owner and money type");
    var byOwnerAndType = totals.ToDictionary(total => (total.HumanName, total.MoneyType), total => total.SumPrice);
    Check(byOwnerAndType[("Alice", 0)] == 4294967294L,
        "sum uses 64-bit arithmetic across two Int32.MaxValue prices");
    Check(byOwnerAndType[("Alice", 1)] == 100L, "totals separate money types");
    Check(byOwnerAndType[("Bob", 0)] == 50L, "totals separate shop owners");
    Check(totals[0].HumanName == "Alice" && totals[^1].HumanName == "Bob",
        "totals follow owner ordering");
    Check(totals.All(total => total.SumPrice is not 40 and not 25 and not 999 and not 777),
        "collected, withdrawn-collected, reserved-collected, and unsold items are excluded");

    Check(database.GetMoneyItem(aliceId, 2) && database.GetMoneyItem(aliceId, 2) &&
          database.GetMoneyItem(aliceId, 3) && database.GetMoneyItem(aliceId, 4) &&
          database.GetMoneyItem(bobId, 1),
        "all remaining proceeds can be collected");
    Check(database.GetSoldAndUncollectedTotals().Count == 0, "fully collected sales leave empty totals");

    InsertListing(c, aliceId, 90, 0, 2, 7, "WhitespaceBuyer", "Whitespace buyer", buyer: "   ");
    InsertListing(c, aliceId, 91, 0, 2, 9, "NullBuyer", "Null buyer", buyer: null);
    InsertListing(c, aliceId, 92, 0, 2, 11, "NullCollected", "Null collected", buyer: "Buyer", isGetMoney: null);
    IReadOnlyList<SoldShopMoneyTotal> edgeTotals = database.GetSoldAndUncollectedTotals();
    Check(edgeTotals.Count == 1 && edgeTotals[0] is { HumanName: "Alice", MoneyType: 2, SumPrice: 7 },
        "totals include nonempty whitespace buyers but exclude NULL buyers and NULL IsGetMoney");
    Check(fixture.Options.Errors.Count == 0, "purchase checks do not log database errors");
}

static void CheckEmptyResults()
{
    using var fixture = new ShopFixture("empty");
    SqliteUserShopDatabase database = fixture.Database;

    Check(database.GetAllShop(0).Count == 0 && database.GetAllShopCount() == 0 &&
          database.GetAllShop(0, "missing", sortType: 99).Count == 0 &&
          database.GetAllShopCount("missing") == 0 && database.GetAllShopEx().Count == 0,
        "empty shop queries return empty lists and zero counts");
    Check(database.GetSellItems(false, 0).Count == 0 && database.GetSellItemsCount(false) == 0 &&
          database.GetSellItems(false, 0, keyword: "missing").Count == 0 &&
          database.GetSellItemsCount(false, keyword: "missing") == 0 &&
          database.GetSellItems(false, 0, category: ShopItemCategory.Storage).Count == 0,
        "empty item queries return empty pages and zero counts");
    Check(database.GetSoldAndUncollectedTotals().Count == 0, "empty totals query returns no rows");
    Check(database.GetUserShopInfo("Nobody") is null &&
          database.GetHumanItemWithMakeIndex(false, "Nobody", ShopItemCategory.Selling, 1) is null,
        "missing shops and make indexes return null");

    Check(database.UpdateItem(9, 9, 0, 1, 0, 10), "zero-row item update reports legacy step success");
    Check(database.BuyItem(9, 9, "Nobody"), "zero-row purchase reports legacy step success");
    Check(database.GetMoneyItem(9, 9), "zero-row collection reports legacy step success");
    Check(database.RenameShop(9, "Missing shop"), "zero-row shop rename reports legacy step success");
    Check(database.RenameHuman("Ghost", "NewGhost"), "zero-row human rename commits successfully");
    Check(database.DeleteItem(9, 9), "zero-row item delete commits successfully");
    Check(database.DeleteShop(9), "zero-row shop delete commits successfully");
    Check(!database.UpdateHumanBusiness("Ghost", true),
        "missing human business update still returns false");
    database.IncrementCareValue("Ghost");
    Check(fixture.Repository.DeletedItems.Count == 1 && fixture.Options.Errors.Count == 0,
        "empty mutations do not produce database errors");
}

static void CheckUpdateHumanBusinessParity()
{
    using var fixture = new ShopFixture("business-return");
    SqliteUserShopDatabase database = fixture.Database;
    Check(database.AddShop("Return Shop", "Alice"), "shop is inserted for business update");
    Check(ScalarInt(fixture.Anchor, "SELECT IsBusiness FROM UserShop WHERE HumanName='Alice'") == 1,
        "new shop starts open");

    database.Initialize();
    Check(ScalarInt(fixture.Anchor, "SELECT IsBusiness FROM UserShop WHERE HumanName='Alice'") == 0,
        "Initialize closes every shop");
    Check(!database.UpdateHumanBusiness("Alice", true),
        "UpdateHumanBusiness returns false despite changing the row because Delphi expects SQLITE_ROW");
    Check(ScalarInt(fixture.Anchor, "SELECT IsBusiness FROM UserShop WHERE HumanName='Alice'") == 1,
        "failed-looking business update still mutates the row");
    Check(!database.UpdateHumanBusiness("Alice", false) &&
          ScalarInt(fixture.Anchor, "SELECT IsBusiness FROM UserShop WHERE HumanName='Alice'") == 0,
        "repeated business updates mutate and return false");
    Check(!database.UpdateHumanBusiness("Missing", true),
        "business update for a missing human returns false");
    Check(fixture.Options.Errors.Count == 0, "business return checks do not log database errors");
}

static void CheckAddAndDeleteItemRollbacks()
{
    using var fixture = new ShopFixture("item-rollbacks");
    SqliteConnection c = fixture.Anchor;
    SqliteUserShopDatabase database = fixture.Database;
    Check(database.AddShop("Alice Shop", "Alice"), "shop is inserted for item rollback checks");
    int shopId = database.GetUserShopInfo("Alice")?.ShopId ??
                 throw new InvalidOperationException("Alice shop is missing");
    Check(database.AddItem(shopId, NewItem("Original", 10)), "original item insert succeeds");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop", ("@shop", shopId)) == 1 &&
          DetailRowCount(c, shopId, 1) == TestItemRepository.DetailTables.Count,
        "original item writes metadata and every detail table");

    fixture.Repository.ThrowOnSave = true;
    Check(!database.AddItem(shopId, NewItem("Rollback save", 20)),
        "item save failure returns false");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop AND ItemID=2", ("@shop", shopId)) == 0 &&
          DetailRowCount(c, shopId, 2) == 0 &&
          ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop", ("@shop", shopId)) == 1,
        "item metadata and detail save roll back together");
    Check(fixture.Options.Errors.Count == 1, "item save failure is logged once");
    fixture.Options.Errors.Clear();
    fixture.Repository.ThrowOnSave = false;

    fixture.Repository.ThrowAfterDelete = true;
    Check(!database.DeleteItem(shopId, 1), "repository failure during item delete returns false");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", shopId)) == 1 &&
          DetailRowCount(c, shopId, 1) == TestItemRepository.DetailTables.Count,
        "repository delete failure rolls back item metadata and detail rows");
    Check(fixture.Options.Errors.Count == 1, "repository delete failure is logged once");
    fixture.Options.Errors.Clear();
    fixture.Repository.ThrowAfterDelete = false;

    Exec(c, """
        CREATE TRIGGER fail_item_metadata_delete
        BEFORE DELETE ON UserShopItem
        WHEN OLD.ShopID = 1 AND OLD.ItemID = 1
        BEGIN
            SELECT RAISE(ABORT, 'forced item metadata delete failure');
        END;
        """);
    Check(!database.DeleteItem(shopId, 1), "later metadata delete failure returns false");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", shopId)) == 1 &&
          DetailRowCount(c, shopId, 1) == TestItemRepository.DetailTables.Count,
        "failure after detail deletion rolls back the whole item transaction");
    Check(fixture.Options.Errors.Count == 1, "metadata delete failure is logged once");
    fixture.Options.Errors.Clear();
    Exec(c, "DROP TRIGGER fail_item_metadata_delete;");

    Check(database.DeleteItem(shopId, 1), "item delete succeeds after failures are removed");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop AND ItemID=1", ("@shop", shopId)) == 0 &&
          DetailRowCount(c, shopId, 1) == 0, "successful delete removes metadata and every detail row");
    Check(fixture.Options.Errors.Count == 0, "successful delete adds no errors");
}

static void CheckDeleteShopRollback()
{
    using var fixture = new ShopFixture("shop-rollback");
    SqliteConnection c = fixture.Anchor;
    SqliteUserShopDatabase database = fixture.Database;
    Check(database.AddShop("Alice Shop", "Alice") && database.AddShop("Bob Shop", "Bob"),
        "two shops are inserted for delete rollback checks");
    int aliceId = database.GetUserShopInfo("Alice")?.ShopId ??
                  throw new InvalidOperationException("Alice shop is missing");
    int bobId = database.GetUserShopInfo("Bob")?.ShopId ??
                throw new InvalidOperationException("Bob shop is missing");
    Check(database.AddItem(aliceId, NewItem("Alice one", 10)) &&
          database.AddItem(aliceId, NewItem("Alice two", 20)) &&
          database.AddItem(bobId, NewItem("Bob one", 30)),
        "shop delete fixture inserts three items");
    Check(ShopDetailRowCount(c, aliceId) == TestItemRepository.DetailTables.Count * 2 &&
          ShopDetailRowCount(c, bobId) == TestItemRepository.DetailTables.Count,
        "shop fixtures populate every detail table");

    Exec(c, """
        CREATE TRIGGER fail_shop_header_delete
        BEFORE DELETE ON UserShop
        WHEN OLD.ShopID = 1
        BEGIN
            SELECT RAISE(ABORT, 'forced shop header delete failure');
        END;
        """);
    Check(!database.DeleteShop(aliceId), "shop header failure returns false");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE ShopID=@shop", ("@shop", aliceId)) == 1 &&
          ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop", ("@shop", aliceId)) == 2 &&
          ShopDetailRowCount(c, aliceId) == TestItemRepository.DetailTables.Count * 2,
        "failure after all item deletes rolls back every table for the shop");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE ShopID=@shop", ("@shop", bobId)) == 1 &&
          ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop", ("@shop", bobId)) == 1 &&
          ShopDetailRowCount(c, bobId) == TestItemRepository.DetailTables.Count,
        "failed shop delete leaves other shops untouched");
    Check(fixture.Options.Errors.Count == 1, "shop delete failure is logged once");
    fixture.Options.Errors.Clear();
    Exec(c, "DROP TRIGGER fail_shop_header_delete;");

    Check(database.DeleteShop(aliceId), "shop delete succeeds after trigger removal");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE ShopID=@shop", ("@shop", aliceId)) == 0 &&
          ScalarInt(c, "SELECT COUNT(*) FROM UserShopItem WHERE ShopID=@shop", ("@shop", aliceId)) == 0 &&
          ShopDetailRowCount(c, aliceId) == 0,
        "successful shop delete clears header, listings, and all detail rows");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE ShopID=@shop", ("@shop", bobId)) == 1,
        "successful shop delete leaves the other shop intact");
    Check(fixture.Options.Errors.Count == 0, "successful shop delete adds no errors");
}

static void CheckRenameHumanRollback()
{
    using var fixture = new ShopFixture("rename-rollback");
    SqliteConnection c = fixture.Anchor;
    SqliteUserShopDatabase database = fixture.Database;
    Check(database.AddShop("Alice Shop", "Alice") && database.AddShop("Bob Shop", "Bob"),
        "shops are inserted for rename checks");
    int aliceId = database.GetUserShopInfo("Alice")?.ShopId ??
                  throw new InvalidOperationException("Alice shop is missing");
    Check(database.AddItem(aliceId, NewItem("Owned", 10)) && database.BuyItem(aliceId, 1, "Alice"),
        "sold item is prepared with a buyer matching the shop owner");

    Exec(c, """
        CREATE TRIGGER fail_buyer_rename
        BEFORE UPDATE OF BuyerName ON UserShopItem
        WHEN OLD.BuyerName = 'Alice'
        BEGIN
            SELECT RAISE(ABORT, 'forced buyer rename failure');
        END;
        """);
    Check(!database.RenameHuman("Alice", "Alicia"), "second rename update failure returns false");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE HumanName='Alice'") == 1 &&
          ScalarText(c, "SELECT BuyerName FROM UserShopItem WHERE ShopID=@shop AND ItemID=1",
              ("@shop", aliceId)) == "Alice",
        "buyer rename failure rolls back the shop-owner update");
    Check(fixture.Options.Errors.Count == 1, "buyer rename failure is logged once");
    fixture.Options.Errors.Clear();
    Exec(c, "DROP TRIGGER fail_buyer_rename;");

    Check(!database.RenameHuman("Alice", "Bob"), "renaming to an existing owner violates uniqueness");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE HumanName='Alice'") == 1 &&
          ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE HumanName='Bob'") == 1 &&
          ScalarText(c, "SELECT BuyerName FROM UserShopItem WHERE ShopID=@shop AND ItemID=1",
              ("@shop", aliceId)) == "Alice",
        "owner uniqueness failure leaves both shops and buyer names unchanged");
    Check(fixture.Options.Errors.Count == 1, "owner uniqueness failure is logged once");
    fixture.Options.Errors.Clear();

    Check(database.RenameHuman("Alice", "Alicia"), "valid human rename commits both tables");
    Check(ScalarInt(c, "SELECT COUNT(*) FROM UserShop WHERE HumanName='Alicia'") == 1 &&
          ScalarText(c, "SELECT BuyerName FROM UserShopItem WHERE ShopID=@shop AND ItemID=1",
              ("@shop", aliceId)) == "Alicia",
        "successful human rename updates shop owner and sold buyer name");
    Check(fixture.Options.Errors.Count == 0, "successful rename adds no errors");
}

static void CheckExpiredListingRules()
{
    var options = new TestOptions
    {
        TimedListingEnabled = true,
        TimedListingMinutes = int.MaxValue,
        MaxStorageItems = 10,
        CanStore = item => item.ItemId != 2
    };
    using var fixture = new ShopFixture("expiry-rules", options);
    SqliteConnection c = fixture.Anchor;
    InsertShop(c, 1, "Alice", "Alice shop", 1);
    long now = NowUnix();
    InsertListing(c, 1, 1, 0, 0, 100, "Store", "Expired store", createDate: now);
    InsertItemDetail(c, 1, 1, 1001);
    InsertListing(c, 1, 2, 0, 0, 100, "Deny", "Expired deny", createDate: now);
    InsertItemDetail(c, 1, 2, 1002);
    InsertListing(c, 1, 3, 0, 0, 100, "Fail", "Expired fail", createDate: now);
    InsertItemDetail(c, 1, 3, 1003);
    InsertListing(c, 1, 4, 0, 0, 100, "Future", "Future item", createDate: now + 3600);
    InsertItemDetail(c, 1, 4, 1004);
    InsertListing(c, 1, 5, 0, 0, 100, "Storage", "Already storage", allowSell: 0, createDate: now);
    InsertItemDetail(c, 1, 5, 1005);
    InsertListing(c, 1, 6, 0, 0, 100, "Sold", "Already sold", createDate: now, buyer: "Buyer");
    InsertItemDetail(c, 1, 6, 1006);

    Exec(c, """
        CREATE TRIGGER fail_expiry_update
        BEFORE UPDATE OF IsAllowSell ON UserShopItem
        WHEN OLD.ShopID = 1 AND OLD.ItemID = 3
        BEGIN
            SELECT RAISE(ABORT, 'forced expiry update failure');
        END;
        """);

    Check(unchecked(int.MaxValue * 60) == -60, "Int32.MaxValue minutes wraps to -60 seconds");
    fixture.Database.ProcessExpiredListings();
    Check(ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=1") == 0,
        "wrapped threshold lets a fresh storable listing enter storage");
    Check(ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=2") == 2,
        "storage-policy denial marks the listing expired");
    Check(ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=3") == 1,
        "failed update leaves the original listing status unchanged");
    Check(ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=4") == 1 &&
          ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=5") == 0 &&
          ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=6") == 1,
        "future, storage, and sold listings are not swept");
    Check(fixture.Options.MovedItems.Count == 1 &&
          fixture.Options.MovedItems[0] is { ShopId: 1, ItemId: 1, AllowSell: 0, MakeIndex: 1001, HumanName: "Alice" },
        "moved callback runs once for the successful storage move with updated local status");
    Check(fixture.Options.CanStoreCalls == 3,
        "storage policy runs only for the three sweep candidates");
    Check(fixture.Options.Errors.Count == 1,
        "failed expiry update is logged and does not abort later processing");
}

static void CheckExpiredStorageCapacity()
{
    var options = new TestOptions
    {
        TimedListingEnabled = true,
        TimedListingMinutes = 0,
        MaxStorageItems = 2
    };
    using var fixture = new ShopFixture("expiry-capacity", options);
    SqliteConnection c = fixture.Anchor;
    InsertShop(c, 1, "Alice", "Alice shop", 1);
    long now = NowUnix();
    InsertListing(c, 1, 1, 0, 0, 10, "StorageOne", "Storage one", allowSell: 0, createDate: now - 500);
    InsertItemDetail(c, 1, 1, 2001);
    InsertListing(c, 1, 2, 256, 0, 10, "MalformedStorage", "Malformed storage", allowSell: 0, createDate: now - 500);
    InsertItemDetail(c, 1, 2, 2002);
    InsertListing(c, 1, 3, 0, 0, 10, "ExpireOne", "Expire one", createDate: now - 100);
    InsertItemDetail(c, 1, 3, 2003);
    InsertListing(c, 1, 4, 0, 0, 10, "ExpireTwo", "Expire two", createDate: now - 100);
    InsertItemDetail(c, 1, 4, 2004);
    InsertListing(c, 1, 5, 0, 0, 10, "Future", "Future", createDate: now + 3600);
    InsertItemDetail(c, 1, 5, 2005);

    Check(fixture.Database.GetSellItemsCount(false, "Alice", category: ShopItemCategory.Storage) == 1,
        "storage capacity count excludes malformed ItemType outside 0..255");
    fixture.Database.ProcessExpiredListings();
    Check(fixture.Database.GetSellItemsCount(false, "Alice", category: ShopItemCategory.Storage) == 2,
        "exactly one expired item enters the remaining storage slot");
    int status3 = ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=3");
    int status4 = ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=4");
    Check(new[] { status3, status4 }.Count(status => status == 0) == 1 &&
          new[] { status3, status4 }.Count(status => status == 2) == 1,
        "capacity stores one expired listing and marks the other expired");
    Check(ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=1") == 0 &&
          ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=2") == 0 &&
          ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=5") == 1,
        "existing storage, malformed excluded storage, and future listing retain their status");
    int storedId = status3 == 0 ? 3 : 4;
    Check(fixture.Options.MovedItems.Count == 1 && fixture.Options.MovedItems[0].ItemId == storedId &&
          fixture.Options.MovedItems[0].AllowSell == 0,
        "only the item admitted to storage receives the moved callback");
    Check(fixture.Options.CanStoreCalls == 2 && fixture.Options.Errors.Count == 0,
        "capacity sweep checks two candidates without database errors");
}

static void CheckExpiredDisabled()
{
    var options = new TestOptions
    {
        TimedListingEnabled = false,
        TimedListingMinutes = 0,
        MaxStorageItems = 10
    };
    using var fixture = new ShopFixture("expiry-disabled", options);
    SqliteConnection c = fixture.Anchor;
    InsertShop(c, 1, "Alice", "Alice shop", 1);
    InsertListing(c, 1, 1, 0, 0, 10, "Old", "Old active", createDate: NowUnix() - 1000);
    InsertItemDetail(c, 1, 1, 3001);

    fixture.Database.ProcessExpiredListings();
    Check(ScalarInt(c, "SELECT IsAllowSell FROM UserShopItem WHERE ShopID=1 AND ItemID=1") == 1 &&
          fixture.Options.MovedItems.Count == 0 && fixture.Options.CanStoreCalls == 0 &&
          fixture.Options.Errors.Count == 0,
        "disabled expiry processing performs no queries, updates, or callbacks");
}

static SqliteUserShopItem NewItem(string name, int price, byte allowSell = 1, byte moneyType = 0,
    byte itemType = 0) => new()
{
    ItemType = itemType,
    AllowSell = allowSell,
    MoneyType = moneyType,
    Price = price,
    CreateDate = DateTime.UtcNow,
    ItemDbName = name.Replace(" ", string.Empty, StringComparison.Ordinal),
    ItemName = name,
    ItemPayload = [1, 2, 3]
};

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static long NowUnix() => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

static void CheckIds(IEnumerable<int> actual, int[] expected, string behavior)
{
    int[] orderedActual = actual.OrderBy(value => value).ToArray();
    int[] orderedExpected = expected.OrderBy(value => value).ToArray();
    Check(orderedActual.SequenceEqual(orderedExpected),
        $"{behavior} (expected [{string.Join(",", orderedExpected)}], actual [{string.Join(",", orderedActual)}])");
}

static void Check(bool condition, string behavior)
{
    if (!condition) throw new InvalidOperationException("CHECK FAILED: " + behavior);
}

static void InsertShop(SqliteConnection connection, int shopId, string humanName, string shopName,
    long? isBusiness, long careValue = 0)
{
    Exec(connection,
        "INSERT INTO UserShop(ShopID,HumanName,ShopName,IsBusiness,CreateDate,CareValue) " +
        "VALUES(@id,@human,@shop,@business,@date,@care)",
        ("@id", shopId), ("@human", humanName), ("@shop", shopName),
        ("@business", isBusiness), ("@date", NowUnix()), ("@care", careValue));
}

static void InsertListing(SqliteConnection connection, int shopId, int itemId, long? itemType,
    long? moneyType, long? price, string dbName, string itemName, long allowSell = 1,
    string? buyer = "", long? createDate = null, long? isGetMoney = 0)
{
    Exec(connection,
        "INSERT INTO UserShopItem(ShopID,ItemID,ItemType,CreateDate,IsAllowSell,MoneyType,ItemPrice," +
        "IsGetMoney,BuyerName,ItemDBName,ItemName) " +
        "VALUES(@shop,@id,@type,@date,@allow,@money,@price,@collected,@buyer,@dbName,@name)",
        ("@shop", shopId), ("@id", itemId), ("@type", itemType), ("@date", createDate ?? NowUnix()),
        ("@allow", allowSell), ("@money", moneyType), ("@price", price),
        ("@collected", isGetMoney), ("@buyer", buyer), ("@dbName", dbName), ("@name", itemName));
}

static void InsertDetail(SqliteConnection connection, int shopId, int itemId, int makeIndex,
    int dbIndex = 1, long isBind = 0, long bindOption = 0, long durability = 900)
{
    Exec(connection,
        "INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,IsBind,BindOption,Dura) " +
        "VALUES(@shop,1,@id,@make,@dbIndex,@isBind,@bindOption,@durability)",
        ("@shop", shopId), ("@id", itemId), ("@make", makeIndex), ("@dbIndex", dbIndex),
        ("@isBind", isBind), ("@bindOption", bindOption), ("@durability", durability));
}

static void InsertItemDetail(SqliteConnection connection, int shopId, int itemId, int makeIndex) =>
    InsertDetail(connection, shopId, itemId, makeIndex);

static int DetailRowCount(SqliteConnection connection, int shopId, int itemId)
{
    int total = 0;
    foreach (string table in TestItemRepository.DetailTables)
    {
        total += ScalarInt(connection,
            $"SELECT COUNT(*) FROM {table} WHERE ParentID=@shop AND ItemType=@type AND ItemIndex=@item",
            ("@shop", shopId), ("@type", 1), ("@item", itemId));
    }
    return total;
}

static int ShopDetailRowCount(SqliteConnection connection, int shopId)
{
    int total = 0;
    foreach (string table in TestItemRepository.DetailTables)
    {
        total += ScalarInt(connection,
            $"SELECT COUNT(*) FROM {table} WHERE ParentID=@shop AND ItemType=@type",
            ("@shop", shopId), ("@type", 1));
    }
    return total;
}

static void Exec(SqliteConnection connection, string sql, params (string Name, object? Value)[] args)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    foreach (var (name, value) in args)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
    command.ExecuteNonQuery();
}

static int ScalarInt(SqliteConnection connection, string sql, params (string Name, object? Value)[] args)
{
    object? value = Scalar(connection, sql, args);
    return value is null || value == DBNull.Value
        ? 0
        : Convert.ToInt32(value, CultureInfo.InvariantCulture);
}

static string? ScalarText(SqliteConnection connection, string sql, params (string Name, object? Value)[] args)
{
    object? value = Scalar(connection, sql, args);
    return value is null || value == DBNull.Value
        ? null
        : Convert.ToString(value, CultureInfo.InvariantCulture);
}

static object? Scalar(SqliteConnection connection, string sql, params (string Name, object? Value)[] args)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    foreach (var (name, value) in args)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
    return command.ExecuteScalar();
}

sealed class ShopFixture : IDisposable
{
    private readonly SqliteConnection _anchor;

    public ShopFixture(string name, TestOptions? options = null)
    {
        ConnectionString = new SqliteConnectionStringBuilder
        {
            DataSource = "wave39-049-" + name,
            Mode = SqliteOpenMode.Memory,
            Cache = SqliteCacheMode.Shared,
            Pooling = false
        }.ToString();
        _anchor = new SqliteConnection(ConnectionString);
        _anchor.Open();
        CreateSchema(_anchor);
        Options = options ?? new TestOptions();
        Database = NewDatabase(Options);
    }

    public string ConnectionString { get; }
    public SqliteConnection Anchor => _anchor;
    public TestItemRepository Repository { get; } = new();
    public TestOptions Options { get; }
    public SqliteUserShopDatabase Database { get; }

    public SqliteUserShopDatabase NewDatabase(TestOptions options) =>
        new(() => new SqliteConnection(ConnectionString), Repository, options, userShopItemType: 1);

    public void Dispose() => _anchor.Dispose();

    private static void CreateSchema(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE UserShop(
                ShopID INTEGER PRIMARY KEY,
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
                ItemDBName TEXT COLLATE NOCASE,
                ItemName TEXT COLLATE NOCASE,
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
            CREATE TABLE ItemElementAdd(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemAddDataByte(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemAddDataInt(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemAddDataText(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemFlute(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemProgress(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemProperty(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            CREATE TABLE ItemValueAdd(
                ParentID INTEGER NOT NULL, ItemType INTEGER NOT NULL, ItemIndex INTEGER NOT NULL,
                ValueIndex INTEGER, Value TEXT);
            """;
        command.ExecuteNonQuery();
    }
}

sealed class TestOptions : ISqliteUserShopOptions
{
    public bool OfflineCloseShops { get; init; }
    public bool TimedListingEnabled { get; init; }
    public int TimedListingMinutes { get; init; } = 60;
    public int MaxStorageItems { get; init; } = 10;
    public Func<SqliteUserShopItem, bool> CanStore { get; init; } = static _ => true;
    public int CanStoreCalls { get; private set; }
    public List<SqliteUserShopItem> MovedItems { get; } = [];
    public List<Exception> Errors { get; } = [];

    public bool CanStoreExpiredItem(SqliteUserShopItem item)
    {
        CanStoreCalls++;
        return CanStore(item);
    }

    public void OnExpiredItemMoved(SqliteUserShopItem item) => MovedItems.Add(item);
    public void LogDatabaseError(Exception exception) => Errors.Add(exception);
}

sealed class TestItemRepository : IShopItemRepository
{
    public static IReadOnlyList<string> DetailTables { get; } = new[]
    {
        "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText", "ItemFlute",
        "ItemProgress", "ItemProperty", "ItemValueAdd", "Items"
    };

    public bool ThrowOnSave { get; set; }
    public bool ThrowAfterDelete { get; set; }
    public List<byte[]> SavedPayloads { get; } = [];
    public List<(int ShopId, int ItemType, int ItemId)> DeletedItems { get; } = [];

    public void Save(DbConnection connection, DbTransaction transaction, int shopId, int itemType,
        int itemId, ReadOnlyMemory<byte> itemPayload)
    {
        foreach (string table in DetailTables)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            if (table == "Items")
            {
                command.CommandText =
                    "INSERT INTO Items(ParentID,ItemType,ItemIndex,MakeIndex,DBIndex,IsBind,BindOption,Dura) " +
                    "VALUES(@shop,@type,@item,@make,17,0,0,900)";
                Add(command, "@shop", shopId);
                Add(command, "@type", itemType);
                Add(command, "@item", itemId);
                Add(command, "@make", 1000 + itemId);
            }
            else
            {
                command.CommandText =
                    $"INSERT INTO {table}(ParentID,ItemType,ItemIndex,ValueIndex,Value) " +
                    "VALUES(@shop,@type,@item,1,@value)";
                Add(command, "@shop", shopId);
                Add(command, "@type", itemType);
                Add(command, "@item", itemId);
                Add(command, "@value", itemId.ToString(CultureInfo.InvariantCulture));
            }
            command.ExecuteNonQuery();
        }
        SavedPayloads.Add(itemPayload.ToArray());
        if (ThrowOnSave) throw new InvalidOperationException("forced item save failure");
    }

    public void Delete(DbConnection connection, DbTransaction transaction, int shopId, int itemType, int itemId)
    {
        foreach (string table in DetailTables)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText =
                $"DELETE FROM {table} WHERE ParentID=@shop AND ItemType=@type AND ItemIndex=@item";
            Add(command, "@shop", shopId);
            Add(command, "@type", itemType);
            Add(command, "@item", itemId);
            command.ExecuteNonQuery();
        }
        DeletedItems.Add((shopId, itemType, itemId));
        if (ThrowAfterDelete) throw new InvalidOperationException("forced item delete failure");
    }

    public SqliteUserShopItem Attach(DbConnection connection, SqliteUserShopItem metadata)
    {
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT MakeIndex,DBIndex,IsBind,BindOption,Dura FROM Items " +
            "WHERE ParentID=@shop AND ItemType=1 AND ItemIndex=@item LIMIT 1";
        Add(command, "@shop", metadata.ShopId);
        Add(command, "@item", metadata.ItemId);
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
            MakeIndex = Convert.ToInt32(reader.GetValue(0), CultureInfo.InvariantCulture),
            ItemIndex = checked((ushort)Convert.ToInt32(reader.GetValue(1), CultureInfo.InvariantCulture)),
            IsBound = Convert.ToInt32(reader.GetValue(2), CultureInfo.InvariantCulture) != 0,
            BindOption = checked((byte)Convert.ToInt32(reader.GetValue(3), CultureInfo.InvariantCulture)),
            Durability = checked((ushort)Convert.ToInt32(reader.GetValue(4), CultureInfo.InvariantCulture)),
            ItemPayload = metadata.ItemPayload,
            ItemDbName = metadata.ItemDbName,
            ItemName = metadata.ItemName
        };
    }

    private static void Add(DbCommand command, string name, object? value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value ?? DBNull.Value;
        command.Parameters.Add(parameter);
    }
}
