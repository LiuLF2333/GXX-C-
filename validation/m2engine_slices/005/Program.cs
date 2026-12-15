using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool expected, bool actual, string name)
{
    if (expected != actual)
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

const int MasterRange = 20;
bool InMasterRange(int x, int y) => Math.Abs((long)x) < MasterRange && Math.Abs((long)y) < MasterRange;

Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, false, 0, 0, InMasterRange), "same tile target retained");
Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, false, 19, -19, InMasterRange), "19-tile axis deltas retained");
Check(true, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, false, 20, 0, InMasterRange), "positive axis boundary discarded");
Check(true, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, false, -20, 0, InMasterRange), "negative axis boundary discarded");
Check(true, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, false, 0, 20, InMasterRange), "vertical axis boundary discarded");

Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    false, true, false, false, 20, 0, InMasterRange), "master-range option disabled this tick skips range enforcement");
Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, false, false, false, 20, 0, InMasterRange), "no target means no discard");
Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, true, false, 20, 0, InMasterRange), "protect mode bypasses autonomous-target cleanup");
Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, true, 20, 0, InMasterRange), "explicit target mode bypasses autonomous-target cleanup");

int predicateCalls = 0;
bool AlwaysInRange(int _, int __) { predicateCalls++; return true; }
Check(false, HeroRangePolicy.ShouldDiscardAutonomousTarget(
    true, true, false, false, 500, -500, AlwaysInRange), "delegated owner-range policy keeps target");
Check(true, predicateCalls == 1, "active range gate invokes policy once");
HeroRangePolicy.ShouldDiscardAutonomousTarget(false, true, false, false, 0, 0, AlwaysInRange);
Check(true, predicateCalls == 1, "disabled range gate does not query owner policy");

Console.WriteLine("Hero autonomous-target range/ownership decision boundary checks passed.");
