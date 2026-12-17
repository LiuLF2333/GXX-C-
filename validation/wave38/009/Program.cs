using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

CheckSourceAnchors();
CheckPackedLayouts();
CheckShortStrings();
CheckConcreteListsAndCopies();
CheckRecoveredOwnedRecordList();
CheckWrappersAndLifecycle();

Console.WriteLine("Wave 38/009 M2DataCommon parity checks passed.");
Console.WriteLine("Historical Wave 38 finding: GetAllHumans dropped Delphi StorageID values; Wave 39/001 adds and validates the provider bridge.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Throws<TException>(Action action, string message) where TException : Exception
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

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static void CheckSourceAnchors()
{
    string root = AppContext.BaseDirectory;
    string delphi = Normalize(File.ReadAllText(Path.Combine(root, "M2DataCommon.pas")));
    string mysqlStorage = Normalize(File.ReadAllText(Path.Combine(root, "MySqlStorageDB.pas")));
    string storageView = Normalize(File.ReadAllText(Path.Combine(root, "uFrmStorageItemsView.pas")));
    string grobal = Normalize(File.ReadAllText(Path.Combine(root, "Grobal2.pas")));
    string managed = Normalize(File.ReadAllText(Path.Combine(root, "M2DataCommon.cs")));
    string recovered = Normalize(File.ReadAllText(Path.Combine(root, "M2DataCommonOwnedRecordList.cs")));

    Check(delphi.Contains("STORAGEEX_ITEM_TYPE = 0; USERSHOP_ITEM_TYPE = 1; GOLDDEAL_ITEM_TYPE = 2; AUCTION_ITEM_TYPE = 5;", StringComparison.Ordinal),
        "Delphi item-type constants");
    Check(managed.Contains("StorageExItemType = 0;") &&
          managed.Contains("UserShopItemType = 1;") &&
          managed.Contains("GoldDealItemType = 2;") &&
          managed.Contains("AuctionItemType = 5;"),
        "C# item-type constants");

    Check(grobal.Contains("MAP_NAME_LEN = 30;") &&
          grobal.Contains("ITEM_NAME_LEN = 60;") &&
          grobal.Contains("ACTOR_NAME_LEN = 14;") &&
          grobal.Contains("MAX_FLUTE_COUNT = 8;") &&
          grobal.Contains("ITEM_PROP_COUNT = 20;"),
        "Grobal2 constants used by the packed record projections");
    Check(delphi.Contains("TUserShop = packed record") &&
          delphi.Contains("TUserShopItem = packed record") &&
          delphi.Contains("TSimpleUserShopItem = packed record") &&
          delphi.Contains("TSelledAndNoGetMoneyTotal = packed record"),
        "Delphi packed record declarations");
    Check(managed.Contains("[StructLayout(LayoutKind.Sequential, Pack = 1)] public struct TUserShop") &&
          managed.Contains("[StructLayout(LayoutKind.Sequential, Pack = 1)] public struct TUserShopItem") &&
          managed.Contains("[StructLayout(LayoutKind.Sequential, Pack = 1)] public struct TSimpleUserShopItem") &&
          managed.Contains("[StructLayout(LayoutKind.Sequential, Pack = 1)] public struct TSelledAndNoGetMoneyTotal"),
        "C# packed record projections");

    string[] cloneAnchors =
    [
        "item.Name = (byte[])item.Name.Clone();",
        "item.btValue = (int[])item.btValue.Clone();",
        "item.btNewValue = (ushort[])item.btNewValue.Clone();",
        "item.Flutes = (TFluteInfo[])item.Flutes.Clone();",
        "item.Progress = (TUserItemProgress[])item.Progress.Clone();",
        "item.Progress[i].Name = (byte[])item.Progress[i].Name.Clone();",
        "custom.Text = (byte[])custom.Text.Clone();",
        "custom.Properties = (TCustomProperty[])custom.Properties.Clone();",
        "custom.Properties[i].Values = (int[])custom.Properties[i].Values.Clone();",
        "origin.MapName = (byte[])origin.MapName.Clone();",
        "origin.MonsterName = (byte[])origin.MonsterName.Clone();",
        "origin.MakerName = (byte[])origin.MakerName.Clone();",
        "item.btAddDataByte = (byte[])item.btAddDataByte.Clone();",
        "item.nAddDataInt = (int[])item.nAddDataInt.Clone();",
        "item.sAddDataText = (byte[])item.sAddDataText.Clone();"
    ];
    foreach (string anchor in cloneAnchors)
        Check(managed.Contains(anchor, StringComparison.Ordinal), "every managed TUserItem array has a clone path: " + anchor);

    Check(delphi.Contains("New(Result); Result^ := UserShop^; FList.Add(Result);") &&
          delphi.Contains("New(Result); Result^ := UserShopItem^; FList.Add(Result);") &&
          delphi.Contains("New(Result); Result^ := AuctionRecord^; FList.Add(Result);") &&
          delphi.Contains("New(Result); Result^ := AuctionRecord^; FList.Insert(0, Result);"),
        "Delphi owning-list allocation and insertion anchors");
    Check(managed.Contains("items.Insert(0, cell);") &&
          managed.Contains("(uint)index < (uint)items.Count ? items[index] : null") &&
          managed.Contains("if ((uint)index < (uint)items.Count) items.RemoveAt(index);"),
        "C# owning-list front insertion, bounds checks, and deletion");
    Check(recovered.Contains("cloneRecord(source.Value)") &&
          recovered.Contains("items.Insert(0, copy);") &&
          recovered.Contains("ArgumentNullException.ThrowIfNull(source);") &&
          recovered.Contains("if ((uint)index < (uint)items.Count) items.RemoveAt(index);"),
        "recovered generic owned-list behavior anchors");

    string[] wrapperContexts =
    [
        "TStorageDB:LoadStorageItems",
        "TStorageDB:SaveStorageItems",
        "TStorageDB:DeleteStorageItem",
        "TStorageDB:AddStorageItem",
        "TStorageDB:ClearStorageItem",
        "TStorageDB:RenameHumanName",
        "TStorageDB:GetAllHumans",
        "TUserShopDB:GetAllShop",
        "TUserShopDB:GetAllShopCount",
        "TUserShopDB:GetAllShopEx",
        "TUserShopDB:GetSellItems",
        "TUserShopDB:GetSellItemsCount",
        "TUserShopDB:GetMyItemWithMakeIndex",
        "TUserShopDB:GetSelledAndNoGetMoneyTotal",
        "TUserShopDB:GetUserShopInfo",
        "TUserShopDB:IncUserShopCareValue",
        "TUserShopDB:HumanNameExists",
        "TUserShopDB:ShopNameExists",
        "TUserShopDB:ShopAdd",
        "TUserShopDB:ShopDelete",
        "TUserShopDB:ShopRename",
        "TUserShopDB:HumanRename",
        "TUserShopDB:UpdateHumanBusiness",
        "TUserShopDB:AddItem",
        "TUserShopDB:UpdateItem",
        "TUserShopDB:GetMoneyItem",
        "TUserShopDB:BuyItem",
        "TUserShopDB:DeleteItem",
        "TUserShopDB:Run",
        "TAuctionDB:QueryAllItems",
        "TAuctionDB:QueryMyItems",
        "TAuctionDB:QueryMyAttentionItems",
        "TAuctionDB:GetAllItemsPageCount",
        "TAuctionDB:GetMyItemsPageCount",
        "TAuctionDB:GetMyAttentionPageCount",
        "TAuctionDB:GetMyAuctioningItemsCount",
        "TAuctionDB:GetMySellFailItemsCount",
        "TAuctionDB:GetMyBuyOKItemsCount",
        "TAuctionDB:AddAuctionItem",
        "TAuctionDB:CancelAuctionItem",
        "TAuctionDB:RetrieveAuctionItem",
        "TAuctionDB:DeleteAuctionItem",
        "TAuctionDB:AddAttentionItem",
        "TAuctionDB:DeleteAttentionItem",
        "TAuctionDB:JoinItemBid",
        "TAuctionDB:GetAuctionInfo",
        "TAuctionDB:GetAuctionRecord",
        "TAuctionDB:HumanRename",
        "TAuctionDB:Run",
        "TM2DataDB:LoadItemsFromDB",
        "TM2DataDB:LoadItemFromDB",
        "TM2DataDB:SaveItemToDB"
    ];
    foreach (string context in wrapperContexts)
    {
        Check(delphi.Contains($"MainOutMessage('[Exception] {context};' + E.Message);", StringComparison.Ordinal),
            "Delphi wrapper exception context: " + context);
        Check(managed.Contains($"\"{context}\"", StringComparison.Ordinal),
            "C# wrapper exception context: " + context);
    }

    Check(delphi.Contains("if (MinPrices <> 0) and (MaxPrices <> 0) and (MinPrices > MaxPrices) then") &&
          managed.Contains("if (minPrices != 0 && maxPrices != 0 && minPrices > maxPrices)"),
        "auction nonzero reversed price-bound normalization");
    Check(delphi.Contains("procedure TM2DataDB.Init; begin DoInit; FIsInitOK := True; FAuctionDB.DoInit; FUserShopDB.DoInit; FStorageDB.DoInit; end;") &&
          managed.Contains("public void Init() { DoInit(); isInitOK = true; AuctionDB.Init(); UserShopDB.Init(); StorageDB.Init(); }"),
        "database initialization order");
    Check(delphi.Contains("procedure TM2DataDB.Final; begin DoFinal; FAuctionDB.DoFinal; FUserShopDB.DoFinal; FStorageDB.DoFinal; end;") &&
          managed.Contains("public void Final() { DoFinal(); AuctionDB.Final(); UserShopDB.Final(); StorageDB.Final(); }"),
        "database finalization order");
    Check(managed.Contains("public void Dispose() { (AuctionDB as IDisposable)?.Dispose(); (UserShopDB as IDisposable)?.Dispose(); (StorageDB as IDisposable)?.Dispose(); }"),
        "managed adapter disposal order");

    Check(delphi.Contains("procedure DoGetAllHumans(var SL: TStringList); virtual; abstract;") &&
          delphi.Contains("procedure GetAllHumans(var SL: TStringList);") &&
          mysqlStorage.Contains("SL.AddObject(HumanName, TObject(StorageID));"),
        "Delphi GetAllHumans transports StorageID through TStringList.Objects");
    Check(managed.Contains("protected abstract void DoGetAllHumans(IList<string> names);") &&
          managed.Contains("public void GetAllHumans(IList<string> names)"),
        "C# TStorageDB contract exposes only human-name strings");
    Check(storageView.Contains("Form.lstUsers.Items.Add(SL[I]);"),
        "the sole checked Delphi view caller consumes only the string value");
}

static void CheckPackedLayouts()
{
    Check(Marshal.SizeOf<PascalShortString14>() == 15, "PascalShortString14 is one length byte plus 14 payload bytes");
    Check(Marshal.SizeOf<TUserItem>() == 998, "Grobal2 TUserItem packed size");
    Check(Marshal.SizeOf<TUserShop>() == 59, "TUserShop packed size");
    Check(Marshal.SizeOf<TUserShopItem>() == 1067, "TUserShopItem packed size");
    Check(Marshal.SizeOf<TSimpleUserShopItem>() == 79, "TSimpleUserShopItem packed size");
    Check(Marshal.SizeOf<TSelledAndNoGetMoneyTotal>() == 24, "TSelledAndNoGetMoneyTotal packed size");

    CheckOffset<TUserShop>(nameof(TUserShop.ShopID), 0);
    CheckOffset<TUserShop>(nameof(TUserShop.boBusiness), 4);
    CheckOffset<TUserShop>(nameof(TUserShop.sShopName), 5);
    CheckOffset<TUserShop>(nameof(TUserShop.sMasterName), 20);
    CheckOffset<TUserShop>(nameof(TUserShop.dCreateDate), 35);
    CheckOffset<TUserShop>(nameof(TUserShop.nCareValue), 43);
    CheckOffset<TUserShop>(nameof(TUserShop.SellItemCount), 47);
    CheckOffset<TUserShop>(nameof(TUserShop.SelledItemCount), 51);
    CheckOffset<TUserShop>(nameof(TUserShop.StorageItemCount), 55);

    CheckOffset<TUserShopItem>(nameof(TUserShopItem.ShopID), 0);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.ItemID), 4);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.btAllowSell), 8);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.boGetMoney), 9);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.btItemType), 10);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.btMoneyType), 11);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.nPrice), 12);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.dCreateDate), 16);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.UserItem), 24);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.sBuyName), 1022);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.sShopName), 1037);
    CheckOffset<TUserShopItem>(nameof(TUserShopItem.sMasterName), 1052);

    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.boGetMoney), 9);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.dCreateDate), 16);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.sBuyName), 24);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.sMasterName), 54);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.MakeIndex), 69);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.wIndex), 73);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.boIsBind), 75);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.btBindOption), 76);
    CheckOffset<TSimpleUserShopItem>(nameof(TSimpleUserShopItem.Dura), 77);

    CheckOffset<TSelledAndNoGetMoneyTotal>(nameof(TSelledAndNoGetMoneyTotal.btMoneyType), 15);
    CheckOffset<TSelledAndNoGetMoneyTotal>(nameof(TSelledAndNoGetMoneyTotal.nSumPrice), 16);
}

