using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Source-backed port of TAnimalObject.FindPickUpItem from ObjBase.pas.
/// The visible-item index is an ordered snapshot of Delphi m_VisibleItems;
/// eligibility and inventory ownership remain explicit host callbacks.
/// </summary>
public partial class TPlayObject
{
    /// <summary>
    /// Selects the nearest eligible floor item for automatic pickup.  Candidate
    /// order and strict Manhattan-distance comparison intentionally preserve the
    /// Delphi loop: equal-distance later entries do not replace the first one.
    /// </summary>
    public ItemObject? FindPickUpItem(bool isPickPlayerDropItem, bool isPickPlayerScatterItem,
        uint pickScatterToPickTime)
    {
        IObjDummyPickupRuntime runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before searching pickup items.");
        ItemObject? selected = null;
        int nearestDistance = 9999;
        int errorStage = 1;
        try
        {
            if (!runtime.IsPickupMapAvailable(this)) return null;

            errorStage = 2;
            foreach (VisibleGroundItem visible in VisibleGroundItems.Snapshot())
            {
                errorStage = 5;
                // Delphi casts VisibleMapItem.BaseObject, not the TKeyItemList
                // key, to TItemObject. A nil BaseObject is skipped; a non-item
                // object reaches the same caught invalid-cast boundary.
                if (visible.BaseObject is null) continue;
                ItemObject item = (ItemObject)visible.BaseObject;
                errorStage = 6;
                if (item.IsGhost) continue;

                // The Delphi expression is an unchecked DWORD subtraction.
                if (unchecked(Runtime.TickCount - item.CanPickUpTick) < pickScatterToPickTime)
                    continue;

                if (item.DroppedBy is not null)
                {
                    TBaseObject dropper = (TBaseObject)item.DroppedBy;
                    if (dropper.m_btRaceServer == RacePlayer || dropper.m_btRaceServer == RaceHero)
                    {
                        if (!item.IsDeathDrop && !isPickPlayerDropItem) continue;
                        if (item.IsDeathDrop && !isPickPlayerScatterItem) continue;
                    }
                }

                errorStage = 7;
                if (!CheckCanPickItem(item)) continue;
                errorStage = 8;
                if (Math.Abs(visible.X - m_nCurrX) > 6 || Math.Abs(visible.Y - m_nCurrY) > 6)
                    continue;
                errorStage = 9;
                if (ReferenceEquals(item, m_SelItemObject)) continue;

                errorStage = 10;
                int distance = Math.Abs(visible.X - m_nCurrX) + Math.Abs(visible.Y - m_nCurrY);
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    selected = item;
                }
            }
        }
        catch (Exception exception)
        {
            // Delphi catches and reports the stage number, returning nil.
            runtime.ReportPickupException(this, nameof(FindPickUpItem), exception, errorStage);
            return null;
        }

        errorStage = 11;
        return selected;
    }
}

