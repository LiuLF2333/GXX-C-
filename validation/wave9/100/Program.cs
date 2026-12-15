using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// The policy boundary uses unsigned DWORD subtraction and preserves Delphi's two reads.
var reads = new Queue<uint>([20_001, 20_007]);
var assigned = new List<uint>();
int readCount = 0;
bool started = Wave9_100_FireDragonLightTickPolicy.TryBeginLightSequence(
    hasVisibleTarget: () => true,
    getTickCount: () => { readCount++; return reads.Dequeue(); },
    previousLightTick: 10_000,
    assignLightTick: assigned.Add);
Check(started && readCount == 2 && assigned.SequenceEqual(new uint[] { 20_007 }),
    "expired sequence compares and assigns from distinct clock reads");

readCount = 0;
assigned.Clear();
started = Wave9_100_FireDragonLightTickPolicy.TryBeginLightSequence(
    hasVisibleTarget: () => false,
    getTickCount: () => { readCount++; return 50_000; },
    previousLightTick: 0,
    assignLightTick: assigned.Add);
Check(!started && readCount == 0 && assigned.Count == 0,
    "no visible target exits before reading the clock");

readCount = 0;
started = Wave9_100_FireDragonLightTickPolicy.TryBeginLightSequence(
    hasVisibleTarget: () => true,
    getTickCount: () => { readCount++; return 15_000; },
    previousLightTick: 5_000,
    assignLightTick: assigned.Add);
Check(!started && readCount == 1, "exactly ten seconds is not expired");

readCount = 0;
started = Wave9_100_FireDragonLightTickPolicy.TryBeginLightSequence(
    hasVisibleTarget: () => true,
    getTickCount: () => { readCount++; return readCount == 1 ? 3_000u : 3_006u; },
    previousLightTick: uint.MaxValue - 20_000,
    assignLightTick: assigned.Add);
Check(started && readCount == 2 && assigned[^1] == 3_006,
    "DWORD subtraction wraps and assignment uses a fresh sample");

// Exercise TFireDragon.AttackTarget itself, compiled from staged/M2Engine/ObjFireDragon.cs.
var noTargetHost = new TestHost([100, 200]);
var noTargetDragon = new TFireDragon(noTargetHost);
Check(!noTargetDragon.AttackTarget() && noTargetHost.TickReadCount == 2,
    "production AttackTarget returns before sampling time when no target is visible");

var sharedMap = new object();
var selectedHost = new TestHost([100, 200, 20_201, 20_207, 20_208, 20_209])
{
    VisibleTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap }
};
var selectedDragon = new TFireDragon(selectedHost) { Map = sharedMap, NextHitTime = int.MaxValue };
var selectedGuard = new TFireDragonGuard(selectedHost) { Map = sharedMap };
selectedHost.Guards.Add(selectedGuard);
Check(selectedDragon.AttackTarget(), "production AttackTarget continues after starting light sequence");
Check(selectedHost.TickReadCount == 6 && selectedDragon.LightTick == 20_207,
    "production method compares at 20,201 and stores a distinct 20,207 sample");
Check(selectedGuard.CanAttack && selectedGuard.IsLight && selectedGuard.LightDuration == 3_000 &&
      selectedGuard.SearchEnemyTick == 20_208,
    "production method selects a guard and keeps its separate search-tick read");
Check(selectedHost.RandomBounds.SequenceEqual(new[] { 6 }) && selectedHost.MonsterListReads == 1,
    "expired production sequence scans guards and selects from six");

var exactHost = new TestHost([0, 5_000, 15_000, 15_001])
{
    VisibleTarget = new TestTarget { X = 1, Y = 1 }
};
var exactDragon = new TFireDragon(exactHost) { NextHitTime = int.MaxValue };
Check(exactDragon.AttackTarget() && exactDragon.LightTick == 5_000 &&
      exactHost.TickReadCount == 4 && exactHost.MonsterListReads == 0,
    "production method does not begin a sequence at the exact 10-second boundary");

var wrapHost = new TestHost([0, uint.MaxValue - 20_000, 3_000, 3_006, 3_007, 3_008])
{
    VisibleTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap }
};
var wrapDragon = new TFireDragon(wrapHost) { Map = sharedMap, NextHitTime = int.MaxValue };
var wrapGuard = new TFireDragonGuard(wrapHost) { Map = sharedMap };
wrapHost.Guards.Add(wrapGuard);
Check(wrapDragon.AttackTarget() && wrapDragon.LightTick == 3_006 && wrapGuard.SearchEnemyTick == 3_007,
    "production method preserves unsigned tick wrap and fresh assignment");

var lowerDamageTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap };
var lowerDamageHost = new TestHost([0, 0, 0, 1, 2, 3]) { VisibleTarget = lowerDamageTarget };
lowerDamageHost.RandomValues.Enqueue(0); // lightning attack
lowerDamageHost.RandomValues.Enqueue(0); // Random(DC2 - DC1): first result
lowerDamageHost.RandomValues.Enqueue(0); // target selection
var lowerDamageDragon = new TFireDragon(lowerDamageHost)
    { Map = sharedMap, NextHitTime = 0, DcMin = 10, DcMax = 15 };
Check(lowerDamageDragon.AttackTarget() && lowerDamageDragon.HitTick == 2 &&
      lowerDamageDragon.TargetFocusTick == 3 && lowerDamageTarget.DelayPowers.SequenceEqual([11]) &&
      lowerDamageHost.RandomBounds.SequenceEqual([3, 5, 4]),
    "ObjFireDragon uses Random(DC2-DC1)+1+DC1, excluding the DC1 lower endpoint");

var upperDamageTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap };
var upperDamageHost = new TestHost([0, 0, 0, 1, 2, 3]) { VisibleTarget = upperDamageTarget };
upperDamageHost.RandomValues.Enqueue(0);
upperDamageHost.RandomValues.Enqueue(4);
upperDamageHost.RandomValues.Enqueue(0);
var upperDamageDragon = new TFireDragon(upperDamageHost)
    { Map = sharedMap, NextHitTime = 0, DcMin = 10, DcMax = 15 };
Check(upperDamageDragon.AttackTarget() && upperDamageTarget.DelayPowers.SequenceEqual([15]),
    "ObjFireDragon can still roll the upper DC endpoint");

var equalDamageTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap };
var equalDamageHost = new TestHost([0, 0, 0, 1, 2, 3]) { VisibleTarget = equalDamageTarget };
equalDamageHost.RandomValues.Enqueue(0);
equalDamageHost.RandomValues.Enqueue(0);
equalDamageHost.RandomValues.Enqueue(0);
var equalDamageDragon = new TFireDragon(equalDamageHost)
    { Map = sharedMap, NextHitTime = 0, DcMin = 17, DcMax = 17 };
Check(equalDamageDragon.AttackTarget() && equalDamageTarget.DelayPowers.SequenceEqual([18]) &&
      equalDamageHost.RandomBounds.SequenceEqual([3, 0, 4]),
    "equal ObjFireDragon DC endpoints preserve Delphi Random(0)+1+DC1 behavior");

var guardDamageTarget = new TestTarget();
var guardDamageHost = new TestHost([1, 2]) { MapTargets = [guardDamageTarget] };
guardDamageHost.RandomValues.Enqueue(4);
var damageGuard = new TFireDragonGuard(guardDamageHost)
    { NextHitTime = 0, DcMin = 10, DcMax = 15, AttackCoordinates = "1,2|" };
Check(damageGuard.AttackTarget() && damageGuard.HitTick == 2 &&
      guardDamageTarget.ReceivedPowers.SequenceEqual([15]) &&
      guardDamageHost.RandomBounds.SequenceEqual([5]),
    "TFireDragonGuard uses the same source damage range at its upper endpoint");

var freshDragonRunHost = new TestHost([0, 0, 1_001, 1_005, 2_001, 2_003, 3_000]);
var freshDragonRun = new TFireDragon(freshDragonRunHost) { WalkSpeed = 0 };
freshDragonRun.Run();
Check(freshDragonRunHost.TickReadCount == 7 && freshDragonRun.SearchEnemyTick == 1_005 &&
      freshDragonRun.WalkTick == 2_003 && freshDragonRun.AttackTick == 0,
    "ObjFireDragon.Run samples search and walk assignments independently from comparisons");

var freshGuardRunHost = new TestHost([100, 102, 3_000, 3_005]);
var freshGuardRun = new TFireDragonGuard(freshGuardRunHost)
    { WalkSpeed = 0, IsLight = true, SearchEnemyTick = 0, LightDuration = 2_500 };