static void CheckOffset<T>(string field, int expected) where T : struct
{
    int actual = Marshal.OffsetOf<T>(field).ToInt32();
    Check(actual == expected, $"{typeof(T).Name}.{field} offset is {expected}, actual {actual}");
}

static void CheckShortStrings()
{
    Encoding encoding = Encoding.ASCII;
    PascalShortString14 longValue = PascalShortString14.FromString("ABCDEFGHIJKLMNOPQRST", encoding);
    Check(longValue.Bytes is { Length: 15 } && longValue.Bytes[0] == 14 &&
          encoding.GetString(longValue.Bytes, 1, 14) == "ABCDEFGHIJKLMN",
        "ShortString[14] writes a one-byte length and truncates the 15th payload byte");
    Check(longValue.ToString(encoding) == "ABCDEFGHIJKLMN", "ShortString[14] reads its length-prefixed payload");

    PascalShortString14 shortValue = PascalShortString14.FromString("abc", encoding);
    Check(shortValue.Bytes is { Length: 15 } && shortValue.Bytes[0] == 3 &&
          shortValue.Bytes[4] == 0 && shortValue.Bytes[14] == 0 &&
          shortValue.ToString(encoding) == "abc",
        "short values leave zeroed tail bytes");

    var malformed = new PascalShortString14 { Bytes = new byte[15] };
    malformed.Bytes[0] = 200;
    for (int i = 1; i < malformed.Bytes.Length; i++) malformed.Bytes[i] = (byte)('a' + (i % 26));
    Check(malformed.ToString(encoding).Length == 14, "ToString clamps a malformed length byte to the 14-byte capacity");
    Check(default(PascalShortString14).ToString(encoding) == string.Empty,
        "default ShortString[14] reads as empty");
}

