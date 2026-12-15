using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static HumanMonsterRangeContext State(
    int homeX = 100, int homeY = 200,
    int currentX = 100, int currentY = 200,
    int targetX = 100, int targetY = 200,
    int range = 5, bool hasMaster = false,
    bool protectMode = true, bool lockAttack = false,
    bool hasTarget = true) => new(
        hasMaster, protectMode, range, homeX, homeY, currentX, currentY,
        lockAttack, hasTarget, targetX, targetY);

Check(!HumanMonsterRangePolicy.ShouldReturnToHome(State()), "at home is in range");
Check(!HumanMonsterRangePolicy.ShouldReturnToHome(State(currentX: 105, currentY: 195)),
    "range boundary is inclusive on both axes");
Check(HumanMonsterRangePolicy.ShouldReturnToHome(State(currentX: 106)), "one cell beyond positive X boundary");
Check(HumanMonsterRangePolicy.ShouldReturnToHome(State(currentY: 194)), "one cell beyond negative Y boundary");
Check(!HumanMonsterRangePolicy.ShouldReturnToHome(State(currentX: 105, currentY: 205)),
    "range is independent per axis, not a summed distance");

Check(!HumanMonsterRangePolicy.IsTargetOutsideProtectedRange(State(targetX: 105, targetY: 195)),
    "target exactly on range boundary remains valid");
Check(HumanMonsterRangePolicy.IsTargetOutsideProtectedRange(State(targetX: 100, targetY: 206)),
    "target one cell outside protected range is rejected");
Check(!HumanMonsterRangePolicy.IsTargetOutsideProtectedRange(State(hasTarget: false, targetX: 10_000, targetY: 10_000)),
    "nil target bypasses target-range test");

Check(!HumanMonsterRangePolicy.ShouldReturnToHome(State(hasMaster: true, currentX: 10_000, lockAttack: true)),
    "master presence bypasses home-range and lock flags");
Check(!HumanMonsterRangePolicy.IsTargetOutsideProtectedRange(State(hasMaster: true, targetX: 10_000, lockAttack: true)),
    "master presence bypasses target-range test");
Check(!HumanMonsterRangePolicy.ShouldReturnToHome(State(protectMode: false, currentX: 10_000, lockAttack: true)),
    "disabled protect mode bypasses distance and lock flags");
Check(!HumanMonsterRangePolicy.IsTargetOutsideProtectedRange(State(protectMode: false, targetX: 10_000, lockAttack: true)),
    "disabled protect mode bypasses target distance and lock flags");
Check(HumanMonsterRangePolicy.ShouldReturnToHome(State(lockAttack: true)), "lock attack triggers return even while at home");
Check(HumanMonsterRangePolicy.IsTargetOutsideProtectedRange(State(lockAttack: true)), "lock attack rejects target even while in range");

Check(HumanMonsterRangePolicy.ShouldReturnToHome(State(homeX: int.MinValue, currentX: int.MaxValue)),
    "coordinate difference is widened safely at integer extremes");
Check(HumanMonsterRangePolicy.ShouldReturnToHome(State(range: -1)), "negative protect range rejects even the same cell");

Console.WriteLine("M2Engine range policy slice 016 checks passed.");
