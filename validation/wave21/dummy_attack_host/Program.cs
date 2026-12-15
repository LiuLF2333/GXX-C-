using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

sealed class Probe : IDummyAttackHost
{
    public List<string> Calls { get; } = new();
    public bool HeroResult { get; set; }
    public bool ActResult { get; set; }
    public bool MoveRangeResult { get; set; }
    public bool FireResult { get; set; }
    public bool AttackResult { get; set; } = true;
    public bool TryHeroJointAttack() { Calls.Add("hero"); return HeroResult; }
    public bool TryActThink(int magicId) { Calls.Add($"act:{magicId}"); return ActResult; }
    public bool TryMoveIntoMagicRange(int x, int y, int range) { Calls.Add("move-range"); return MoveRangeResult; }
    public bool TryMoveToOwnedFire() { Calls.Add("move-fire"); return FireResult; }
    public bool TryStartAttack(int magicId) { Calls.Add($"attack:{magicId}"); return AttackResult; }
}

static class Runner
{
private static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
public static void Main()
{
var warrior = new Probe();
var warriorRequest = new DummyAttackRequest(
    0, 7, 1_000, 0, 100, 0, 0, 0, 0, true,
    10, 10, 10, 11, 3, 0, 0);
var warriorDecision = DummyAttackHostAdapter.TryAttackTarget(warriorRequest, 100, 100, 100, warrior);
Check(warrior.Calls.SequenceEqual(new[] { "hero", "act:7", "attack:7" }), "warrior order");
Check(warriorDecision.Flow == DummyAttackFlow.Continue && warriorDecision.HitTick == 1_000, "warrior result");

var mage = new Probe { MoveRangeResult = true };
var mageRequest = warriorRequest with { Job = 1, SelectMagic = -1, TargetX = 30, TargetY = 10, MagicAttackRange = 3 };
var mageDecision = DummyAttackHostAdapter.TryAttackTarget(mageRequest, 100, 100, 100, mage);
Check(mage.Calls.SequenceEqual(new[] { "act:-1", "move-range" }), "mage movement order");
Check(mageDecision.Flow == DummyAttackFlow.ImmediateExit && mageDecision.MovementRequested, "mage movement exit");

var act = new Probe { ActResult = true };
var actDecision = DummyAttackHostAdapter.TryAttackTarget(warriorRequest with { Job = 1 }, 100, 100, 100, act);
Check(act.Calls.SequenceEqual(new[] { "act:7" }), "act think short circuit");
Check(actDecision.Flow == DummyAttackFlow.BaseAndExit, "act think flow");

var cooldown = new Probe();
var cooldownDecision = DummyAttackHostAdapter.TryAttackTarget(warriorRequest with { HitTick = 950 }, 100, 100, 100, cooldown);
Check(cooldown.Calls.Count == 0 && cooldownDecision.Flow == DummyAttackFlow.Continue, "cooldown gate");

// Delphi's movement gate is a raw DWORD subtraction, unlike tick_diff used
// for hit cooldowns.  A wrap from High(Cardinal) to zero therefore has a
// one-tick elapsed value and may request movement when walk time is zero.
var wrappedMove = new Probe { MoveRangeResult = true };
var wrappedRequest = warriorRequest with
{
    Job = 1,
    SelectMagic = -1,
    TargetX = 30,
    TargetY = 10,
    HitTick = 100,
    MoveTimeTick = uint.MaxValue,
    NowTick = 0,
    WalkTime = 0
};
var wrappedDecision = DummyAttackHostAdapter.TryAttackTarget(wrappedRequest, 100, 100, 100, wrappedMove);
Check(wrappedMove.Calls.SequenceEqual(new[] { "act:-1", "move-range" }) && wrappedDecision.MovementRequested,
    "raw DWORD movement subtraction across wrap");

// Delphi's mixed DWORD/Integer comparison converts a negative walk interval
// to an unsigned DWORD.  It must not be clamped to zero by the adapter.
var negativeWalk = new Probe { MoveRangeResult = true };
var negativeWalkDecision = DummyAttackHostAdapter.TryAttackTarget(
    wrappedRequest with { WalkTime = -1 }, 100, 100, 100, negativeWalk);
Check(negativeWalk.Calls.SequenceEqual(new[] { "act:-1", "hero", "attack:-1" }) &&
      !negativeWalkDecision.MovementRequested,
    "negative walk interval uses unchecked DWORD comparison");

Console.WriteLine("Dummy attack host checks passed");
}
}
