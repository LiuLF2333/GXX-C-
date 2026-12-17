// Staging port of GameOfGeeM2/M2Engine/M2DataCommon.pas.
// The database engines, Grobal2 item layouts, and M2Share diagnostics remain external dependencies.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.M2Engine;

public static class M2DataConstants
{
    public const int StorageExItemType = 0;
    public const int UserShopItemType = 1;
    public const int GoldDealItemType = 2;
    public const int AuctionItemType = 5;
}

/// <summary>Inline Delphi ShortString[14]: one length byte followed by 14 payload bytes.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 15)]
public struct PascalShortString14
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 15)] public byte[] Bytes;

    public static PascalShortString14 FromString(string? value, Encoding encoding)
    {
        var result = new PascalShortString14 { Bytes = new byte[15] };
        byte[] encoded = encoding.GetBytes(value ?? string.Empty);
        int count = Math.Min(encoded.Length, 14);
        result.Bytes[0] = (byte)count;
        Array.Copy(encoded, 0, result.Bytes, 1, count);
        return result;
    }

    public string ToString(Encoding encoding)
    {
        if (Bytes is null || Bytes.Length != 15) return string.Empty;
        int count = Math.Min(Bytes[0], (byte)14);
        return encoding.GetString(Bytes, 1, count);
    }
}

public enum TShopItemType { Selling, Selled, Storage, SellingAndStorage }

