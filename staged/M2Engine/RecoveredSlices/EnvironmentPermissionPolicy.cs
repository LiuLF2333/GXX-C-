namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Only the map permission fields needed by Envir.AllowStdItems,
/// AllowDropToBagItem, and AllowMagics. This is deliberately detached from the
/// engine's packed map flags and global item/magic tables.
/// </summary>
public sealed record EnvironmentPermissionRules(
    bool RestrictStdItems,
    string? RestrictedStdItemsText,
    string? DropToBagItemsText,
    bool RestrictMagics,
    string? RestrictedMagicsText);

/// <summary>
/// Host access to map-owned item and magic tables. Names resolve using the same
/// lookup semantics as TUserEngine.GetStdItemIdx and FindMagicEx; return false
/// (or a negative index for items) for a missing table entry.
/// </summary>
public interface IEnvironmentPermissionData
{
    bool TryResolveStandardItemIndex(string name, out int itemIndex);
    bool TryResolveMagicId(string name, out ushort magicId);
}

/// <summary>
/// Port of the three Envir permission checks plus the map-name-list materializer
/// they consume. Restricted items/magics use sorted deny lists; bag-drop items
/// use a separate sorted allow list. The item/magic table itself remains owned
/// by the host through <see cref="IEnvironmentPermissionData"/>.
/// </summary>
public sealed class EnvironmentPermissionPolicy
{
    private static readonly char[] RuleSeparators = ['|', '\\', '/', ','];
    private readonly int[] _blockedStandardItemIds;
    private readonly int[] _dropToBagItemIds;
    private readonly int[] _blockedMagicIds;

    private EnvironmentPermissionPolicy(bool restrictStdItems, bool restrictMagics,
        int[] blockedStandardItemIds, int[] dropToBagItemIds, int[] blockedMagicIds)
    {
        RestrictStdItems = restrictStdItems;
        RestrictMagics = restrictMagics;
        _blockedStandardItemIds = blockedStandardItemIds;
        _dropToBagItemIds = dropToBagItemIds;
        _blockedMagicIds = blockedMagicIds;
    }

    public bool RestrictStdItems { get; }
    public bool RestrictMagics { get; }

    /// <summary>Sorted resolved IDs, retaining duplicates as the Delphi lists do.</summary>
    public IReadOnlyList<int> BlockedStandardItemIds => _blockedStandardItemIds;
    public IReadOnlyList<int> DropToBagItemIds => _dropToBagItemIds;
    public IReadOnlyList<int> BlockedMagicIds => _blockedMagicIds;

    public static EnvironmentPermissionPolicy FromMapRules(
        EnvironmentPermissionRules rules,
        IEnvironmentPermissionData data)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(data);

        int[] blockedItems = rules.RestrictStdItems
            ? ResolveItemNames(rules.RestrictedStdItemsText, data)
            : [];
        int[] bagItems = ResolveItemNames(rules.DropToBagItemsText, data);
        int[] blockedMagics = rules.RestrictMagics
            ? ResolveMagicNames(rules.RestrictedMagicsText, data)
            : [];

        Array.Sort(blockedItems);
        Array.Sort(bagItems);
        Array.Sort(blockedMagics);
        return new EnvironmentPermissionPolicy(rules.RestrictStdItems, rules.RestrictMagics,
            blockedItems, bagItems, blockedMagics);
    }

    /// <summary>
    /// Returns false only when restriction mode is enabled and the item index is
    /// in the map's deny list. The original method defaults to true for a nil list.
    /// </summary>
    public bool AllowStdItems(int itemIndex) =>
        !RestrictStdItems || !Contains(_blockedStandardItemIds, itemIndex);

    /// <summary>
    /// Returns true only for an item explicitly resolved from the map's bag-drop
    /// allow list. Unlike deny-list checks, an absent list denies all items.
    /// </summary>
    public bool AllowDropToBagItem(int itemIndex) =>
        Contains(_dropToBagItemIds, itemIndex);

    /// <summary>Magic restriction follows the same default-allow rule as items.</summary>
    public bool AllowMagics(int magicIndex) =>
        !RestrictMagics || !Contains(_blockedMagicIds, magicIndex);

    private static int[] ResolveItemNames(string? text, IEnvironmentPermissionData data)
    {
        var result = new List<int>();
        foreach (string name in SplitNames(text))
        {
            if (data.TryResolveStandardItemIndex(name, out int index) && index >= 0)
                result.Add(index);
        }
        return result.ToArray();
    }

    private static int[] ResolveMagicNames(string? text, IEnvironmentPermissionData data)
    {
        var result = new List<int>();
        foreach (string name in SplitNames(text))
        {
            if (data.TryResolveMagicId(name, out ushort id)) result.Add(id);
        }
        return result.ToArray();
    }

    private static IEnumerable<string> SplitNames(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) yield break;

        // Envir first Trim()s the whole string, ExtractStrings ignores empty
        // tokens between separators, and then each emitted token is Trim()ed.
        foreach (string token in text.Trim().Split(RuleSeparators, StringSplitOptions.RemoveEmptyEntries))
        {
            string name = token.Trim();
            if (name.Length != 0) yield return name;
        }
    }

    private static bool Contains(int[] sorted, int value)
    {
        int low = 0;
        int high = sorted.Length - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            // Delphi calculates List[I] - requested index and compares its sign.
            // CompareTo avoids overflow for adversarial Int32 inputs.
            int comparison = sorted[middle].CompareTo(value);
            if (comparison < 0) low = middle + 1;
            else if (comparison > 0) high = middle - 1;
            else return true;
        }
        return false;
    }
}
