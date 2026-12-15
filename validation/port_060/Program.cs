using GameOfGeeM2.CSharp.M2Engine;

var runtime = new FakeRuntime { TickCount = 3001 };
var monster = new MonsterTargetState { X = 10, Y = 10, ThinkTick = 0 };
runtime.ObjectCount = 2;
runtime.Walk = (m, _) => { m.X++; return true; };
Check(ObjMonRules.Think(monster, runtime), "duplicate tile should move");
Check(!monster.DuplicateTileMode && monster.ThinkTick == 3001, "successful move clears mode and updates think tick");
Check(runtime.LastDirection is >= 0 and < 8, "random direction bound");

monster.X = 1; monster.Y = 1; monster.DuplicateTileMode = true;
runtime.Walk = (_, _) => false;
Check(!ObjMonRules.Think(monster, runtime) && monster.DuplicateTileMode, "failed movement retains duplicate mode");

var safePet = new MonsterTargetState { X = 3, Y = 4, InSafeZone = true,
    Master = new MonsterTargetState { RaceServer = (byte)runtime.PlayerRaceServer }, ThinkTick = 0 };
runtime.NpcCount = 1;
runtime.Walk = (m, _) => { m.Y++; return true; };
Check(ObjMonRules.Think(safePet, runtime) && safePet.Y == 5, "safe-zone pet checks stacked NPCs");

var target = new MonsterTargetState { X = 5, Y = 6, MapName = "map1" };
monster = new MonsterTargetState { MapName = "map1", Target = target, NextHitTime = 100, HitTick = 1000 };
runtime.TickCount = 1101;
runtime.AttackDirection = true;
Check(ObjMonRules.AttackTarget(monster, runtime), "in-range target is handled");
Check(runtime.AttackCount == 1 && monster.HitTick == 1101 && monster.TargetFocusTick == 1101,
    "attack cooldown expiry updates ticks and attacks");

runtime.TickCount = 1150;
Check(ObjMonRules.AttackTarget(monster, runtime) && runtime.AttackCount == 1,
    "cooldown uses strict greater-than and still reports handled target");

runtime.AttackDirection = false;
Check(!ObjMonRules.AttackTarget(monster, runtime) && monster.TargetX == target.X && monster.TargetY == target.Y,
    "same-map out-of-range target becomes movement destination");
target.MapName = "map2";
Check(!ObjMonRules.AttackTarget(monster, runtime) && monster.Target is null, "different-map target is cleared");

target = new MonsterTargetState { RaceServer = (byte)runtime.PlayerRaceServer };
monster = new MonsterTargetState { Target = target, Master = new MonsterTargetState(), SlaveAttackHumanPowerRate = 0 };
Check(!ObjMonRules.AttackTarget(monster, runtime) && monster.Target is null, "zero-power pet drops player target");

runtime.AttackDirection = true;
runtime.TickCount = 9000;
monster = new MonsterTargetState { Target = target, Appearance = ObjMonRules.PoisonStoneAppearance,
    HitTick = 0, NextHitTime = 1 };
runtime.RandomValues.Enqueue(0);
runtime.RandomValues.Enqueue(2);
Check(ObjMonRules.AttackTarget(monster, runtime) && runtime.PoisonSeconds == 4,
    "stone appearance poison chance and duration");

Check(ObjMonRules.Elapsed(uint.MaxValue - 5, 4) == 10, "tick rollover uses unsigned arithmetic");
// The Delphi helper used by AttackTarget has a distinct wrap branch:
// High(Cardinal) - start + end (9 here), not unsigned subtraction's 10.
runtime.TickCount = 4;
runtime.AttackDirection = true;
runtime.RandomValues.Clear();
monster = new MonsterTargetState { Target = new MonsterTargetState(), HitTick = uint.MaxValue - 5,
    NextHitTime = 9 };
int attacksBeforeWrapBoundary = runtime.AttackCount;
Check(ObjMonRules.AttackTarget(monster, runtime) && runtime.AttackCount == attacksBeforeWrapBoundary,
    "wrapped tick_diff equals the cooldown at the strict boundary");
monster.NextHitTime = 8;
Check(ObjMonRules.AttackTarget(monster, runtime) && runtime.AttackCount == attacksBeforeWrapBoundary + 1,
    "wrapped tick_diff exceeds a smaller cooldown by one");
Console.WriteLine("ObjMon target behavior checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class FakeRuntime : IMonsterTargetRuntime
{
    public uint TickCount { get; set; }
    public int PlayerRaceServer => 0;
    public int StonePoisonType => 5;
    public int ObjectCount { get; set; }
    public int NpcCount { get; set; }
    public int? LastDirection { get; set; }
    public int AttackCount { get; private set; }
    public int PoisonSeconds { get; private set; }
    public bool AttackDirection { get; set; }
    public Func<MonsterTargetState, int, bool> Walk { get; set; } = (_, _) => false;
    public Queue<int> RandomValues { get; } = new();
    public bool IsProperTarget(MonsterTargetState monster, MonsterTargetState? target) => target is not null && !target.Dead && !target.Ghost;
    public bool AreOnSameMap(MonsterTargetState first, MonsterTargetState second) =>
        string.Equals(first.MapName, second.MapName, StringComparison.Ordinal);
    public int GetObjectCountAt(MonsterTargetState monster, int x, int y) => ObjectCount;
    public int GetNpcObjectCountAt(MonsterTargetState monster, int x, int y) => NpcCount;
    public int NextRandom(int exclusiveUpperBound)
    {
        int value = RandomValues.Count == 0 ? 0 : RandomValues.Dequeue();
        return Math.Clamp(value, 0, exclusiveUpperBound - 1);
    }
    public bool WalkTo(MonsterTargetState monster, int direction, bool allowOccupied)
    { LastDirection = direction; return Walk(monster, direction); }
    public bool TryGetAttackDirection(MonsterTargetState monster, MonsterTargetState target, out byte direction)
    { direction = 3; return AttackDirection; }
    public void ClearTarget(MonsterTargetState monster) => monster.Target = null;
    public void SetTargetPosition(MonsterTargetState monster, int x, int y) { monster.TargetX = x; monster.TargetY = y; }
    public void Attack(MonsterTargetState monster, MonsterTargetState target, byte direction) => AttackCount++;
    public void BreakHolySeizeMode(MonsterTargetState monster) { }
    public void ApplyPoison(MonsterTargetState target, int poisonType, int seconds, int power) => PoisonSeconds = seconds;
}
