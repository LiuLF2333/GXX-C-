namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Host-provided snapshot of one already-resolved inventory item. The adapter remains
/// responsible for traversing live inventory, resolving wIndex to standard item data,
/// querying stackability, and excluding items being sold in the hero shop.
/// </summary>
public readonly record struct QuestItemSnapshot(
    int ItemIndex,
    string StandardName,
    string ChangedName,
    byte ChangedNameMarker,
    ushort Durability,
    bool IsOverlappable);

/// <summary>The per-item quantity contribution returned by the source predicate.</summary>
public readonly record struct QuestItemContribution(int Count, int DurabilityParameter, ushort Durability);

/// <summary>Totals accumulated by the host while it traverses live item collections.</summary>
public readonly record struct QuestItemTotals(int Count, int DurabilityParameter, int MaximumDurability)
{
    public QuestItemTotals Add(QuestItemContribution contribution) => new(
        unchecked(Count + contribution.Count),
        unchecked(DurabilityParameter + contribution.DurabilityParameter),
        Math.Max(MaximumDurability, contribution.Durability));
}

/// <summary>
/// Implements only the pure matching and per-item quantity rules from
/// TBaseObject.QuestCheckItemEx. Inventory traversal, item mutation, map state, and
/// selecting/returning the live item pointer stay with the server host adapter.
/// </summary>
public static class QuestItemMatchPolicy
{
    /// <summary>
    /// Resolve the name used by CheckChangedName. Delphi uses a user-defined name only
    /// when the item has a positive index, marker btValue[13] is exactly 1, and the name
    /// is non-empty; otherwise it compares the standard item name.
    /// </summary>
    public static string ResolveMatchName(QuestItemSnapshot item, bool checkChangedName)
    {
        if (checkChangedName && item.ItemIndex > 0 && item.ChangedNameMarker == 1 && item.ChangedName.Length > 0)
            return item.ChangedName;
        return item.StandardName;
    }

    /// <summary>
    /// Delphi FullNameCheck uses SameText (current-culture case-insensitive equality).
    /// The partial-name branch uses Pos, which is case-sensitive and does not trim either
    /// string. In particular, an empty search string follows Delphi Pos's empty-substring
    /// behavior and matches at offset one.
    /// </summary>
    public static bool MatchesName(QuestItemSnapshot item, string requestedName, bool fullNameCheck, bool checkChangedName)
    {
        ArgumentNullException.ThrowIfNull(requestedName);
        string candidateName = ResolveMatchName(item, checkChangedName);
        if (fullNameCheck)
            return string.Equals(candidateName, requestedName, StringComparison.CurrentCultureIgnoreCase);

        return candidateName.IndexOf(requestedName, StringComparison.Ordinal) >= 0;
    }

    /// <summary>
    /// Stackable items count as Dura+1 units; ordinary items count as one. The source
    /// always adds Dura to nParam and separately chooses the greatest Dura for nDura.
    /// </summary>
    public static QuestItemContribution GetContribution(QuestItemSnapshot item) => new(
        item.IsOverlappable ? item.Durability + 1 : 1,
        item.Durability,
        item.Durability);

    public static bool TryMatch(
        QuestItemSnapshot item,
        string requestedName,
        bool fullNameCheck,
        bool checkChangedName,
        out QuestItemContribution contribution)
    {
        if (MatchesName(item, requestedName, fullNameCheck, checkChangedName))
        {
            contribution = GetContribution(item);
            return true;
        }

        contribution = default;
        return false;
    }
}
