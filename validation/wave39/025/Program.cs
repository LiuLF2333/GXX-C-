using System.Collections;
using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;
using static Program;

internal static class Program
{
    private static void Main()
    {
        CheckDelphiAnchors();
        CheckQueryPlansAndParameterization();
        CheckTaxAndCurrencyBoundaries();
        CheckMappersAndNulls();
        CheckQueriesAndPageCounts();
        CheckAddAuctionTransactions();
        CheckCancelRetrieveAndAttention();
        CheckJoinBidTransactions();
        CheckDeleteAndRenameTransactions();
        CheckSettlementTransactions();
        CheckConnectionFailureDefaults();

        Console.WriteLine("Wave 39 / 025 MySqlAuctionDB parity checks passed.");
    }

    private static void CheckDelphiAnchors()
    {
        string auction = Normalize(ReadOutputFile("MySqlAuctionDB.pas"));
        string common = Normalize(ReadOutputFile("M2DataCommon.pas"));
        string wrapper = Normalize(ReadOutputFile("MySqlDataBase.pas"));
        string schema = Normalize(ReadOutputFile("MySqlCreateTableSql.pas"));
        string compilerOptions = Normalize(ReadOutputFile("M2Server.cfg"));

        const string PriceSwap =
            "if (MinPrices <> 0) and (MaxPrices <> 0) and (MinPrices > MaxPrices) then";
        Check(Count(common, PriceSwap) == 2,
            "TAuctionDB swaps reversed nonzero price bounds for both listing and page count");
        Check(common.Contains("TempPrices := MinPrices;", StringComparison.Ordinal),
            "the TAuctionDB wrapper retains the source swap sequence");

        string add = Slice(auction,
            "function TMySqlAuctionDB.DoAddAuctionItem",
            "function TMySqlAuctionDB.DoCancelAuctionItem");
        Check(add.Contains("FDB.StartTransaction;", StringComparison.Ordinal) &&
              add.Contains("Owner.SaveItemToDB(UserItem, AuctionID, AUCTION_ITEM_TYPE, 0);", StringComparison.Ordinal) &&
              add.Contains("FDB.Commit;", StringComparison.Ordinal) &&
              add.Contains("FDB.RollBack;", StringComparison.Ordinal),
            "DoAddAuctionItem binds insert and item persistence to one transaction");

        string delete = Slice(auction,
            "function TMySqlAuctionDB.DoDeleteAuctionItem",
            "function TMySqlAuctionDB.DoAddAttentionItem");
        foreach (string table in new[]
                 {
                     "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
                     "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items",
                     "AuctionAttention", "AuctionData"
                 })
        {
            Check(delete.Contains("DELETE FROM " + table, StringComparison.Ordinal),
                "DoDeleteAuctionItem deletes " + table);
        }
        Check(delete.Contains("FDB.StartTransaction;", StringComparison.Ordinal) &&
              delete.Contains("FDB.Commit;", StringComparison.Ordinal) &&
              delete.Contains("FDB.RollBack;", StringComparison.Ordinal),
            "DoDeleteAuctionItem wraps all eleven deletes in one transaction");

        string join = Slice(auction,
            "function TMySqlAuctionDB.DoJoinItemBid",
            "function TMySqlAuctionDB.DoQueryAllItems");
        Check(join.Contains("AddAttentionItem(HumanName, Index);", StringComparison.Ordinal) &&
              join.Contains("FStatementBuyItem.Step", StringComparison.Ordinal) &&
              join.Contains("FStatementJoinItemBid.Step", StringComparison.Ordinal),
            "DoJoinItemBid performs attention then bid/buy update and ignores attention failure");
        Check(!join.Contains("StartTransaction", StringComparison.Ordinal),
            "legacy Delphi join is a two-statement autocommit sequence");

        string settlement = Slice(auction,
            "procedure TMySqlAuctionDB.DoRun",
            "function TMySqlAuctionDB.DoHumanRename");
        Check(settlement.Contains(
                "LastBidPrice - Round((LastBidPrice / 100 * nAuctionTaxRate))",
                StringComparison.Ordinal),
            "DoRun computes seller credit with Extended division, multiplication, and Round");
        Check(settlement.Contains("FStatementUpdateAuctionItemFail.Step;", StringComparison.Ordinal) &&
              settlement.Contains("FStatementQueryAuctionItemSuccess.Query", StringComparison.Ordinal) &&
              settlement.Contains("FStatementUpdateAuctionItemSuccess.Step;", StringComparison.Ordinal),
            "DoRun expires unbid auctions, queries settled winners, then marks them succeeded");
        Check(!settlement.Contains("StartTransaction", StringComparison.Ordinal),
            "legacy Delphi settlement uses autocommit statements");

        string rename = auction[auction.LastIndexOf(
            "function TMySqlAuctionDB.DoHumanRename",
            StringComparison.Ordinal)..];
        Check(auction.Contains("update AuctionData set HumanName = ? where HumanName = ?", StringComparison.Ordinal) &&
              auction.Contains("update AuctionData set LastBidder = ? where LastBidder = ?", StringComparison.Ordinal) &&
              auction.Contains("update AuctionAttention set HumanName = ? where HumanName = ?", StringComparison.Ordinal) &&
              rename.Contains("FStatementAuctionDataHumanRename.Step;", StringComparison.Ordinal) &&
              rename.Contains("FStatementAuctionDataLastBidderRename.Step;", StringComparison.Ordinal) &&
              rename.Contains("FStatementAuctionAttentionRename.Step;", StringComparison.Ordinal) &&
              rename.Contains("FDB.StartTransaction;", StringComparison.Ordinal) &&
              rename.Contains("FDB.Commit;", StringComparison.Ordinal) &&
              rename.Contains("FDB.RollBack;", StringComparison.Ordinal),
            "DoHumanRename updates all owner columns in one transaction");

        string getBool = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueBool",
            "function TMySqlStatement.GetColumnValueDateTime");
        Check(getBool.Contains("Result := PBoolean(BindValue.Buf)^;", StringComparison.Ordinal),
            "Delphi reads Boolean fields from the low byte of the bound buffer");
        string getInt = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueInt",
            "function TMySqlStatement.GetColumnValueUInt");
        Check(getInt.Contains("Result := PInteger(BindValue.Buf)^;", StringComparison.Ordinal),
            "Delphi reads Integer fields as the low 32 bits of the bound buffer");
        string getDate = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueDateTime",
            "function TMySqlStatement.GetColumnValueDouble");
        Check(getDate.Contains("EncodeDate(Time0506.year, Time0506.month, Time0506.day)", StringComparison.Ordinal) &&
              getDate.Contains("EncodeTime(Time0506.hour, Time0506.minute, Time0506.second, 0)", StringComparison.Ordinal),
            "Delphi datetime and NULL mappings use TDateTime components and zero defaults");
        string getText = Slice(wrapper,
            "function TMySqlStatement.GetColumnValueText",
            "function TMySqlStatement.OrderGetColumnValueBool");
        Check(getText.Contains("Result := '';", StringComparison.Ordinal) &&
              getText.Contains("not FFieldNullValues[Index]", StringComparison.Ordinal) &&
              getText.Contains("FFieldLength[Index] > 0", StringComparison.Ordinal),
            "Delphi text accessor maps NULL and empty fields to an empty string");

        Check(compilerOptions.Contains("-$R-", StringComparison.Ordinal) &&
              compilerOptions.Contains("-$Q-", StringComparison.Ordinal) &&
              compilerOptions.Contains("-$Z1", StringComparison.Ordinal),
            "M2Server disables range/overflow checks and uses one-byte minimum enums");
        Check(schema.Contains("CREATE TABLE `AuctionData`", StringComparison.Ordinal) &&
              schema.Contains("`AddDateTime` datetime(0) NULL DEFAULT CURRENT_TIMESTAMP,", StringComparison.Ordinal) &&
              schema.Contains("`LastBidPrice` INTEGER,", StringComparison.Ordinal) &&
              schema.Contains("`IsItemGive` INTEGER NOT NULL DEFAULT 0,", StringComparison.Ordinal),
            "AuctionData schema anchors nullable datetime/bid values and integer flags");
    }

    private static void CheckQueryPlansAndParameterization()
    {
        const string TextCanary = "O'Brien%_ -- @x";
        const string AttentionCanary = "H'ero%_ --";
        byte[] colors = [11, 22, 33, 44, 55, 66];
        var request = new MySqlAuctionSearch(
            TextCanary,
            TItemGroup.Weapon,
            0b001111,
            colors,
            3,
            900,
            100,
            SortField: 2,
            SortAscending: true,
            TopmostAuctionId: 424242,
            Page: 4,
            PageSize: 9,
            AttentionHumanName: AttentionCanary);
        MySqlAuctionQueryPlan listing = MySqlAuctionDB.BuildListingQuery(request);
        MySqlAuctionQueryPlan count = MySqlAuctionDB.BuildCountQuery(request);

        Check(!listing.CommandText.Contains(TextCanary, StringComparison.Ordinal) &&
              !listing.CommandText.Contains(AttentionCanary, StringComparison.Ordinal) &&
              !listing.CommandText.Contains("424242", StringComparison.Ordinal),
            "listing SQL contains no caller text or topmost id");
        Check(!count.CommandText.Contains(TextCanary, StringComparison.Ordinal),
            "count SQL contains no caller text");
        Check(Equals(PlanValue(listing, "@attentionHumanName"), AttentionCanary) &&
              Equals(PlanValue(listing, "@topmostAuctionId"), 424242) &&
              Equals(PlanValue(listing, "@itemName"), "%" + TextCanary + "%"),
            "listing caller text, wildcard, and topmost id are bound parameters");
        Check(Equals(PlanValue(listing, "@minPrice"), 100u) &&
              Equals(PlanValue(listing, "@maxPrice"), 900u) &&
              Equals(PlanValue(count, "@minPrice"), 100u) &&
              Equals(PlanValue(count, "@maxPrice"), 900u),
            "listing and count swap a reversed nonzero price range");
        Check(Equals(PlanValue(listing, "@limit"), 9) && Equals(PlanValue(listing, "@offset"), 27) &&
              listing.PageSize == 9,
            "custom page size changes limit, offset, and page-count divisor");
        Check(Equals(PlanValue(listing, "@itemGroup"), (int)TItemGroup.Weapon) &&
              Equals(PlanValue(listing, "@currencyType"), 2) &&
              Equals(PlanValue(listing, "@color0"), (byte)11) &&
              Equals(PlanValue(listing, "@color1"), (byte)22) &&
              Equals(PlanValue(listing, "@color2"), (byte)33) &&
              Equals(PlanValue(listing, "@color3"), (byte)44),
            "group, one-based currency selector, and configured color bits bind expected values");
        Check(listing.CommandText.Contains(
                "order by A.SellingPrice limit @limit offset @offset;",
                StringComparison.Ordinal),
            "whitelisted sort expression is interpolated while pagination is bound");

        var oneSidedLower = new MySqlAuctionSearch("", TItemGroup.All, 0, Array.Empty<byte>(),
            0, 0, 80, PageSize: 7);
        var oneSidedUpper = new MySqlAuctionSearch("", TItemGroup.All, 0, Array.Empty<byte>(),
            0, 70, 0, PageSize: 7);
        Check(!MySqlAuctionDB.BuildListingQuery(oneSidedLower).Parameters.Any(p => p.Name == "@minPrice") &&
              Equals(PlanValue(MySqlAuctionDB.BuildListingQuery(oneSidedLower), "@maxPrice"), 80u) &&
              Equals(PlanValue(MySqlAuctionDB.BuildListingQuery(oneSidedUpper), "@minPrice"), 70u) &&
              !MySqlAuctionDB.BuildListingQuery(oneSidedUpper).Parameters.Any(p => p.Name == "@maxPrice"),
            "a zero price bound does not trigger swapping or add an extra predicate");

        var missingColorSlot = new MySqlAuctionSearch("", TItemGroup.All, 0b100000,
            new byte[] { 1, 2 }, 0, 0, 0);
        Check(!MySqlAuctionDB.BuildCountQuery(missingColorSlot).CommandText.Contains("ItemColor in", StringComparison.Ordinal),
            "an absent configured color slot omits the color predicate");

        MySqlAuctionQueryPlan newest = MySqlAuctionDB.BuildListingQuery(new MySqlAuctionSearch(
            "", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0,
            SortField: 0, SortAscending: true, PageSize: 7));
        Check(newest.CommandText.EndsWith("order by A.AuctionID desc limit @limit offset @offset;", StringComparison.Ordinal),
            "SortField 0 always orders newest first even when SortAscending is true");
        MySqlAuctionQueryPlan unknownSort = MySqlAuctionDB.BuildListingQuery(new MySqlAuctionSearch(
            "", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0,
            SortField: 99, PageSize: 7));
        Check(!unknownSort.CommandText.Contains("order by", StringComparison.Ordinal),
            "unknown sort fields omit ORDER BY like Delphi's empty sort string");

        CheckPlanOrder("listing", listing.CommandText, listing.Parameters);
        CheckPlanOrder("count", count.CommandText, count.Parameters);

        var commandPlans = new List<(string Name, MySqlAuctionCommandPlan Plan)>
        {
            ("expire", MySqlAuctionDB.BuildExpireUnbidItemsCommand()),
            ("mark", MySqlAuctionDB.BuildMarkAuctionSucceededCommand(73)),
            ("candidates", MySqlAuctionDB.BuildSettlementCandidatesQuery()),
            ("my-items", MySqlAuctionDB.BuildMyItemsQuery(AttentionCanary, 2, 8)),
            ("my-items-count", MySqlAuctionDB.BuildMyItemsCountQuery(AttentionCanary)),
            ("attention", MySqlAuctionDB.BuildMyAttentionQuery(AttentionCanary, 2, 8)),
            ("attention-count", MySqlAuctionDB.BuildMyAttentionCountQuery(AttentionCanary)),
            ("info", MySqlAuctionDB.BuildAuctionInfoQuery(73)),
            ("auctioning-count", MySqlAuctionDB.BuildAuctioningCountQuery(AttentionCanary)),
            ("sell-fail-count", MySqlAuctionDB.BuildSellFailNotRetrievedCountQuery(AttentionCanary)),
            ("won-count", MySqlAuctionDB.BuildWonNotRetrievedCountQuery(AttentionCanary)),
            ("max-id", MySqlAuctionDB.BuildMaxAuctionIdQuery()),
            ("insert", MySqlAuctionDB.BuildInsertAuctionItemCommand(
                73, AttentionCanary, 1, 2, 24, 10, 100, 0, TextCanary, AttentionCanary)),
            ("join", MySqlAuctionDB.BuildJoinItemBidCommand(AttentionCanary, 123, 73)),
            ("buy", MySqlAuctionDB.BuildBuyItemCommand(AttentionCanary, 123, 73)),
            ("attention-exists", MySqlAuctionDB.BuildAttentionExistsQuery(AttentionCanary, 73)),
            ("attention-insert", MySqlAuctionDB.BuildInsertAttentionCommand(AttentionCanary, 73)),
            ("attention-delete", MySqlAuctionDB.BuildDeleteAttentionCommand(AttentionCanary, 73)),
            ("cancel", MySqlAuctionDB.BuildCancelAuctionCommand(AttentionCanary, 73)),
            ("retrieve", MySqlAuctionDB.BuildRetrieveAuctionCommand(73))
        };
        IReadOnlyList<MySqlAuctionCommandPlan> deletes = MySqlAuctionDB.BuildDeleteAuctionCommands(73);
        for (int index = 0; index < deletes.Count; index++)
            commandPlans.Add(("delete-" + index.ToString(CultureInfo.InvariantCulture), deletes[index]));
        IReadOnlyList<MySqlAuctionCommandPlan> renames =
            MySqlAuctionDB.BuildHumanRenameCommands(AttentionCanary, TextCanary);
        for (int index = 0; index < renames.Count; index++)
            commandPlans.Add(("rename-" + index.ToString(CultureInfo.InvariantCulture), renames[index]));

        foreach ((string name, MySqlAuctionCommandPlan plan) in commandPlans)
        {
            CheckPlanOrder(name, plan.CommandText, plan.Parameters);
            Check(!plan.CommandText.Contains(AttentionCanary, StringComparison.Ordinal) &&
                  !plan.CommandText.Contains(TextCanary, StringComparison.Ordinal),
                name + " SQL does not interpolate caller text");
            Check(plan.Parameters.All(parameter => parameter.Value is not null),
                name + " binds non-null parameter values");
        }

        MySqlAuctionCommandPlan myItems = commandPlans.Single(entry => entry.Name == "my-items").Plan;
        Check(Equals(PlanValue(myItems, "@humanName"), AttentionCanary) &&
              Equals(PlanValue(myItems, "@limit"), 8) &&
              Equals(PlanValue(myItems, "@offset"), 8),
            "my-items page query binds name, limit, and unchecked offset");
        MySqlAuctionCommandPlan insert = commandPlans.Single(entry => entry.Name == "insert").Plan;
        Check(Equals(PlanValue(insert, "@itemName"), AttentionCanary) &&
              Equals(PlanValue(insert, "@itemDbName"), TextCanary),
            "insert keeps item names in bound string parameters");

        Check(deletes.Count == 11, "auction deletion plans eleven statements");
        string[] expectedTables =
        [
            "ItemElementAdd", "ItemAddDataByte", "ItemAddDataInt", "ItemAddDataText",
            "ItemFlute", "ItemProgress", "ItemProperty", "ItemValueAdd", "Items",
            "AuctionAttention", "AuctionData"
        ];
        for (int index = 0; index < expectedTables.Length; index++)
        {
            string table = Regex.Match(deletes[index].CommandText, @"DELETE FROM ([A-Za-z]+)").Groups[1].Value;
            Check(table == expectedTables[index],
                "delete statement " + index.ToString(CultureInfo.InvariantCulture) + " matches Delphi order");
        }
        Check(deletes.Take(9).All(plan =>
                Equals(PlanValue(plan, "@auctionId"), 73) &&
                Equals(PlanValue(plan, "@itemType"), MySqlAuctionDB.AuctionItemType) &&
                Equals(PlanValue(plan, "@itemIndex"), 0)),
            "all item deletes bind ParentID, AUCTION_ITEM_TYPE, and ItemIndex 0");

        Check(renames.Count == 3 &&
              renames.All(plan => Equals(PlanValue(plan, "@newName"), TextCanary) &&
                                  Equals(PlanValue(plan, "@oldName"), AttentionCanary)),
            "all rename statements bind new name then old name");

        Check(MySqlAuctionDB.BuildExpireUnbidItemsCommand().CommandText.Contains(
                "(TIMESTAMPDIFF(SECOND, CURRENT_TIMESTAMP, date_add(AddDateTime, interval AuctionTime hour)) <= 0)",
                StringComparison.Ordinal) &&
              MySqlAuctionDB.BuildSettlementCandidatesQuery().CommandText.Contains(
                "(ifnull(A.TradingStatus, 0) = 0)",
                StringComparison.Ordinal),
            "expiry uses <= 0 while active listing and settlement candidates split at the boundary");

        Throws<ArgumentOutOfRangeException>(() => MySqlAuctionDB.BuildListingQuery(
            new MySqlAuctionSearch("", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0, PageSize: 0)),
            "zero page size is rejected");
        Check(MySqlAuctionDB.CalculatePageCount(0, 7) == 0 &&
              MySqlAuctionDB.CalculatePageCount(1, 7) == 1 &&
              MySqlAuctionDB.CalculatePageCount(7, 7) == 1 &&
              MySqlAuctionDB.CalculatePageCount(8, 7) == 2 &&
              MySqlAuctionDB.CalculatePageCount(int.MaxValue, int.MaxValue) == 1,
            "page counts round up without count-plus-divisor overflow");
    }

    private static void CheckTaxAndCurrencyBoundaries()
    {
        Check(MySqlAuctionDB.CalculateSellerTax(100, 50) == 50,
            "exact integer percentage taxes to 50");
        Check(MySqlAuctionDB.CalculateSellerTax(59, 50) == 29 &&
              MySqlAuctionDB.SellerProceeds(59, 50) == 30,
            "binary80 division/multiplication preserves Delphi's 59%50 direction before Round");
        Check(MySqlAuctionDB.CalculateSellerTax(101, 50) == 50 &&
              MySqlAuctionDB.SellerProceeds(101, 50) == 51,
            "binary80 division/multiplication preserves Delphi's 101%50 direction before Round");
        Check(MySqlAuctionDB.CalculateSellerTax(99, 50) == 50,
            "99%50 rounds the post-multiply binary80 value to the even integer 50");
        Check(MySqlAuctionDB.CalculateSellerTax(7, 150) == 10 &&
              MySqlAuctionDB.SellerProceeds(7, 150) == -3,
            "7%150 tax follows binary80 intermediate rounding rather than decimal 10.5");
        Check(MySqlAuctionDB.CalculateSellerTax(-7, 150) == -10 &&
              MySqlAuctionDB.SellerProceeds(-7, 150) == 3,
            "negative bid amounts use symmetric binary80 rounding");

        Check(MySqlAuctionDB.CalculateSellerTax(int.MaxValue, 100) == int.MaxValue &&
              MySqlAuctionDB.CalculateSellerTax(int.MinValue, 100) == int.MinValue &&
              MySqlAuctionDB.SellerProceeds(int.MaxValue, 100) == 0 &&
              MySqlAuctionDB.SellerProceeds(int.MinValue, 100) == 0,
            "int32 bid extrema are handled without overflow at a 100 percent rate");
        Check(MySqlAuctionDB.CalculateSellerTax(100, uint.MaxValue) == -1,
            "a LongWord tax rate narrows to Delphi's signed Integer local before arithmetic");
        Check(MySqlAuctionDB.CalculateSellerTax(100, 0x80000000u) == int.MinValue &&
              MySqlAuctionDB.SellerProceeds(100, 0x80000000u) ==
              unchecked((int)(100L - (long)int.MinValue)),
            "seller credit narrows Int64 proceeds to 32-bit Integer under disabled range checks");

        Check(MySqlAuctionDB.AddCurrencyWithCap(uint.MaxValue - 5, 10) == uint.MaxValue &&
              MySqlAuctionDB.AddCurrencyWithCap(500, 100, 550) == 550 &&
              MySqlAuctionDB.AddCurrencyWithCap(600, 0, 550) == 550 &&
              MySqlAuctionDB.AddCurrencyWithCap(10, -20) == unchecked((uint)-10),
            "currency addition caps Int64 sums and wraps negative values to LongWord");
        Check(MySqlAuctionDB.AddCurrencyWithCap(900, 2, 200, 1000) == 1000 &&
              MySqlAuctionDB.AddCurrencyWithCap(uint.MaxValue - 1, 0, 10, 1000) == uint.MaxValue &&
              MySqlAuctionDB.AddCurrencyWithCap(42, 5, 100, 1000) == 42 &&
              MySqlAuctionDB.AddCurrencyWithCap(42, -1, 100, 1000) == 42,
            "currency 2 uses nHumanMaxGold, other valid currencies use LongWord max, invalid currencies no-op");
    }

    private static void CheckMappersAndNulls()
    {
        DateTime when = new(2024, 2, 3, 4, 5, 6, DateTimeKind.Unspecified);
        DataTable allNull = CreateColumns("N0", "N1", "N2", "N3", "N4", "N5", "N6", "N7", "N8", "N9", "N10");
        AddRow(allNull, Enumerable.Repeat((object?)DBNull.Value, 11).ToArray());
        using (DataTableReader reader = allNull.CreateDataReader())
        {
            Check(reader.Read(), "NULL mapping row exists");
            int dateCalls = 0;
            MySqlAuctionInfo info = MySqlAuctionDB.MapAuctionInfo(reader, 17, _ =>
            {
                dateCalls++;
                return -1d;
            });
            Check(info.AuctionId == 17 && info.HumanName == "" && info.AddDateTime == 0d &&
                  info.AuctionTime == 0 && info.TimeLeft == 0 && info.StartingPrice == 0 &&
                  info.SellingPrice == 0 && info.CurrencyType == 0 && info.LastBidPrice == 0 &&
                  info.LastBidder == "" && info.TradingStatus == 0 && !info.IsItemGive,
                "SQL NULL maps to Delphi accessor defaults");
            Check(dateCalls == 0, "NULL AddDateTime never invokes a hosted date converter");
        }

        DataTable mapping = CreateColumns("N0", "N1", "N2", "N3", "N4", "N5", "N6", "N7", "N8", "N9", "N10");
        AddRow(mapping, "Hero", when, 24, 4294967297L, -1, unchecked((int)3500000000u),
            2, -7, "Bidder", 2, 257);
        using (DataTableReader reader = mapping.CreateDataReader())
        {
            Check(reader.Read(), "mapping row exists");
            object? receivedDate = null;
            MySqlAuctionRecord record = MySqlAuctionDB.MapAuctionRecord(reader, 99, value =>
            {
                receivedDate = value;
                return ((DateTime)value).ToOADate();
            });
            Check(receivedDate is DateTime actual && actual == when &&
                  record.AuctionId == 99 && record.AddDateTime == when.ToOADate() &&
                  record.HumanName == "Hero" && record.TimeLeft == 1 &&
                  record.StartingPrice == uint.MaxValue && record.SellingPrice == 3500000000u &&
                  record.CurrencyType == 2 && record.LastBidPrice == -7 &&
                  record.LastBidder == "Bidder" && record.TradingStatus == 2 &&
                  record.IsItemGive && !record.IsAttention,
                "record mapping preserves ordinals, low 32 bits, and low-byte Boolean");
        }

        DataTable listing = CreateColumns("x0", "x1", "x2", "x3", "x4", "x5", "x6",
            "x7", "x8", "x9", "x10", "x11", "x12");
        AddRow(listing, ulong.MaxValue, "Hero", DBNull.Value, 1, 2, 3, 4, 5, 6, "B", 7, 257, 257);
        AddRow(listing, 42, "Other", when, 1, 2, 3, 4, 5, 6, "B", 7, 255, 256);
        using (DataTableReader reader = listing.CreateDataReader())
        {
            Check(reader.Read(), "first listing row exists");
            MySqlAuctionRecord first = MySqlAuctionDB.MapListingRow(reader, _ => -1d);
            Check(first.AuctionId == -1 && first.AddDateTime == 0d &&
                  first.IsItemGive && first.IsAttention,
                "listing maps AuctionID low bits, NULL date, and two low-byte flags");
            Check(reader.Read(), "second listing row exists");
            MySqlAuctionRecord second = MySqlAuctionDB.MapListingRow(reader, value => ((DateTime)value).ToOADate());
            Check(second.AuctionId == 42 && second.IsItemGive && !second.IsAttention,
                "listing IsAttention uses only the low byte, so 256 is false");
        }

        DataTable myItems = CreateColumns("m0", "m1", "m2", "m3", "m4", "m5",
            "m6", "m7", "m8", "m9", "m10", "m11");
        AddRow(myItems, 77, "Hero", DBNull.Value, 1, 2, 3, 4, 5, 6, "B", 7, 0);
        using (DataTableReader reader = myItems.CreateDataReader())
        {
            Check(reader.Read(), "my-items row exists");
            MySqlAuctionRecord record = MySqlAuctionDB.MapMyItemsRow(reader, _ => -1d);
            Check(record.AuctionId == 77 && record.HumanName == "Hero" &&
                  record.SellingPrice == 4u && record.IsItemGive == false,
                "my-items maps twelve columns with the leading AuctionID");
        }

        DataTable candidateTable = CreateColumns("c0", "c1", "c2", "c3", "c4", "c5", "c6", "c7", "c8");
        AddRow(candidateTable, Enumerable.Repeat((object?)DBNull.Value, 9).ToArray());
        using (DataTableReader reader = candidateTable.CreateDataReader())
        {
            Check(reader.Read(), "settlement candidate row exists");
            MySqlAuctionSettlementCandidate candidate = MySqlAuctionDB.MapSettlementCandidate(reader);
            Check(candidate.AuctionId == 0 && candidate.HumanName == "" &&
                  candidate.CurrencyType == 0 && candidate.LastBidder == "" &&
                  candidate.LastBidPrice == 0 && candidate.DbIndex == 0,
                "settlement candidates map NULL columns to Delphi accessor defaults");
        }
    }

    private static void CheckQueriesAndPageCounts()
    {
        DateTime when = new(2024, 5, 6, 7, 8, 9, DateTimeKind.Unspecified);
        FakeDb fake = new();
        FakeAuctionHost host = new();
        DataTable listing = CreateListingTable();
        AddRow(listing, 10, "Seller", when, 24, 100, 50, 200, 0, 160, "BuyerA", 0, 1, 0);
        AddRow(listing, 11, "Seller2", DBNull.Value, 12, -1, -1, 9, 2, 0, "BuyerB", 0, 1, 257);
        fake.EnqueueReader(listing);
        host.Loader = (_, transaction, auctionId, itemType, itemIndex) =>
        {
            Check(fake.ActiveReaders == 0, "listing loads items only after the DataReader is disposed");
            Check(transaction is null && itemType == MySqlAuctionDB.AuctionItemType && itemIndex == 0,
                "listing item loader gets no transaction and auction item type/index");
            return "payload-" + auctionId.ToString(CultureInfo.InvariantCulture);
        };

        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            var target = new List<MySqlAuctionRecord>();
            int added = adapter.QueryAllItems(new MySqlAuctionSearch(
                "", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0), target);
            Check(added == 2 && target.Count == 2 &&
                  target[0].AuctionId == 10 && target[0].ActionItem as string == "payload-10" &&
                  target[1].AuctionId == 11 && target[1].StartingPrice == uint.MaxValue &&
                  target[1].IsAttention,
                "listing query maps rows and attaches loaded items");
        }
        Check(fake.ActiveReaders == 0 && fake.LiveConnections == 0 && host.Errors.Count == 0,
            "listing query disposes reader and connection without errors");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        DataTable myItems = CreateListingTable(includeAttention: false);
        AddRow(myItems, 21, "Seller", when, 1, 2, 3, 4, 5, 6, "Bidder", 7, 1);
        fake.EnqueueReader(myItems);
        host.Loader = (_, _, id, _, _) =>
        {
            Check(fake.ActiveReaders == 0, "my-items disposes its reader before loading items");
            return id;
        };
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            IReadOnlyList<MySqlAuctionRecord> result = adapter.QueryMyItems("Seller", 2);
            Check(result.Count == 1 && result[0].AuctionId == 21 && Equals(result[0].ActionItem, 21),
                "my-items convenience overload returns mapped records");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        DataTable attentionIds = CreateColumns("AuctionID");
        AddRow(attentionIds, 41);
        AddRow(attentionIds, 42);
        DataTable existingAuction = CreateInfoTable();
        AddRow(existingAuction, "Seller", when, 24, 100, 5, 10, 0, 0, "Bidder", 0, 0);
        DataTable missingAuction = CreateInfoTable();
        fake.EnqueueReader(attentionIds);
        fake.EnqueueReader(existingAuction);
        fake.EnqueueReader(missingAuction);
        host.Loader = (_, _, id, _, _) =>
        {
            Check(fake.ActiveReaders == 0, "attention item loads happen with no active reader");
            return "attention-" + id.ToString(CultureInfo.InvariantCulture);
        };
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            IReadOnlyList<MySqlAuctionRecord> result = adapter.QueryMyAttentionItems("Watcher", 1);
            Check(result.Count == 2 && result[0].AuctionId == 41 && result[0].LastBidder == "Bidder" &&
                  Equals(result[0].ActionItem, "attention-41") &&
                  result[1].AuctionId == 42 && result[1].HumanName == "" &&
                  result[1].StartingPrice == 0 && !result[1].IsAttention &&
                  Equals(result[1].ActionItem, "attention-42"),
                "attention query maps existing rows and produces a deterministic empty record for a missing auction");
        }
        Check(host.Errors.Count == 0, "missing attention target is not reported as a database failure");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        DataTable infoTable = CreateInfoTable();
        AddRow(infoTable, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value,
            DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);
        fake.EnqueueReader(infoTable);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.TryGetAuctionInfo(50, out MySqlAuctionInfo? info) && info is not null &&
                  info.AuctionId == 50 && info.HumanName == "" && info.AddDateTime == 0d && !info.IsItemGive,
                "TryGetAuctionInfo maps one all-NULL row and uses the requested id");
            Check(host.LoadCalls.Count == 0, "GetAuctionInfo does not load an item");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueReader(CreateInfoTable());
        fake.EnqueueReader(CreateInfoTable());
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.TryGetAuctionInfo(51, out MySqlAuctionInfo? missingInfo) && missingInfo is null &&
                  adapter.GetAuctionInfo(51) is null,
                "empty auction-info results return false/null");
        }
        Check(host.Errors.Count == 0, "an empty single-row query is not a database error");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        DataTable recordTable = CreateInfoTable();
        AddRow(recordTable, "Seller", when, 24, 10, 20, 30, 0, 40, "Buyer", 1, 256);
        fake.EnqueueReader(recordTable);
        host.Loader = (_, transaction, id, _, _) =>
        {
            Check(fake.ActiveReaders == 0 && transaction is null,
                "GetAuctionRecord loads its item after closing the reader");
            return "record-" + id.ToString(CultureInfo.InvariantCulture);
        };
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.TryGetAuctionRecord(60, out MySqlAuctionRecord? record) && record is not null &&
                  record.AuctionId == 60 && !record.IsItemGive && !record.IsAttention &&
                  Equals(record.ActionItem, "record-60"),
                "GetAuctionRecord loads an item and always initializes IsAttention false");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueReader(CreateInfoTable());
        fake.EnqueueReader(CreateInfoTable());
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.TryGetAuctionRecord(61, out MySqlAuctionRecord? missingRecord) &&
                  missingRecord is null && adapter.GetAuctionRecord(61) is null,
                "empty auction-record results return false/null");
            Check(host.LoadCalls.Count == 0 && host.Errors.Count == 0,
                "empty auction-record results neither load an item nor report an error");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost { AuctionItemColors = new byte[] { 3, 4, 5, 6, 7, 8 } };
        fake.EnqueueScalar(15);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            int pages = adapter.GetAllItemsPageCount("", TItemGroup.All, 0b11, 0, 500, 100);
            Check(pages == 3, "page count uses ceiling division over AUCTION_PAGE_COUNT");
        }
        Check(fake.Commands.Count == 1 &&
              Equals(ParameterValue(fake.Commands[0], "@color0"), (byte)3) &&
              Equals(ParameterValue(fake.Commands[0], "@color1"), (byte)4) &&
              Equals(ParameterValue(fake.Commands[0], "@minPrice"), 100u) &&
              Equals(ParameterValue(fake.Commands[0], "@maxPrice"), 500u),
            "legacy page-count overload reads host colors and swaps reversed bounds");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(8);
        fake.EnqueueScalar(14);
        fake.EnqueueScalar(DBNull.Value);
        fake.EnqueueScalar(9L);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.GetMyItemsPageCount("Hero") == 2 &&
                  adapter.GetMyAttentionPageCount("Hero") == 2 &&
                  adapter.GetMyAuctioningItemsCount("Hero") == 0 &&
                  adapter.GetMySellFailItemsCount("Hero") == 9,
                "page counts and raw counts map NULL to zero and truncate numeric scalars");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueError("page count failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.GetMyItemsPageCount("Hero") == 0 &&
                  host.Errors.Count == 1 && host.Errors[0] == "page count failed",
                "page-count database failures are reported and return zero");
        }

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueReader(CreateListingTable());
        host.Loader = (_, _, _, _, _) => throw new InvalidOperationException("loader failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.QueryAllItems(new MySqlAuctionSearch(
                "", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0)).Count == 0,
                "empty listing reader returns an empty result");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueError("open reader failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.TryGetAuctionRecord(5, out _) &&
                  host.Errors.Count == 1 && host.Errors[0] == "open reader failed",
                "query exceptions are reported through the database failure callback");
        }
        Check(fake.LiveConnections == 0, "failed queries dispose their connection");

        fake = new FakeDb();
        fake.EnqueueScalar(15L);
        using (FakeConnection connection = fake.CreateConnection())
        {
            var countPlan = new MySqlAuctionQueryPlan(
                "select Count(*) from AuctionData;",
                Array.Empty<MySqlAuctionParameter>(),
                7);
            Check(connection.State == ConnectionState.Closed,
                "ExecutePageCount receives a closed caller connection");
            int pages = MySqlAuctionDB.ExecutePageCount(connection, countPlan);
            Check(pages == 3 && connection.State == ConnectionState.Closed,
                "ExecutePageCount opens a closed connection, maps the count, and closes it again");
        }
        fake.AssertExhausted();
    }

    private static void CheckAddAuctionTransactions()
    {
        const string Seller = "Seller'O%_ --";
        FakeDb fake = new();
        FakeAuctionHost host = new();
        fake.EnqueueScalar(41);
        fake.EnqueueNonQuery(1);
        host.NameProcessor = name => "Renamed:" + name;
        host.Saver = (connection, transaction, payload, auctionId, itemType, itemIndex) =>
        {
            Check(fake.ActiveReaders == 0, "AddAuctionItem persists the item with no active reader");
            Check(payload as string == "payload", "SaveItemToDb receives the user item payload");
            Check(transaction is FakeTransaction fakeTransaction &&
                  fakeTransaction.State == FakeTransactionState.Active,
                "SaveItemToDb runs inside the still-active insert transaction");
            Check(connection is FakeConnection fakeConnection &&
                  ReferenceEquals(fakeConnection.CurrentTransaction, transaction),
                "SaveItemToDb receives the same connection/transaction as the auction insert");
            fake.EventLog.Add("host.save");
        };

        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            int id = adapter.AddAuctionItem(
                Seller,
                24,
                100,
                500,
                2,
                new MySqlAuctionUserItem(Color: 0, NameFlagValue: 1, Name: "Custom", Payload: "payload"),
                new MySqlAuctionStdItem(StdMode: 10, Overlap: 0, Shape: 0, Color: 7, DbName: "Dress.db"));
            Check(id == 41, "AddAuctionItem returns the allocated id after commit");
        }

        Check(fake.Commands.Count == 2 && fake.Commands[0].CommandText.StartsWith("select ifnull", StringComparison.Ordinal) &&
              fake.Commands[0].Transaction is null &&
              fake.Commands[1].CommandText.StartsWith("insert into AuctionData", StringComparison.Ordinal),
            "AddAuctionItem allocates id before starting the insert transaction");
        FakeCommand insert = fake.Commands[1];
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.Committed &&
              ReferenceEquals(insert.Transaction, fake.Transactions[0]),
            "auction insert and item persistence commit in one transaction");
        Check(Equals(ParameterValue(insert, "@auctionId"), 41) &&
              Equals(ParameterValue(insert, "@humanName"), Seller) &&
              Equals(ParameterValue(insert, "@itemGroup"), (int)TItemGroup.Dress) &&
              Equals(ParameterValue(insert, "@itemColor"), 7) &&
              Equals(ParameterValue(insert, "@auctionTime"), 24) &&
              Equals(ParameterValue(insert, "@startingPrice"), 100) &&
              Equals(ParameterValue(insert, "@sellingPrice"), 500) &&
              Equals(ParameterValue(insert, "@currencyType"), 2) &&
              Equals(ParameterValue(insert, "@itemDbName"), "Dress.db") &&
              Equals(ParameterValue(insert, "@itemName"), "Renamed:Custom"),
            "insert binds Delphi's item group, fallback color, prices, and renamed item");
        Check(!insert.CommandText.Contains(Seller, StringComparison.Ordinal) &&
              !insert.CommandText.Contains("Renamed:Custom", StringComparison.Ordinal),
            "insert parameterizes seller and item text");
        Check(host.ProcessedNames.Count == 1 && host.ProcessedNames[0] == "Custom" &&
              host.SaveCalls.Count == 1 && host.SaveCalls[0].AuctionId == 41 &&
              host.SaveCalls[0].ItemType == MySqlAuctionDB.AuctionItemType &&
              host.SaveCalls[0].ItemIndex == 0,
            "named-item processing and item save use the allocated auction id");
        int saveEvent = fake.EventLog.IndexOf("host.save");
        int commitEvent = fake.EventLog.IndexOf("db.commit");
        Check(saveEvent >= 0 && commitEvent > saveEvent,
            "item save occurs before the transaction commit");
        Check(host.Errors.Count == 0 && fake.LiveConnections == 0, "successful add closes its connection");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(null);
        fake.EnqueueNonQuery();
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            int id = adapter.AddAuctionItem(
                "Seller",
                12,
                5,
                9,
                0,
                new MySqlAuctionUserItem(Color: 5, NameFlagValue: 1, Name: "", Payload: null),
                new MySqlAuctionStdItem(StdMode: 5, Overlap: 0, Shape: 0, Color: 8, DbName: "Weapon.db"));
            Check(id == 1, "an empty max-id result starts allocation at one");
        }
        insert = fake.Commands[1];
        Check(Equals(ParameterValue(insert, "@auctionId"), 1) &&
              Equals(ParameterValue(insert, "@itemGroup"), (int)TItemGroup.Weapon) &&
              Equals(ParameterValue(insert, "@itemColor"), 5) &&
              Equals(ParameterValue(insert, "@itemName"), "") &&
              host.ProcessedNames.Count == 0,
            "AddAuctionItem uses non-zero user color and skips empty-name processing");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(DBNull.Value);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            int id = adapter.AddAuctionItem(
                "Seller",
                1,
                1,
                1,
                0,
                new MySqlAuctionUserItem(),
                new MySqlAuctionStdItem());
            Check(id == 0, "a selected NULL max-id maps to zero and skips opening a transaction");
        }
        Check(fake.Transactions.Count == 0 && fake.Commands.Count == 1 && host.Errors.Count == 0,
            "nonpositive auction id returns 0 without transaction or error reporting");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost
        {
            NameProcessor = _ => throw new InvalidOperationException("rename failed")
        };
        fake.EnqueueScalar(12);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            int id = adapter.AddAuctionItem(
                "Seller",
                1,
                1,
                1,
                0,
                new MySqlAuctionUserItem(Color: 1, NameFlagValue: 1, Name: "Bad"),
                new MySqlAuctionStdItem(StdMode: 1));
            Check(id == 0 && host.Errors.Count == 1 && host.Errors[0] == "rename failed",
                "item-name processing failure returns 0 and reports the error");
        }
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              fake.Commands.Count == 1 && host.SaveCalls.Count == 0,
            "name processing executes inside the transaction and rolls it back on failure");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost
        {
            Saver = (_, _, _, _, _, _) => throw new InvalidOperationException("save failed")
        };
        fake.EnqueueScalar(13);
        fake.EnqueueNonQuery();
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.AddAuctionItem(
                      "Seller",
                      1,
                      1,
                      1,
                      0,
                      new MySqlAuctionUserItem(),
                      new MySqlAuctionStdItem()) == 0 &&
                  host.Errors.Contains("save failed"),
                "SaveItemToDb failure returns 0 and reports the exception");
        }
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              fake.Commands.Count == 2,
            "SaveItemToDb failure rolls back the preceding auction insert");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(14);
        fake.EnqueueNonQuery();
        fake.FailNextCommit = true;
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.AddAuctionItem(
                      "Seller",
                      1,
                      1,
                      1,
                      0,
                      new MySqlAuctionUserItem(),
                      new MySqlAuctionStdItem()) == 0 &&
                  host.Errors.Contains("forced commit failure"),
                "commit failure returns 0 rather than retaining Delphi's stale pre-commit id");
        }
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              fake.LiveConnections == 0,
            "commit failure invokes rollback and disposes the connection");
        fake.AssertExhausted();
    }

    private static void CheckCancelRetrieveAndAttention()
    {
        const string Human = "H'ero%_ --";
        FakeDb fake = new();
        FakeAuctionHost host = new();
        fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.CancelAuctionItem(Human, 73),
                "CancelAuctionItem returns true even when zero rows are affected");
        }
        Check(fake.Transactions.Count == 0 && fake.Commands.Count == 1 &&
              !fake.Commands[0].CommandText.Contains(Human, StringComparison.Ordinal) &&
              Equals(ParameterValue(fake.Commands[0], "@auctionId"), 73) &&
              Equals(ParameterValue(fake.Commands[0], "@humanName"), Human),
            "cancel binds owner/name and does not open a transaction");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueError("cancel failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.CancelAuctionItem(Human, 73) &&
                  host.Errors.Count == 1 && host.Errors[0] == "cancel failed",
                "cancel database failure reports and returns false");
        }
        Check(fake.LiveConnections == 0, "failed cancel disposes its connection");

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.RetrieveAuctionItem(74),
                "RetrieveAuctionItem returns true even when zero rows are affected");
        }
        Check(fake.Transactions.Count == 0 &&
              Equals(ParameterValue(fake.Commands[0], "@auctionId"), 74),
            "retrieve binds the auction id without a transaction");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueError("retrieve failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.RetrieveAuctionItem(74) && host.Errors[0] == "retrieve failed",
                "retrieve database failure reports and returns false");
        }

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.AddAttentionItem(Human, 80) && fake.Commands.Count == 1,
                "adding an existing attention returns false without inserting");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(DBNull.Value);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.AddAttentionItem(Human, 80) && fake.Commands.Count == 1,
                "a selected DBNull still counts as an existing attention row");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(null);
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.AddAttentionItem(Human, 81), "adding a new attention executes the insert");
        }
        Check(fake.Transactions.Count == 0 && fake.Commands.Count == 2 &&
              fake.Commands[1].CommandText.StartsWith("INSERT INTO AuctionAttention", StringComparison.Ordinal) &&
              Equals(ParameterValue(fake.Commands[1], "@humanName"), Human) &&
              Equals(ParameterValue(fake.Commands[1], "@auctionId"), 81) &&
              !fake.Commands[1].CommandText.Contains(Human, StringComparison.Ordinal),
            "attention insert is parameterized and uses no explicit transaction");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(null);
        fake.EnqueueError("attention insert failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.AddAttentionItem(Human, 81) &&
                  host.Errors.Count == 1 && host.Errors[0] == "attention insert failed",
                "attention insert failure reports and returns false");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(null);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.DeleteAttentionItem(Human, 82) && fake.Commands.Count == 1,
                "deleting a missing attention returns false without executing delete");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(DBNull.Value);
        fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.DeleteAttentionItem(Human, 82) && fake.Commands.Count == 2,
                "a selected DBNull counts as an existing row and attempts delete");
        }
        Check(fake.Transactions.Count == 0 &&
              Equals(ParameterValue(fake.Commands[1], "@humanName"), Human) &&
              Equals(ParameterValue(fake.Commands[1], "@auctionId"), 82),
            "attention delete binds name/id without a transaction");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(1);
        fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.DeleteAttentionItem(Human, 83),
                "attention delete returns true on a successful zero-row delete");
        }
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(1);
        fake.EnqueueError("attention delete failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.DeleteAttentionItem(Human, 83) &&
                  host.Errors.Contains("attention delete failed"),
                "attention delete failure reports and returns false");
        }
        fake.AssertExhausted();
    }

    private static void CheckJoinBidTransactions()
    {
        const string Human = "Bidder'O%_";
        FakeDb fake = new();
        FakeAuctionHost host = new();
        fake.EnqueueScalar(null);
        fake.EnqueueNonQuery(1);
        fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.JoinItemBid(Human, 73, 250, isSell: false),
                "normal bid inserts attention and updates the bid in one transaction");
        }
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.Committed &&
              fake.Commands.Count == 3 &&
              fake.Commands.All(command => ReferenceEquals(command.Transaction, fake.Transactions[0])),
            "attention insert and bid update share the committed transaction");
        FakeCommand update = fake.Commands[2];
        Check(update.CommandText.StartsWith("UPDATE AuctionData set LastBidder", StringComparison.Ordinal) &&
              update.CommandText.Contains("LastBidPrice = @price", StringComparison.Ordinal) &&
              !update.CommandText.Contains("TradingStatus = 2", StringComparison.Ordinal) &&
              !update.CommandText.Contains(Human, StringComparison.Ordinal) &&
              Equals(ParameterValue(update, "@humanName"), Human) &&
              Equals(ParameterValue(update, "@price"), 250) &&
              Equals(ParameterValue(update, "@auctionId"), 73),
            "normal bid uses parameterized bid update without marking it sold");
        Check(host.Errors.Count == 0, "normal join has no reported error");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(1);
        fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.JoinItemBid(Human, 74, 900, isSell: true),
                "existing attention skips insert and commits a buy-now update");
        }
        Check(fake.Commands.Count == 2 &&
              fake.Commands[1].CommandText.Contains("TradingStatus = 2", StringComparison.Ordinal) &&
              fake.Transactions.Count == 1 &&
              fake.Transactions[0].State == FakeTransactionState.Committed,
            "one-price purchase updates bid fields and TradingStatus=2");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueError("attention lookup failed");
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.JoinItemBid(Human, 75, 300, isSell: false) &&
                  host.Errors.Count == 1 && host.Errors[0] == "attention lookup failed",
                "attention failure is reported but ignored before the bid update");
        }
        Check(fake.Commands.Count == 2 &&
              ReferenceEquals(fake.Commands[1].Transaction, fake.Transactions[0]) &&
              fake.Transactions[0].State == FakeTransactionState.Committed,
            "ignored attention failure still commits the bid update");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(null);
        fake.EnqueueError("attention insert failed");
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.JoinItemBid(Human, 76, 301, isSell: false) &&
                  host.Errors.Count == 1 && host.Errors[0] == "attention insert failed",
                "attention insert failure is caught while the transaction remains usable");
        }
        Check(fake.Commands.Count == 3 &&
              fake.Transactions[0].State == FakeTransactionState.Committed,
            "bid update commits after a caught attention insert failure");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueScalar(null);
        fake.EnqueueNonQuery(1);
        fake.EnqueueError("bid update failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.JoinItemBid(Human, 77, 302, isSell: false) &&
                  host.Errors.Count == 1 && host.Errors[0] == "bid update failed",
                "bid update failure reports and returns false");
        }
        Check(fake.Transactions.Count == 1 &&
              fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              fake.Commands.Count == 3 &&
              fake.LiveConnections == 0,
            "bid update failure rolls back the earlier attention insert");
        fake.AssertExhausted();
    }

    private static void CheckDeleteAndRenameTransactions()
    {
        FakeDb fake = new();
        FakeAuctionHost host = new();
        for (int index = 0; index < 11; index++)
            fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.DeleteAuctionItem("unused'name", 73),
                "DeleteAuctionItem returns true after all eleven zero-row deletes");
        }
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.Committed &&
              fake.Commands.Count == 11 &&
              fake.Commands.All(command => ReferenceEquals(command.Transaction, fake.Transactions[0])),
            "all eleven delete statements share one committed transaction");
        Check(fake.Commands.All(command => !command.CommandText.Contains("unused", StringComparison.Ordinal)) &&
              fake.Commands.Take(9).All(command =>
                  Equals(ParameterValue(command, "@auctionId"), 73) &&
                  Equals(ParameterValue(command, "@itemType"), MySqlAuctionDB.AuctionItemType) &&
                  Equals(ParameterValue(command, "@itemIndex"), 0)) &&
              fake.Commands.Skip(9).All(command =>
                  Equals(ParameterValue(command, "@auctionId"), 73)),
            "delete commands bind auction id and source item type/index");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        for (int index = 0; index < 4; index++)
            fake.EnqueueNonQuery(1);
        fake.EnqueueError("delete statement failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.DeleteAuctionItem("unused", 74) &&
                  host.Errors.Count == 1 && host.Errors[0] == "delete statement failed",
                "a middle delete failure reports and returns false");
        }
        Check(fake.Transactions.Count == 1 &&
              fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              fake.Commands.Count == 5 && fake.LiveConnections == 0,
            "a middle delete failure rolls back every prior delete and stops the loop");
        fake.AssertExhausted();

        const string OldName = "Old'O%_ --";
        const string NewName = "New\"X%_ --";
        fake = new FakeDb();
        host = new FakeAuctionHost();
        for (int index = 0; index < 3; index++)
            fake.EnqueueNonQuery(0);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.HumanRename(OldName, NewName),
                "HumanRename returns true after all three zero-row updates");
        }
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.Committed &&
              fake.Commands.Count == 3 &&
              fake.Commands.All(command =>
                  ReferenceEquals(command.Transaction, fake.Transactions[0]) &&
                  !command.CommandText.Contains(OldName, StringComparison.Ordinal) &&
                  !command.CommandText.Contains(NewName, StringComparison.Ordinal) &&
                  Equals(ParameterValue(command, "@newName"), NewName) &&
                  Equals(ParameterValue(command, "@oldName"), OldName)),
            "all three rename updates bind new/old names in one transaction");
        Check(fake.Commands[0].CommandText.Contains("set HumanName = @newName where HumanName = @oldName", StringComparison.Ordinal) &&
              fake.Commands[1].CommandText.Contains("set LastBidder = @newName where LastBidder = @oldName", StringComparison.Ordinal) &&
              fake.Commands[2].CommandText.Contains("set HumanName = @newName where HumanName = @oldName", StringComparison.Ordinal),
            "rename covers AuctionData owner, LastBidder, and AuctionAttention");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueNonQuery();
        fake.EnqueueError("rename failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(!adapter.HumanRename(OldName, NewName) &&
                  host.Errors.Count == 1 && host.Errors[0] == "rename failed",
                "rename second-statement failure reports and returns false");
        }
        Check(fake.Transactions.Count == 1 &&
              fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              fake.Commands.Count == 2 && fake.LiveConnections == 0,
            "rename failure rolls back prior updates and stops");
        fake.AssertExhausted();
    }

    private static void CheckSettlementTransactions()
    {
        FakeDb fake = new();
        FakeAuctionHost host = new();
        FakeSettlementSession session = new(fake.EventLog);
        host.TaxRates[0] = 50;
        host.StandardItemFinder = dbIndex =>
            dbIndex == 55 ? new MySqlAuctionStandardItemInfo("Sword", true) : null;
        host.SettlementFactory = () => session;
        DataTable candidates = CreateCandidateTable();
        AddRow(candidates, 7, "Seller", 0, 10, 60, "Buyer", 59, 55, 77);
        AddRow(candidates, 8, "Seller2", 9, 20, 80, "Buyer2", 80, 56, 88);
        fake.EnqueueNonQuery(2);
        fake.EnqueueReader(candidates);
        fake.EnqueueNonQuery(1);
        fake.EnqueueNonQuery(1);

        MySqlAuctionRunResult run;
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
            run = adapter.RunSettlement();

        Check(run.ExpiredUnbidCount == 2 && run.Settlements.Count == 2 &&
              host.SettlementStarts == 1,
            "settlement expires unbid rows, loads candidates, and starts one host session");
        Check(host.TaxRateRequests.SequenceEqual([0]),
            "tax configuration is queried only for currency types 0 through 4");
        Check(run.Settlements[0].AuctionId == 7 && run.Settlements[0].SellerName == "Seller" &&
              run.Settlements[0].BuyerName == "Buyer" && run.Settlements[0].FinalPrice == 59 &&
              run.Settlements[0].TaxRatePercent == 50 && run.Settlements[0].SellerTax == 29 &&
              run.Settlements[0].SellerProceeds == 30 && run.Settlements[0].ItemName == "Sword" &&
              run.Settlements[1].AuctionId == 8 && run.Settlements[1].TaxRatePercent == 0 &&
              run.Settlements[1].SellerTax == 0 && run.Settlements[1].SellerProceeds == 80 &&
              run.Settlements[1].ItemName == "",
            "settlement records capture tax, proceeds, missing standard items, and invalid currency defaults");
        Check(session.Credits.Count == 1 &&
              session.Credits[0] == new FakeCredit("Seller", 77, 0, 30, "Sword"),
            "seller credit uses binary80 tax, MakeIndex, currency, and item name");
        Check(session.Logs.Count == 2 &&
              session.Logs[0].Kind == MySqlAuctionItemTransferLogKind.Sell &&
              session.Logs[0].ItemName == "Sword" && session.Logs[0].MakeIndex == 77 &&
              session.Logs[0].SellerName == "Seller" && session.Logs[0].BuyerName == "Buyer" &&
              session.Logs[0].PlayerName == "Seller" &&
              session.Logs[1].Kind == MySqlAuctionItemTransferLogKind.Buy &&
              session.Logs[1].PlayerName == "Buyer",
            "NeedIdentify emits seller and buyer transfer logs with source fields");
        Check(session.Scripts.Count == 4 &&
              session.Scripts.Select(call => call.ScriptLabel).SequenceEqual(
                  [MySqlAuctionDB.SellerSettlementScript, MySqlAuctionDB.BuyerSettlementScript,
                   MySqlAuctionDB.SellerSettlementScript, MySqlAuctionDB.BuyerSettlementScript]) &&
              session.Scripts[0].PlayerName == "Seller" &&
              session.Scripts[1].PlayerName == "Buyer" &&
              session.Scripts[0].Context.StartingPrice == 10 &&
              session.Scripts[0].Context.SellingPrice == 60 &&
              session.Scripts[0].Context.FinalPrice == 59 &&
              session.Scripts[0].Context.InvalidPrice == 0 &&
              session.Scripts[0].Context.CurrencyType == 0 &&
              session.Scripts[0].Context.Sold &&
              session.Scripts[2].Context.CurrencyType == 9 &&
              session.Scripts[2].Context.ItemName == "",
            "online script callbacks run seller then buyer for every candidate");
        Check(fake.Transactions.Count == 1 && fake.Transactions[0].State == FakeTransactionState.Committed &&
              fake.Commands.Count == 4 &&
              fake.Commands.All(command => ReferenceEquals(command.Transaction, fake.Transactions[0])) &&
              fake.Commands[2].CommandText.StartsWith("update AuctionData set TradingStatus = 2", StringComparison.Ordinal) &&
              Equals(ParameterValue(fake.Commands[2], "@auctionId"), 7) &&
              Equals(ParameterValue(fake.Commands[3], "@auctionId"), 8),
            "expiry, candidate query, and mark-sold updates share one transaction");
        int databaseCommit = fake.EventLog.IndexOf("db.commit");
        int sessionCommit = fake.EventLog.IndexOf("session.commit");
        Check(databaseCommit >= 0 && sessionCommit > databaseCommit &&
              session.CommitCalled && !session.RollbackCalled && session.Disposed,
            "database commits before host settlement effects commit and the session is disposed");
        Check(host.Errors.Count == 0 && fake.LiveConnections == 0, "normal settlement closes the connection");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        fake.EnqueueNonQuery(3);
        fake.EnqueueReader(CreateCandidateTable());
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            MySqlAuctionRunResult empty = adapter.RunSettlement();
            Check(empty.ExpiredUnbidCount == 3 && empty.Settlements.Count == 0,
                "an empty settlement candidate set returns only the expiry count");
        }
        Check(fake.Transactions[0].State == FakeTransactionState.Committed &&
              host.SettlementStarts == 0,
            "empty candidate settlement commits expiry without starting a host session");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        session = new FakeSettlementSession(fake.EventLog)
        {
            OnLog = count =>
            {
                if (count == 1) throw new InvalidOperationException("log failed");
            }
        };
        host.StandardItemFinder = _ => new MySqlAuctionStandardItemInfo("Ring", true);
        host.SettlementFactory = () => session;
        candidates = CreateCandidateTable();
        AddRow(candidates, 10, "Seller", 0, 1, 2, "Buyer", 3, 90, 91);
        fake.EnqueueNonQuery(0);
        fake.EnqueueReader(candidates);
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            MySqlAuctionRunResult result = adapter.RunSettlement();
            Check(result.Settlements.Count == 1, "log failure does not abort settlement");
        }
        Check(session.Credits.Count == 1 && session.Logs.Count == 1 && session.Scripts.Count == 0 &&
              session.CommitCalled && host.Errors.Count == 0,
            "transfer-log exceptions are swallowed and skip later scripts while still committing");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        session = new FakeSettlementSession(fake.EventLog)
        {
            OnScript = count =>
            {
                if (count == 1) throw new InvalidOperationException("script failed");
            }
        };
        host.SettlementFactory = () => session;
        candidates = CreateCandidateTable();
        AddRow(candidates, 11, "Seller", 0, 1, 2, "Buyer", 3, 90, 91);
        fake.EnqueueNonQuery(0);
        fake.EnqueueReader(candidates);
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Check(adapter.RunSettlement().Settlements.Count == 1,
                "seller script failure does not abort settlement");
        }
        Check(session.Scripts.Count == 1 &&
              session.Scripts[0].ScriptLabel == MySqlAuctionDB.SellerSettlementScript &&
              session.CommitCalled && host.Errors.Count == 0,
            "a thrown seller script skips the buyer script but still marks the auction sold");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        session = new FakeSettlementSession(fake.EventLog);
        host.SettlementFactory = () => session;
        candidates = CreateCandidateTable();
        AddRow(candidates, 20, "Seller1", 0, 1, 2, "Buyer1", 3, 90, 91);
        AddRow(candidates, 21, "Seller2", 0, 1, 2, "Buyer2", 4, 92, 93);
        fake.EnqueueNonQuery(0);
        fake.EnqueueReader(candidates);
        fake.EnqueueNonQuery(1);
        fake.EnqueueError("mark sold failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Throws<InvalidOperationException>(() => adapter.RunSettlement(),
                "direct RunSettlement propagates a mark-sold database failure");
        }
        Check(fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              session.RollbackCalled && !session.CommitCalled && session.Disposed && host.Errors.Count == 0,
            "mark-sold failure rolls back the database transaction and staged host effects");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        session = new FakeSettlementSession(fake.EventLog)
        {
            OnCredit = count =>
            {
                if (count == 2) throw new InvalidOperationException("credit failed");
            }
        };
        host.SettlementFactory = () => session;
        candidates = CreateCandidateTable();
        AddRow(candidates, 30, "Seller1", 0, 1, 2, "Buyer1", 3, 90, 91);
        AddRow(candidates, 31, "Seller2", 0, 1, 2, "Buyer2", 4, 92, 93);
        fake.EnqueueNonQuery(0);
        fake.EnqueueReader(candidates);
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Throws<InvalidOperationException>(() => adapter.RunSettlement(),
                "seller-credit failure propagates out of direct RunSettlement");
        }
        Check(fake.Commands.Count == 3 && fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              session.Credits.Count == 2 && session.RollbackCalled && !session.CommitCalled,
            "credit failure rolls back earlier marks and all staged credits");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        session = new FakeSettlementSession(fake.EventLog);
        host.SettlementFactory = () => session;
        candidates = CreateCandidateTable();
        AddRow(candidates, 40, "Seller", 0, 1, 2, "Buyer", 3, 90, 91);
        fake.EnqueueNonQuery(0);
        fake.EnqueueReader(candidates);
        fake.EnqueueError("run mark failed");
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            adapter.Run();
            Check(host.Errors.Count == 1 && host.Errors[0] == "run mark failed",
                "Run catches and reports settlement failures instead of throwing");
        }
        Check(fake.Transactions[0].State == FakeTransactionState.RolledBack &&
              session.RollbackCalled && session.Disposed,
            "Run still rolls back database and session on failure");
        fake.AssertExhausted();

        fake = new FakeDb();
        host = new FakeAuctionHost();
        session = new FakeSettlementSession(fake.EventLog)
        {
            OnCommit = () => throw new InvalidOperationException("session commit failed")
        };
        host.SettlementFactory = () => session;
        candidates = CreateCandidateTable();
        AddRow(candidates, 50, "Seller", 0, 1, 2, "Buyer", 3, 90, 91);
        fake.EnqueueNonQuery(0);
        fake.EnqueueReader(candidates);
        fake.EnqueueNonQuery(1);
        using (MySqlAuctionDatabase adapter = new(fake.CreateConnection, host))
        {
            Throws<InvalidOperationException>(() => adapter.RunSettlement(),
                "session commit failure propagates after database commit");
        }
        Check(fake.Transactions[0].State == FakeTransactionState.Committed &&
              session.CommitCalled && session.RollbackCalled && session.Disposed,
            "session commit failure attempts host rollback but cannot undo the committed database transaction");
        Check(fake.EventLog.IndexOf("db.commit") < fake.EventLog.IndexOf("session.commit"),
            "database commit precedes the host session commit boundary");
        fake.AssertExhausted();
    }

    private static void CheckConnectionFailureDefaults()
    {
        FakeAuctionHost host = new();
        using (MySqlAuctionDatabase adapter = new(() => null!, host))
        {
            IReadOnlyList<MySqlAuctionRecord> items = adapter.QueryMyItems("Hero", 1);
            Check(items.Count == 0 && host.Errors.Count == 1 &&
                  host.Errors[0].Contains("null", StringComparison.OrdinalIgnoreCase),
                "null connection factory maps to empty query result and reports the failure");
        }

        host = new FakeAuctionHost();
        using (MySqlAuctionDatabase adapter = new(() => null!, host))
        {
            adapter.Run();
            Check(host.Errors.Count == 1 && host.Errors[0].Contains("null", StringComparison.OrdinalIgnoreCase),
                "Run maps connection acquisition failures to the database error callback");
        }
    }

    private static void CheckPlanOrder(string name, string sql, IReadOnlyList<MySqlAuctionParameter> parameters)
    {
        List<string> occurrences = Regex.Matches(sql, @"@[A-Za-z_][A-Za-z0-9_]*")
            .Cast<Match>()
            .Select(match => match.Value)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        List<string> bound = parameters.Select(parameter => parameter.Name).ToList();
        Check(occurrences.SequenceEqual(bound, StringComparer.Ordinal),
            name + " parameter order follows first SQL occurrence");
    }

    private static object? PlanValue(MySqlAuctionQueryPlan plan, string name) =>
        plan.Parameters.Single(parameter => parameter.Name == name).Value;

    private static object? PlanValue(MySqlAuctionCommandPlan plan, string name) =>
        plan.Parameters.Single(parameter => parameter.Name == name).Value;

    private static object? ParameterValue(FakeCommand command, string name) =>
        command.Parameters.Cast<DbParameter>().Single(parameter => parameter.ParameterName == name).Value;

    private static DataTable CreateColumns(params string[] names)
    {
        var table = new DataTable();
        foreach (string name in names)
            table.Columns.Add(name, typeof(object));
        return table;
    }

    private static DataTable CreateListingTable(bool includeAttention = true)
    {
        var names = new List<string>
        {
            "AuctionID", "HumanName", "AddDateTime", "AuctionTime", "TimeLeft",
            "StartingPrice", "SellingPrice", "CurrencyType", "LastBidPrice",
            "LastBidder", "TradingStatus", "IsItemGive"
        };
        if (includeAttention)
            names.Add("IsAttention");
        return CreateColumns(names.ToArray());
    }

    private static DataTable CreateInfoTable() => CreateColumns(
        "HumanName", "AddDateTime", "AuctionTime", "TimeLeft", "StartingPrice",
        "SellingPrice", "CurrencyType", "LastBidPrice", "LastBidder",
        "TradingStatus", "IsItemGive");

    private static DataTable CreateCandidateTable() => CreateColumns(
        "AuctionID", "HumanName", "CurrencyType", "StartingPrice", "SellingPrice",
        "LastBidder", "LastBidPrice", "DBIndex", "MakeIndex");

    private static void AddRow(DataTable table, params object?[] values)
    {
        DataRow row = table.NewRow();
        for (int index = 0; index < values.Length; index++)
            row[index] = values[index] ?? DBNull.Value;
        table.Rows.Add(row);
    }

    private static string ReadOutputFile(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static string Normalize(string text) =>
        Regex.Replace(text.Replace("\r\n", "\n").Replace('\r', '\n'), @"\s+", " ").Trim();

    private static string Slice(string text, string startMarker, string endMarker)
    {
        int start = text.IndexOf(startMarker, StringComparison.Ordinal);
        Check(start >= 0, "missing source anchor: " + startMarker);
        int end = text.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
        Check(end > start, "missing source anchor: " + endMarker);
        return text[start..end];
    }

    private static int Count(string text, string needle)
    {
        int count = 0;
        int index = 0;
        while ((index = text.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }
        return count;
    }

    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private static void Throws<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        throw new InvalidOperationException("FAILED: " + message);
    }
}

