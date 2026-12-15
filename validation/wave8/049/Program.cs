using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

var entries = new NearActorHintInfo[4];
entries[0] = new NearActorHintInfo(10, 20, 0);
entries[1] = new NearActorHintInfo(30, 40, 1);
var byIndex = NearActorHintInfoReferencePolicy.Resolve(entries, 2, 0);
Check(byIndex.Length == 1 && byIndex[0].X == 10, "valid index resolves the addressed entry");
byIndex[0] = byIndex[0] with { X = 11, FriendFlag = 3 };
Check(entries[0].X == 11 && entries[0].FriendFlag == 3, "returned reference mutates the original entry");
var latest = NearActorHintInfoReferencePolicy.Resolve(entries, 2, -8);
latest[0] = latest[0] with { Y = 41 };
Check(entries[1].Y == 41, "any negative index resolves the latest entry by reference");
Check(NearActorHintInfoReferencePolicy.Resolve(entries, 2, 2).IsEmpty, "out-of-range nonnegative index has no entry");
Check(NearActorHintInfoReferencePolicy.Resolve(entries, 0, -1).IsEmpty, "empty collection has no entry");

// Exercise the public manager accessor itself: the helper must be wired to the live array,
// not merely correct when called separately by a host.
var manager = new NearActorHintEffectManager(new HintClock());
manager.AddActorHint(10, 20, 0);
manager.AddActorHint(30, 40, 1);
Span<NearActorHintInfo> managerEntry = manager.GetHintInfo(0);
Check(managerEntry.Length == 1, "manager returns one pointer-like entry for a valid index");
managerEntry[0] = managerEntry[0] with { X = 11 };
Check(manager.GetHintInfo(0)[0].X == 11, "mutation through manager's returned span updates its active record");
manager.GetHintInfo(-1)[0] = manager.GetHintInfo(-1)[0] with { FriendFlag = 7 };
Check(manager.GetHintInfo(1)[0].FriendFlag == 7, "negative manager index aliases the latest active record");
Check(manager.GetHintInfo(2).IsEmpty && manager.GetHintInfo(-1).Length == 1,
    "out-of-range positive is nil-like, while negative addresses latest");
manager.ClearHint();
Check(manager.GetHintInfo(-1).IsEmpty, "cleared manager has no pointer-like active entry");
Console.WriteLine("Wave8/049 NearActorHint pointer compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class HintClock : INearActorHintClock
{
    public uint TickCount => 0;
}
