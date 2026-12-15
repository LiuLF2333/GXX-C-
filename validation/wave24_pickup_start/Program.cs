using System;
using System.IO;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
var csPath = Path.Combine(root, "CSharpPort", "staged", "M2Engine", "ObjDummy.cs");
var pasPath = Path.Combine(root, "M2Engine", "ObjBase.pas");
string cs = File.ReadAllText(csPath);
string pas = File.ReadAllText(pasPath);

Check(DummyPickupTargetPolicy.Select(moveToItem: false, alreadyAtItem: false) == DummyPickupTargetAction.Reselect,
    "MoveToItem=false reselects a distant target without attempting movement");
Check(DummyPickupTargetPolicy.Select(moveToItem: true, alreadyAtItem: false) == DummyPickupTargetAction.MoveToItem,
    "MoveToItem=true moves toward a distant selected target");
Check(DummyPickupTargetPolicy.Select(moveToItem: false, alreadyAtItem: true) == DummyPickupTargetAction.PickUp,
    "an item on the actor's tile is still picked even when movement is disabled");

// MoveToItem is a real behavior switch in TAnimalObject.StartPickUpItem:
// false must skip blocker/path checks and continue to the fallback search.
Check(pas.Contains("if MoveToItem then", StringComparison.Ordinal),
    "Delphi MoveToItem guard remains present");
Check(cs.Contains("DummyPickupTargetPolicy.Select(MoveToItem", StringComparison.Ordinal),
    "managed pickup uses the tested target policy");
int guard = cs.IndexOf("DummyPickupTargetAction.MoveToItem", StringComparison.Ordinal);
int blocker = cs.IndexOf("GetMovingObjectEx(this", StringComparison.Ordinal);
int fallback = cs.IndexOf("m_SelItemObject = FindPriorityPickUpItem", StringComparison.Ordinal);
Check(guard >= 0 && blocker > guard && fallback > blocker,
    "path/blocker handling stays inside the guarded branch before fallback selection");
Check(cs.Contains("if (!GotoNextOne(selectedItem.MapX, selectedItem.MapY, true))", StringComparison.Ordinal),
    "guarded movement still drops an unreachable selection");

Console.WriteLine("Wave24 StartPickUpItem MoveToItem checks passed.");