internal enum FakeResultKind
{
    Scalar,
    NonQuery,
    Reader,
    Error
}

internal sealed record FakeResult(
    FakeResultKind Kind,
    object? ScalarValue = null,
    int AffectedRows = 0,
    DataTable? Table = null,
    Exception? Exception = null);

internal sealed class FakeDb
{
    private readonly Queue<FakeResult> _responses = new();
    private readonly List<FakeConnection> _connections = new();

    public List<FakeCommand> Commands { get; } = new();
    public List<FakeTransaction> Transactions { get; } = new();
    public List<string> EventLog { get; } = new();
    public int ActiveReaders { get; private set; }
    public int LiveConnections => _connections.Count(connection => !connection.IsDisposed);
    public bool FailNextCommit { get; set; }

    public void EnqueueScalar(object? value) =>
        _responses.Enqueue(new FakeResult(FakeResultKind.Scalar, ScalarValue: value));

    public void EnqueueNonQuery(int affectedRows = 0) =>
        _responses.Enqueue(new FakeResult(FakeResultKind.NonQuery, AffectedRows: affectedRows));

    public void EnqueueReader(DataTable table) =>
        _responses.Enqueue(new FakeResult(FakeResultKind.Reader, Table: table));

    public void EnqueueError(string message) =>
        _responses.Enqueue(new FakeResult(FakeResultKind.Error,
            Exception: new InvalidOperationException(message)));

