using System.Data;
using GameOfGeeM2.CSharp.M2Engine;

var when = new DateTime(2024, 2, 3, 4, 5, 6, DateTimeKind.Unspecified);
var table = CreateAuctionQueryTable();
table.Rows.Add("Hero 中文", when, 24, 60, 0xFFFFFFFFL, 3500000000L, 2, -7,
    "Buyer", 2, 1);
using (var reader = table.CreateDataReader())
{
    Assert(reader.Read(), "one auction query row exists");
    var info = MySqlAuctionResultMapper.MapAuctionInfo(reader, 1234, ConvertDate);
    Assert(info.AuctionID == 1234, "auction info uses requested ID rather than a result column");
    Assert(info.HumanName == "Hero 中文" && info.LastBidder == "Buyer", "text columns map unchanged");
    Assert(info.AddDateTime == when.ToOADate(), "provider date maps to Delphi TDateTime days");
    Assert(info.AuctionTime == 24 && info.TimeLeft == 60, "duration columns map in query order");
    Assert(info.StartingPrice == uint.MaxValue && info.SellingPrice == 3500000000u,
        "unsigned prices preserve Delphi DWORD bit patterns");
    Assert(info.CurrencyType == 2 && info.LastBidPrice == -7 && info.TradingStatus == 2 && info.IsItemGive,
        "remaining auction fields map in source order");
}

using (var reader = table.CreateDataReader())
{
    Assert(reader.Read(), "record row exists");
    var loadOrder = new List<int>();
    var record = MySqlAuctionResultMapper.MapAuctionRecord(reader, 1234, ConvertDate, id =>
    {
        loadOrder.Add(id);
        return new TUserItem { MakeIndex = 77, wIndex = 88 };
    });
    Assert(record.AuctionID == 1234 && record.HumanName == "Hero 中文", "auction record metadata maps");
    Assert(record.AddDateTime == when.ToOADate() && record.StartingPrice == uint.MaxValue &&
           record.SellingPrice == 3500000000u, "auction record date and unsigned fields map");
    Assert(record.IsItemGive && !record.IsAttention, "record item-given flag and default attention value");
    Assert(record.ActionItem.MakeIndex == 77 && record.ActionItem.wIndex == 88,
        "loaded item payload is assigned after metadata");
    Assert(loadOrder.SequenceEqual(new[] { 1234 }), "item payload load runs once with requested ID after query mapping");
}

var emptyTable = CreateAuctionQueryTable();
emptyTable.Rows.Add(DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value,
    DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);
using (var reader = emptyTable.CreateDataReader())
{
    Assert(reader.Read(), "null row exists");
    int dateConversionCalls = 0;
    var info = MySqlAuctionResultMapper.MapAuctionInfo(reader, 9, value =>
    {
        dateConversionCalls++;
        return ConvertDate(value);
    });
    Assert(info.HumanName == "" && info.AddDateTime == 0d && info.AuctionTime == 0 &&
           info.StartingPrice == 0 && info.LastBidder == "" && !info.IsItemGive,
        "database nulls map to Delphi statement accessor defaults");
    Assert(dateConversionCalls == 0, "null date does not invoke provider conversion");
}

// Delphi TUserShopItemList.Add and TAuctionItemList.Add/Insert allocate a record
// and copy its packed inline TUserItem arrays by value. Managed struct assignment must
// not leave those arrays aliased to the caller.
var sourceUserItem = CreateInlineItem(10);
var shopItemList = new TUserShopItemList();
var addedShopItem = shopItemList.Add(new TUserShopItem { UserItem = sourceUserItem });
addedShopItem.Value.ItemID = 41;
Assert(shopItemList[0]!.Value.ItemID == 41,
    "shop item Add returns the mutable stored record cell");
shopItemList[0]!.Value.ItemID = 42;
Assert(shopItemList[0]!.Value.ItemID == 42,
    "shop item indexer exposes the mutable stored record cell");
