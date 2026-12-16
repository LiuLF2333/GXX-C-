using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjFireDragon.pas"));
int bossStart = pascal.IndexOf("function TFireDragon.AttackTarget: Boolean;", StringComparison.Ordinal);
int bossFullRange = pascal.IndexOf("if not CheckAttackTarget(m_nViewRange) then", bossStart, StringComparison.Ordinal);
int lightCheck = pascal.IndexOf("if (MyGetTickCount - m_dwLightTick > 10000)", bossStart, StringComparison.Ordinal);
int closeRange = pascal.IndexOf("if not CheckAttackTarget(m_nViewRange - 2) then", lightCheck, StringComparison.Ordinal);
Check(bossStart >= 0 && bossFullRange > bossStart && lightCheck > bossFullRange && closeRange > lightCheck,
    "Delphi boss checks visibility, coordinates guard lighting, then checks the shorter attack range");
Check(pascal.Contains("K := Random(6)", StringComparison.Ordinal) &&
      pascal.Contains("Random(WAbil.DC2 - WAbil.DC1) + 1) + WAbil.DC1", StringComparison.Ordinal),
    "Delphi guard selection and damage use the source random bounds");
string sharePascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
Check(sharePascal.Contains("function tick_diff(tick_start, tick_end: Cardinal): Cardinal;", StringComparison.Ordinal) &&
      sharePascal.Contains("Result := High(Cardinal) - tick_start + tick_end", StringComparison.Ordinal),
    "M2Share tick_diff uses High(Cardinal) rather than modular subtraction on wrap");
Check(pascal.Split("tick_diff(", StringSplitOptions.None).Length - 1 == 4,
    "ObjFireDragon uses the source tick_diff helper for boss and guard hit and walk cooldowns");
Check(pascal.Contains("m_TargetCret.SendRefMsg(RM_10205, 0, 0, 0, 83, '', 500)", StringComparison.Ordinal) &&
      pascal.Contains("TFireBurnEvent.Create(self, nX, nY, ET_FIREDRAGON, 4000, 0)", StringComparison.Ordinal),
    "Delphi source defines the boss focus and guard fire-event effects");
Check(pascal.Contains("Pos('|', s_AttickXY) > 0", StringComparison.Ordinal) &&
      pascal.Contains("if m_boAttick and (not m_boLight) and (s_AttickXY <> '')", StringComparison.Ordinal),
    "Delphi guard only parses pipe-separated attacks and gates them on its light state");

var initHost = new TestHost([101, 102]);
var dragon = new TFireDragon(initHost);
Check(dragon.AttackTick == 101 && dragon.LightTick == 102 && dragon.ViewRange == 13 &&
      !dragon.IsAnimal && dragon.StickMode && dragon.AntiPoison == 200 && dragon.UnParalysis && !dragon.FixedHideMode,
    "boss constructor preserves source defaults and separately samples attack and light ticks");
dragon.RecalculateAbilities();
Check(initHost.RecalculateCalls == 1 && dragon.StickMode && dragon.AntiPoison == 200 &&
      dragon.UnParalysis && !dragon.FixedHideMode,
    "boss recalculation restores its source-specific ability values");

var emptyHost = new TestHost([10, 11]);
var emptyDragon = new TFireDragon(emptyHost);
Check(!emptyDragon.AttackTarget() && emptyHost.TickReadCount == 2 && emptyHost.MonsterListReads == 0,
    "boss exits on no visible target before clock, monster-list, or random access");

var map = new object();
var nearTarget = new TestTarget { X = 12, Y = 1, Map = map };
var edgeHost = new TestHost([0, 0, 20_001, 20_002, 20_003])
{
    VisibleTargets = [nearTarget],
    MonsterObjects = [new TFireDragonGuard(new TestHost([])) { Map = map }]
};
edgeHost.RandomValues.Enqueue(0);
var edgeDragon = new TFireDragon(edgeHost) { Map = map, NextHitTime = int.MaxValue };
Check(!edgeDragon.AttackTarget() && edgeDragon.LightTick == 20_002 && edgeHost.MonsterListReads == 1 &&
      edgeHost.RandomBounds.SequenceEqual([6]) && edgeHost.TickReadCount == 5,
    "a target in view range may start guard lighting, then fail the shorter attack range");