    public FakeConnection CreateConnection()
    {
        var connection = new FakeConnection(this);
        _connections.Add(connection);
        return connection;
    }

    public void AssertExhausted()
    {
        Check(_responses.Count == 0,
            "all scripted fake database responses were consumed; remaining=" +
            _responses.Count.ToString(CultureInfo.InvariantCulture));
    }

    public void ReaderOpened() => ActiveReaders++;

    public void ReaderClosed()
    {
        Check(ActiveReaders > 0, "fake reader close count remains non-negative");
        ActiveReaders--;
    }

    internal object? ExecuteScalar(FakeCommand command)
    {
        EnsureExecutable(command);
        command.ExecutionCount++;
        FakeResult result = NextResult(command, FakeResultKind.Scalar);
        return result.ScalarValue;
    }

    internal int ExecuteNonQuery(FakeCommand command)
    {
        EnsureExecutable(command);
        command.ExecutionCount++;
        FakeResult result = NextResult(command, FakeResultKind.NonQuery);
        return result.AffectedRows;
    }

    internal DbDataReader ExecuteReader(FakeCommand command, CommandBehavior behavior)
    {
        EnsureExecutable(command);
        command.ExecutionCount++;
        FakeResult result = NextResult(command, FakeResultKind.Reader);
        if (result.Table is null)
            throw new InvalidOperationException("Reader response had no table.");
        _ = behavior;
        return new FakeDataReader(this, result.Table);
    }

