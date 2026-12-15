using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// The pickup-selection state declared on Delphi TAnimalObject.
///
/// Delphi stores m_SelItemObject as an object reference and
/// m_PickUpItemFailList as a non-owning TList of object references. This
/// projection deliberately keeps pointer identity, insertion order, and
/// duplicate entries. It does not own or dispose the floor item objects.
/// </summary>
public sealed class AnimalPickupState
{
    private readonly List<ItemObject> _failedItems = new();

    /// <summary>Delphi m_SelItemObject; null means no current pickup target.</summary>
    public ItemObject? SelectedItem { get; set; }

    /// <summary>
    /// Read-only view of the Delphi TList contents. Entries are references to
    /// world-owned ItemObject instances and remain ordered as inserted.
    /// </summary>
    public IReadOnlyList<ItemObject> FailedItems => _failedItems;

    /// <summary>Matches TList.Add: append the reference, including duplicates.</summary>
    public void AddFailedItem(ItemObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _failedItems.Add(item);
    }

    /// <summary>
    /// Matches ObjBase.CheckCanPickItem's pointer comparison over TList.Items.
    /// </summary>
    public bool ContainsFailedItem(ItemObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        foreach (ItemObject failed in _failedItems)
        {
            if (ReferenceEquals(failed, item)) return true;
        }
        return false;
    }

    /// <summary>Matches Delphi TList.Clear without disposing referenced items.</summary>
    public void ClearFailedItems() => _failedItems.Clear();
}