static void CheckConcreteListsAndCopies()
{
    Encoding encoding = Encoding.ASCII;
    TUserShop sourceShop = new()
    {
        ShopID = 7,
        boBusiness = true,
        sShopName = PascalShortString14.FromString("SHOP-ONE", encoding),
        sMasterName = PascalShortString14.FromString("MASTER-ONE", encoding),
        dCreateDate = 45123.25,
        nCareValue = 9,
        SellItemCount = 10,
        SelledItemCount = 11,
        StorageItemCount = 12
    };
    var shops = new TUserShopList();
    var shopCell = shops.Add(sourceShop);
    Check(shops.Count == 1 && ReferenceEquals(shops[0], shopCell),
        "TUserShopList.Add returns the same mutable cell stored in the list");
    Check(shops[-1] is null && shops[1] is null && shops[int.MinValue] is null,
        "TUserShopList indexer returns null outside [0, Count)");
    sourceShop.sShopName.Bytes![1] = (byte)'X';
    sourceShop.sMasterName.Bytes![1] = (byte)'Y';
    Check(shopCell.Value.sShopName.ToString(encoding) == "SHOP-ONE" &&
          shopCell.Value.sMasterName.ToString(encoding) == "MASTER-ONE",
        "TUserShopList.Add deep-copies both inline ShortStrings");
    shopCell.Value.ShopID = 8;
    Check(shops[0]!.Value.ShopID == 8 && sourceShop.ShopID == 7,
        "mutation through the returned TUserShop cell persists in the list only");
    shops.SetCapacity(16);
    shops.SetCapacity(16);
    Check(shops.Count == 1 && shops[0]!.Value.ShopID == 8, "TUserShopList.SetCapacity preserves stored entries");
    shops.Clear();
    Check(shops.Count == 0 && shops[0] is null, "TUserShopList.Clear drops entries");

    TUserItem sourceItem = CreateMarkerItem(13);
    var shopItems = new TUserShopItemList();
    var shopItemCell = shopItems.Add(new TUserShopItem
    {
        ShopID = 21,
        ItemID = 22,
        btAllowSell = 1,
        boGetMoney = true,
        btItemType = 3,
        btMoneyType = 4,
        nPrice = 5000,
        dCreateDate = 45123.75,
        UserItem = sourceItem,
        sBuyName = PascalShortString14.FromString("BUYER", encoding),
        sShopName = PascalShortString14.FromString("SHOP-ITEM", encoding),
        sMasterName = PascalShortString14.FromString("MASTER-ITEM", encoding)
    });
    Check(shopItems.Count == 1 && ReferenceEquals(shopItems[0], shopItemCell),
        "TUserShopItemList.Add returns the stored mutable cell");
    Check(shopItems[-1] is null && shopItems[1] is null,
        "TUserShopItemList indexer returns null outside [0, Count)");
    CheckCopiedItem(shopItemCell.Value.UserItem, sourceItem, 13);
    sourceItem.Flutes![0].GemIndex = 999;
    sourceItem.Progress![0].Name![0] = 99;
    sourceItem.CustomProperty.Properties![0].Values![0] = 999;
    sourceItem.ItemFrom.MapName![0] = 99;
    sourceItem.btAddDataByte![0] = 99;
    sourceItem.nAddDataInt![0] = 999;
    sourceItem.sAddDataText![0] = 99;
    Check(shopItemCell.Value.UserItem.Flutes![0].GemIndex == 13 &&
          shopItemCell.Value.UserItem.Progress![0].Name![0] == 13 &&
          shopItemCell.Value.UserItem.CustomProperty.Properties![0].Values![0] == 13 &&
          shopItemCell.Value.UserItem.ItemFrom.MapName![0] == 13 &&
          shopItemCell.Value.UserItem.btAddDataByte![0] == 13 &&
          shopItemCell.Value.UserItem.nAddDataInt![0] == 13 &&
          shopItemCell.Value.UserItem.sAddDataText![0] == 13,
        "TUserShopItemList.Add isolates nested item arrays and inline structs");
    shopItemCell.Value.UserItem.Name![0] = 77;
    Check(sourceItem.Name![0] != 77, "mutating stored TUserItem bytes does not affect the caller");
    shopItems.Add(new TUserShopItem { ItemID = 23 });
    shopItems.Delete(-1);
    shopItems.Delete(shopItems.Count);
    Check(shopItems.Count == 2 && shopItems[0]!.Value.ItemID == 22,
        "TUserShopItemList.Delete ignores out-of-range indexes");
    shopItems.Delete(0);
    Check(shopItems.Count == 1 && shopItems[0]!.Value.ItemID == 23,
        "TUserShopItemList.Delete removes exactly the requested cell");
    shopItems.SetCapacity(32);
    shopItems.Clear();
    Check(shopItems.Count == 0 && shopItems[0] is null, "TUserShopItemList.Clear drops entries");

    TUserItem firstAuctionItem = CreateMarkerItem(31);
    TUserItem secondAuctionItem = CreateMarkerItem(32);
    TUserItem insertedAuctionItem = CreateMarkerItem(33);
    var auctions = new TAuctionItemList();
    var firstAuctionCell = auctions.Add(new TAuctionRecord
    {
        AuctionID = 100,
        HumanName = "seller-one",
        LastBidder = "bidder-one",
        IsAttention = true,
        ActionItem = firstAuctionItem
    });
    var secondAuctionCell = auctions.Add(new TAuctionRecord
    {
        AuctionID = 200,
        ActionItem = secondAuctionItem
    });
    var insertedAuctionCell = auctions.Insert(new TAuctionRecord
    {
        AuctionID = 300,
        ActionItem = insertedAuctionItem
    });
    Check(auctions.Count == 3 &&
          ReferenceEquals(auctions[0], insertedAuctionCell) &&
          ReferenceEquals(auctions[1], firstAuctionCell) &&
          ReferenceEquals(auctions[2], secondAuctionCell),
        "TAuctionItemList.Insert copies at index zero and Add appends");
    Check(auctions[-1] is null && auctions[3] is null, "TAuctionItemList indexer returns null outside bounds");
    CheckCopiedItem(auctions[1]!.Value.ActionItem, firstAuctionItem, 31);
    CheckCopiedItem(auctions[0]!.Value.ActionItem, insertedAuctionItem, 33);
    firstAuctionItem.Progress![1].Name![31] = 88;
    Check(auctions[1]!.Value.ActionItem.Progress![1].Name![31] == 31,
        "TAuctionItemList.Add copies nested progress bytes");
    insertedAuctionItem.CustomProperty.Text![128] = 88;
    Check(auctions[0]!.Value.ActionItem.CustomProperty.Text![128] == 33,
        "TAuctionItemList.Insert copies custom-property text");
    insertedAuctionCell.Value.AuctionID = 301;
    Check(auctions[0]!.Value.AuctionID == 301, "auction cells remain mutable by reference");
    auctions.SetCapacity(8);
    auctions.Clear();
    Check(auctions.Count == 0 && auctions[0] is null, "TAuctionItemList.Clear drops entries");
}

static TUserItem CreateMarkerItem(byte marker) => new()
{
    MakeIndex = marker,
    Name = Enumerable.Repeat(marker, 61).ToArray(),
    btValue = Enumerable.Repeat((int)marker, 14).ToArray(),
    btNewValue = Enumerable.Repeat((ushort)marker, 30).ToArray(),
    Flutes = Enumerable.Repeat(new TFluteInfo { GemIndex = marker, GemCount = marker }, 8).ToArray(),
    Progress = Enumerable.Repeat(new TUserItemProgress { Name = Enumerable.Repeat(marker, 32).ToArray() }, 2).ToArray(),
    CustomProperty = new TUserItemProperty
    {
        Text = Enumerable.Repeat(marker, 129).ToArray(),
        Properties = Enumerable.Repeat(
            new TCustomProperty { Values = Enumerable.Repeat((int)marker, 3).ToArray() }, 20).ToArray()
    },
    ItemFrom = new TUserItemFrom
    {
        MapName = Enumerable.Repeat(marker, 31).ToArray(),
        MonsterName = Enumerable.Repeat(marker, 41).ToArray(),
        MakerName = Enumerable.Repeat(marker, 15).ToArray()
    },
    btAddDataByte = Enumerable.Repeat(marker, 20).ToArray(),
    nAddDataInt = Enumerable.Repeat((int)marker, 10).ToArray(),
    sAddDataText = Enumerable.Repeat(marker, 42).ToArray()
};