    internal void RecordCommit(FakeTransaction transaction)
    {
        if (FailNextCommit)
        {
            FailNextCommit = false;
            throw new InvalidOperationException("forced commit failure");
        }
        transaction.State = FakeTransactionState.Committed;
        transaction.OwnerConnection.ClearTransaction();
        EventLog.Add("db.commit");
    }

    internal void RecordRollback(FakeTransaction transaction)
    {
        transaction.State = FakeTransactionState.RolledBack;
        transaction.OwnerConnection.ClearTransaction();
        EventLog.Add("db.rollback");
    }

    private FakeResult NextResult(FakeCommand command, FakeResultKind expected)
    {
        if (_responses.Count == 0)
            throw new InvalidOperationException("Unexpected fake command: " + command.CommandText);
        FakeResult result = _responses.Dequeue();
        if (result.Kind == FakeResultKind.Error)
            throw result.Exception ?? new InvalidOperationException("scripted fake error");
        if (result.Kind != expected)
            throw new InvalidOperationException(
                "Expected fake " + expected + " response but scripted " + result.Kind);
        return result;
    }

    private void EnsureExecutable(FakeCommand command)
    {
        Check(ActiveReaders == 0, "nested command execution while a fake DataReader is open");
        if (command.ConnectionInternal is not FakeConnection connection ||
            connection.State != ConnectionState.Open)
            throw new InvalidOperationException("fake command requires an open connection");
        if (connection.CurrentTransaction is null)
        {
            Check(command.TransactionInternal is null,
                "command outside a transaction must not carry a transaction");
        }
        else
        {
            Check(ReferenceEquals(command.TransactionInternal, connection.CurrentTransaction),
                "transaction-bound command must use the connection's active transaction");
            Check(connection.CurrentTransaction.State == FakeTransactionState.Active,
                "transaction must still be active when its command executes");
        }
    }
}