Check(edgeHost.MonsterObjects[0] is TFireDragonGuard selectedGuard && selectedGuard.CanAttack && selectedGuard.IsLight &&
      selectedGuard.LightDuration == 3_000 && selectedGuard.SearchEnemyTick == 20_003,
    "six-member guard selection sets the final guard's attack and light state using a fresh tick");

var lightningTarget = new TestTarget { X = 4, Y = 5, Map = map };
var ringTarget = new TestTarget { X = 5, Y = 6, Map = map };
var ghostTarget = new TestTarget { X = 4, Y = 5, IsGhost = true, Map = map };
var deadTarget = new TestTarget { X = 4, Y = 5, IsDead = true, Map = map };
var improperTarget = new TestTarget { X = 4, Y = 5, Map = map };
var combatHost = new TestHost([0, 0, 20_001, 20_002, 20_003, 20_004, 20_005,
    20_010, 20_011, 20_012])
{
    VisibleTargets = [lightningTarget],
    MapObjects = [ringTarget, ghostTarget, deadTarget, improperTarget],
    IsProper = (_, target) => !ReferenceEquals(target, improperTarget)
};
combatHost.RandomValues.Enqueue(0); // Lightning branch.
combatHost.RandomValues.Enqueue(4); // DC2-DC1 draw.
combatHost.RandomValues.Enqueue(0); // Select visible target.
combatHost.RandomValues.Enqueue(1); // Fire-ring branch.
combatHost.RandomValues.Enqueue(2); // DC2-DC1 draw.
var combatDragon = new TFireDragon(combatHost)
    { Map = map, NextHitTime = 0, DcMin = 10, DcMax = 15 };
Check(combatDragon.AttackTarget() && combatHost.DelayMessages.Count == 1 &&
      combatHost.DelayMessages[0].Power == 15 && combatHost.DelayMessages[0].PackedPosition == ((ushort)4 | (5 << 16)) &&
      ReferenceEquals(combatDragon.CurrentTarget, lightningTarget),
    "lightning rolls the source upper endpoint, packs target coordinates, and may select the target");
Check(combatDragon.AttackTarget() && combatHost.MapQueries.Single() == (4, 5, 3) &&
      combatHost.TargetMessages.Single() is var focus && ReferenceEquals(focus.Recipient, lightningTarget) &&
      focus.Message == TFireDragon.FireDragonFocusEffect && focus.P1 == 0 && focus.P2 == 0 &&
      focus.P3 == 0 && focus.P4 == 83 && focus.Delay == 500,
    "boss fire-ring uses the current target for direction and emits its delayed focus message first");
Check(ringTarget.Messages.Single().Message == FireDragonMessages.MagStruck &&
      ringTarget.Messages.Single().P2 == 13 && combatHost.ActorMessages.Single() is var lighting &&
      lighting.Message == FireDragonMessages.Lighting && ReferenceEquals(lighting.Reference, lightningTarget) &&
      combatHost.RandomBounds.SequenceEqual([3, 5, 4, 3, 5]),
    "fire-ring filters dead, ghost, and improper targets, then reports a hit with source damage bounds");

var bossWrapHost = new TestHost([0, 0, 0, 5])
{
    VisibleTargets = [new TestTarget { X = 1, Y = 1 }]
};
var bossWrapDragon = new TFireDragon(bossWrapHost)
    { HitTick = uint.MaxValue - 10, NextHitTime = 15 };
Check(bossWrapDragon.AttackTarget() && bossWrapDragon.HitTick == uint.MaxValue - 10 &&
      bossWrapHost.RandomBounds.Count == 0,
    "boss hit cooldown at tick_diff's exact wrapped threshold does not attack early");

var guardWrapHost = new TestHost([5]);
var guardWrap = new TFireDragonGuard(guardWrapHost)
    { HitTick = uint.MaxValue - 10, NextHitTime = 15 };
Check(!guardWrap.AttackTarget() && guardWrap.HitTick == uint.MaxValue - 10 &&
      guardWrapHost.RandomBounds.Count == 0,
    "guard hit cooldown at tick_diff's exact wrapped threshold does not attack early");

var bossWalkWrapHost = new TestHost([0, 0, 5, 5]);
var bossWalkWrap = new TFireDragon(bossWalkWrapHost)
{
    WalkTick = uint.MaxValue - 10,
    SearchEnemyTick = 5,
    WalkSpeed = 15
};
bossWalkWrap.Run();
Check(bossWalkWrap.WalkTick == uint.MaxValue - 10 && bossWalkWrapHost.TickReadCount == 4,
    "boss walk cooldown at tick_diff's exact wrapped threshold does not run early");

