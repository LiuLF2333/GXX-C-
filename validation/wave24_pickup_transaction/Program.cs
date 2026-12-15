using System.Collections.Generic;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var actor = new TPlayObject();
Check(!actor.DoPickUpItem(2, 3, null, false, false), "null item is ignored");
var ghost = new ItemObject { IsGhost = true };
Check(!actor.DoPickUpItem(2, 3, ghost, false, false), "ghost item is ignored");
var noRuntimeFailed = false;
try { actor.DoPickUpItem(2, 3, new ItemObject(), false, false); }
catch (InvalidOperationException) { noRuntimeFailed = true; }
Check(noRuntimeFailed, "missing real inventory/map host fails explicitly");

var runtime = new FakePickupRuntime();
actor.DummyPickupRuntime = runtime;
var item = new ItemObject();
Check(actor.DoPickUpItem(12, 34, item, true, true), "bound runtime determines pickup result");
Check(ReferenceEquals(runtime.Actor, actor) && ReferenceEquals(runtime.Item, item), "actor and item are forwarded unchanged");
Check(runtime.X == 12 && runtime.Y == 34 && runtime.IsGamePet && runtime.IsToGamePetBag, "pickup mode arguments are forwarded");
Check(runtime.MapAvailabilityChecks == 1, "map availability gate runs before transaction");
Check(actor.CheckCanPickItem(item), "eligibility result comes from the bound transaction host");
Check(ReferenceEquals(runtime.CheckedActor, actor) && ReferenceEquals(runtime.CheckedItem, item), "eligibility check forwards actor and item");
actor.m_PickUpItemFailList.Add(item);
var checksBeforeFailureExclusion = runtime.EligibilityChecks;
Check(!actor.CheckCanPickItem(item), "failed item identity is excluded before consulting host eligibility");
Check(runtime.EligibilityChecks == checksBeforeFailureExclusion, "failed item exclusion prevents a repeated host transaction check");
actor.m_PickUpItemFailList.Clear();
Check(actor.IsPickupMapAvailable(), "map availability comes from the bound host");
Check(actor.IsPriorityPickupAllowed(item), "priority policy comes from the bound host");
actor.ReportPickupException("FindPickUpItem", new InvalidOperationException("test"), 7);
Check(ReferenceEquals(runtime.ReportedActor, actor) && runtime.ReportedOperation == "FindPickUpItem" && runtime.ReportedStage == 7,
    "exception report forwards operation and stage to the host");
Console.WriteLine("ObjDummy pickup transaction binding checks passed.");

sealed class FakePickupRuntime : IObjDummyPickupRuntime
{
    public TPlayObject? Actor { get; private set; }
    public ItemObject? Item { get; private set; }
    public TPlayObject? CheckedActor { get; private set; }
    public ItemObject? CheckedItem { get; private set; }
    public TPlayObject? ReportedActor { get; private set; }
    public string? ReportedOperation { get; private set; }
    public int ReportedStage { get; private set; }
    public int X { get; private set; }
    public int Y { get; private set; }
    public bool IsGamePet { get; private set; }
    public bool IsToGamePetBag { get; private set; }
    public int MapAvailabilityChecks { get; private set; }
    public int EligibilityChecks { get; private set; }
    public bool IsPickupMapAvailable(TPlayObject actor) { MapAvailabilityChecks++; return true; }
    public bool IsPriorityPickupAllowed(TPlayObject actor, ItemObject item) => ReferenceEquals(actor, Actor) && ReferenceEquals(item, Item);
    public bool CheckCanPickItem(TPlayObject actor, ItemObject item)
    {
        EligibilityChecks++;
        CheckedActor = actor; CheckedItem = item;
        return true;
    }
    public bool DoPickUpItem(TPlayObject actor, int x, int y, ItemObject item, bool isGamePet, bool isToGamePetBag)
    {
        Actor = actor; X = x; Y = y; Item = item; IsGamePet = isGamePet; IsToGamePetBag = isToGamePetBag;
        return true;
    }
    public void ReportPickupException(TPlayObject actor, string operation, Exception exception, int stage)
    {
        ReportedActor = actor; ReportedOperation = operation; ReportedStage = stage;
    }
}

namespace GameOfGeeM2.CSharp.M2Engine
{
    public partial class TPlayObject { public List<ItemObject> m_PickUpItemFailList { get; } = new(); }
    public sealed class ItemObject { public bool IsGhost { get; init; } }
}