internal enum FakeTransactionState
{
    Active,
    Committed,
    RolledBack
}

internal sealed class FakeConnection : DbConnection
{
    private readonly FakeDb _database;
    private ConnectionState _state = ConnectionState.Closed;
    private string _connectionString = string.Empty;

    public FakeConnection(FakeDb database)
    {
        _database = database;
    }

    public bool IsDisposed { get; private set; }
    public FakeTransaction? CurrentTransaction { get; private set; }

    [AllowNull]
    public override string ConnectionString
    {
        get => _connectionString;
        set => _connectionString = value ?? string.Empty;
    }

    public override string Database => "fake";
    public override string DataSource => "memory";
    public override string ServerVersion => "fake-1";
    public override ConnectionState State => _state;

    public override void ChangeDatabase(string databaseName)
    {
    }

    public override void Close() => _state = ConnectionState.Closed;

    public override void Open()
    {
        if (IsDisposed) throw new ObjectDisposedException(nameof(FakeConnection));
        _state = ConnectionState.Open;
    }

    protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
    {
        Check(_state == ConnectionState.Open, "fake transaction requires an open connection");
        Check(CurrentTransaction is null, "fake connection supports only one active transaction");
        var transaction = new FakeTransaction(this, _database, isolationLevel);
        CurrentTransaction = transaction;
        _database.Transactions.Add(transaction);
        return transaction;
    }

