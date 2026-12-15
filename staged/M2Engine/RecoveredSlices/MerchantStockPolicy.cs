namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>An entry in TMerchant.m_ItemPriceList (the list itself may contain nil slots).</summary>
public sealed record MerchantStockPriceEntry(int ItemIndex, int Price);

/// <summary>Access to UserEngine.GetStdItem and FrmDB.SaveGoodPriceRecord used by CheckItemPrice/AddItemPrice.</summary>
public interface IMerchantStockPriceHost
{
    int? GetStandardItemPrice(int itemIndex);

    /// <summary>Persists the merchant's complete price list after the new entry was appended.</summary>
    void SaveGoodPriceRecord();
}

public enum MerchantStockPriceResult
{
    ExistingOverride = 0,
    AddedMarkupPrice = 1,
    StandardItemMissing = 2
}

/// <summary>
/// Compatibility entry point for the stock-oriented caller of CheckItemPrice.
/// The single source-backed CheckItemPrice implementation lives in
/// <see cref="MerchantAuxPolicy.CheckItemPrice"/>. This adapter preserves this
/// slice's public entry/host/result shapes without duplicating its algorithm.
/// </summary>
public static class MerchantStockPolicy
{
    public static MerchantStockPriceResult EnsureItemPrice(
        int itemIndex,
        IList<MerchantStockPriceEntry?> itemPrices,
        IMerchantStockPriceHost host)
    {
        ArgumentNullException.ThrowIfNull(itemPrices);
        ArgumentNullException.ThrowIfNull(host);

        var hostAdapter = new StockHostAdapter(host);
        var listAdapter = new StockPriceListAdapter(itemPrices);
        MerchantAuxPolicy.CheckItemPrice(itemIndex, listAdapter, string.Empty, string.Empty, hostAdapter);

        if (hostAdapter.PriceWasSaved)
            return MerchantStockPriceResult.AddedMarkupPrice;
        return hostAdapter.StandardItemWasQueried
            ? MerchantStockPriceResult.StandardItemMissing
            : MerchantStockPriceResult.ExistingOverride;
    }

    private sealed class StockHostAdapter(IMerchantStockPriceHost host) : IMerchantAuxPolicyHost
    {
        public bool StandardItemWasQueried { get; private set; }
        public bool PriceWasSaved { get; private set; }

        public MerchantStandardItem? FindStandardItem(int itemIndex)
        {
            StandardItemWasQueried = true;
            int? price = host.GetStandardItemPrice(itemIndex);
            return price.HasValue ? new MerchantStandardItem(0, price.Value) : null;
        }

        public void SaveGoodPriceRecord(string merchantScriptMapKey)
        {
            // This entry point's host already owns the merchant identity/key.
            // The common implementation still performs the save after Add.
            host.SaveGoodPriceRecord();
            PriceWasSaved = true;
        }
    }

    /// <summary>Live view so an append is observable before the persistence callback.</summary>
    private sealed class StockPriceListAdapter(IList<MerchantStockPriceEntry?> entries) : IList<MerchantItemPrice?>
    {
        public MerchantItemPrice? this[int index]
        {
            get => ToShared(entries[index]);
            set => entries[index] = ToStock(value);
        }

        public int Count => entries.Count;
        public bool IsReadOnly => entries.IsReadOnly;
        public void Add(MerchantItemPrice? item) => entries.Add(ToStock(item));
        public void Clear() => entries.Clear();
        public bool Contains(MerchantItemPrice? item) => IndexOf(item) >= 0;
        public void CopyTo(MerchantItemPrice?[] array, int arrayIndex)
        {
            for (int i = 0; i < entries.Count; i++) array[arrayIndex + i] = ToShared(entries[i]);
        }
        public IEnumerator<MerchantItemPrice?> GetEnumerator()
        {
            foreach (MerchantStockPriceEntry? entry in entries) yield return ToShared(entry);
        }
        public int IndexOf(MerchantItemPrice? item)
        {
            for (int i = 0; i < entries.Count; i++)
                if (Equals(ToShared(entries[i]), item)) return i;
            return -1;
        }
        public void Insert(int index, MerchantItemPrice? item) => entries.Insert(index, ToStock(item));
        public bool Remove(MerchantItemPrice? item)
        {
            int index = IndexOf(item);
            if (index < 0) return false;
            entries.RemoveAt(index);
            return true;
        }
        public void RemoveAt(int index) => entries.RemoveAt(index);
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();

        private static MerchantItemPrice? ToShared(MerchantStockPriceEntry? entry) =>
            entry is null ? null : new MerchantItemPrice(entry.ItemIndex, entry.Price);
        private static MerchantStockPriceEntry? ToStock(MerchantItemPrice? entry) =>
            entry is null ? null : new MerchantStockPriceEntry(entry.ItemIndex, entry.Price);
    }
}