sourceUserItem.Name[0] = 99;
sourceUserItem.CustomProperty.Properties[0].Values[0] = 99;
Assert(shopItemList[0]!.Value.UserItem.Name[0] == 10,
    "user shop Add owns a copy of the top-level item byte arrays");
Assert(shopItemList[0]!.Value.UserItem.CustomProperty.Properties[0].Values[0] == 10,
    "user shop Add owns a deep copy of nested custom-property arrays");

var auctionInput = CreateInlineItem(20);
var auctionRecord = new TAuctionRecord { ActionItem = auctionInput };
var auctionList = new TAuctionItemList();
var addedAuction = auctionList.Add(auctionRecord);
addedAuction.Value.AuctionID = 51;
Assert(auctionList[0]!.Value.AuctionID == 51,
    "auction Add returns the mutable stored record cell");
auctionList[0]!.Value.AuctionID = 52;
Assert(auctionList[0]!.Value.AuctionID == 52,
    "auction indexer exposes the mutable stored record cell");
auctionList.Insert(new TAuctionRecord { ActionItem = CreateInlineItem(30) });
auctionInput.Progress[0].Name[0] = 99;
auctionInput.ItemFrom.MapName[0] = 99;
auctionInput.btNewValue[0] = 99;
Assert(auctionList[1]!.Value.ActionItem.Progress[0].Name[0] == 20 &&
       auctionList[1]!.Value.ActionItem.ItemFrom.MapName[0] == 20 &&
       auctionList[1]!.Value.ActionItem.btNewValue[0] == 20,
    "auction Add owns copies of nested progress, origin, and value arrays");
Assert(auctionList[0]!.Value.ActionItem.Name[0] == 30,
    "auction Insert stores the copied record at index zero");

var shopList = new TUserShopList();
var addedShop = shopList.Add(new TUserShop());
addedShop.Value.ShopID = 61;
Assert(shopList[0]!.Value.ShopID == 61,
    "shop Add returns the mutable stored record cell");
shopList[0]!.Value.ShopID = 62;
Assert(shopList[0]!.Value.ShopID == 62,
    "shop indexer exposes the mutable stored record cell");

Console.WriteLine("MySqlAuctionResultMapper compatibility checks passed.");

static TUserItem CreateInlineItem(byte marker) => new()
{
    Name = [marker],
    btValue = [marker],
    btNewValue = [marker],
    Flutes = [new TFluteInfo { GemIndex = marker, GemCount = marker }],
    Progress = [new TUserItemProgress { Name = [marker] }],
    CustomProperty = new TUserItemProperty
    {
        Text = [marker],
        Properties = [new TCustomProperty { Values = [marker] }]
    },
    ItemFrom = new TUserItemFrom { MapName = [marker], MonsterName = [marker], MakerName = [marker] },
    btAddDataByte = [marker],
    nAddDataInt = [marker],
    sAddDataText = [marker]
};

static DataTable CreateAuctionQueryTable()
{
    var table = new DataTable();
    table.Columns.Add("HumanName", typeof(string));
    table.Columns.Add("AddDateTime", typeof(DateTime));
    table.Columns.Add("AuctionTime", typeof(int));
    table.Columns.Add("TimeLeft", typeof(int));
    table.Columns.Add("StartingPrice", typeof(long));
    table.Columns.Add("SellingPrice", typeof(long));
    table.Columns.Add("CurrencyType", typeof(int));
    table.Columns.Add("LastBidPrice", typeof(int));
    table.Columns.Add("LastBidder", typeof(string));
    table.Columns.Add("TradingStatus", typeof(int));
    table.Columns.Add("IsItemGive", typeof(bool));
    return table;
}

static double ConvertDate(object value) => value switch
{
    DateTime dateTime => dateTime.ToOADate(),
    double days => days,
    _ => throw new InvalidCastException("The validation provider only supplies DateTime or Delphi day values.")
};

static void Assert(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException("Failed: " + detail);
}