static void CheckCopiedItem(TUserItem copy, TUserItem source, byte marker)
{
    Check(!ReferenceEquals(copy.Name, source.Name) &&
          !ReferenceEquals(copy.btValue, source.btValue) &&
          !ReferenceEquals(copy.btNewValue, source.btNewValue) &&
          !ReferenceEquals(copy.Flutes, source.Flutes) &&
          !ReferenceEquals(copy.Progress, source.Progress) &&
          !ReferenceEquals(copy.Progress[0].Name, source.Progress[0].Name) &&
          !ReferenceEquals(copy.CustomProperty.Text, source.CustomProperty.Text) &&
          !ReferenceEquals(copy.CustomProperty.Properties, source.CustomProperty.Properties) &&
          !ReferenceEquals(copy.CustomProperty.Properties[0].Values, source.CustomProperty.Properties[0].Values) &&
          !ReferenceEquals(copy.ItemFrom.MapName, source.ItemFrom.MapName) &&
          !ReferenceEquals(copy.ItemFrom.MonsterName, source.ItemFrom.MonsterName) &&
          !ReferenceEquals(copy.ItemFrom.MakerName, source.ItemFrom.MakerName) &&
          !ReferenceEquals(copy.btAddDataByte, source.btAddDataByte) &&
          !ReferenceEquals(copy.nAddDataInt, source.nAddDataInt) &&
          !ReferenceEquals(copy.sAddDataText, source.sAddDataText),
        $"TUserItem copy owns every managed array for marker {marker}");
    Check(copy.MakeIndex == marker &&
          copy.Name.All(value => value == marker) &&
          copy.btValue.All(value => value == marker) &&
          copy.btNewValue.All(value => value == marker) &&
          copy.Flutes.All(value => value.GemIndex == marker && value.GemCount == marker) &&
          copy.Progress.All(value => value.Name.All(item => item == marker)) &&
          copy.CustomProperty.Text.All(value => value == marker) &&
          copy.CustomProperty.Properties.All(value => value.Values.All(item => item == marker)) &&
          copy.ItemFrom.MapName.All(value => value == marker) &&
          copy.ItemFrom.MonsterName.All(value => value == marker) &&
          copy.ItemFrom.MakerName.All(value => value == marker) &&
          copy.btAddDataByte.All(value => value == marker) &&
          copy.nAddDataInt.All(value => value == marker) &&
          copy.sAddDataText.All(value => value == marker),
        $"TUserItem copy preserves every field for marker {marker}");
}

static void CheckRecoveredOwnedRecordList()
{
    int cloneCalls = 0;
    Throws<ArgumentNullException>(
        () => _ = new M2DataCommonOwnedRecordList<ProbeRecord>(null!),
        "generic owned list rejects a null clone adapter");

    var list = new M2DataCommonOwnedRecordList<ProbeRecord>(source =>
    {
        cloneCalls++;
        return source with { Payload = (byte[])source.Payload.Clone() };
    });
    var source = new M2OwnedRecordCell<ProbeRecord>(new ProbeRecord(1, "source", [1, 2, 3]));
    var first = list.AddCopy(source);
    Check(cloneCalls == 1 && !ReferenceEquals(first, source) &&
          first.Value.Number == 1 && first.Value.Label == "source" &&
          first.Value.Payload.SequenceEqual(new byte[] { 1, 2, 3 }),
        "generic AddCopy allocates and clones the source cell");
    Check(!ReferenceEquals(first.Value.Payload, source.Value.Payload),
        "generic AddCopy delegates deep payload ownership to the clone adapter");
    Check(ReferenceEquals(list.GetItem(0), first), "generic GetItem returns the stored mutable cell");

    first.Value = new ProbeRecord(9, "changed", [9]);
    Check(list.GetItem(0)!.Value.Number == 9 && source.Value.Number == 1,
        "mutating the returned cell persists without changing the source");
    first.Value = new ProbeRecord(1, "source", [10, 2, 3]);
    first.Value.Payload[0] = 77;
    Check(source.Value.Payload[0] == 1, "mutating cloned inline data leaves the source payload intact");

    var front = list.InsertCopyAtFront(new M2OwnedRecordCell<ProbeRecord>(new ProbeRecord(2, "front", [2])));
    Check(cloneCalls == 2 && list.Count == 2 &&
          ReferenceEquals(list.GetItem(0), front) &&
          ReferenceEquals(list.GetItem(1), first),
        "generic InsertCopyAtFront allocates at index zero");
    Check(list.GetItem(-1) is null && list.GetItem(list.Count) is null &&
          list.GetItem(int.MinValue) is null && list.GetItem(int.MaxValue) is null,
        "generic GetItem returns null for every out-of-range index");

    list.DeleteIfInRange(-1);
    list.DeleteIfInRange(int.MinValue);
    list.DeleteIfInRange(list.Count);
    list.DeleteIfInRange(int.MaxValue);
    Check(list.Count == 2, "generic DeleteIfInRange ignores out-of-range indexes");
    list.DeleteIfInRange(0);
    Check(list.Count == 1 && ReferenceEquals(list.GetItem(0), first),
        "generic DeleteIfInRange removes exactly the selected cell");

    Throws<ArgumentNullException>(() => list.AddCopy(null!), "generic AddCopy rejects a null source pointer");
    Throws<ArgumentNullException>(() => list.InsertCopyAtFront(null!),
        "generic InsertCopyAtFront rejects a null source pointer");
    Check(cloneCalls == 2 && list.Count == 1, "rejected null sources are not cloned or inserted");

    list.Clear();
    Check(list.Count == 0 && list.GetItem(0) is null, "generic Clear removes all cells");
    Check(first.Value.Payload[0] == 77 && front.Value.Number == 2,
        "external cell references retain their values after Clear");
}

static void CheckWrappersAndLifecycle()
{
    Action<string> previousOutput = M2Diagnostics.Output;
    var diagnostics = new List<string>();
    M2Diagnostics.Output = diagnostics.Add;
    try
    {
        var db = new FakeDatabase();
        Check(ReferenceEquals(db.Auction.Owner, db) &&
              ReferenceEquals(db.Shop.Owner, db) &&
              ReferenceEquals(db.Storage.Owner, db),
            "TM2DataDB creates all three adapters with itself as owner");

        CheckStorageWrappers(db, diagnostics);
        CheckUserShopWrappers(db, diagnostics);
        CheckAuctionWrappers(db, diagnostics);
        CheckDatabaseWrappersAndLifecycle(db, diagnostics);
    }
    finally
    {
        M2Diagnostics.Output = previousOutput;
    }
}

static void CheckStorageWrappers(FakeDatabase db, List<string> diagnostics)
{
    TStorageDB storage = db.StorageDB;
    db.Events.Clear();
    diagnostics.Clear();
    var payload = new List<object>();
    int storageId = 1;
    storage.LoadStorageItems("Hero", payload, ref storageId);
    storage.SaveStorageItems("Hero", payload, storageId);
    Check(storage.DeleteStorageItem(storageId, "Hero", 2, 3), "storage Delete success result");
    Check(storage.AddStorageItem(storageId, "Hero", new PTUserItem(new TUserItem())), "storage Add success result");
    Check(storage.ClearStorageItem(storageId, "Hero"), "storage Clear success result");
    storage.RenameHumanName("Hero", "Renamed");
    var humans = new List<string>();
    storage.GetAllHumans(humans);
    Check(storageId == 77 && payload.SequenceEqual(new object[] { "loaded" }) &&
          humans.SequenceEqual(new[] { "Alice" }),
        "storage wrappers forward ref storage ID, object list, and string-name list");
    Check(db.Events.SequenceEqual(new[]
    {
        "storage:load|locked=1",
        "storage:save|locked=1",
        "storage:delete|locked=1",
        "storage:add|locked=1",
        "storage:clear|locked=1",
        "storage:rename|locked=1",
        "storage:humans|locked=1"
    }), "storage wrappers hold the owner lock for every adapter call");
    Check(!db.IsGateHeld && diagnostics.Count == 0, "storage success paths release the lock without diagnostics");

    diagnostics.Clear();
    db.Events.Clear();
    db.Failure = new InvalidOperationException("storage-boom");
    storageId = 1;
    payload.Clear();
    storage.LoadStorageItems("Hero", payload, ref storageId);
    storage.SaveStorageItems("Hero", payload, storageId);
    Check(!storage.DeleteStorageItem(storageId, "Hero", 2, 3), "storage Delete failure fallback");
    Check(!storage.AddStorageItem(storageId, "Hero", new PTUserItem(new TUserItem())), "storage Add failure fallback");
    Check(!storage.ClearStorageItem(storageId, "Hero"), "storage Clear failure fallback");
    storage.RenameHumanName("Hero", "Renamed");
    var failedHumans = new List<string>();
    storage.GetAllHumans(failedHumans);
    Check(storageId == 77 && payload.SequenceEqual(new object[] { "loaded" }) &&
          failedHumans.SequenceEqual(new[] { "Alice" }),
        "storage failure paths preserve partial ref/list mutations before catching");
    CheckDiagnostics(diagnostics, new[]
    {
        "TStorageDB:LoadStorageItems",
        "TStorageDB:SaveStorageItems",
        "TStorageDB:DeleteStorageItem",
        "TStorageDB:AddStorageItem",
        "TStorageDB:ClearStorageItem",
        "TStorageDB:RenameHumanName",
        "TStorageDB:GetAllHumans"
    }, "storage-boom");
    Check(db.Events.Count == 7 &&
          db.Events.All(item => item.EndsWith("|locked=1", StringComparison.Ordinal)) &&
          !db.IsGateHeld,
        "storage failure paths unlock and retain Delphi exception contexts");
    db.Failure = null;
}

