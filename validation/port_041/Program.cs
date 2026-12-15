using System.Data;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(MySqlAuctionDB.ClassifyItem(10, 0, 0) == TItemGroup.Dress, "dress");
Check(MySqlAuctionDB.ClassifyItem(5, 0, 0) == TItemGroup.Weapon, "weapon");
Check(MySqlAuctionDB.ClassifyItem(19, 4, 0) == TItemGroup.Special, "special necklace overlap");
Check(MySqlAuctionDB.ClassifyItem(15, 4, 0) == TItemGroup.Special, "special helmet overlap");
Check(MySqlAuctionDB.ClassifyItem(78, 4, 0) == TItemGroup.Helmet, "overlap does not affect mode 78");
Check(MySqlAuctionDB.ClassifyItem(24, 2, 0) == TItemGroup.Special, "special armring overlap");
Check(MySqlAuctionDB.ClassifyItem(22, 0, 0) == TItemGroup.Ring, "ring");
Check(MySqlAuctionDB.ClassifyItem(89, 0, 0) == TItemGroup.Fashion, "fashion boundary");
Check(MySqlAuctionDB.ClassifyItem(90, 0, 0) == TItemGroup.Special, "special item");
Check(MySqlAuctionDB.ClassifyItem(3, 0, 12) == TItemGroup.Drug, "shape drug");
Check(MySqlAuctionDB.ClassifyItem(3, 0, 11) == TItemGroup.Other, "other shape");

var request = new MySqlAuctionSearch(
    "sword%' OR 1=1 --", TItemGroup.Weapon, 0b001011,
    new byte[] { 2, 3, 4, 5, 6, 7 }, 2, 100, 500, 2, true, 44, 3, 7, "Hero");
var page = MySqlAuctionDB.BuildListingQuery(request);
Check(page.CommandText.Contains("ItemGroup = @itemGroup"), "group predicate");
Check(page.CommandText.Contains("ItemColor in (@color0, @color1, @color2)"), "color bit mask");
Check(page.CommandText.Contains("CurrencyType = @currencyType"), "currency maps from one-based selector");
Check(page.CommandText.Contains("SellingPrice >= @minPrice") && page.CommandText.Contains("SellingPrice <= @maxPrice"), "price range");
Check(page.CommandText.Contains("ItemDBName like @itemName") && !page.CommandText.Contains("sword%' OR 1=1"), "item name is parameterized");
Check(page.CommandText.Contains("order by A.SellingPrice limit @limit offset @offset"), "sort and page");
Check(Equals(Value(page, "@attentionHumanName"), "Hero"), "attention parameter comes first for MySQL positional providers");
Check(Equals(Value(page, "@itemName"), "%sword%' OR 1=1 --%"), "wildcard text binding");
Check(Equals(Value(page, "@limit"), 7) && Equals(Value(page, "@offset"), 14), "page offset");
Check(Equals(Value(page, "@color0"), (byte)2) && Equals(Value(page, "@color1"), (byte)3) && Equals(Value(page, "@color2"), (byte)5), "selected configured colors");
var customPageSize = new MySqlAuctionSearch("", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0, Page: 3, PageSize: 10);
var customPageQuery = MySqlAuctionDB.BuildListingQuery(customPageSize);
var customCountQuery = MySqlAuctionDB.BuildCountQuery(customPageSize);
Check(Equals(Value(customPageQuery, "@limit"), 10) && Equals(Value(customPageQuery, "@offset"), 20), "custom page size controls query limit and offset");
Check(customCountQuery.PageSize == 10, "page-count plan carries its matching page size");
Check(MySqlAuctionDB.CalculatePageCount(0, 10) == 0 && MySqlAuctionDB.CalculatePageCount(1, 10) == 1 &&
      MySqlAuctionDB.CalculatePageCount(10, 10) == 1 && MySqlAuctionDB.CalculatePageCount(11, 10) == 2,
      "page count rounds up using requested page size");
Check(MySqlAuctionDB.CalculatePageCount(int.MaxValue, int.MaxValue) == 1, "page count avoids count-plus-size overflow");

var count = MySqlAuctionDB.BuildCountQuery(request);
Check(count.CommandText.StartsWith("select Count(*) from AuctionData where ", StringComparison.Ordinal), "count query");
Check(!count.CommandText.Contains("@topmostAuctionId"), "count query does not exclude topmost listing");
Check(!count.CommandText.Contains("@limit"), "count query has no pagination");
Check(Equals(Value(count, "@itemName"), "%sword%' OR 1=1 --%"), "same filter semantics");

var onlyUnavailableColor = MySqlAuctionDB.BuildCountQuery(new MySqlAuctionSearch(
    "", TItemGroup.All, 1 << 5, new byte[] { 1, 2 }, 0, 0, 0));
Check(!onlyUnavailableColor.CommandText.Contains("ItemColor in"), "source omits color predicate if selected config slot is absent");
var noFilter = MySqlAuctionDB.BuildCountQuery(new MySqlAuctionSearch("", TItemGroup.All, 0, Array.Empty<byte>(), 0, 0, 0));
Check(noFilter.Parameters.Count == 0, "empty search has no binds");

Console.WriteLine("MySqlAuctionDB compatibility checks passed.");

static object Value(MySqlAuctionQueryPlan plan, string name) => plan.Parameters.Single(parameter => parameter.Name == name).Value;