freshGuardRun.Run();
Check(freshGuardRunHost.TickReadCount == 4 && freshGuardRun.WalkTick == 102 &&
      freshGuardRun.SearchEnemyTick == 3_005 && !freshGuardRun.IsLight,
    "TFireDragonGuard.Run samples walk and light assignments independently");

// The older FireDragonMonster adapter must preserve the same independent reads.
var sharedMonsterHost = new TestHost([100, 200, 10_201, 10_207, 10_208, 10_209])
{
    VisibleTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap }
};
var sharedMonster = new FireDragonMonster(sharedMonsterHost)
    { Map = sharedMap, NextHitTime = int.MaxValue };
var sharedMonsterGuard = new FireDragonGuard(sharedMonsterHost) { Map = sharedMap };
sharedMonsterHost.Guards.Add(sharedMonsterGuard);
Check(sharedMonster.AttackTarget() && sharedMonster.LightTick == 10_207 &&
      sharedMonsterGuard.SearchEnemyTick == 10_208 && sharedMonsterHost.TickReadCount == 6,
    "shared FireDragonMonster samples comparison, assignment, and guard ticks independently");

var sharedHitHost = new TestHost([0, 0, 10_001, 10_002, 20_000, 20_005, 20_006])
{
    VisibleTarget = new TestTarget { X = 1, Y = 1, Map = sharedMap }
};
var sharedHitDragon = new FireDragonMonster(sharedHitHost) { Map = sharedMap, NextHitTime = 0 };
Check(sharedHitDragon.AttackTarget() && sharedHitDragon.HitTick == 20_005 &&
      sharedHitDragon.TargetFocusTick == 20_006 && sharedHitHost.TickReadCount == 7,
    "shared FireDragonMonster separately samples the hit comparison, hit assignment, and focus tick");

var sharedRunHost = new TestHost([0, 0, 1_001, 1_005, 2_001, 2_003, 4_005, 10_001, 10_006]);
var sharedRunDragon = new FireDragonMonster(sharedRunHost);
sharedRunDragon.Run();
Check(sharedRunDragon.SearchEnemyTick == 1_005 && sharedRunDragon.WalkTick == 2_003 &&
      sharedRunDragon.AttackTick == 10_006 && sharedRunHost.TickReadCount == 9 &&
      sharedRunHost.ClearedVisibleActors == 1,
    "shared FireDragonMonster Run preserves separate search, walk, attack-time comparison and assignment reads");

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjFireDragon.pas"));
int targetCheck = delphi.IndexOf("if not CheckAttackTarget(m_nViewRange) then", StringComparison.Ordinal);
int comparison = delphi.IndexOf("if (MyGetTickCount - m_dwLightTick > 10000)", StringComparison.Ordinal);
int freshAssignment = comparison < 0 ? -1 : delphi.IndexOf(
    "m_dwLightTick := MyGetTickCount()", comparison, StringComparison.Ordinal);
Check(targetCheck >= 0 && targetCheck < comparison && comparison < freshAssignment,
    "Delphi source checks visibility before comparison and reads afresh for assignment");
Check(delphi.Contains("Random(WAbil.DC2 - WAbil.DC1) + 1) + WAbil.DC1", StringComparison.Ordinal),
    "Delphi source preserves the exclusive-lower-bound damage formula");
int hitComparison = delphi.IndexOf("tick_diff(m_dwHitTick, MyGetTickCount) > m_nNextHitTime + m_nHitDelay", StringComparison.Ordinal);
int hitAssignment = hitComparison < 0 ? -1 : delphi.IndexOf("m_dwHitTick := MyGetTickCount()", hitComparison, StringComparison.Ordinal);
int searchComparison = delphi.IndexOf("if ((MyGetTickCount - m_dwSearchEnemyTick) > 1000)", StringComparison.Ordinal);
int searchAssignment = searchComparison < 0 ? -1 : delphi.IndexOf("m_dwSearchEnemyTick := MyGetTickCount()", searchComparison, StringComparison.Ordinal);
Check(hitComparison >= 0 && hitAssignment > hitComparison && searchComparison >= 0 && searchAssignment > searchComparison,
    "Delphi source samples fresh ticks for attack and search assignments");

string sharedDelphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FireDragon.pas"));
int sharedTargetCheck = sharedDelphi.IndexOf(
    "if not CheckAttackTarget(m_nViewRange) then Exit", StringComparison.Ordinal);
int sharedComparison = sharedDelphi.IndexOf(
    "if (MyGetTickCount - m_dwLightTick > 10000)", StringComparison.Ordinal);
int sharedFreshAssignment = sharedDelphi.IndexOf(
    "m_dwLightTick := MyGetTickCount()", sharedComparison, StringComparison.Ordinal);
int sharedGuardTick = sharedDelphi.IndexOf(
    "m_dwSearchEnemyTick := MyGetTickCount()", sharedFreshAssignment, StringComparison.Ordinal);
Check(sharedTargetCheck >= 0 && sharedTargetCheck < sharedComparison &&
      sharedComparison < sharedFreshAssignment && sharedFreshAssignment < sharedGuardTick,
    "FireDragon Delphi source confirms visibility-first and independent tick reads");

Console.WriteLine("Wave9/100 FireDragon light-tick checks passed.");

sealed class TestHost : IObjFireDragonHost
{
    private readonly Queue<uint> _ticks;

    public TestHost(IEnumerable<uint> ticks) => _ticks = new Queue<uint>(ticks);

    public int TickReadCount { get; private set; }
    public int MonsterListReads { get; private set; }
    public int ClearedVisibleActors { get; private set; }
    public int SearchTargets { get; private set; }
    public List<int> RandomBounds { get; } = [];
    public Queue<int> RandomValues { get; } = new();
    public List<IFireDragonTarget?> Guards { get; } = [];
    public IFireDragonTarget? VisibleTarget { get; init; }
    public IReadOnlyList<IFireDragonTarget?> MapTargets { get; init; } = Array.Empty<IFireDragonTarget?>();

    public uint GetTickCount()
    {
        if (_ticks.Count == 0)
            throw new InvalidOperationException("Unexpected production tick read.");
        TickReadCount++;
        return _ticks.Dequeue();
    }

    public int NextRandom(int exclusiveUpperBound)
    {
        RandomBounds.Add(exclusiveUpperBound);
        return RandomValues.Count == 0 ? 0 : RandomValues.Dequeue();
    }

    public int GetNextDirection(int fromX, int fromY, int toX, int toY) => 0;
    public bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target) => true;
    public IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner) =>
        VisibleTarget is null ? Array.Empty<IFireDragonVisibleActor?>() : [new TestVisibleActor(VisibleTarget)];

    public IReadOnlyList<IFireDragonTarget?> GetMonsterObjects()
    {
        MonsterListReads++;
        return Guards.ToArray();
    }

    public IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range) =>
        MapTargets;
    public void SetTarget(IFireDragonActor owner, IFireDragonTarget target) { }
    public void SendMessage(IFireDragonTarget recipient, IFireDragonActor source, int message,
        int p1, int p2, int p3, int p4, string text) { }
    public void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) { }
    public void SendTargetReferenceMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) { }
    public void SendTargetMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, int p4,
        string text, int delay = 0) { }
    public void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y) { }
    public void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition,
        int attackType, IFireDragonTarget target, string text, int delay)
    {
        if (target is TestTarget testTarget) testTarget.DelayPowers.Add(power);
    }
    public void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage) { }
    public void SearchTarget(FireDragonMonster monster) => SearchTargets++;
    public void SearchTarget(IFireDragonActor owner) { }
    public void ClearVisibleActors(IFireDragonActor owner) => ClearedVisibleActors++;
    public void RunBase(IFireDragonActor actor) { }
    public void RecalculateBaseAbility(IFireDragonActor actor) { }
    public void LogException(string message) => throw new InvalidOperationException(message);
}

sealed class TestVisibleActor(IFireDragonTarget baseObject) : IFireDragonVisibleActor
{
    public IFireDragonTarget? BaseObject { get; } = baseObject;
}

sealed class TestTarget : IFireDragonTarget
{
    public List<int> DelayPowers { get; } = [];
    public List<int> ReceivedPowers { get; } = [];
    public int X { get; init; }
    public int Y { get; init; }
    public bool IsDead { get; init; }
    public bool IsGhost { get; init; }
    public object? Map { get; init; }
    public void SendMessage(IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text) =>
        ReceivedPowers.Add(p2);
}