    protected override DbCommand CreateDbCommand()
    {
        var command = new FakeCommand(this, _database);
        _database.Commands.Add(command);
        return command;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && !IsDisposed)
        {
            IsDisposed = true;
            _state = ConnectionState.Closed;
        }
        base.Dispose(disposing);
    }

    internal void ClearTransaction() => CurrentTransaction = null;
}

internal sealed class FakeTransaction : DbTransaction
{
    private readonly IsolationLevel _isolationLevel;

    public FakeTransaction(FakeConnection connection, FakeDb database, IsolationLevel isolationLevel)
    {
        OwnerConnection = connection;
        Database = database;
        _isolationLevel = isolationLevel;
    }

    public FakeConnection OwnerConnection { get; }
    public FakeDb Database { get; }
    public FakeTransactionState State { get; set; } = FakeTransactionState.Active;
    public override IsolationLevel IsolationLevel => _isolationLevel;
    protected override DbConnection DbConnection => OwnerConnection;

    public override void Commit()
    {
        Check(State == FakeTransactionState.Active, "cannot commit a completed fake transaction");
        Database.RecordCommit(this);
    }

    public override void Rollback()
    {
        Check(State == FakeTransactionState.Active, "cannot roll back a completed fake transaction");
        Database.RecordRollback(this);
    }
}

