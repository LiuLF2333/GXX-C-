namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models Delphi's ordinal, locale-independent ASCII case folding used by
/// CompareText and SameText in TSndaShopList.Get, GetEx, Add, and UpdateStdItem.
/// </summary>
public static class Wave9_059_SndaShopNameSearchPolicy
{
    public static bool SameText(string? left, string? right)
    {
        left ??= string.Empty;
        right ??= string.Empty;
        if (left.Length != right.Length)
            return false;

        for (int index = 0; index < left.Length; index++)
        {
            if (FoldAsciiLower(left[index]) != FoldAsciiLower(right[index]))
                return false;
        }

        return true;
    }

    public static SndaShopItem? Find(
        IReadOnlyList<IReadOnlyList<SndaShopItem>> buckets,
        string? itemName)
    {
        ArgumentNullException.ThrowIfNull(buckets);

        for (int bucket = 0; bucket < buckets.Count; bucket++)
        {
            IReadOnlyList<SndaShopItem> items = buckets[bucket];
            for (int index = 0; index < items.Count; index++)
            {
                SndaShopItem item = items[index];
                if (SameText(item.StdItem.Name, itemName))
                    return item;
            }
        }

        return null;
    }

    public static SndaShopItem? FindByMoneyType(
        IReadOnlyList<IReadOnlyList<SndaShopItem>> buckets,
        string? itemName,
        int moneyType)
    {
        ArgumentNullException.ThrowIfNull(buckets);

        for (int bucket = 0; bucket < buckets.Count; bucket++)
        {
            IReadOnlyList<SndaShopItem> items = buckets[bucket];
            for (int index = 0; index < items.Count; index++)
            {
                SndaShopItem item = items[index];
                if (item.GameMoney == moneyType && SameText(item.StdItem.Name, itemName))
                    return item;
            }
        }

        return null;
    }

    public static bool HasDuplicateName(
        IReadOnlyList<IReadOnlyList<SndaShopItem>> buckets,
        string? itemName)
    {
        ArgumentNullException.ThrowIfNull(buckets);

        for (int bucket = 0; bucket < buckets.Count; bucket++)
        {
            IReadOnlyList<SndaShopItem> items = buckets[bucket];
            for (int index = 0; index < items.Count; index++)
                if (SameText(items[index].StdItem.Name, itemName))
                    return true;
        }

        return false;
    }

    private static char FoldAsciiLower(char value) =>
        value is >= 'a' and <= 'z' ? (char)(value ^ 0x20) : value;
}