static void CheckUserShopWrappers(FakeDatabase db, List<string> diagnostics)
{
    TUserShopDB shop = db.UserShopDB;
    var shops = new TUserShopList();
    var items = new TUserShopItemList();
    db.Events.Clear();
    diagnostics.Clear();
    Check(shop.GetAllShop(1, "ring", true, 2, shops) == 101, "GetAllShop success result");
    Check(db.Shop.LastKeyword == "ring" && db.Shop.LastKeywordHumanName == true, "GetAllShop argument forwarding");
    Check(shop.GetAllShopCount("ring", true) == 102, "GetAllShopCount success result");
    Check(shop.GetAllShopEx(shops) == 103, "GetAllShopEx success result");
    Check(shop.GetSellItems(false, 2, "Hero", "sword", 1, 2, 300, 400, 3, items) == 104,
        "GetSellItems success result");
    Check(db.Shop.LastShopItemType == TShopItemType.Selling,
        "GetSellItems preserves Delphi default sitSelling");
    Check(shop.GetSellItemsCount(false, "Hero", "sword", 1, 2, 300, 400) == 105,
        "GetSellItemsCount success result");
    Check(db.Shop.LastShopItemType == TShopItemType.Selling,
        "GetSellItemsCount preserves Delphi default sitSelling");
    var simple = new TSimpleUserShopItem { MakeIndex = 5 };
    Check(shop.GetHumanItemWithMakeIndex(false, "Hero", TShopItemType.Storage, 10, ref simple) &&
          simple.MakeIndex == 501,
        "GetHumanItemWithMakeIndex success and ref mutation");
    Check(shop.GetSelledAndNoGetMoneyTotal(new List<object>()) == 106,
        "GetSelledAndNoGetMoneyTotal success result");
    var userShop = new TUserShop { ShopID = 5 };
    Check(shop.GetUserShopInfo("Hero", ref userShop) && userShop.ShopID == 601,
        "GetUserShopInfo success and ref mutation");
    shop.IncUserShopCareValue("Hero");
    Check(shop.HumanNameExists("Hero") && shop.ShopNameExists("Shop"), "name-exists success results");
    Check(shop.ShopAdd("Shop", "Hero") && shop.ShopDelete(1) && shop.ShopRename(1, "Shop2"),
        "shop mutation success results");
    Check(shop.HumanRename("Hero", "Hero2") && shop.UpdateHumanBusiness("Hero2", true),
        "human mutation success results");
    var shopItem = new TUserShopItem { ItemID = 5 };
    Check(shop.AddItem(1, ref shopItem, "Sword") && shopItem.ItemID == 701,
        "AddItem success and ref mutation");
    Check(shop.UpdateItem(1, 2, 3, 4, 5, 600) &&
          shop.GetMoneyItem(1, 2) &&
          shop.BuyItem(1, 2, "Buyer") &&
          shop.DeleteItem(1, 2),
        "remaining shop boolean wrappers return provider results");
    Check(db.Events.Count == 21 &&
          db.Events.All(item => item.EndsWith("|locked=1", StringComparison.Ordinal)) &&
          !db.IsGateHeld && diagnostics.Count == 0,
        "all normal TUserShopDB wrappers lock, forward results, and release on success");

    uint initialTick = shop.RunTick2;
    Thread.Sleep(50);
    db.Events.Clear();
    shop.Run();
    uint tickAfterRun = shop.RunTick2;
    Check(tickAfterRun != initialTick && db.Events.SequenceEqual(new[] { "shop:run|locked=0" }) &&
          diagnostics.Count == 0,
        "TUserShopDB.Run runs without the owner lock and updates RunTick2 on success");
    Thread.Sleep(50);
    diagnostics.Clear();
    db.Failure = new InvalidOperationException("shop-run-boom");
    shop.Run();
    Check(shop.RunTick2 == tickAfterRun && !db.IsGateHeld,
        "failed TUserShopDB.Run leaves RunTick2 unchanged and does not lock");
    CheckDiagnostics(diagnostics, new[] { "TUserShopDB:Run" }, "shop-run-boom");
    db.Failure = null;

    db.Events.Clear();
    diagnostics.Clear();
    db.Failure = new InvalidOperationException("shop-boom");
    Check(shop.GetAllShop(1, "ring", true, 2, shops) == 0, "GetAllShop failure fallback");
    Check(shop.GetAllShopCount("ring", true) == 0, "GetAllShopCount failure fallback");
    Check(shop.GetAllShopEx(shops) == 0, "GetAllShopEx failure fallback");
    Check(shop.GetSellItems(false, 2, "Hero", "sword", 1, 2, 300, 400, 3, items) == 0,
        "GetSellItems failure fallback");
    Check(shop.GetSellItemsCount(false, "Hero", "sword", 1, 2, 300, 400) == 0,
        "GetSellItemsCount failure fallback");
    Check(!shop.GetHumanItemWithMakeIndex(false, "Hero", TShopItemType.Storage, 10, ref simple) &&
          simple.MakeIndex == 501,
        "GetHumanItemWithMakeIndex failure fallback");
    Check(shop.GetSelledAndNoGetMoneyTotal(new List<object>()) == 0,
        "GetSelledAndNoGetMoneyTotal failure fallback");
    Check(!shop.GetUserShopInfo("Hero", ref userShop) && userShop.ShopID == 601,
        "GetUserShopInfo failure fallback");
    shop.IncUserShopCareValue("Hero");
    Check(!shop.HumanNameExists("Hero") && !shop.ShopNameExists("Shop") &&
          !shop.ShopAdd("Shop", "Hero") && !shop.ShopDelete(1) && !shop.ShopRename(1, "Shop2") &&
          !shop.HumanRename("Hero", "Hero2") && !shop.UpdateHumanBusiness("Hero2", true),
        "shop and human boolean failure fallbacks");
    Check(!shop.AddItem(1, ref shopItem, "Sword") && shopItem.ItemID == 701 &&
          !shop.UpdateItem(1, 2, 3, 4, 5, 600) &&
          !shop.GetMoneyItem(1, 2) && !shop.BuyItem(1, 2, "Buyer") && !shop.DeleteItem(1, 2),
        "item wrapper failure fallbacks");
    CheckDiagnostics(diagnostics, new[]
    {
        "TUserShopDB:GetAllShop",
        "TUserShopDB:GetAllShopCount",
        "TUserShopDB:GetAllShopEx",
        "TUserShopDB:GetSellItems",
        "TUserShopDB:GetSellItemsCount",
        "TUserShopDB:GetMyItemWithMakeIndex",
        "TUserShopDB:GetSelledAndNoGetMoneyTotal",
        "TUserShopDB:GetUserShopInfo",
        "TUserShopDB:IncUserShopCareValue",
        "TUserShopDB:HumanNameExists",
        "TUserShopDB:ShopNameExists",
        "TUserShopDB:ShopAdd",
        "TUserShopDB:ShopDelete",
        "TUserShopDB:ShopRename",
        "TUserShopDB:HumanRename",
        "TUserShopDB:UpdateHumanBusiness",
        "TUserShopDB:AddItem",
        "TUserShopDB:UpdateItem",
        "TUserShopDB:GetMoneyItem",
        "TUserShopDB:BuyItem",
        "TUserShopDB:DeleteItem"
    }, "shop-boom");
    Check(db.Events.Count == 21 &&
          db.Events.All(item => item.EndsWith("|locked=1", StringComparison.Ordinal)) &&
          !db.IsGateHeld,
        "all normal TUserShopDB failures catch, unlock, and preserve contexts");
    db.Failure = null;
}

