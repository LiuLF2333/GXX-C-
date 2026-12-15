namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Persistence hook used by TMerchant.AddItemPrice. The record is appended to the
/// caller-owned list before this callback, matching the Delphi side-effect order.
/// </summary>
public interface IMerchantAuxPolicyHost : IMerchantStandardItemLookup
{
    void SaveGoodPriceRecord(string merchantScriptMapKey);
}

/// <summary>
/// Additional compact policies from M2Engine/ObjNpc.pas not covered by the
/// merchant eligibility, override-price, refill-list, or member-rate slices.
/// </summary>
public static class MerchantAuxPolicy
{
    /// <summary>
    /// TMerchant.CheckItemPrice: any existing non-null entry for the index short-circuits,
    /// regardless of whether its price is negative. Otherwise the standard item is queried;
    /// if found, a 110% Delphi-rounded entry is appended and the merchant price record is saved.
    /// </summary>
    public static void CheckItemPrice(
        int itemIndex,
        IList<MerchantItemPrice?> itemPrices,
        string? merchantScript,
        string? merchantMapName,
        IMerchantAuxPolicyHost host)
    {
        ArgumentNullException.ThrowIfNull(itemPrices);
        ArgumentNullException.ThrowIfNull(host);

        for (int i = 0; i < itemPrices.Count; i++)
        {
            MerchantItemPrice? itemPrice = itemPrices[i];
            if (itemPrice is not null && itemPrice.ItemIndex == itemIndex)
                return;
        }

        MerchantStandardItem? standardItem = host.FindStandardItem(itemIndex);
        if (standardItem is null)
            return;

        int adjustedPrice = RoundLikeDelphi(standardItem.Value.Price * 1.1d);
        AddItemPrice(itemIndex, adjustedPrice, itemPrices, merchantScript, merchantMapName, host);
    }

    /// <summary>
    /// TMerchant.AddItemPrice: append every requested entry (without a duplicate check),
    /// narrow the item index to the Delphi Word field, then persist the complete record.
    /// </summary>
    public static void AddItemPrice(
        int itemIndex,
        int price,
        IList<MerchantItemPrice?> itemPrices,
        string? merchantScript,
        string? merchantMapName,
        IMerchantAuxPolicyHost host)
    {
        ArgumentNullException.ThrowIfNull(itemPrices);
        ArgumentNullException.ThrowIfNull(host);

        itemPrices.Add(new MerchantItemPrice(unchecked((ushort)itemIndex), price));
        host.SaveGoodPriceRecord(string.Concat(merchantScript, "-", merchantMapName));
    }

    /// <summary>TMerchant.GetSellItemPrice: return Delphi Round(nPrice / 2.0).</summary>
    public static int GetSellItemPrice(int price) => RoundLikeDelphi(price / 2.0d);

    private static int RoundLikeDelphi(double value)
    {
        double rounded = Math.Round(value, MidpointRounding.ToEven);
        // Delphi Round returns Int64; assignment to Integer narrows with the
        // default range-checking mode used by this legacy project.
        return unchecked((int)(long)rounded);
    }
}
