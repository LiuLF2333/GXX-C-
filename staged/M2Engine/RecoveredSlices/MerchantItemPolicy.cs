// Pure merchant item policy slice recovered from M2Engine/ObjNpc.pas:
// TMerchant.CheckItemType and TMerchant.GetItemPrice.

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>A merchant override entry from m_ItemPriceList; null slots are valid.</summary>
public sealed record MerchantItemPrice(int ItemIndex, int Price);

/// <summary>The standard database facts consulted for fallback pricing.</summary>
public readonly record struct MerchantStandardItem(int StandardMode, int Price);

/// <summary>Host lookup equivalent to UserEngine.GetStdItem(nIndex).</summary>
public interface IMerchantStandardItemLookup
{
    MerchantStandardItem? FindStandardItem(int itemIndex);
}

public enum MerchantPriceSource
{
    Unavailable = 0,
    MerchantOverride = 1,
    StandardItem = 2
}

public readonly record struct MerchantPriceDecision(int Price, MerchantPriceSource Source)
{
    /// <summary>ObjNpc returns -1 when it has no usable price.</summary>
    public bool IsAvailable => Price >= 0;
}

/// <summary>
/// Preserves ObjNpc's eligibility and price precedence rules. Explicit prices
/// are checked in list order; only a nonnegative first matching override wins.
/// A negative result falls through to the standard item lookup, whose price is
/// accepted only when its StdMode appears in the merchant's exact mode list.
/// </summary>
public static class MerchantItemPolicy
{
    public static bool CheckItemType(IReadOnlyList<int>? merchantModes, int standardMode)
    {
        if (merchantModes is null) return false;
        for (int i = 0; i < merchantModes.Count; i++)
            if (merchantModes[i] == standardMode) return true;
        return false;
    }

    public static MerchantPriceDecision ResolvePrice(
        int itemIndex,
        IReadOnlyList<MerchantItemPrice?>? merchantPrices,
        IReadOnlyList<int>? merchantModes,
        IMerchantStandardItemLookup standardItemLookup)
    {
        ArgumentNullException.ThrowIfNull(standardItemLookup);

        if (merchantPrices is not null)
        {
            for (int i = 0; i < merchantPrices.Count; i++)
            {
                MerchantItemPrice? price = merchantPrices[i];
                if (price is null || price.ItemIndex != itemIndex) continue;

                // ObjNpc breaks on the first matching entry, then uses the
                // standard-item fallback if that result is still negative.
                if (price.Price >= 0)
                    return new MerchantPriceDecision(price.Price, MerchantPriceSource.MerchantOverride);
                break;
            }
        }

        MerchantStandardItem? standardItem = standardItemLookup.FindStandardItem(itemIndex);
        if (standardItem is null || !CheckItemType(merchantModes, standardItem.Value.StandardMode))
            return new MerchantPriceDecision(-1, MerchantPriceSource.Unavailable);

        // StandardItem.Price is returned verbatim, including a negative price,
        // exactly as TMerchant.GetItemPrice does after its eligibility check.
        return new MerchantPriceDecision(standardItem.Value.Price, MerchantPriceSource.StandardItem);
    }
}
