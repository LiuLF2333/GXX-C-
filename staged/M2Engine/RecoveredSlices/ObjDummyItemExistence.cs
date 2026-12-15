using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed counterpart of one TVisibleMapItem record.  The host-owned base
/// object is kept separate from the key object because Delphi resolves the key
/// and then checks the record's BaseObject pointer for identity.
/// </summary>
public sealed record VisibleGroundItem(ItemObject Item, object? BaseObject, int X, int Y);

/// <summary>
/// Per-owner index for items currently in a play object's visible map list.
/// Delphi uses TKeyItemList keyed by NativeInt(ItemObject); managed code uses
/// reference identity and preserves registration order for deterministic
/// enumeration. Duplicate item keys are ignored, matching TKeyItemList's
/// default Duplicates=false behavior.
/// </summary>
public sealed class VisibleGroundItemIndex
{
    private readonly object _sync = new();
    private readonly Dictionary<ItemObject, VisibleGroundItem> _byIdentity =
        new(ReferenceEqualityComparer.Instance);
    private readonly List<VisibleGroundItem> _ordered = new();

    /// <summary>Registers the item itself as the visible base object.</summary>
    public bool Add(ItemObject item) => Add(item, item, item.MapX, item.MapY);

    /// <summary>Registers a source record, preserving its key/base-object split.</summary>
    public bool Add(ItemObject item, object? baseObject, int x, int y)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_sync)
        {
            if (_byIdentity.ContainsKey(item)) return false;
            var entry = new VisibleGroundItem(item, baseObject, x, y);
            _byIdentity.Add(item, entry);
            _ordered.Add(entry);
            return true;
        }
    }

    /// <summary>Removes the exact item identity from the visible map list.</summary>
    public bool Remove(ItemObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        lock (_sync)
        {
            if (!_byIdentity.Remove(item, out VisibleGroundItem? entry)) return false;
            _ordered.Remove(entry);
            return true;
        }
    }

    /// <summary>Looks up an entry by managed object identity, not value equality.</summary>
    public bool TryGetByIdentity(ItemObject item, out VisibleGroundItem entry)
    {
        if (item is not null)
        {
            lock (_sync)
            {
                if (_byIdentity.TryGetValue(item, out VisibleGroundItem? found))
                {
                    entry = found;
                    return true;
                }
            }
        }

        entry = null!;
        return false;
    }

    /// <summary>Returns a stable snapshot for map-item search policies.</summary>
    public IReadOnlyList<VisibleGroundItem> Snapshot()
    {
        lock (_sync) return _ordered.ToArray();
    }
}

/// <summary>Pure identity/ghost projection for Delphi TAnimalObject.CheckItemExists.</summary>
public static class VisibleGroundItemExistencePolicy
{
    public static ItemObject? Check(VisibleGroundItemIndex visibleItems, ItemObject? item)
    {
        ArgumentNullException.ThrowIfNull(visibleItems);
        if (item is null || item.IsGhost) return null;
        return visibleItems.TryGetByIdentity(item, out VisibleGroundItem entry) &&
               ReferenceEquals(entry.BaseObject, item)
            ? entry.Item
            : null;
    }
}

/// <summary>ObjDummy's source-backed check against its current visible-item list.</summary>
public partial class TPlayObject
{
    /// <summary>
    /// The map/session host must add and remove entries as items enter and leave
    /// this actor's visible-item set. The list is per actor, like Delphi's
    /// <c>m_VisibleItems</c>, and can be replaced by the owning runtime adapter.
    /// </summary>
    public VisibleGroundItemIndex VisibleGroundItems { get; set; } = new();

    /// <summary>
    /// Matches TAnimalObject.CheckItemExists: reject nil/ghost objects, resolve
    /// by the visible-list identity key, and require BaseObject to be that exact
    /// item instance.
    /// </summary>
    public ItemObject? CheckItemExists(ItemObject? item)
        => VisibleGroundItemExistencePolicy.Check(VisibleGroundItems, item);
}