internal sealed class FakeCommand : DbCommand
{
    private readonly FakeConnection _connection;
    private readonly FakeDb _database;
    private readonly FakeParameterCollection _parameters = new();
    private DbTransaction? _transaction;

    public FakeCommand(FakeConnection connection, FakeDb database)
    {
        _connection = connection;
        _database = database;
    }

    public FakeConnection ConnectionInternal => _connection;
    public DbTransaction? TransactionInternal => _transaction;
    public int ExecutionCount { get; set; }
    [AllowNull]
    public override string CommandText { get; set; } = string.Empty;
    public override int CommandTimeout { get; set; }
    public override CommandType CommandType { get; set; } = CommandType.Text;
    public override bool DesignTimeVisible { get; set; }
    public override UpdateRowSource UpdatedRowSource { get; set; }

    protected override DbConnection? DbConnection
    {
        get => _connection;
        set => throw new NotSupportedException();
    }

    protected override DbParameterCollection DbParameterCollection => _parameters;

    protected override DbTransaction? DbTransaction
    {
        get => _transaction;
        set => _transaction = value;
    }

    public override void Cancel()
    {
    }

    public override int ExecuteNonQuery() => _database.ExecuteNonQuery(this);
    public override object? ExecuteScalar() => _database.ExecuteScalar(this);
    public override void Prepare()
    {
    }

