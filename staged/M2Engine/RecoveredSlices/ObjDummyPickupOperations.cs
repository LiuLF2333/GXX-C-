using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Required deployment service for the legacy TAnimalObject.DoPickUpItem
/// transaction. The Delphi routine coordinates map ownership, player/hero
/// inventory, overlap, gold, item rules, and NPC callbacks; those services are
/// not represented by the staged TPlayObject inventory model. A host must bind
/// an implementation that performs that transaction before dummy pickup runs.
/// </summary>
public interface IObjDummyPickupRuntime
{
    bool IsPickupMapAvailable(TPlayObject actor);
    bool IsPriorityPickupAllowed(TPlayObject actor, ItemObject item);
    bool CheckCanPickItem(TPlayObject actor, ItemObject item);
    bool DoPickUpItem(TPlayObject actor, int x, int y, ItemObject item,
        bool isGamePet, bool isToGamePetBag);
    void ReportPickupException(TPlayObject actor, string operation, Exception exception, int stage);
}

/// <summary>Pickup seam used by the partially migrated dummy actor.</summary>
public partial class TPlayObject
{
    /// <summary>
    /// Concrete application hosts bind the real inventory/map transaction here.
    /// Leaving it unset fails explicitly instead of deleting a map item without
    /// granting it to an inventory.
    /// </summary>
    public IObjDummyPickupRuntime? DummyPickupRuntime { get; set; }

    public bool IsPickupMapAvailable()
    {
        var runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before querying pickup map state.");
        return runtime.IsPickupMapAvailable(this);
    }

    public bool IsPriorityPickupAllowed(ItemObject item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before querying priority pickup policy.");
        return runtime.IsPriorityPickupAllowed(this, item);
    }

    public void ReportPickupException(string operation, Exception exception, int stage)
    {
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(exception);
        var runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before reporting pickup exceptions.");
        runtime.ReportPickupException(this, operation, exception, stage);
    }

    public bool CheckCanPickItem(ItemObject? item)
    {
        if (item is null || item.IsGhost) return false;
        var runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before checking item pickup eligibility.");
        int errorStage = 0;
        try
        {
            // ObjBase.pas performs this pointer-identity exclusion itself,
            // before returning an otherwise eligible item. Keep it in the
            // managed wrapper so a host callback cannot accidentally retry a
            // pickup transaction that already failed this tick.
            errorStage = 10;
            foreach (ItemObject failedItem in m_PickUpItemFailList)
            {
                if (ReferenceEquals(failedItem, item)) return false;
            }
            errorStage = 11;
            return runtime.CheckCanPickItem(this, item);
        }
        catch (Exception exception)
        {
            runtime.ReportPickupException(this, "TAnimalObject.CheckCanPickItem", exception, errorStage);
            return false;
        }
    }

    public bool DoPickUpItem(int x, int y, ItemObject? item, bool isGamePet, bool isToGamePetBag)
    {
        if (item is null || item.IsGhost) return false;
        var runtime = DummyPickupRuntime ?? throw new InvalidOperationException(
            "Bind IObjDummyPickupRuntime before invoking ObjDummy item pickup.");
        if (!runtime.IsPickupMapAvailable(this)) return false;
        try
        {
            return runtime.DoPickUpItem(this, x, y, item, isGamePet, isToGamePetBag);
        }
        catch (Exception exception)
        {
            runtime.ReportPickupException(this, "TAnimalObject.DoPickUpItem", exception, 0);
            return false;
        }
    }
}