static void CheckAuctionWrappers(FakeDatabase db, List<string> diagnostics)
{
    TAuctionDB auction = db.AuctionDB;
    var items = new TAuctionItemList();
    var userItem = new PTUserItem(new TUserItem());
    var stdItem = new PTStdItem(new TStdItem());
    db.Events.Clear();
    diagnostics.Clear();
    Check(auction.QueryAllItems("sword", TItemGroup.Weapon, "Hero", 1, 2, 3, 4, true, 5, 900, 100, items) == 201 &&
          db.Auction.LastQueryMin == 100 && db.Auction.LastQueryMax == 900,
        "QueryAllItems swaps two reversed nonzero bounds");
    Check(auction.QueryAllItems("sword", TItemGroup.Weapon, "Hero", 1, 2, 3, 4, true, 5, 0, 100, items) == 201 &&
          db.Auction.LastQueryMin == 0 && db.Auction.LastQueryMax == 100,
        "QueryAllItems does not swap when the minimum is zero");
    Check(auction.QueryAllItems("sword", TItemGroup.Weapon, "Hero", 1, 2, 3, 4, true, 5, 100, 0, items) == 201 &&
          db.Auction.LastQueryMin == 100 && db.Auction.LastQueryMax == 0,
        "QueryAllItems does not swap when the maximum is zero");
    Check(auction.GetAllItemsPageCount("sword", TItemGroup.Weapon, 3, 5, 700, 300) == 204 &&
          db.Auction.LastPageMin == 300 && db.Auction.LastPageMax == 700,
        "GetAllItemsPageCount swaps two reversed nonzero bounds");
    Check(auction.GetAllItemsPageCount("sword", TItemGroup.Weapon, 3, 5, 0, 700) == 204 &&
          db.Auction.LastPageMin == 0 && db.Auction.LastPageMax == 700,
        "GetAllItemsPageCount does not swap when the minimum is zero");
    Check(auction.GetAllItemsPageCount("sword", TItemGroup.Weapon, 3, 5, 300, 0) == 204 &&
          db.Auction.LastPageMin == 300 && db.Auction.LastPageMax == 0,
        "GetAllItemsPageCount does not swap when the maximum is zero");
    Check(auction.GetAllItemsPageCount("sword", TItemGroup.Weapon, 3, 5, uint.MaxValue, 1) == 204 &&
          db.Auction.LastPageMin == 1 && db.Auction.LastPageMax == uint.MaxValue,
        "unsigned price normalization preserves high-bit LongWord values");
    Check(auction.QueryMyItems("Hero", 1, items) == 202 &&
          auction.QueryMyAttentionItems("Hero", 1, items) == 203 &&
          auction.GetMyItemsPageCount("Hero") == 205 &&
          auction.GetMyAttentionPageCount("Hero") == 206 &&
          auction.GetMyAuctioningItemsCount("Hero") == 207 &&
          auction.GetMySellFailItemsCount("Hero") == 208 &&
          auction.GetMyBuyOKItemsCount("Hero") == 209 &&
          auction.AddAuctionItem("Hero", 24, 100, 500, 0, userItem, stdItem) == 210,
        "auction query and add wrappers return provider results");
    Check(auction.CancelAuctionItem("Hero", 1) &&
          auction.RetrieveAuctionItem(1) &&
          auction.DeleteAuctionItem("Hero", 1) &&
          auction.AddAttentionItem("Hero", 1) &&
          auction.DeleteAttentionItem("Hero", 1) &&
          auction.JoinItemBid("Hero", 1, 200, false) &&
          auction.HumanRename("Hero", "Hero2"),
        "auction boolean wrappers return provider results");
    var info = new TAuctionInfo { AuctionID = 1 };
    var record = new TAuctionRecord { AuctionID = 1 };
    Check(auction.GetAuctionInfo(1, ref info) && info.AuctionID == 801,
        "GetAuctionInfo success and ref mutation");
    Check(auction.GetAuctionRecord(1, ref record) && record.AuctionID == 802,
        "GetAuctionRecord success and ref mutation");
    Check(db.Events.Count == 24 &&
          db.Events.All(item => item.EndsWith("|locked=1", StringComparison.Ordinal)) &&
          !db.IsGateHeld && diagnostics.Count == 0,
        "all auction wrappers lock, catch, and release on success");

    uint initialTick = auction.RunTick2;
    Thread.Sleep(50);
    db.Events.Clear();
    auction.Run();
    uint tickAfterRun = auction.RunTick2;
    Check(tickAfterRun != initialTick && db.Events.SequenceEqual(new[] { "auction:run|locked=0" }) &&
          diagnostics.Count == 0,
        "TAuctionDB.Run runs without the owner lock and updates RunTick2 on success");
    Thread.Sleep(50);
    diagnostics.Clear();
    db.Failure = new InvalidOperationException("auction-run-boom");
    auction.Run();
    Check(auction.RunTick2 == tickAfterRun && !db.IsGateHeld,
        "failed TAuctionDB.Run leaves RunTick2 unchanged and does not lock");
    CheckDiagnostics(diagnostics, new[] { "TAuctionDB:Run" }, "auction-run-boom");
    db.Failure = null;

    db.Events.Clear();
    diagnostics.Clear();
    db.Failure = new InvalidOperationException("auction-boom");
    Check(auction.QueryAllItems("sword", TItemGroup.Weapon, "Hero", 1, 2, 3, 4, true, 5, 900, 100, items) == 0,
        "QueryAllItems failure fallback");
    Check(auction.QueryMyItems("Hero", 1, items) == 0 &&
          auction.QueryMyAttentionItems("Hero", 1, items) == 0 &&
          auction.GetAllItemsPageCount("sword", TItemGroup.Weapon, 3, 5, 700, 300) == 0 &&
          auction.GetMyItemsPageCount("Hero") == 0 &&
          auction.GetMyAttentionPageCount("Hero") == 0 &&
          auction.GetMyAuctioningItemsCount("Hero") == 0 &&
          auction.GetMySellFailItemsCount("Hero") == 0 &&
          auction.GetMyBuyOKItemsCount("Hero") == 0 &&
          auction.AddAuctionItem("Hero", 24, 100, 500, 0, userItem, stdItem) == 0,
        "auction integer failure fallbacks");
    Check(!auction.CancelAuctionItem("Hero", 1) &&
          !auction.RetrieveAuctionItem(1) &&
          !auction.DeleteAuctionItem("Hero", 1) &&
          !auction.AddAttentionItem("Hero", 1) &&
          !auction.DeleteAttentionItem("Hero", 1) &&
          !auction.JoinItemBid("Hero", 1, 200, false) &&
          !auction.HumanRename("Hero", "Hero2"),
        "auction boolean failure fallbacks");
    Check(!auction.GetAuctionInfo(1, ref info) && info.AuctionID == 801 &&
          !auction.GetAuctionRecord(1, ref record) && record.AuctionID == 802,
        "auction ref failure fallbacks preserve caller values");
    CheckDiagnostics(diagnostics, new[]
    {
        "TAuctionDB:QueryAllItems",
        "TAuctionDB:QueryMyItems",
        "TAuctionDB:QueryMyAttentionItems",
        "TAuctionDB:GetAllItemsPageCount",
        "TAuctionDB:GetMyItemsPageCount",
        "TAuctionDB:GetMyAttentionPageCount",
        "TAuctionDB:GetMyAuctioningItemsCount",
        "TAuctionDB:GetMySellFailItemsCount",
        "TAuctionDB:GetMyBuyOKItemsCount",
        "TAuctionDB:AddAuctionItem",
        "TAuctionDB:CancelAuctionItem",
        "TAuctionDB:RetrieveAuctionItem",
        "TAuctionDB:DeleteAuctionItem",
        "TAuctionDB:AddAttentionItem",
        "TAuctionDB:DeleteAttentionItem",
        "TAuctionDB:JoinItemBid",
        "TAuctionDB:HumanRename",
        "TAuctionDB:GetAuctionInfo",
        "TAuctionDB:GetAuctionRecord"
    }, "auction-boom");
    Check(db.Events.Count == 19 &&
          db.Events.All(item => item.EndsWith("|locked=1", StringComparison.Ordinal)) &&
          !db.IsGateHeld,
        "all auction wrapper failures catch, unlock, and preserve contexts");
    db.Failure = null;
}

