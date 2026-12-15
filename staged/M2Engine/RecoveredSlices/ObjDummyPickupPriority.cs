using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Source-backed projection of TAnimalObject.FindPriorityPickUpItem.
/// Candidate order, tick-wrap arithmetic, drop toggles, range gates, and
/// strict Manhattan-distance ties match ObjBase.pas. Client pick lists and
/// map/global configuration are explicit runtime policies.
/// </summary>
public partial class TPlayObject
{
    public ItemObject? FindPriorityPickUpItem(bool isPickPlayerDropItem, bool isPickPlayerScatterItem,
        uint pickScatterToPickTime)
    {
        var runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before searching priority pickup items.");
        ItemObject? selected = null;
        int nearestDistance = 9999;
        int errorStage = 1;
        try
        {
            // ObjBase.pas first checks that m_PEnvir is available and then
            // executes the complete scan inside its exception boundary.  Keep
            // the host environment probe in that same boundary so adapter
            // failures are reported and converted to a nil result instead of
            // escaping FindPriorityPickUpItem unexpectedly.
            if (!runtime.IsPickupMapAvailable(this)) return null;

            foreach (VisibleGroundItem visible in VisibleGroundItems.Snapshot())
            {
                errorStage = 5;
                // ObjBase.pas casts VisibleMapItem.BaseObject, not the key
                // stored by m_VisibleItems. Keep this distinction visible in
                // case an adapter is carrying a non-item base object.
                if (visible.BaseObject is null) continue;
                ItemObject item = (ItemObject)visible.BaseObject;
                errorStage = 6;
                if (item.IsGhost) continue;

                // ObjBase.pas subtracts DWORD ticks directly; elapsed is modulo 2^32.
                if (unchecked(Runtime.TickCount - item.CanPickUpTick) < pickScatterToPickTime)
                    continue;

                if (item.DroppedBy is TBaseObject dropper &&
                    (dropper.m_btRaceServer == RacePlayer || dropper.m_btRaceServer == RaceHero))
                {
                    if (!item.IsDeathDrop && !isPickPlayerDropItem) continue;
                    if (item.IsDeathDrop && !isPickPlayerScatterItem) continue;
                }

                errorStage = 7;
                if (!CheckCanPickItem(item)) continue;
                if (!runtime.IsPriorityPickupAllowed(this, item)) continue;

                // Delphi uses m_nViewRange for both axes here, not the normal
                // FindPickUpItem fixed six-cell square.
                errorStage = 8;
                if (Math.Abs(visible.X - m_nCurrX) > m_nViewRange ||
                    Math.Abs(visible.Y - m_nCurrY) > m_nViewRange)
                    continue;

                errorStage = 9;
                int distance = Math.Abs(visible.X - m_nCurrX) + Math.Abs(visible.Y - m_nCurrY);
                if (distance < nearestDistance)
                {
                    errorStage = 10;
                    nearestDistance = distance;
                    selected = item;
                }
            }
            errorStage = 11;
        }
        catch (Exception exception)
        {
            runtime.ReportPickupException(this, nameof(FindPriorityPickUpItem), exception, errorStage);
            return null;
        }

        return selected;
    }
}