var guardWalkWrapHost = new TestHost([5]);
var guardWalkWrap = new TFireDragonGuard(guardWalkWrapHost)
    { WalkTick = uint.MaxValue - 10, WalkSpeed = 15 };
guardWalkWrap.Run();
Check(guardWalkWrap.WalkTick == uint.MaxValue - 10 && guardWalkWrapHost.TickReadCount == 1,
    "guard walk cooldown at tick_diff's exact wrapped threshold does not run early");

var guardHost = new TestHost([1, 2]) { MapObjects = [] };
guardHost.RandomValues.Enqueue(4);
var guard = new TFireDragonGuard(guardHost)
    { DcMin = 10, DcMax = 15, AttackCoordinates = "10,20|30\t40|,5|x,20|" };
Check(guard.StoneMode && !guard.IsAnimal && guard.StickMode && guard.AntiPoison == 200 && guard.UnParalysis &&
      guard.LightDuration == 2_500 && guard.AttackTarget(),
    "guard constructor and cooldown preserve source defaults");
Check(guardHost.FireEvents.Select(e => (e.X, e.Y)).SequenceEqual([(10, 20), (30, 40), (5, 0), (0, 20)]) &&
      guardHost.FireEvents.All(e => e.EventType == FireDragonMessages.FireDragonEvent && e.Duration == 4_000 && e.Damage == 0) &&
      guardHost.RandomBounds.SequenceEqual([5]),
    "guard parses every nonempty coordinate, rolls power once, and emits each source fire event");
guard.RecalculateAbilities();
Check(guardHost.RecalculateCalls == 1 && guard.StoneMode && !guard.IsAnimal && guard.StickMode &&
      guard.AntiPoison == 200 && guard.UnParalysis,
    "guard recalculation restores its source-specific ability values");

var guardRunHost = new TestHost([3_001, 3_002, 4_000, 4_001, 5_000, 5_001]);
guardRunHost.RandomValues.Enqueue(0);
var guardRun = new TFireDragonGuard(guardRunHost)
{
    WalkSpeed = 0,
    IsLight = true,
    CanAttack = true,
    SearchEnemyTick = 0,
    LightDuration = 2_500,
    AttackCoordinates = "1,2|3,4"
};
guardRun.Run();
Check(!guardRun.IsLight && !guardRun.CanAttack && guardRun.LightDuration == 2_500 &&
      guardRun.SearchEnemyTick == 4_001 && guardRunHost.FireEvents.Count == 2 && guardRunHost.BaseRuns == 1,
    "guard run expires the light, resets its duration, attacks configured tiles, then runs the base once");

var bossRunHost = new TestHost([0, 0, 1_001, 1_005, 2_001, 2_003, 4_001, 10_001, 10_006]);
var bossRun = new TFireDragon(bossRunHost) { WalkSpeed = 0 };
bossRun.Run();
Check(bossRunHost.SearchCalls == 1 && bossRunHost.ClearedVisibleActors == 1 && bossRun.AttackTick == 10_006 &&
      bossRun.SearchEnemyTick == 1_005 && bossRun.WalkTick == 2_003 && bossRunHost.BaseRuns == 1,
    "boss run searches, clears stale visible actors after ten seconds, and invokes base Run once");

Console.WriteLine("Wave37/009 ObjFireDragon parity checks passed.");

sealed class TestHost(IEnumerable<uint> ticks) : IObjFireDragonHost
{
    private readonly Queue<uint> _ticks = new(ticks);
    public List<IFireDragonTarget?> VisibleTargets { get; init; } = [];
    public List<IFireDragonTarget?> MonsterObjects { get; init; } = [];
    public List<IFireDragonTarget?> MapObjects { get; init; } = [];
    public Func<IFireDragonActor, IFireDragonTarget, bool> IsProper { get; init; } = (_, _) => true;
    public Queue<int> RandomValues { get; } = new();
    public List<int> RandomBounds { get; } = [];
    public List<(IFireDragonTarget Recipient, int Message, int P1, int P2, int P3, int P4, string Text, int Delay)> TargetMessages { get; } = [];
    public List<(IFireDragonActor Source, int Message, int P1, int P2, int P3, object? Reference, string Text, int Delay)> ActorMessages { get; } = [];
    public List<(int Power, int PackedPosition, int AttackType, IFireDragonTarget Target, string Text, int Delay)> DelayMessages { get; } = [];
    public List<(int X, int Y, int Range)> MapQueries { get; } = [];
    public List<(int X, int Y, int EventType, int Duration, int Damage)> FireEvents { get; } = [];
    public int TickReadCount { get; private set; }
    public int MonsterListReads { get; private set; }
    public int SearchCalls { get; private set; }
    public int ClearedVisibleActors { get; private set; }
    public int BaseRuns { get; private set; }
    public int RecalculateCalls { get; private set; }