static void CheckDatabaseWrappersAndLifecycle(FakeDatabase db, List<string> diagnostics)
{
    var items = new List<object>();
    var item = new PTUserItem(new TUserItem { MakeIndex = 1 });
    db.Events.Clear();
    diagnostics.Clear();
    Check(db.DataBase is "fake-db", "DataBase property delegates to the provider");
    db.LoadItemsFromDB(10, 11, true, items);
    db.LoadItemFromDB(item, 10, 11, 12);
    db.SaveItemToDB(item, 10, 11, 12);
    Check(items.SequenceEqual(new object[] { "db-item" }) && item.Value.MakeIndex == 901,
        "TM2DataDB direct item methods forward mutable item/list state");
    Check(db.Events.SequenceEqual(new[]
    {
        "db:loaditems|locked=0",
        "db:loaditem|locked=0",
        "db:saveitem|locked=0"
    }) && !db.IsGateHeld && diagnostics.Count == 0,
        "TM2DataDB direct item methods are unlocked and successful");

    db.Events.Clear();
    diagnostics.Clear();
    db.Failure = new InvalidOperationException("db-boom");
    db.LoadItemsFromDB(10, 11, true, items);
    db.LoadItemFromDB(item, 10, 11, 12);
    db.SaveItemToDB(item, 10, 11, 12);
    CheckDiagnostics(diagnostics, new[]
    {
        "TM2DataDB:LoadItemsFromDB",
        "TM2DataDB:LoadItemFromDB",
        "TM2DataDB:SaveItemToDB"
    }, "db-boom");
    Check(db.Events.Count == 3 && !db.IsGateHeld,
        "TM2DataDB direct item failures are caught without locking");
    db.Failure = null;

    db.Events.Clear();
    diagnostics.Clear();
    db.Init();
    Check(db.IsInitOK && db.Events.SequenceEqual(new[]
    {
        "db:init",
        "auction:init",
        "shop:init",
        "storage:init"
    }) && diagnostics.Count == 0 && !db.IsGateHeld,
        "TM2DataDB.Init runs provider then auction, shop, storage and marks IsInitOK");

    db.Events.Clear();
    db.Final();
    Check(db.IsInitOK && db.Events.SequenceEqual(new[]
    {
        "db:final",
        "auction:final",
        "shop:final",
        "storage:final"
    }) && diagnostics.Count == 0 && !db.IsGateHeld,
        "TM2DataDB.Final runs provider then auction, shop, storage without clearing IsInitOK");

    db.Events.Clear();
    db.Dispose();
    Check(db.Events.SequenceEqual(new[]
    {
        "auction:dispose",
        "shop:dispose",
        "storage:dispose"
    }), "TM2DataDB.Dispose disposes auction, shop, then storage adapters");
}

static void CheckDiagnostics(IReadOnlyList<string> actual, IEnumerable<string> contexts, string message)
{
    string[] expected = contexts.Select(context => $"[Exception] {context};{message}").ToArray();
    Check(actual.SequenceEqual(expected),
        "diagnostics mismatch; expected [" + string.Join(" | ", expected) + "], actual [" + string.Join(" | ", actual) + "]");
}

readonly record struct ProbeRecord(int Number, string Label, byte[] Payload);

sealed class FakeDatabase : TM2DataDB
{
    public List<string> Events { get; } = [];
    public Exception? Failure { get; set; }
    public object Gate { get; }
    public RecordingAuctionDB Auction => (RecordingAuctionDB)AuctionDB;
    public RecordingUserShopDB Shop => (RecordingUserShopDB)UserShopDB;
    public RecordingStorageDB Storage => (RecordingStorageDB)StorageDB;
    public bool IsGateHeld => Monitor.IsEntered(Gate);

    public FakeDatabase()
    {
        Gate = typeof(TM2DataDB)
            .GetField("criticalSection", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(this)!;
    }

    public void ThrowIfConfigured()
    {
        if (Failure is not null) throw Failure;
    }

    public override object? DataBase => "fake-db";
    protected override TAuctionDB CreateAuctionDB() => new RecordingAuctionDB(this);
    protected override TUserShopDB CreateUserShopDB() => new RecordingUserShopDB(this);
    protected override TStorageDB CreateStorageDB() => new RecordingStorageDB(this);

    protected override void DoInit() => Events.Add("db:init");
    protected override void DoFinal() => Events.Add("db:final");

    protected override void DoLoadItemsFromDB(int parentId, int itemType, bool isSort, IList<object> list)
    {
        Events.Add($"db:loaditems|locked={(IsGateHeld ? 1 : 0)}");
        list.Add("db-item");
        ThrowIfConfigured();
    }

    protected override void DoLoadItemFromDB(PTUserItem userItem, int parentId, int itemType, int itemIndex)
    {
        Events.Add($"db:loaditem|locked={(IsGateHeld ? 1 : 0)}");
        userItem.Value.MakeIndex = 901;
        ThrowIfConfigured();
    }

    protected override void DoSaveItemToDB(PTUserItem userItem, int parentId, int itemType, int itemIndex)
    {
        Events.Add($"db:saveitem|locked={(IsGateHeld ? 1 : 0)}");
        ThrowIfConfigured();
    }
}

sealed class RecordingStorageDB(TM2DataDB owner) : TStorageDB(owner), IDisposable
{
    private FakeDatabase Db => (FakeDatabase)Owner;

    private void Enter(string operation)
    {
        Db.Events.Add($"storage:{operation}|locked={(Db.IsGateHeld ? 1 : 0)}");
        Db.ThrowIfConfigured();
    }

    protected override void DoInit() => Db.Events.Add("storage:init");
    protected override void DoFinal() => Db.Events.Add("storage:final");

    protected override void DoLoadStorageItems(string humanName, IList<object> list, ref int storageId)
    {
        Db.Events.Add($"storage:load|locked={(Db.IsGateHeld ? 1 : 0)}");
        storageId = 77;
        list.Add("loaded");
        Db.ThrowIfConfigured();
    }

    protected override void DoSaveStorageItems(string humanName, IList<object> list, int storageId) => Enter("save");
    protected override bool DoDeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex)
    {
        Enter("delete");
        return true;
    }
    protected override bool DoAddStorageItem(int storageId, string humanName, PTUserItem userItem)
    {
        Enter("add");
        return true;
    }
    protected override bool DoClearStorageItem(int storageId, string humanName)
    {
        Enter("clear");
        return true;
    }
    protected override void DoRenameHumanName(string oldName, string newName) => Enter("rename");
    protected override void DoGetAllHumans(IList<string> names)
    {
        Db.Events.Add($"storage:humans|locked={(Db.IsGateHeld ? 1 : 0)}");
        names.Add("Alice");
        Db.ThrowIfConfigured();
    }

    public void Dispose() => Db.Events.Add("storage:dispose");
}