    protected override DbParameter CreateDbParameter() => new FakeParameter();

    protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) =>
        _database.ExecuteReader(this, behavior);
}

internal sealed class FakeParameter : DbParameter
{
    public override DbType DbType { get; set; }
    public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;
    public override bool IsNullable { get; set; }
    [AllowNull]
    public override string ParameterName { get; set; } = string.Empty;
    public override int Size { get; set; }
    [AllowNull]
    public override string SourceColumn { get; set; } = string.Empty;
    public override bool SourceColumnNullMapping { get; set; }
    public override object? Value { get; set; }
    public override void ResetDbType() => DbType = DbType.Object;
}

internal sealed class FakeParameterCollection : DbParameterCollection
{
    private readonly List<DbParameter> _items = new();

    public override int Count => _items.Count;
    public override object SyncRoot => this;
    public override bool IsFixedSize => false;
    public override bool IsReadOnly => false;
    public override bool IsSynchronized => false;

    public override int Add(object value)
    {
        var parameter = (DbParameter)value;
        _items.Add(parameter);
        return _items.Count - 1;
    }

    public override void AddRange(Array values)
    {
        foreach (object value in values)
            Add(value);
    }

    public override void Clear() => _items.Clear();

    public override bool Contains(object value) => _items.Contains((DbParameter)value);

    public override bool Contains(string value) =>
        _items.Any(parameter => parameter.ParameterName == value);

    public override void CopyTo(Array array, int index) =>
        ((ICollection)_items).CopyTo(array, index);

    public override IEnumerator GetEnumerator() => _items.GetEnumerator();

    public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);

    public override int IndexOf(string parameterName) =>
        _items.FindIndex(parameter => parameter.ParameterName == parameterName);

    public override void Insert(int index, object value) =>
        _items.Insert(index, (DbParameter)value);

    public override void Remove(object value) => _items.Remove((DbParameter)value);
    public override void RemoveAt(int index) => _items.RemoveAt(index);
    public override void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));

    protected override DbParameter GetParameter(int index) => _items[index];

    protected override DbParameter GetParameter(string parameterName) =>
        _items[IndexOf(parameterName)];

    protected override void SetParameter(int index, DbParameter value) => _items[index] = value;

    protected override void SetParameter(string parameterName, DbParameter value) =>
        _items[IndexOf(parameterName)] = value;
}

internal sealed class FakeDataReader : DbDataReader
{
    private readonly FakeDb _database;
    private readonly DataTableReader _inner;
    private bool _disposed;

    public FakeDataReader(FakeDb database, DataTable table)
    {
        _database = database;
        _inner = new DataTableReader(table);
        _database.ReaderOpened();
    }

    public override int Depth => _inner.Depth;
    public override int FieldCount => _inner.FieldCount;
    public override bool HasRows => _inner.HasRows;
    public override bool IsClosed => _disposed || _inner.IsClosed;
    public override int RecordsAffected => _inner.RecordsAffected;
    public override object this[int ordinal] => _inner[ordinal];
    public override object this[string name] => _inner[name];
    public override bool Read() => _inner.Read();
    public override bool NextResult() => _inner.NextResult();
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
    public override Type GetFieldType(int ordinal) => _inner.GetFieldType(ordinal);
    public override float GetFloat(int ordinal) => _inner.GetFloat(ordinal);
    public override Guid GetGuid(int ordinal) => _inner.GetGuid(ordinal);
    public override short GetInt16(int ordinal) => _inner.GetInt16(ordinal);
    public override int GetInt32(int ordinal) => _inner.GetInt32(ordinal);
    public override long GetInt64(int ordinal) => _inner.GetInt64(ordinal);
    public override string GetName(int ordinal) => _inner.GetName(ordinal);
    public override int GetOrdinal(string name) => _inner.GetOrdinal(name);
    public override string GetString(int ordinal) => _inner.GetString(ordinal);
    public override object GetValue(int ordinal) => _inner.GetValue(ordinal);
    public override int GetValues(object[] values) => _inner.GetValues(values);
    public override bool IsDBNull(int ordinal) => _inner.IsDBNull(ordinal);
    public override IEnumerator GetEnumerator() => new DbEnumerator(this, closeReader: false);
    public override DataTable? GetSchemaTable() => _inner.GetSchemaTable();

    public override void Close() => Release();

    protected override void Dispose(bool disposing)
    {
        if (disposing) Release();
        base.Dispose(disposing);
    }

    private void Release()
    {
        if (_disposed) return;
        _disposed = true;
        _inner.Dispose();
        _database.ReaderClosed();
    }
}

internal sealed class FakeAuctionHost : IMySqlAuctionDbHost
{
    public IReadOnlyList<byte> AuctionItemColors { get; set; } = new byte[] { 1, 2, 3, 4, 5, 6 };
    public Dictionary<int, uint> TaxRates { get; } = new();
    public List<int> TaxRateRequests { get; } = new();
    public List<string> ProcessedNames { get; } = new();
    public List<(int AuctionId, int ItemType, int ItemIndex, DbTransaction? Transaction)> LoadCalls { get; } = new();
    public List<(int AuctionId, int ItemType, int ItemIndex, DbTransaction? Transaction)> SaveCalls { get; } = new();
    public List<string> Errors { get; } = new();
    public int SettlementStarts { get; private set; }

    public Func<DbConnection, DbTransaction?, int, int, int, object?>? Loader { get; set; }
    public Action<DbConnection, DbTransaction, object?, int, int, int>? Saver { get; set; }
    public Func<string, string>? NameProcessor { get; set; }
    public Func<int, MySqlAuctionStandardItemInfo?>? StandardItemFinder { get; set; }
    public Func<IMySqlAuctionSettlementSession>? SettlementFactory { get; set; }

    public uint GetAuctionTaxRate(int currencyType)
    {
        TaxRateRequests.Add(currencyType);
        return TaxRates.TryGetValue(currencyType, out uint rate) ? rate : 0u;
    }

    public string ProcessItemName(string name)
    {
        ProcessedNames.Add(name);
        return NameProcessor is null ? name : NameProcessor(name);
    }

    public MySqlAuctionStandardItemInfo? FindStandardItem(int dbIndex) =>
        StandardItemFinder?.Invoke(dbIndex);

    public object? LoadItemFromDb(
        DbConnection connection,
        DbTransaction? transaction,
        int auctionId,
        int itemType,
        int itemIndex)
    {
        LoadCalls.Add((auctionId, itemType, itemIndex, transaction));
        return Loader is null
            ? "loaded-" + auctionId.ToString(CultureInfo.InvariantCulture)
            : Loader(connection, transaction, auctionId, itemType, itemIndex);
    }

    public void SaveItemToDb(
        DbConnection connection,
        DbTransaction transaction,
        object? userItem,
        int auctionId,
        int itemType,
        int itemIndex)
    {
        SaveCalls.Add((auctionId, itemType, itemIndex, transaction));
        Saver?.Invoke(connection, transaction, userItem, auctionId, itemType, itemIndex);
    }

    public IMySqlAuctionSettlementSession BeginSettlement(
        DbConnection connection,
        DbTransaction transaction)
    {
        SettlementStarts++;
        return SettlementFactory is null
            ? throw new InvalidOperationException("No fake settlement session configured.")
            : SettlementFactory();
    }

    public void ReportDatabaseError(string message) => Errors.Add(message);
}

internal sealed record FakeCredit(
    string SellerName,
    int MakeIndex,
    int CurrencyType,
    int Amount,
    string ItemName);

internal sealed record FakeScriptCall(
    string PlayerName,
    string ScriptLabel,
    MySqlAuctionSettlementScriptContext Context);

internal sealed class FakeSettlementSession : IMySqlAuctionSettlementSession
{
    private readonly List<string> _eventLog;

    public FakeSettlementSession(List<string> eventLog)
    {
        _eventLog = eventLog;
    }

    public List<FakeCredit> Credits { get; } = new();
    public List<MySqlAuctionItemTransferLog> Logs { get; } = new();
    public List<FakeScriptCall> Scripts { get; } = new();
    public bool CommitCalled { get; private set; }
    public bool RollbackCalled { get; private set; }
    public bool Disposed { get; private set; }

    public Action<int>? OnCredit { get; set; }
    public Action<int>? OnLog { get; set; }
    public Action<int>? OnScript { get; set; }
    public Action? OnCommit { get; set; }

    public void CreditSeller(string sellerName, int makeIndex, int currencyType, int amount, string itemName)
    {
        Credits.Add(new FakeCredit(sellerName, makeIndex, currencyType, amount, itemName));
        OnCredit?.Invoke(Credits.Count);
    }

    public void AddItemTransferLog(MySqlAuctionItemTransferLog entry)
    {
        Logs.Add(entry);
        OnLog?.Invoke(Logs.Count);
    }

    public void RunAuctionScriptIfOnline(string playerName, string scriptLabel,
        MySqlAuctionSettlementScriptContext context)
    {
        Scripts.Add(new FakeScriptCall(playerName, scriptLabel, context));
        OnScript?.Invoke(Scripts.Count);
    }

    public void Commit()
    {
        CommitCalled = true;
        _eventLog.Add("session.commit");
        OnCommit?.Invoke();
    }

    public void Rollback()
    {
        RollbackCalled = true;
        _eventLog.Add("session.rollback");
    }

    public void Dispose() => Disposed = true;
}