// Delphi packed records use one-byte Boolean and byte-packed fields. The imported Grobal2
// TUserItem is required for the two item-bearing records; keep it inline to preserve that layout.
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TUserShop
{
    public int ShopID;
    [MarshalAs(UnmanagedType.I1)] public bool boBusiness;
    public PascalShortString14 sShopName;
    public PascalShortString14 sMasterName;
    public double dCreateDate; // Delphi TDateTime (days since 1899-12-30)
    public int nCareValue;
    public int SellItemCount;
    public int SelledItemCount;
    public int StorageItemCount;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TUserShopItem
{
    public int ShopID;
    public int ItemID;
    public byte btAllowSell;
    [MarshalAs(UnmanagedType.I1)] public bool boGetMoney;
    public byte btItemType;
    public byte btMoneyType;
    public int nPrice;
    public double dCreateDate;
    public TUserItem UserItem;
    public PascalShortString14 sBuyName;
    public PascalShortString14 sShopName;
    public PascalShortString14 sMasterName;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TSimpleUserShopItem
{
    public int ShopID;
    public int ItemID;
    public byte btAllowSell;
    [MarshalAs(UnmanagedType.I1)] public bool boGetMoney;
    public byte btItemType;
    public byte btMoneyType;
    public int nPrice;
    public double dCreateDate;
    public PascalShortString14 sBuyName;
    public PascalShortString14 sShopName;
    public PascalShortString14 sMasterName;
    public int MakeIndex;
    public ushort wIndex;
    [MarshalAs(UnmanagedType.I1)] public bool boIsBind;
    public byte btBindOption;
    public ushort Dura;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TSelledAndNoGetMoneyTotal
{
    public PascalShortString14 sMasterName;
    public byte btMoneyType;
    public long nSumPrice;
}

public struct TAuctionRecord
{
    public int AuctionID;
    public string HumanName;
    public double AddDateTime;
    public int AuctionTime;
    public int TimeLeft;
    public uint StartingPrice;
    public uint SellingPrice;
    public int CurrencyType;
    public int LastBidPrice;
    public string LastBidder;
    public int TradingStatus;
    public bool IsItemGive;
    public bool IsAttention;
    public TUserItem ActionItem;
}

public struct TAuctionInfo
{
    public int AuctionID;
    public string HumanName;
    public double AddDateTime;
    public int AuctionTime;
    public int TimeLeft;
    public uint StartingPrice;
    public uint SellingPrice;
    public int CurrencyType;
    public int LastBidPrice;
    public string LastBidder;
    public int TradingStatus;
    public bool IsItemGive;
}

/// <summary>Database adapter contract for the storage portion of M2DataCommon.</summary>
public abstract class TStorageDB
{
    protected TStorageDB(TM2DataDB owner) => Owner = owner ?? throw new ArgumentNullException(nameof(owner));
    public TM2DataDB Owner { get; }
    protected abstract void DoInit();
    protected abstract void DoFinal();
    protected abstract void DoLoadStorageItems(string humanName, IList<object> list, ref int storageId);
    protected abstract void DoSaveStorageItems(string humanName, IList<object> list, int storageId);
    protected abstract bool DoDeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex);
    protected abstract bool DoAddStorageItem(int storageId, string humanName, PTUserItem userItem);
    protected abstract bool DoClearStorageItem(int storageId, string humanName);
    protected abstract void DoRenameHumanName(string oldName, string newName);
    protected abstract void DoGetAllHumans(IList<string> names);

    /// <summary>
    /// Structured provider hook preserving StorageID. Existing subclasses keep their legacy
    /// override; this default projects those names through UnknownStorageId. Providers with an
    /// ID channel override this member and populate the caller-owned list in query order.
    /// </summary>
    protected virtual void DoGetAllHumans(IList<TStorageHuman> humans)
    {
        ArgumentNullException.ThrowIfNull(humans);
        DoGetAllHumans(new LegacyHumanNames(humans));
    }

    public void Init() => DoInit();
    public void Final() => DoFinal();
    public void LoadStorageItems(string humanName, IList<object> list, ref int storageId)
    {
        Owner.Lock();
        try { try { DoLoadStorageItems(humanName, list, ref storageId); } catch (Exception e) { Owner.ReportException("TStorageDB:LoadStorageItems", e); } }
        finally { Owner.UnLock(); }
    }
    public void SaveStorageItems(string humanName, IList<object> list, int storageId) => Owner.Execute(() => DoSaveStorageItems(humanName, list, storageId), "TStorageDB:SaveStorageItems");
    public bool DeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex) => Owner.Execute(() => DoDeleteStorageItem(storageId, humanName, makeIndex, dbIndex), false, "TStorageDB:DeleteStorageItem");
    public bool AddStorageItem(int storageId, string humanName, PTUserItem userItem) => Owner.Execute(() => DoAddStorageItem(storageId, humanName, userItem), false, "TStorageDB:AddStorageItem");
    public bool ClearStorageItem(int storageId, string humanName) => Owner.Execute(() => DoClearStorageItem(storageId, humanName), false, "TStorageDB:ClearStorageItem");
    public void RenameHumanName(string oldName, string newName) => Owner.Execute(() => DoRenameHumanName(oldName, newName), "TStorageDB:RenameHumanName");
    public void GetAllHumans(IList<string> names) => Owner.Execute(() => DoGetAllHumans(names), "TStorageDB:GetAllHumans");
    /// <summary>
    /// Structured overload preserving StorageID carried by Delphi TStringList.Objects.
    /// Null lists are reported through the same TStorageDB:GetAllHumans wrapper as Delphi's
    /// catch-all exception handler. Providers clear and populate the list in query order.
    /// </summary>
    public void GetAllHumans(IList<TStorageHuman> humans)
    {
        Owner.Execute(() =>
        {
            ArgumentNullException.ThrowIfNull(humans);
            DoGetAllHumans(humans);
        }, "TStorageDB:GetAllHumans");
    }

    /// <summary>
    /// Adapts structured cells to the legacy string hook without buffering, so provider-driven
    /// Clear/Add calls, partial writes, and ordering remain visible on the legacy path.
    /// </summary>
    private sealed class LegacyHumanNames : IList<string>
    {
        private readonly IList<TStorageHuman> humans;

        internal LegacyHumanNames(IList<TStorageHuman> humans) => this.humans = humans;

        public string this[int index]
        {
            get => humans[index].HumanName;
            set
            {
                TStorageHuman current = humans[index];
                humans[index] = new TStorageHuman(current.StorageId, value);
            }
        }

        public int Count => humans.Count;
        public bool IsReadOnly => humans.IsReadOnly;

        public void Add(string item) => humans.Add(new TStorageHuman(TStorageHuman.UnknownStorageId, item));
        public void Clear() => humans.Clear();
        public bool Contains(string item) => IndexOf(item) >= 0;
        public void CopyTo(string[] array, int arrayIndex)
        {
            ArgumentNullException.ThrowIfNull(array);
            if (arrayIndex < 0 || arrayIndex > array.Length)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < humans.Count)
                throw new ArgumentException("Destination array is not long enough.", nameof(array));
            for (int i = 0; i < humans.Count; i++)
                array[arrayIndex + i] = humans[i].HumanName;
        }
        public IEnumerator<string> GetEnumerator()
        {
            for (int i = 0; i < humans.Count; i++)
                yield return humans[i].HumanName;
        }
        public int IndexOf(string item)
        {
            for (int i = 0; i < humans.Count; i++)
                if (string.Equals(humans[i].HumanName, item, StringComparison.Ordinal))
                    return i;
            return -1;
        }
        public void Insert(int index, string item) => humans.Insert(index, new TStorageHuman(TStorageHuman.UnknownStorageId, item));
        public bool Remove(string item)
        {
            int index = IndexOf(item);
            if (index < 0) return false;
            humans.RemoveAt(index);
            return true;
        }
        public void RemoveAt(int index) => humans.RemoveAt(index);
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}

public sealed class TUserShopList
{
    private readonly List<M2DataCommonRecordCell<TUserShop>> items = new();
    public int Count => items.Count;
    public M2DataCommonRecordCell<TUserShop>? this[int index] => (uint)index < (uint)items.Count ? items[index] : null;
    public M2DataCommonRecordCell<TUserShop> Add(TUserShop item)
    {
        item.sShopName = M2DataCommonRecordCopy.CopyShortString(item.sShopName);
        item.sMasterName = M2DataCommonRecordCopy.CopyShortString(item.sMasterName);
        var cell = new M2DataCommonRecordCell<TUserShop>(item);
        items.Add(cell);
        return cell;
    }
    public void Clear() => items.Clear();
    public void SetCapacity(int value) { if (value < 0) throw new ArgumentOutOfRangeException(nameof(value)); items.Capacity = value; }
}

internal static class M2DataCommonRecordCopy
{
    // Delphi Add/Insert allocate a new record and assign all packed inline arrays by value.
    // C# struct assignment copies the array references, so duplicate every inline payload.
    internal static PascalShortString14 CopyShortString(PascalShortString14 value)
    {
        if (value.Bytes is not null) value.Bytes = (byte[])value.Bytes.Clone();
        return value;
    }

    internal static TUserItem CopyUserItem(TUserItem item)
    {
        if (item.Name is not null) item.Name = (byte[])item.Name.Clone();
        if (item.btValue is not null) item.btValue = (int[])item.btValue.Clone();
        if (item.btNewValue is not null) item.btNewValue = (ushort[])item.btNewValue.Clone();
        if (item.Flutes is not null) item.Flutes = (TFluteInfo[])item.Flutes.Clone();

        if (item.Progress is not null)
        {
            item.Progress = (TUserItemProgress[])item.Progress.Clone();
            for (int i = 0; i < item.Progress.Length; i++)
                if (item.Progress[i].Name is not null)
                    item.Progress[i].Name = (byte[])item.Progress[i].Name.Clone();
        }

        TUserItemProperty custom = item.CustomProperty;
        if (custom.Text is not null) custom.Text = (byte[])custom.Text.Clone();
        if (custom.Properties is not null)
        {
            custom.Properties = (TCustomProperty[])custom.Properties.Clone();
            for (int i = 0; i < custom.Properties.Length; i++)
                if (custom.Properties[i].Values is not null)
                    custom.Properties[i].Values = (int[])custom.Properties[i].Values.Clone();
        }
        item.CustomProperty = custom;

        TUserItemFrom origin = item.ItemFrom;
        if (origin.MapName is not null) origin.MapName = (byte[])origin.MapName.Clone();
        if (origin.MonsterName is not null) origin.MonsterName = (byte[])origin.MonsterName.Clone();
        if (origin.MakerName is not null) origin.MakerName = (byte[])origin.MakerName.Clone();
        item.ItemFrom = origin;

        if (item.btAddDataByte is not null) item.btAddDataByte = (byte[])item.btAddDataByte.Clone();
        if (item.nAddDataInt is not null) item.nAddDataInt = (int[])item.nAddDataInt.Clone();
        if (item.sAddDataText is not null) item.sAddDataText = (byte[])item.sAddDataText.Clone();
        return item;
    }
}

/// <summary>
/// Reference-backed record storage for Delphi owning lists, whose indexers and
/// Add/Insert methods expose mutable pointers to the stored heap record.
/// </summary>
public sealed class M2DataCommonRecordCell<T> where T : struct
{
    private T value;

    internal M2DataCommonRecordCell(T value) => this.value = value;

    /// <summary>Returns the stored record by reference so field writes persist.</summary>
    public ref T Value => ref value;
}

public sealed class TUserShopItemList
{
    private readonly List<M2DataCommonRecordCell<TUserShopItem>> items = new();
    public int Count => items.Count;
    public M2DataCommonRecordCell<TUserShopItem>? this[int index] => (uint)index < (uint)items.Count ? items[index] : null;
    public M2DataCommonRecordCell<TUserShopItem> Add(TUserShopItem item)
    {
        item.UserItem = M2DataCommonRecordCopy.CopyUserItem(item.UserItem);
        item.sBuyName = M2DataCommonRecordCopy.CopyShortString(item.sBuyName);
        item.sShopName = M2DataCommonRecordCopy.CopyShortString(item.sShopName);
        item.sMasterName = M2DataCommonRecordCopy.CopyShortString(item.sMasterName);
        var cell = new M2DataCommonRecordCell<TUserShopItem>(item);
        items.Add(cell);
        return cell;
    }
    public void Clear() => items.Clear();
    public void SetCapacity(int value) { if (value < 0) throw new ArgumentOutOfRangeException(nameof(value)); items.Capacity = value; }
    public void Delete(int index) { if ((uint)index < (uint)items.Count) items.RemoveAt(index); }
}

public abstract class TUserShopDB
{
    private uint runTick;
    protected TUserShopDB(TM2DataDB owner) { Owner = owner ?? throw new ArgumentNullException(nameof(owner)); runTick = TickCount; }
    public TM2DataDB Owner { get; }
    public uint RunTick2 => runTick;
    private static uint TickCount => unchecked((uint)Environment.TickCount);
    protected abstract void DoInit();
    protected abstract void DoFinal();
    protected abstract int DoGetAllShop(int startIndex, string keyword, bool isKeywordHumanName, int sortType, TUserShopList shops);
    protected abstract int DoGetAllShopCount(string keyword, bool isKeywordHumanName);
    protected abstract int DoGetAllShopEx(TUserShopList shops);
    protected abstract int DoGetSellItems(bool isMyShop, int startIndex, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, int sortType, TUserShopItemList items, TShopItemType shopItemType);
    protected abstract int DoGetSellItemsCount(bool isMyShop, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, TShopItemType shopItemType);
    protected abstract bool DoGetHumanItemWithMakeIndex(bool isMyShop, string humanName, TShopItemType shopItemType, int itemMakeIndex, ref TSimpleUserShopItem item);
    protected abstract int DoGetSelledAndNoGetMoneyTotal(IList<object> items);
    protected abstract bool DoGetUserShopInfo(string humanName, ref TUserShop shop);
    protected abstract void DoIncUserShopCareValue(string humanName);
    protected abstract bool DoHumanNameExists(string humanName);
    protected abstract bool DoShopNameExists(string shopName);
    protected abstract bool DoShopAdd(string shopName, string humanName);
    protected abstract bool DoShopDelete(int shopId);
    protected abstract bool DoShopRename(int shopId, string newShopName);
    protected abstract bool DoHumanRename(string oldName, string newName);
    protected abstract bool DoUpdateHumanBusiness(string humanName, bool isBusiness);
    protected abstract bool DoAddItem(int shopId, ref TUserShopItem shopItem, string itemName);
    protected abstract bool DoUpdateItem(int shopId, int itemId, int itemType, int allowSell, int moneyType, int price);
    protected abstract bool DoBuyItem(int shopId, int itemId, string buyer);
    protected abstract bool DoGetMoneyItem(int shopId, int itemId);
    protected abstract bool DoDeleteItem(int shopId, int itemId);
    protected abstract void DoRun();

    public void Init() => DoInit();
    public void Final() => DoFinal();
    public int GetAllShop(int startIndex, string keyword, bool isKeywordHumanName, int sortType, TUserShopList shops) => Owner.Execute(() => DoGetAllShop(startIndex, keyword, isKeywordHumanName, sortType, shops), 0, "TUserShopDB:GetAllShop");
    public int GetAllShopCount(string keyword, bool isKeywordHumanName) => Owner.Execute(() => DoGetAllShopCount(keyword, isKeywordHumanName), 0, "TUserShopDB:GetAllShopCount");
    public int GetAllShopEx(TUserShopList shops) => Owner.Execute(() => DoGetAllShopEx(shops), 0, "TUserShopDB:GetAllShopEx");
    public int GetSellItems(bool isMyShop, int startIndex, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, int sortType, TUserShopItemList items, TShopItemType shopItemType = TShopItemType.Selling) => Owner.Execute(() => DoGetSellItems(isMyShop, startIndex, humanName, keyword, itemType, moneyType, minPrice, maxPrice, sortType, items, shopItemType), 0, "TUserShopDB:GetSellItems");
    public int GetSellItemsCount(bool isMyShop, string humanName, string keyword, int itemType, int moneyType, int minPrice, int maxPrice, TShopItemType shopItemType = TShopItemType.Selling) => Owner.Execute(() => DoGetSellItemsCount(isMyShop, humanName, keyword, itemType, moneyType, minPrice, maxPrice, shopItemType), 0, "TUserShopDB:GetSellItemsCount");
    public bool GetHumanItemWithMakeIndex(bool isMyShop, string humanName, TShopItemType shopItemType, int itemMakeIndex, ref TSimpleUserShopItem item)
    {
        Owner.Lock();
        try { try { return DoGetHumanItemWithMakeIndex(isMyShop, humanName, shopItemType, itemMakeIndex, ref item); } catch (Exception e) { Owner.ReportException("TUserShopDB:GetMyItemWithMakeIndex", e); return false; } }
        finally { Owner.UnLock(); }
    }
    public int GetSelledAndNoGetMoneyTotal(IList<object> items) => Owner.Execute(() => DoGetSelledAndNoGetMoneyTotal(items), 0, "TUserShopDB:GetSelledAndNoGetMoneyTotal");
    public bool GetUserShopInfo(string humanName, ref TUserShop shop)
    {
        Owner.Lock();
        try { try { return DoGetUserShopInfo(humanName, ref shop); } catch (Exception e) { Owner.ReportException("TUserShopDB:GetUserShopInfo", e); return false; } }
        finally { Owner.UnLock(); }
    }
    public void IncUserShopCareValue(string humanName) => Owner.Execute(() => DoIncUserShopCareValue(humanName), "TUserShopDB:IncUserShopCareValue");
    public bool HumanNameExists(string humanName) => Owner.Execute(() => DoHumanNameExists(humanName), false, "TUserShopDB:HumanNameExists");
    public bool ShopNameExists(string shopName) => Owner.Execute(() => DoShopNameExists(shopName), false, "TUserShopDB:ShopNameExists");
    public bool ShopAdd(string shopName, string humanName) => Owner.Execute(() => DoShopAdd(shopName, humanName), false, "TUserShopDB:ShopAdd");
    public bool ShopDelete(int shopId) => Owner.Execute(() => DoShopDelete(shopId), false, "TUserShopDB:ShopDelete");
    public bool ShopRename(int shopId, string newShopName) => Owner.Execute(() => DoShopRename(shopId, newShopName), false, "TUserShopDB:ShopRename");
    public bool HumanRename(string oldName, string newName) => Owner.Execute(() => DoHumanRename(oldName, newName), false, "TUserShopDB:HumanRename");
    public bool UpdateHumanBusiness(string humanName, bool isBusiness) => Owner.Execute(() => DoUpdateHumanBusiness(humanName, isBusiness), false, "TUserShopDB:UpdateHumanBusiness");
    public bool AddItem(int shopId, ref TUserShopItem shopItem, string itemName)
    {
        Owner.Lock();
        try { try { return DoAddItem(shopId, ref shopItem, itemName); } catch (Exception e) { Owner.ReportException("TUserShopDB:AddItem", e); return false; } }
        finally { Owner.UnLock(); }
    }
    public bool UpdateItem(int shopId, int itemId, int itemType, int allowSell, int moneyType, int price) => Owner.Execute(() => DoUpdateItem(shopId, itemId, itemType, allowSell, moneyType, price), false, "TUserShopDB:UpdateItem");
    public bool BuyItem(int shopId, int itemId, string buyer) => Owner.Execute(() => DoBuyItem(shopId, itemId, buyer), false, "TUserShopDB:BuyItem");
    public bool GetMoneyItem(int shopId, int itemId) => Owner.Execute(() => DoGetMoneyItem(shopId, itemId), false, "TUserShopDB:GetMoneyItem");
    public bool DeleteItem(int shopId, int itemId) => Owner.Execute(() => DoDeleteItem(shopId, itemId), false, "TUserShopDB:DeleteItem");
    public void Run() { try { DoRun(); runTick = TickCount; } catch (Exception e) { Owner.ReportException("TUserShopDB:Run", e); } }
}

public sealed class TAuctionItemList
{
    private readonly List<M2DataCommonRecordCell<TAuctionRecord>> items = new();
    public int Count => items.Count;
    public M2DataCommonRecordCell<TAuctionRecord>? this[int index] => (uint)index < (uint)items.Count ? items[index] : null;
    public M2DataCommonRecordCell<TAuctionRecord> Add(TAuctionRecord item)
    {
        item.ActionItem = M2DataCommonRecordCopy.CopyUserItem(item.ActionItem);
        var cell = new M2DataCommonRecordCell<TAuctionRecord>(item);
        items.Add(cell);
        return cell;
    }
    public M2DataCommonRecordCell<TAuctionRecord> Insert(TAuctionRecord item)
    {
        item.ActionItem = M2DataCommonRecordCopy.CopyUserItem(item.ActionItem);
        var cell = new M2DataCommonRecordCell<TAuctionRecord>(item);
        items.Insert(0, cell);
        return cell;
    }
    public void Clear() => items.Clear();
    public void SetCapacity(int value) { if (value < 0) throw new ArgumentOutOfRangeException(nameof(value)); items.Capacity = value; }
}

public abstract class TAuctionDB
{
    private uint runTick;
    protected TAuctionDB(TM2DataDB owner) { Owner = owner ?? throw new ArgumentNullException(nameof(owner)); runTick = unchecked((uint)Environment.TickCount); }
    public TM2DataDB Owner { get; }
    public uint RunTick2 => runTick;
    protected abstract void DoInit();
    protected abstract void DoFinal();
    protected abstract int DoQueryAllItems(string itemName, TItemGroup itemGroup, string humanName, int page, int topmostAuctionId, int itemColors, int sortField, bool sortAscending, int moneyType, uint minPrices, uint maxPrices, TAuctionItemList items);
    protected abstract int DoQueryMyItems(string humanName, int page, TAuctionItemList items);
    protected abstract int DoQueryMyAttentionItems(string humanName, int page, TAuctionItemList items);
    protected abstract int DoGetAllItemsPageCount(string itemName, TItemGroup itemGroup, int itemColors, int moneyType, uint minPrices, uint maxPrices);
    protected abstract int DoGetMyItemsPageCount(string humanName);
    protected abstract int DoGetMyAttentionPageCount(string humanName);
    protected abstract int DoGetMyAuctioningItemsCount(string humanName);
    protected abstract int DoGetMySellFailItemsCount(string humanName);
    protected abstract int DoGetMyBuyOKItemsCount(string humanName);
    protected abstract int DoAddAuctionItem(string humanName, int auctionTime, int startingPrice, int sellingPrice, int currencyType, PTUserItem userItem, PTStdItem stdItem);
    protected abstract bool DoCancelAuctionItem(string humanName, int auctionId);
    protected abstract bool DoRetrieveAuctionItem(int auctionId);
    protected abstract bool DoDeleteAuctionItem(string humanName, int auctionId);
    protected abstract bool DoAddAttentionItem(string humanName, int index);
    protected abstract bool DoDeleteAttentionItem(string humanName, int index);
    protected abstract bool DoJoinItemBid(string humanName, int index, int prices, bool isSell);
    protected abstract bool DoGetAuctionInfo(int index, ref TAuctionInfo info);
    protected abstract bool DoGetAuctionRecord(int index, ref TAuctionRecord record);
    protected abstract bool DoHumanRename(string oldName, string newName);
    protected abstract void DoRun();
    public void Init() => DoInit();
    public void Final() => DoFinal();
    public int QueryAllItems(string itemName, TItemGroup itemGroup, string humanName, int page, int topmostAuctionId, int itemColors, int sortField, bool sortAscending, int moneyType, uint minPrices, uint maxPrices, TAuctionItemList items)
    {
        if (minPrices != 0 && maxPrices != 0 && minPrices > maxPrices) (minPrices, maxPrices) = (maxPrices, minPrices);
        return Owner.Execute(() => DoQueryAllItems(itemName, itemGroup, humanName, page, topmostAuctionId, itemColors, sortField, sortAscending, moneyType, minPrices, maxPrices, items), 0, "TAuctionDB:QueryAllItems");
    }
    public int QueryMyItems(string humanName, int page, TAuctionItemList items) => Owner.Execute(() => DoQueryMyItems(humanName, page, items), 0, "TAuctionDB:QueryMyItems");
    public int QueryMyAttentionItems(string humanName, int page, TAuctionItemList items) => Owner.Execute(() => DoQueryMyAttentionItems(humanName, page, items), 0, "TAuctionDB:QueryMyAttentionItems");
    public int GetAllItemsPageCount(string itemName, TItemGroup itemGroup, int itemColors, int moneyType, uint minPrices, uint maxPrices)
    {
        if (minPrices != 0 && maxPrices != 0 && minPrices > maxPrices) (minPrices, maxPrices) = (maxPrices, minPrices);
        return Owner.Execute(() => DoGetAllItemsPageCount(itemName, itemGroup, itemColors, moneyType, minPrices, maxPrices), 0, "TAuctionDB:GetAllItemsPageCount");
    }
    public int GetMyItemsPageCount(string humanName) => Owner.Execute(() => DoGetMyItemsPageCount(humanName), 0, "TAuctionDB:GetMyItemsPageCount");
    public int GetMyAttentionPageCount(string humanName) => Owner.Execute(() => DoGetMyAttentionPageCount(humanName), 0, "TAuctionDB:GetMyAttentionPageCount");
    public int GetMyAuctioningItemsCount(string humanName) => Owner.Execute(() => DoGetMyAuctioningItemsCount(humanName), 0, "TAuctionDB:GetMyAuctioningItemsCount");
    public int GetMySellFailItemsCount(string humanName) => Owner.Execute(() => DoGetMySellFailItemsCount(humanName), 0, "TAuctionDB:GetMySellFailItemsCount");
    public int GetMyBuyOKItemsCount(string humanName) => Owner.Execute(() => DoGetMyBuyOKItemsCount(humanName), 0, "TAuctionDB:GetMyBuyOKItemsCount");
    public int AddAuctionItem(string humanName, int auctionTime, int startingPrice, int sellingPrice, int currencyType, PTUserItem userItem, PTStdItem stdItem) => Owner.Execute(() => DoAddAuctionItem(humanName, auctionTime, startingPrice, sellingPrice, currencyType, userItem, stdItem), 0, "TAuctionDB:AddAuctionItem");
    public bool CancelAuctionItem(string humanName, int auctionId) => Owner.Execute(() => DoCancelAuctionItem(humanName, auctionId), false, "TAuctionDB:CancelAuctionItem");
    public bool RetrieveAuctionItem(int auctionId) => Owner.Execute(() => DoRetrieveAuctionItem(auctionId), false, "TAuctionDB:RetrieveAuctionItem");
    public bool DeleteAuctionItem(string humanName, int auctionId) => Owner.Execute(() => DoDeleteAuctionItem(humanName, auctionId), false, "TAuctionDB:DeleteAuctionItem");
    public bool AddAttentionItem(string humanName, int index) => Owner.Execute(() => DoAddAttentionItem(humanName, index), false, "TAuctionDB:AddAttentionItem");
    public bool DeleteAttentionItem(string humanName, int index) => Owner.Execute(() => DoDeleteAttentionItem(humanName, index), false, "TAuctionDB:DeleteAttentionItem");
    public bool JoinItemBid(string humanName, int index, int prices, bool isSell) => Owner.Execute(() => DoJoinItemBid(humanName, index, prices, isSell), false, "TAuctionDB:JoinItemBid");
    public bool GetAuctionInfo(int index, ref TAuctionInfo info)
    {
        Owner.Lock();
        try { try { return DoGetAuctionInfo(index, ref info); } catch (Exception e) { Owner.ReportException("TAuctionDB:GetAuctionInfo", e); return false; } }
        finally { Owner.UnLock(); }
    }
    public bool GetAuctionRecord(int index, ref TAuctionRecord record)
    {
        Owner.Lock();
        try { try { return DoGetAuctionRecord(index, ref record); } catch (Exception e) { Owner.ReportException("TAuctionDB:GetAuctionRecord", e); return false; } }
        finally { Owner.UnLock(); }
    }
    public bool HumanRename(string oldName, string newName) => Owner.Execute(() => DoHumanRename(oldName, newName), false, "TAuctionDB:HumanRename");
    public void Run() { try { DoRun(); runTick = unchecked((uint)Environment.TickCount); } catch (Exception e) { Owner.ReportException("TAuctionDB:Run", e); } }
}

public abstract class TM2DataDB : IDisposable
{
    private readonly object criticalSection = new();
    private bool isInitOK;
    protected TM2DataDB()
    {
        // Delphi creates the concrete adapters through virtual class references in its constructor.
        AuctionDB = CreateAuctionDB();
        UserShopDB = CreateUserShopDB();
        StorageDB = CreateStorageDB();
    }
    public bool IsInitOK => isInitOK;
    public TAuctionDB AuctionDB { get; }
    public TUserShopDB UserShopDB { get; }
    public TStorageDB StorageDB { get; }
    public abstract object? DataBase { get; }
    protected abstract TAuctionDB CreateAuctionDB();
    protected abstract TUserShopDB CreateUserShopDB();
    protected abstract TStorageDB CreateStorageDB();
    protected abstract void DoInit();
    protected abstract void DoFinal();
    protected abstract void DoLoadItemsFromDB(int parentId, int itemType, bool isSort, IList<object> list);
    protected abstract void DoLoadItemFromDB(PTUserItem userItem, int parentId, int itemType, int itemIndex);
    protected abstract void DoSaveItemToDB(PTUserItem userItem, int parentId, int itemType, int itemIndex);
    public void Lock() => System.Threading.Monitor.Enter(criticalSection);
    public void UnLock() => System.Threading.Monitor.Exit(criticalSection);
    internal T Execute<T>(Func<T> action, T fallback, string context)
    {
        Lock();
        try { try { return action(); } catch (Exception e) { ReportException(context, e); return fallback; } }
        finally { UnLock(); }
    }
    internal void Execute(Action action, string context)
    {
        Lock();
        try { try { action(); } catch (Exception e) { ReportException(context, e); } }
        finally { UnLock(); }
    }
    internal void ReportException(string context, Exception exception) => M2Diagnostics.Output($"[Exception] {context};{exception.Message}");
    public void LoadItemsFromDB(int parentId, int itemType, bool isSort, IList<object> list) { try { DoLoadItemsFromDB(parentId, itemType, isSort, list); } catch (Exception e) { ReportException("TM2DataDB:LoadItemsFromDB", e); } }
    public void LoadItemFromDB(PTUserItem userItem, int parentId, int itemType, int itemIndex) { try { DoLoadItemFromDB(userItem, parentId, itemType, itemIndex); } catch (Exception e) { ReportException("TM2DataDB:LoadItemFromDB", e); } }
    public void SaveItemToDB(PTUserItem userItem, int parentId, int itemType, int itemIndex) { try { DoSaveItemToDB(userItem, parentId, itemType, itemIndex); } catch (Exception e) { ReportException("TM2DataDB:SaveItemToDB", e); } }
    public void Init() { DoInit(); isInitOK = true; AuctionDB.Init(); UserShopDB.Init(); StorageDB.Init(); }
    public void Final() { DoFinal(); AuctionDB.Final(); UserShopDB.Final(); StorageDB.Final(); }
    public virtual void Run() { }
    public void Dispose() { (AuctionDB as IDisposable)?.Dispose(); (UserShopDB as IDisposable)?.Dispose(); (StorageDB as IDisposable)?.Dispose(); }
}

/// <summary>Diagnostic bridge for M2Share.MainOutMessage, supplied by the host during integration.</summary>
public static class M2Diagnostics
{
    public static Action<string> Output { get; set; } = _ => { };
}