    public uint GetTickCount()
    {
        if (_ticks.Count == 0)
            throw new InvalidOperationException("Unexpected production clock read.");
        TickReadCount++;
        return _ticks.Dequeue();
    }

    public int NextRandom(int exclusiveUpperBound)
    {
        RandomBounds.Add(exclusiveUpperBound);
        int value = RandomValues.Count == 0 ? 0 : RandomValues.Dequeue();
        if (exclusiveUpperBound > 0 && (value < 0 || value >= exclusiveUpperBound))
            throw new InvalidOperationException("Fake random value is outside the requested range.");
        return value;
    }

    public int GetNextDirection(int fromX, int fromY, int toX, int toY) => 7;
    public bool IsProperTarget(IFireDragonActor attacker, IFireDragonTarget target) => IsProper(attacker, target);
    public IReadOnlyList<IFireDragonVisibleActor?> GetVisibleActors(IFireDragonActor owner) =>
        VisibleTargets.Select(target => target is null ? null : new TestVisibleActor(target)).ToArray();
    public IReadOnlyList<IFireDragonTarget?> GetMonsterObjects()
    {
        MonsterListReads++;
        return MonsterObjects.ToArray();
    }
    public IReadOnlyList<IFireDragonTarget?> GetMapBaseObjects(IFireDragonActor owner, int x, int y, int range)
    {
        MapQueries.Add((x, y, range));
        return MapObjects.ToArray();
    }
    public void SetTarget(IFireDragonActor owner, IFireDragonTarget target) { }
    public void SendMessage(IFireDragonTarget recipient, IFireDragonActor source,
        int message, int p1, int p2, int p3, int p4, string text) =>
        ((TestTarget)recipient).Messages.Add((message, p1, p2, p3, p4, text));
    public void SendReferenceMessage(IFireDragonActor source, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) =>
        ActorMessages.Add((source, message, p1, p2, p3, reference, text, delay));
    public void SendTargetReferenceMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3,
        object? reference, string text, int delay = 0) { }
    public void SendTargetMessage(IFireDragonTarget recipient, int message, int p1, int p2, int p3, int p4,
        string text, int delay = 0) => TargetMessages.Add((recipient, message, p1, p2, p3, p4, text, delay));
    public void SendAttackMessage(IFireDragonActor owner, int message, int direction, int x, int y) { }
    public void SendDelayMessage(IFireDragonActor owner, int message, int power, int packedPosition,
        int attackType, IFireDragonTarget target, string text, int delay)
    {
        DelayMessages.Add((power, packedPosition, attackType, target, text, delay));
    }
    public void AddFireBurnEvent(IFireDragonActor owner, int x, int y, int eventType, int duration, int damage) =>
        FireEvents.Add((x, y, eventType, duration, damage));
    public void SearchTarget(FireDragonMonster monster) => SearchCalls++;
    public void SearchTarget(IFireDragonActor owner) => SearchCalls++;
    public void ClearVisibleActors(IFireDragonActor owner) => ClearedVisibleActors++;
    public void RunBase(IFireDragonActor actor) => BaseRuns++;
    public void RecalculateBaseAbility(IFireDragonActor actor) => RecalculateCalls++;
    public void LogException(string message) => throw new InvalidOperationException(message);
}

sealed class TestVisibleActor(IFireDragonTarget target) : IFireDragonVisibleActor
{
    public IFireDragonTarget? BaseObject { get; } = target;
}

sealed class TestTarget : IFireDragonTarget
{
    public int X { get; init; }
    public int Y { get; init; }
    public bool IsDead { get; init; }
    public bool IsGhost { get; init; }
    public object? Map { get; init; }
    public List<(int Message, int P1, int P2, int P3, int P4, string Text)> Messages { get; } = [];
    public void SendMessage(IFireDragonActor source, int message, int p1, int p2, int p3, int p4, string text) =>
        Messages.Add((message, p1, p2, p3, p4, text));
}
