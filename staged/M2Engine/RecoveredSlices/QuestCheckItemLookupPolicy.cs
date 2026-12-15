// Distinct live-inventory lookup contract from TBaseObject.QuestCheckItem in ObjBase.pas.
// QuestItemMatchPolicy covers the pure per-item rules used by QuestCheckItemEx; this slice
// additionally traverses a host-supplied inventory and selects the item pointer returned.

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Host view over a real TBaseObject.m_ItemList. Enumeration must preserve the list's
/// current index order and may yield null slots. Standard-item resolution mirrors
/// UserEngine.GetStdItem(wIndex); unresolved standard items are skipped. No inventory
/// storage or item state is fabricated by this policy.
/// </summary>
public interface IQuestCheckItemInventory<TItem> where TItem : class
{
    IEnumerable<TItem?> EnumerateItemsInInventoryOrder();
    bool TryGetStandardItemName(TItem userItem, out string standardItemName);
    ushort GetDurability(TItem userItem);
}

/// <summary>
/// Outputs of TBaseObject.QuestCheckItem. Item is the actual inventory item selected by
/// the source algorithm; a no-match result returns null and all numeric outputs as zero.
/// </summary>
public readonly record struct QuestCheckItemLookupResult<TItem>(
    TItem? Item,
    int Count,
    int DurabilityParameter,
    int MaximumDurability) where TItem : class;

/// <summary>Inventory lookup and output-selection policy from ObjBase.pas.</summary>
public static class QuestCheckItemLookupPolicy
{
    /// <summary>
    /// Searches inventory entries in source order, exact-matching the standard item name
    /// case-insensitively. Each matching item contributes one to Count and its Dura to
    /// DurabilityParameter. MaximumDurability is the greatest Dura; Item is the first
    /// matching item with that greatest Dura (ties do not replace the earlier item).
    /// Unlike QuestCheckItemEx, stackability does not affect Count here.
    /// </summary>
    public static QuestCheckItemLookupResult<TItem> Find<TItem>(
        IQuestCheckItemInventory<TItem> inventory,
        string requestedName) where TItem : class
    {
        ArgumentNullException.ThrowIfNull(inventory);
        ArgumentNullException.ThrowIfNull(requestedName);

        TItem? selectedItem = null;
        var count = 0;
        var durabilityParameter = 0;
        var maximumDurability = 0;

        foreach (var userItem in inventory.EnumerateItemsInInventoryOrder())
        {
            if (userItem is null || !inventory.TryGetStandardItemName(userItem, out var standardItemName))
                continue;

            if (!string.Equals(standardItemName, requestedName, StringComparison.CurrentCultureIgnoreCase))
                continue;

            var durability = inventory.GetDurability(userItem);
            if (durability > maximumDurability)
            {
                maximumDurability = durability;
                selectedItem = userItem;
            }

            durabilityParameter = unchecked(durabilityParameter + durability);
            if (selectedItem is null)
                selectedItem = userItem;
            count = unchecked(count + 1);
        }

        return new QuestCheckItemLookupResult<TItem>(selectedItem, count, durabilityParameter, maximumDurability);
    }
}