sealed class RecordingUserShopDB(TM2DataDB owner) : TUserShopDB(owner), IDisposable
{
    private FakeDatabase Db => (FakeDatabase)Owner;
    public string? LastKeyword { get; private set; }
    public bool? LastKeywordHumanName { get; private set; }
    public TShopItemType? LastShopItemType { get; private set; }

    private void Enter(string operation)
    {
        Db.Events.Add($"shop:{operation}|locked={(Db.IsGateHeld ? 1 : 0)}");
        Db.ThrowIfConfigured();
    }

    protected override void DoInit() => Db.Events.Add("shop:init");
    protected override void DoFinal() => Db.Events.Add("shop:final");
    protected override int DoGetAllShop(int startIndex, string keyword, bool isKeywordHumanName, int sortType, TUserShopList shops)
    {
        Enter("all");
        LastKeyword = keyword;
        LastKeywordHumanName = isKeywordHumanName;
        return 101;
    }
    protected override int DoGetAllShopCount(string keyword, bool isKeywordHumanName)
    {
        Enter("count");
        return 102;
    }
    protected override int DoGetAllShopEx(TUserShopList shops)
    {
        Enter("ex");
        return 103;
    }
    protected override int DoGetSellItems(bool isMyShop, int startIndex, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, int sortType, TUserShopItemList items, TShopItemType shopItemType)
    {
        Enter("sell");
        LastShopItemType = shopItemType;
        return 104;
    }
    protected override int DoGetSellItemsCount(bool isMyShop, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, TShopItemType shopItemType)
    {
        Enter("sellcount");
        LastShopItemType = shopItemType;
        return 105;
    }
    protected override bool DoGetHumanItemWithMakeIndex(bool isMyShop, string humanName, TShopItemType shopItemType, int itemMakeIndex, ref TSimpleUserShopItem item)
    {
        Enter("humanitem");
        item.MakeIndex = 501;
        return true;
    }
    protected override int DoGetSelledAndNoGetMoneyTotal(IList<object> items)
    {
        Enter("selled");
        return 106;
    }
    protected override bool DoGetUserShopInfo(string humanName, ref TUserShop shop)
    {
        Enter("info");
        shop.ShopID = 601;
        return true;
    }
    protected override void DoIncUserShopCareValue(string humanName) => Enter("care");
    protected override bool DoHumanNameExists(string humanName)
    {
        Enter("humanexists");
        return true;
    }
    protected override bool DoShopNameExists(string shopName)
    {
        Enter("shopexists");
        return true;
    }
    protected override bool DoShopAdd(string shopName, string humanName)
    {
        Enter("shopadd");
        return true;
    }
    protected override bool DoShopDelete(int shopId)
    {
        Enter("shopdelete");
        return true;
    }
    protected override bool DoShopRename(int shopId, string newShopName)
    {
        Enter("shoprename");
        return true;
    }
    protected override bool DoHumanRename(string oldName, string newName)
    {
        Enter("humanrename");
        return true;
    }
    protected override bool DoUpdateHumanBusiness(string humanName, bool isBusiness)
    {
        Enter("business");
        return true;
    }
    protected override bool DoAddItem(int shopId, ref TUserShopItem shopItem, string itemName)
    {
        Enter("additem");
        shopItem.ItemID = 701;
        return true;
    }
    protected override bool DoUpdateItem(int shopId, int itemId, int itemType, int allowSell, int moneyType, int price)
    {
        Enter("updateitem");
        return true;
    }
    protected override bool DoGetMoneyItem(int shopId, int itemId)
    {
        Enter("money");
        return true;
    }
    protected override bool DoBuyItem(int shopId, int itemId, string buyer)
    {
        Enter("buy");
        return true;
    }
    protected override bool DoDeleteItem(int shopId, int itemId)
    {
        Enter("deleteitem");
        return true;
    }
    protected override void DoRun()
    {
        Db.Events.Add($"shop:run|locked={(Db.IsGateHeld ? 1 : 0)}");
        Db.ThrowIfConfigured();
    }

    public void Dispose() => Db.Events.Add("shop:dispose");
}

sealed class RecordingAuctionDB(TM2DataDB owner) : TAuctionDB(owner), IDisposable
{
    private FakeDatabase Db => (FakeDatabase)Owner;
    public uint LastQueryMin { get; private set; }
    public uint LastQueryMax { get; private set; }
    public uint LastPageMin { get; private set; }
    public uint LastPageMax { get; private set; }

    private void Enter(string operation)
    {
        Db.Events.Add($"auction:{operation}|locked={(Db.IsGateHeld ? 1 : 0)}");
        Db.ThrowIfConfigured();
    }

    protected override void DoInit() => Db.Events.Add("auction:init");
    protected override void DoFinal() => Db.Events.Add("auction:final");
    protected override int DoQueryAllItems(string itemName, TItemGroup itemGroup, string humanName, int page, int topmostAuctionId, int itemColors, int sortField, bool sortAscending, int moneyType, uint minPrices, uint maxPrices, TAuctionItemList items)
    {
        Enter("queryall");
        LastQueryMin = minPrices;
        LastQueryMax = maxPrices;
        return 201;
    }
    protected override int DoQueryMyItems(string humanName, int page, TAuctionItemList items)
    {
        Enter("querymy");
        return 202;
    }
    protected override int DoQueryMyAttentionItems(string humanName, int page, TAuctionItemList items)
    {
        Enter("attention");
        return 203;
    }
    protected override int DoGetAllItemsPageCount(string itemName, TItemGroup itemGroup, int itemColors, int moneyType, uint minPrices, uint maxPrices)
    {
        Enter("pageall");
        LastPageMin = minPrices;
        LastPageMax = maxPrices;
        return 204;
    }
    protected override int DoGetMyItemsPageCount(string humanName)
    {
        Enter("pagemine");
        return 205;
    }
    protected override int DoGetMyAttentionPageCount(string humanName)
    {
        Enter("pageattention");
        return 206;
    }
    protected override int DoGetMyAuctioningItemsCount(string humanName)
    {
        Enter("auctioning");
        return 207;
    }
    protected override int DoGetMySellFailItemsCount(string humanName)
    {
        Enter("sellfail");
        return 208;
    }
    protected override int DoGetMyBuyOKItemsCount(string humanName)
    {
        Enter("buyok");
        return 209;
    }
    protected override int DoAddAuctionItem(string humanName, int auctionTime, int startingPrice, int sellingPrice, int currencyType, PTUserItem userItem, PTStdItem stdItem)
    {
        Enter("add");
        return 210;
    }
    protected override bool DoCancelAuctionItem(string humanName, int auctionId)
    {
        Enter("cancel");
        return true;
    }
    protected override bool DoRetrieveAuctionItem(int auctionId)
    {
        Enter("retrieve");
        return true;
    }
    protected override bool DoDeleteAuctionItem(string humanName, int auctionId)
    {
        Enter("delete");
        return true;
    }
    protected override bool DoAddAttentionItem(string humanName, int index)
    {
        Enter("addattention");
        return true;
    }
    protected override bool DoDeleteAttentionItem(string humanName, int index)
    {
        Enter("deleteattention");
        return true;
    }
    protected override bool DoJoinItemBid(string humanName, int index, int prices, bool isSell)
    {
        Enter("join");
        return true;
    }
    protected override bool DoGetAuctionInfo(int index, ref TAuctionInfo info)
    {
        Enter("auctioninfo");
        info.AuctionID = 801;
        return true;
    }
    protected override bool DoGetAuctionRecord(int index, ref TAuctionRecord record)
    {
        Enter("auctionrecord");
        record.AuctionID = 802;
        return true;
    }
    protected override bool DoHumanRename(string oldName, string newName)
    {
        Enter("humanrename");
        return true;
    }
    protected override void DoRun()
    {
        Db.Events.Add($"auction:run|locked={(Db.IsGateHeld ? 1 : 0)}");
        Db.ThrowIfConfigured();
    }

    public void Dispose() => Db.Events.Add("auction:dispose");
}

namespace GameOfGeeM2.CSharp.Common
{
    internal static class NamespaceMarker
    {
    }
}
