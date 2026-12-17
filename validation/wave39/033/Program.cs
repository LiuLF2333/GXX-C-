using System.Text.RegularExpressions;
using Axe = GameOfGeeM2.CSharp.M2Engine.AxeMonsterBehavior;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static Axe.Actor Target(
    string name,
    int x,
    int y,
    object? environment = null,
    bool dead = false,
    bool hidden = false,
    bool safe = false,
    bool ghost = false)
    => new(
        x,
        y,
        IsDead: dead,
        IsHidden: hidden,
        IsInSafeZone: safe,
        Environment: environment,
        IsGhost: ghost,
        Name: name);

static Axe.RunState NewRunState(
    int x = 0,
    int y = 0,
    Axe.Actor? target = null,
    int targetX = -1,
    int targetY = -1,
    uint searchTick = 0,
    uint walkTick = 0,
    int walkSpeed = 100,
    int walkDelay = 0,
    byte direction = 4,
    bool dead = false,
    bool disabled = false,
    bool ghost = false,
    bool canMove = true,
    bool coolEye = false,
    uint targetFocusTick = 0,
    uint setTargetCretTick = 0,
    string? requiredTargetName = null)
    => new(
        x,
        y,
        target,
        targetX,
        targetY,
        searchTick,
        walkTick,
        walkSpeed,
        walkDelay,
        direction,
        dead,
        disabled,
        ghost,
        canMove,
        coolEye,
        targetFocusTick,
        setTargetCretTick,
        requiredTargetName);

static Axe.RunResult ExecuteWalkGate(
    FakeMap map,
    int x,
    int y,
    Axe.Actor target,
    int random0To2,
    byte direction = 4)
{
    // Search gate closed (5000 - 5000 < 3000), then walk gate opens
    // (tick_diff(0, 5001) > 0 + 5).
    var host = new FakeHost(map, [5000, 5001]);
    var state = NewRunState(
        x: x,
        y: y,
        target: target,
        searchTick: 5000,
        walkTick: 0,
        walkSpeed: 0,
        walkDelay: 5,
        direction: direction);
    return Axe.Run(state, [], random0To2, host);
}

// ---------------------------------------------------------------------------
// Delphi source and compiler-configuration anchors.
// ---------------------------------------------------------------------------

string unitSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjAxeMon.pas"));
string cfgSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));

Check(Regex.IsMatch(cfgSource, @"(?m)^-\$Q-\s*$"), "M2Server.cfg disables overflow checks (-$Q-)");
Check(Regex.IsMatch(cfgSource, @"(?m)^-\$R-\s*$"), "M2Server.cfg disables range checks (-$R-)");
Check(Regex.IsMatch(cfgSource, @"(?m)^-\$B-\s*$"), "M2Server.cfg uses short-circuit boolean evaluation (-$B-)");

Check(Regex.IsMatch(
    unitSource,
    @"if\s*\(MyGetTickCount\s*-\s*m_dwSearchEnemyTick\)\s*>=\s*3000\s*then\s*begin\s*m_dwSearchEnemyTick\s*:=\s*MyGetTickCount\(\)",
    RegexOptions.IgnoreCase | RegexOptions.Singleline),
    "search gate samples the clock for the interval check and again when storing the tick");
Check(Regex.IsMatch(
    unitSource,
    @"if\s+tick_diff\(m_dwHitTick,\s*MyGetTickCount\)\s*>\s*m_nNextHitTime\s*\+\s*m_nHitDelay",
    RegexOptions.IgnoreCase),
    "attack gate compares tick_diff to NextHitTime + HitDelay");
Check(Regex.IsMatch(
    unitSource,
    @"if\s*\(m_nAttackMax\s*-\s*1\)\s*>\s*m_nAttackCount",
    RegexOptions.IgnoreCase),
    "volley slot test uses m_nAttackMax - 1");
Check(Regex.IsMatch(
    unitSource,
    @"if\s*\(tick_diff\(m_dwWalkTick,\s*MyGetTickCount\)\s*>\s*m_nWalkSpeed\s*\+\s*m_nWalkDelay\)\s*and\s*\(m_TargetCret\s*<>\s*nil\)\s*then\s*begin\s*m_nWalkDelay\s*:=\s*0;",
    RegexOptions.IgnoreCase | RegexOptions.Singleline),
    "walk gate resets m_nWalkDelay immediately after the tick/target gate");
Check(Regex.IsMatch(unitSource, @"GetBackPosition\(m_nTargetX,\s*m_nTargetY\)", RegexOptions.IgnoreCase),
    "walk branch calls GetBackPosition with m_nTargetX/m_nTargetY var parameters");
Check(Regex.IsMatch(unitSource, @"SetTargetXY\(m_TargetCret\.m_nCurrX,\s*m_TargetCret\.m_nCurrY\)", RegexOptions.IgnoreCase),
    "out-of-window same-map chase updates target coordinates");
Check(Regex.IsMatch(unitSource, @"DelTargetCreat\(\)", RegexOptions.IgnoreCase),
    "cross-map chase clears the current target");
Check(!Regex.IsMatch(unitSource, @"\b(?:Drop\w*|MonGetRandomItems)\b", RegexOptions.IgnoreCase),
    "ObjAxeMon.pas owns no drop/rate logic; drops belong to inherited TBaseObject.Die");

// ---------------------------------------------------------------------------
// Profiles from the three Delphi constructors.
// ---------------------------------------------------------------------------

Check(Axe.Profile.DualAxe == new Axe.Profile(5, 250, 3000, 2, 87), "TDualAxeMonster profile");
Check(Axe.Profile.ThornDark == new Axe.Profile(5, 250, 3000, 3, 93), "TThornDarkMonster profile");
Check(Axe.Profile.Archer == new Axe.Profile(5, 250, 3000, 6, 104), "TArcherMonster profile");

// ---------------------------------------------------------------------------
// tick_diff parity, including the missing +1 in the wrap branch.
// ---------------------------------------------------------------------------

Check(Axe.TickDiff(10, 20) == 10, "tick_diff normal forward interval");
Check(Axe.TickDiff(10, 10) == 0, "tick_diff equal ticks");
Check(Axe.TickDiff(0, uint.MaxValue) == uint.MaxValue, "tick_diff forward full range");
Check(Axe.TickDiff(uint.MaxValue - 5, 3) == 8, "tick_diff wrap branch omits +1");
Check(Axe.TickDiff(10, 9) == uint.MaxValue - 10 + 9, "tick_diff wrap branch backwards by one");
Check(Axe.TickDiff(uint.MaxValue, 0) == 0, "tick_diff(MaxValue, 0) wraps to 0 without +1");

// ---------------------------------------------------------------------------
// SearchTarget: guards, interval rollover, callback order, distance math.
// ---------------------------------------------------------------------------

var guardState = new Axe.SearchState(0, 0, 1000);
foreach (var (state, name) in new (Axe.SearchState, string)[]
{
    (guardState with { IsDead = true }, "dead"),
    (guardState with { IsDisabled = true }, "bo558 disabled"),
    (guardState with { IsGhost = true }, "ghost"),
    (guardState with { CanMove = false }, "cannot move")
})
{
    int reads = 0;
    var guardResult = Axe.SearchTarget(
        state,
        [new(Target("t", 1, 1))],
        () => { reads++; return 4000; },
        _ => true);
    Check(!guardResult.Searched && guardResult.Target is null &&
          guardResult.LastSearchTick == 1000 && reads == 0,
        $"search guard skips {name} before clock access");
}

int earlyReads = 0;
var earlySearch = Axe.SearchTarget(
    guardState,
    [],
    () => { earlyReads++; return 3999; },
    _ => true);
Check(!earlySearch.Searched && earlyReads == 1 && earlySearch.LastSearchTick == 1000,
    "search interval 2999 closes after one clock read");

uint[] dueTicks = [4000, 4007];
int dueIndex = 0;
var dueSearch = Axe.SearchTarget(
    guardState,
    [],
    () => dueTicks[dueIndex++],
    _ => true);
Check(dueSearch.Searched && dueIndex == 2 && dueSearch.LastSearchTick == 4007 &&
      dueSearch.Target is null,
    "search interval 3000 opens and stores the second clock read");

uint[] rolloverTicks = [2999, 777];
int rolloverIndex = 0;
var rolloverSearch = Axe.SearchTarget(
    guardState with { LastSearchTick = uint.MaxValue },
    [],
    () => rolloverTicks[rolloverIndex++],
    _ => true);
Check(rolloverSearch.Searched && rolloverIndex == 2 && rolloverSearch.LastSearchTick == 777,
    "unsigned search interval wraps across uint.MaxValue to exactly 3000");

var deadActor = Target("dead", 0, 0, dead: true);
var hiddenActor = Target("hidden", 0, 1, hidden: true);
var visibleActor = Target("visible", 1, 0);
var tieActor = Target("tie", 0, 1);
var properCalls = new List<Axe.Actor>();
var filteredSearch = Axe.SearchTarget(
    guardState,
    [null, new(null), new(deadActor), new(hiddenActor), new(visibleActor)],
    4000,
    actor =>
    {
        properCalls.Add(actor);
        return true;
    });
Check(ReferenceEquals(filteredSearch.Target, visibleActor),
    "search skips dead/hidden entries and keeps the nearest visible actor");
Check(properCalls.Count == 2 &&
      ReferenceEquals(properCalls[0], hiddenActor) &&
      ReferenceEquals(properCalls[1], visibleActor),
    "search calls IsProperTarget for hidden actors before the CoolEye filter and skips dead actors");

var coolEyeSearch = Axe.SearchTarget(
    guardState with { CoolEye = true },
    [new(null), new(hiddenActor)],
    4000,
    _ => true);
Check(ReferenceEquals(coolEyeSearch.Target, hiddenActor), "CoolEye admits hidden targets");

var tieSearch = Axe.SearchTarget(
    guardState,
    [new(visibleActor), new(tieActor)],
    4000,
    _ => true);
Check(ReferenceEquals(tieSearch.Target, visibleActor), "equal Manhattan distances keep the first actor");

var notProper = Axe.SearchTarget(guardState, [new(visibleActor)], 4000, _ => false);
Check(notProper.Searched && notProper.Target is null, "IsProperTarget false excludes an actor");

var distance9999 = Target("d9999", 9999, 0);
var distance9998 = Target("d9998", 9998, 0);
Check(Axe.SearchTarget(guardState, [new(distance9999)], 4000, _ => true).Target is null,
    "distance 9999 is excluded by the strict < 9999 sentinel");
Check(ReferenceEquals(
        Axe.SearchTarget(guardState, [new(distance9998)], 4000, _ => true).Target,
        distance9998),
    "distance 9998 is selected");

var zeroActor = Target("zero", 0, 0);
var negativeDistanceActor = Target("negative", int.MinValue, 0);
var negativeWins = Axe.SearchTarget(
    guardState,
    [new(zeroActor), new(negativeDistanceActor)],
    4000,
    _ => true);
Check(ReferenceEquals(negativeWins.Target, negativeDistanceActor),
    "wrapped negative Manhattan distance is below 9999 and beats distance zero");

var extremeCornerActor = Target("extreme-corner", int.MinValue, int.MinValue);
var wrappedZeroTie = Axe.SearchTarget(
    guardState,
    [new(extremeCornerActor), new(zeroActor)],
    4000,
    _ => true);
Check(ReferenceEquals(wrappedZeroTie.Target, extremeCornerActor),
    "Abs(MinValue)+Abs(MinValue) wraps to zero and ties keep the first actor");

// Model the literal Delphi Manhattan expression over 7^4 extreme combinations.
int[] extremeCoordinates =
[
    int.MinValue, int.MinValue + 1, -1, 0, 1, int.MaxValue - 1, int.MaxValue
];
foreach (int sx in extremeCoordinates)
foreach (int sy in extremeCoordinates)
foreach (int ax in extremeCoordinates)
foreach (int ay in extremeCoordinates)
{
    int modelDistance = unchecked(
        DelphiAbs(unchecked(sx - ax)) +
        DelphiAbs(unchecked(sy - ay)));
    var modelState = new Axe.SearchState(sx, sy, 0);
    var modelActor = Target("model", ax, ay);
    var modelResult = Axe.SearchTarget(modelState, [new(modelActor)], 4000, _ => true);
    Check((modelResult.Target is not null) == (modelDistance < 9999),
        $"search model mismatch at ({sx},{sy}) -> ({ax},{ay}) distance={modelDistance}");
}

// ---------------------------------------------------------------------------
// AttackTarget: fake map/host, clock samples, 32-bit wrap, ranges and state.
// ---------------------------------------------------------------------------

var attackEnv = new object();
var defaultTarget = Target("default-target", 4, 4, attackEnv);
var baselineAttack = new Axe.AttackState(
    defaultTarget,
    X: 0,
    Y: 0,
    Environment: attackEnv,
    HitTick: 100,
    NextHitTime: 50,
    HitDelay: 3,
    AttackCount: 0,
    AttackMax: 2,
    TargetFocusTick: 77,
    Direction: 6);

var nilEvents = new List<string>();
var nilMap = new FakeMap(nilEvents);
var nilHost = new FakeHost(nilMap, [999], nilEvents);
var nilResult = Axe.AttackTarget(baselineAttack with { Target = null }, nilHost, 0);
Check(!nilResult.Handled && nilResult.Action == Axe.AttackAction.None &&
      nilResult.State == (baselineAttack with { Target = null }) &&
      nilHost.TickReads.Count == 0 && nilMap.CanFlyCalls.Count == 0 &&
      nilEvents.Count == 0,
    "nil target exits before any clock/CanFly call");

var safeEvents = new List<string>();
var safeMap = new FakeMap(safeEvents);
var safeHost = new FakeHost(safeMap, [999], safeEvents);
var safeResult = Axe.AttackTarget(
    baselineAttack with { Target = defaultTarget with { IsInSafeZone = true } },
    safeHost,
    0);
Check(!safeResult.Handled && safeHost.TickReads.Count == 0 &&
      safeMap.CanFlyCalls.Count == 0 && safeEvents.Count == 0,
    "safe-zone target exits before any clock/CanFly call");

var closedMap = new FakeMap();
var closedHost = new FakeHost(closedMap, [153]);
var closedResult = Axe.AttackTarget(baselineAttack, closedHost, 0);
Check(!closedResult.Handled && closedResult.State == baselineAttack &&
      closedHost.TickReads.Count == 1 && closedMap.CanFlyCalls.Count == 0,
    "hit gate is strict: diff 53 <= 50 + 3 closes after one clock sample");

var launchEvents = new List<string>();
var launchMap = new FakeMap(launchEvents);
var launchHost = new FakeHost(launchMap, [154, 155, 158], launchEvents);
var launchResult = Axe.AttackTarget(
    baselineAttack,
    launchHost,
    2,
    (sx, sy, tx, ty) =>
    {
        launchEvents.Add("direction");
        return Axe.GetNextDirection(sx, sy, tx, ty);
    });
Check(launchResult.Handled && launchResult.Action == Axe.AttackAction.LaunchFlyAxe &&
      launchResult.Direction == 3 && launchResult.State.Direction == 3,
    "available in-range volley launches with GetNextDirection(0,0 -> 4,4) = 3");
Check(launchResult.State.HitTick == 155 && launchResult.State.HitDelay == 0 &&
      launchResult.State.AttackCount == 1 && launchResult.State.TargetFocusTick == 158,
    "attack stores HitTick, clears HitDelay, increments count, and stores focus tick");
Check(launchEvents.SequenceEqual(
        ["tick:154", "tick:155", "tick:158", "canfly:0,0->4,4", "direction"]),
    "attack samples gate/HitTick/focus, then calls CanFly, then chooses direction");

var noFlyEvents = new List<string>();
var noFlyMap = new FakeMap(noFlyEvents) { CanFlyResult = (_, _, _, _) => false };
var noFlyHost = new FakeHost(noFlyMap, [154, 155, 158], noFlyEvents);
var noFlyResult = Axe.AttackTarget(
    baselineAttack,
    noFlyHost,
    2,
    (_, _, _, _) =>
    {
        noFlyEvents.Add("direction");
        return 7;
    });
Check(noFlyResult.Handled && noFlyResult.Action == Axe.AttackAction.None &&
      noFlyResult.State.Direction == baselineAttack.Direction &&
      noFlyResult.State.AttackCount == 1 && noFlyResult.State.TargetFocusTick == 158 &&
      noFlyResult.Direction == 0,
    "CanFly false still consumes the volley slot but leaves direction unchanged");
Check(noFlyEvents.SequenceEqual(["tick:154", "tick:155", "tick:158", "canfly:0,0->4,4"]),
    "direction callback is not invoked when CanFly returns false");

var exhaustedState = baselineAttack with { AttackCount = 1 };
var resetMap = new FakeMap();
var resetHost = new FakeHost(resetMap, [154, 155]);
var resetResult = Axe.AttackTarget(exhaustedState, resetHost, 0);
Check(resetResult.Handled && resetResult.Action == Axe.AttackAction.None &&
      resetResult.State.AttackCount == 0 && resetResult.State.TargetFocusTick == 77 &&
      resetResult.State.HitTick == 155 && resetHost.TickReads.Count == 2 &&
      resetMap.CanFlyCalls.Count == 0,
    "exhausted volley with random 0 resets count after two clock samples and skips focus/CanFly");

var keepMap = new FakeMap();
var keepHost = new FakeHost(keepMap, [154, 155]);
var keepResult = Axe.AttackTarget(exhaustedState, keepHost, 1);
Check(keepResult.Handled && keepResult.State.AttackCount == 1 &&
      keepResult.State.TargetFocusTick == 77 && keepHost.TickReads.Count == 2 &&
      keepMap.CanFlyCalls.Count == 0,
    "exhausted volley with nonzero random keeps count");

// NextHitTime + HitDelay wraps as Int32 before the Cardinal/Integer comparison
// is widened to Int64 (verified against dcc32 W1023 behavior).
var thresholdWrapMap = new FakeMap();
var thresholdWrapState = baselineAttack with
{
    HitTick = 0,
    NextHitTime = int.MaxValue,
    HitDelay = 1
};
var thresholdWrapHost = new FakeHost(thresholdWrapMap, [10, 11, 12]);
var thresholdWrapResult = Axe.AttackTarget(thresholdWrapState, thresholdWrapHost, 2);
Check(thresholdWrapResult.Handled &&
      thresholdWrapResult.Action == Axe.AttackAction.LaunchFlyAxe &&
      thresholdWrapHost.TickReads.Count == 3 &&
      thresholdWrapResult.State.HitTick == 11 &&
      thresholdWrapResult.State.TargetFocusTick == 12,
    "Int32.MaxValue + 1 wraps to Low(Integer), so diff 10 opens the hit gate");

var widenedTickMap = new FakeMap();
var widenedTickState = baselineAttack with
{
    HitTick = 5,
    NextHitTime = int.MaxValue,
    HitDelay = 0
};
var widenedTickHost = new FakeHost(widenedTickMap, [3, 4, 5]);
var widenedTickResult = Axe.AttackTarget(widenedTickState, widenedTickHost, 2);
Check(widenedTickResult.Handled && widenedTickHost.TickReads.Count == 3,
    "tick_diff wrap value 4294967293 is widened to Int64 and exceeds Int32.MaxValue");

var wrappedEdgeState = baselineAttack with
{
    HitTick = uint.MaxValue - 5,
    NextHitTime = 8,
    HitDelay = 0
};
var wrappedEdgeHost = new FakeHost(new FakeMap(), [3]);
var wrappedEdgeResult = Axe.AttackTarget(wrappedEdgeState, wrappedEdgeHost, 2);
Check(!wrappedEdgeResult.Handled && wrappedEdgeHost.TickReads.Count == 1,
    "tick_diff wrap edge returns 8, so 8 > 8 closes the hit gate");
var wrappedEdgeOpenHost = new FakeHost(new FakeMap(), [3, 4, 5]);
var wrappedEdgeOpenResult = Axe.AttackTarget(
    wrappedEdgeState with { NextHitTime = 7 },
    wrappedEdgeOpenHost,
    2);
Check(wrappedEdgeOpenResult.Handled && wrappedEdgeOpenHost.TickReads.Count == 3,
    "wrapped tick_diff 8 opens against threshold 7");

var maxWrapState = baselineAttack with
{
    HitTick = 0,
    NextHitTime = -1,
    HitDelay = 0,
    AttackCount = 0,
    AttackMax = int.MinValue
};
var maxWrapMap = new FakeMap();
var maxWrapHost = new FakeHost(maxWrapMap, [0, 1, 2]);
var maxWrapResult = Axe.AttackTarget(maxWrapState, maxWrapHost, 2);
Check(maxWrapResult.Handled && maxWrapResult.Action == Axe.AttackAction.LaunchFlyAxe &&
      maxWrapResult.State.AttackCount == 1 && maxWrapHost.TickReads.Count == 3,
    "AttackMax Low(Integer) minus 1 wraps to Int32.MaxValue and opens a volley slot");
var maxExhaustMap = new FakeMap();
var maxExhaustHost = new FakeHost(maxExhaustMap, [0, 1]);
var maxExhaustResult = Axe.AttackTarget(
    maxWrapState with { AttackCount = int.MaxValue },
    maxExhaustHost,
    0);
Check(maxExhaustResult.Handled && maxExhaustResult.State.AttackCount == 0 &&
      maxExhaustHost.TickReads.Count == 2 && maxExhaustMap.CanFlyCalls.Count == 0,
    "wrapped AttackMax-1 == Int32.MaxValue is not greater than count Int32.MaxValue");

var rangeEnv = new object();
var rangeState = new Axe.AttackState(
    Target("range", 8, 0, rangeEnv),
    X: 0,
    Y: 0,
    Environment: rangeEnv,
    HitTick: 0,
    NextHitTime: -1,
    HitDelay: 0,
    AttackCount: 0,
    AttackMax: 2,
    TargetFocusTick: 0,
    TargetX: 50,
    TargetY: 60);

var in7State = rangeState with { Target = Target("in7", 7, 7, rangeEnv) };
var in7Map = new FakeMap();
var in7Host = new FakeHost(in7Map, [0, 1, 2]);
var in7Result = Axe.AttackTarget(in7State, in7Host, 2);
Check(in7Result.Handled && in7Result.Action == Axe.AttackAction.LaunchFlyAxe &&
      in7Host.TickReads.Count == 3 && in7Map.CanFlyCalls.Count == 1,
    "dx=7, dy=7 is inside the attack window");

var out7Map = new FakeMap();
var out7Host = new FakeHost(out7Map, [0, 1]);
var out7Result = Axe.AttackTarget(rangeState, out7Host, 2);
Check(!out7Result.Handled &&
      out7Result.Action == Axe.AttackAction.MoveTowardTarget &&
      out7Result.State.TargetX == 8 && out7Result.State.TargetY == 0 &&
      ReferenceEquals(out7Result.State.Target, rangeState.Target) &&
      out7Result.State.HitTick == 1 && out7Result.State.HitDelay == 0 &&
      out7Result.State.AttackCount == 0 && out7Result.State.TargetFocusTick == 0 &&
      out7Host.TickReads.Count == 2 && out7Map.CanFlyCalls.Count == 0,
    "dx=8 exits attack window, samples two ticks, and calls SetTargetXY(8,0)");

var in11State = rangeState with { Target = Target("in11", 11, 11, rangeEnv) };
var in11Result = Axe.AttackTarget(in11State, new FakeHost(new FakeMap(), [0, 1]), 2);
Check(in11Result.Action == Axe.AttackAction.MoveTowardTarget &&
      in11Result.State.TargetX == 11 && in11Result.State.TargetY == 11,
    "dx=11, dy=11 is inside the chase window");

var out11Target = Target("out11", 12, 0, rangeEnv);
var out11State = rangeState with { Target = out11Target };
var out11Result = Axe.AttackTarget(out11State, new FakeHost(new FakeMap(), [0, 1]), 2);
Check(out11Result.Action == Axe.AttackAction.None &&
      out11Result.State.TargetX == 50 && out11Result.State.TargetY == 60 &&
      ReferenceEquals(out11Result.State.Target, out11Target) &&
      out11Result.State.HitTick == 1 && out11Result.State.HitDelay == 0,
    "dx=12 retains target and old target coordinates after opening the hit gate");

var in7ExtremeTarget = Target("extreme7", int.MinValue, 0, rangeEnv);
var in7ExtremeResult = Axe.AttackTarget(
    rangeState with { Target = in7ExtremeTarget },
    new FakeHost(new FakeMap(), [0, 1, 2]),
    2);
Check(in7ExtremeResult.Handled && in7ExtremeResult.Action == Axe.AttackAction.LaunchFlyAxe,
    "Abs(0 - Int32.MinValue) wraps to Low(Integer), which satisfies <= 7");

var mixedExtremeTarget = Target("mixed-extreme", int.MinValue, 8, rangeEnv);
var mixedExtremeResult = Axe.AttackTarget(
    rangeState with { Target = mixedExtremeTarget },
    new FakeHost(new FakeMap(), [0, 1]),
    2);
Check(mixedExtremeResult.Action == Axe.AttackAction.MoveTowardTarget &&
      mixedExtremeResult.State.TargetX == int.MinValue &&
      mixedExtremeResult.State.TargetY == 8,
    "wrapped negative dx passes the 11-tile move check while dy=8 fails the 7-tile attack check");

var otherAttackEnv = new object();
var crossMapTarget = Target("cross-map", 8, 0, otherAttackEnv);
var crossMapResult = Axe.AttackTarget(
    rangeState with { Target = crossMapTarget },
    new FakeHost(new FakeMap(), [0, 1]),
    2);
Check(!crossMapResult.Handled && crossMapResult.Action == Axe.AttackAction.DeleteTarget &&
      crossMapResult.State.Target is null &&
      crossMapResult.State.TargetX == 50 && crossMapResult.State.TargetY == 60 &&
      crossMapResult.State.HitTick == 1 && crossMapResult.State.HitDelay == 0 &&
      crossMapResult.State.TargetFocusTick == 0,
    "different environment calls DelTargetCreat, clearing Target but not target coordinates");

var crossMapCloseTarget = Target("cross-map-close", 1, 1, otherAttackEnv);
var crossMapCloseResult = Axe.AttackTarget(
    rangeState with { Target = crossMapCloseTarget },
    new FakeHost(new FakeMap(), [0, 1, 2]),
    2);
Check(crossMapCloseResult.Handled &&
      crossMapCloseResult.Action == Axe.AttackAction.LaunchFlyAxe,
    "in-range attack reaches FlyAxeAttack before comparing environments");

// Existing legacy overloads remain source-compatible and behavior-compatible.
var legacyNow = Axe.AttackTarget(baselineAttack, 153, 0, true);
Check(!legacyNow.Handled && legacyNow.State == baselineAttack,
    "legacy uint-now AttackTarget overload remains compatible");
var legacyTicks = new Queue<uint>([154, 155, 158]);
var legacyFunc = Axe.AttackTarget(baselineAttack, () => legacyTicks.Dequeue(), 2, true);
Check(legacyFunc.Handled && legacyFunc.State.AttackCount == 1 &&
      legacyTicks.Count == 0,
    "legacy readTick AttackTarget overload remains compatible");
var legacyNoFly = Axe.AttackTarget(baselineAttack, 154, 2, false);
Check(legacyNoFly.Handled && legacyNoFly.State.AttackCount == 1 &&
      legacyNoFly.State.Direction == baselineAttack.Direction,
    "legacy bool CanFly overload preserves in-range handled behavior");

// Model the wrapped-sum widening rule over an adversarial matrix.
var gateEdges = new (uint HitTick, uint GateTick)[]
{
    (0, 0),
    (0, 10),
    (uint.MaxValue - 5, 3),
    (5, 3),
    (10, 9)
};
int[] nextHitTimes = [int.MinValue, -1, 0, int.MaxValue];
int[] hitDelays = [-1, 0, 1];
foreach (var (hitTick, gateTick) in gateEdges)
foreach (int nextHitTime in nextHitTimes)
foreach (int hitDelay in hitDelays)
{
    int rawThreshold = unchecked(nextHitTime + hitDelay);
    bool expectedOpen = (long)Axe.TickDiff(hitTick, gateTick) > rawThreshold;
    var matrixState = baselineAttack with
    {
        HitTick = hitTick,
        NextHitTime = nextHitTime,
        HitDelay = hitDelay,
        AttackCount = 0,
        AttackMax = 2
    };
    var matrixHost = new FakeHost(new FakeMap(), [gateTick, 1, 2]);
    var matrixResult = Axe.AttackTarget(matrixState, matrixHost, 2);
    Check(matrixResult.Handled == expectedOpen &&
          matrixHost.TickReads.Count == (expectedOpen ? 3 : 1),
        $"hit gate model mismatch hit={hitTick} gate={gateTick} next={nextHitTime} delay={hitDelay}");
}

// ---------------------------------------------------------------------------
// ShouldChooseBackPosition legacy helper and 32-bit walk boundaries.
// ---------------------------------------------------------------------------

Check(Axe.ShouldChooseBackPosition(100, 100, 104, 100, 10, 111, 100, 0, 2),
    "distance four repositions after walk deadline");
Check(Axe.ShouldChooseBackPosition(100, 100, 102, 102, 10, 111, 100, 0, 0),
    "distance two uses random 0 to reposition");
Check(!Axe.ShouldChooseBackPosition(100, 100, 102, 102, 10, 111, 100, 0, 1),
    "distance two keeps position on random 1");
Check(!Axe.ShouldChooseBackPosition(100, 100, 101, 101, 10, 110, 100, 0, 0),
    "walk threshold equality keeps gate closed");
Check(!Axe.ShouldChooseBackPosition(100, 100, 105, 100, 10, 111, 100, 0, 0),
    "distance five does not request back position");
Check(Axe.ShouldChooseBackPosition(0, 0, 3, 0, 0, 10, int.MaxValue, 1, 2),
    "walkSpeed + walkDelay wraps to Low(Integer) before widening");
Check(Axe.ShouldChooseBackPosition(0, 0, int.MinValue, 0, 0, 10, 0, 0, 0),
    "wrapped negative distance is treated as inside distance two");
Check(!Axe.ShouldChooseBackPosition(0, 0, int.MinValue, 0, 0, 10, 0, 0, 1),
    "wrapped negative distance still honors random when inside distance two");

// ---------------------------------------------------------------------------
// Run: guard, clock order, SetTargetCreat state, WalkDelay, GetBackPosition.
// ---------------------------------------------------------------------------

foreach (var (state, name) in new (Axe.RunState, string)[]
{
    (NewRunState(dead: true), "dead"),
    (NewRunState(disabled: true), "bo558 disabled"),
    (NewRunState(ghost: true), "ghost"),
    (NewRunState(canMove: false), "cannot move")
})
{
    var events = new List<string>();
    var map = new FakeMap(events);
    var host = new FakeHost(map, [], events);
    var result = Axe.Run(state, [new(Target("t", 1, 1))], 0, host);
    Check(!result.GuardPassed && !result.SearchGateOpened &&
          !result.TargetFound && !result.TargetChanged &&
          !result.WalkGateOpened && !result.WalkDelayReset &&
          !result.BackPositionRequested,
        $"Run prelude guard rejects {name}");
    Check(host.TickReads.Count == 0 && host.ProperTargetCalls.Count == 0 &&
          map.CanFlyCalls.Count == 0 && map.GetBackPositionCalls.Count == 0,
        $"Run prelude guard {name} skips timer and AI callbacks");
    Check(host.InheritedCalls.Count == 1 && host.InheritedCalls[0] == state &&
          result.State == state,
        $"inherited Run still runs when guard fails for {name}");
}

var nilTargetRunEvents = new List<string>();
var nilTargetRunMap = new FakeMap(nilTargetRunEvents);
var nilTargetRunHost = new FakeHost(nilTargetRunMap, [3099, 4000], nilTargetRunEvents);
var nilTargetRunState = NewRunState(
    searchTick: 100,
    walkTick: 0,
    walkSpeed: 1000,
    walkDelay: 500);
var nilTargetRun = Axe.Run(nilTargetRunState, [], 1, nilTargetRunHost);
Check(nilTargetRun.GuardPassed && !nilTargetRun.SearchGateOpened &&
      nilTargetRun.WalkGateOpened && !nilTargetRun.WalkDelayReset &&
      nilTargetRun.State.WalkDelay == 500 &&
      nilTargetRun.State.SearchEnemyTick == 100 &&
      !nilTargetRun.BackPositionRequested,
    "nil target still samples walk clock and opens walk gate but never resets WalkDelay");
Check(nilTargetRunHost.TickReads.SequenceEqual([3099u, 4000u]) &&
      nilTargetRunHost.InheritedCalls.Count == 1 &&
      nilTargetRunHost.InheritedCalls[0] == nilTargetRun.State,
    "nil target Run clock order and inherited-state handoff");

var farTarget = Target("far", 5, 0);
var farRunMap = new FakeMap();
var farRunHost = new FakeHost(farRunMap, [4000, 4001]);
var farRunState = NewRunState(
    target: farTarget,
    targetX: 50,
    targetY: 60,
    searchTick: 4000,
    walkTick: 0,
    walkSpeed: 1000,
    walkDelay: 500);
var farRun = Axe.Run(farRunState, [], 1, farRunHost);
Check(farRun.GuardPassed && !farRun.SearchGateOpened &&
      farRun.WalkGateOpened && farRun.WalkDelayReset &&
      farRun.State.WalkDelay == 0 && !farRun.BackPositionRequested &&
      farRun.State.TargetX == 50 && farRun.State.TargetY == 60,
    "distance >4 still resets WalkDelay when walk gate opens");
Check(farRunHost.TickReads.SequenceEqual([4000u, 4001u]) &&
      farRunHost.InheritedCalls.Count == 1 && farRunMap.GetBackPositionCalls.Count == 0,
    "far target resets delay without requesting a back position");

var walkWrapTarget = Target("walk-wrap", 3, 0);
var walkWrapHost = new FakeHost(new FakeMap(), [4000, 10]);
var walkWrapState = NewRunState(
    target: walkWrapTarget,
    searchTick: 4000,
    walkTick: 0,
    walkSpeed: int.MaxValue,
    walkDelay: 1);
var walkWrapResult = Axe.Run(walkWrapState, [], 2, walkWrapHost);
Check(walkWrapResult.WalkGateOpened && walkWrapResult.WalkDelayReset &&
      walkWrapResult.State.WalkDelay == 0 && walkWrapResult.BackPositionRequested,
    "Run walk threshold wraps Int32.MaxValue+1 and 10 > Low(Integer) opens gate");

var strictWalkTarget = Target("strict", 3, 0);
var strictWalkState = NewRunState(
    target: strictWalkTarget,
    searchTick: 4000,
    walkTick: 10,
    walkSpeed: 100,
    walkDelay: 5);
var strictWalkHost = new FakeHost(new FakeMap(), [4000, 115]);
var strictWalkResult = Axe.Run(strictWalkState, [], 1, strictWalkHost);
Check(!strictWalkResult.WalkGateOpened && !strictWalkResult.WalkDelayReset &&
      strictWalkResult.State.WalkDelay == 5 && !strictWalkResult.BackPositionRequested,
    "Run walk gate requires tick_diff strictly greater than speed + delay");
var openWalkHost = new FakeHost(new FakeMap(), [4000, 116]);
var openWalkResult = Axe.Run(strictWalkState, [], 1, openWalkHost);
Check(openWalkResult.WalkGateOpened && openWalkResult.WalkDelayReset &&
      openWalkResult.State.WalkDelay == 0 && openWalkResult.BackPositionRequested,
    "Run walk gate opens at speed + delay + 1");

var changedEvents = new List<string>();
var changedMap = new FakeMap(changedEvents);
var changedOldTarget = Target("old", 20, 20);
var changedNewTarget = Target("new", 1, 0);
var changedHost = new FakeHost(
    changedMap,
    [4000, 4001, 4002, 4003, 4004],
    changedEvents);
var changedState = NewRunState(
    target: changedOldTarget,
    targetX: 10,
    targetY: 0,
    searchTick: 100,
    walkTick: 0,
    walkSpeed: 1000,
    walkDelay: 7,
    direction: 6);
var changedResult = Axe.Run(changedState, [null, new(changedNewTarget)], 0, changedHost);
Check(changedResult.GuardPassed && changedResult.SearchGateOpened &&
      changedResult.TargetFound && changedResult.TargetChanged &&
      ReferenceEquals(changedResult.State.Target, changedNewTarget),
    "Run search updates target through SetTargetCreat");
Check(changedResult.State.SearchEnemyTick == 4001 &&
      changedResult.State.TargetFocusTick == 4002 &&
      changedResult.State.SetTargetCretTick == 4003,
    "SetTargetCreat samples two fresh ticks for focus and set-target timestamps");
Check(changedResult.WalkGateOpened && changedResult.WalkDelayReset &&
      changedResult.State.WalkDelay == 0 && changedResult.BackPositionRequested &&
      changedResult.State.TargetX == 1 && changedResult.State.TargetY == 0,
    "walk uses the newly acquired target and GetBackPosition overwrites TargetX/TargetY");
Check(changedHost.TickReads.SequenceEqual([4000u, 4001u, 4002u, 4003u, 4004u]),
    "changing target consumes five clock samples in exact source order");
Check(changedEvents.SequenceEqual([
        "tick:4000",
        "tick:4001",
        "proper:new",
        "tick:4002",
        "tick:4003",
        "tick:4004",
        "getback:0,0,dir=6",
        "inherited:target=new"]),
    "Run callback ordering: search ticks, proper-target, SetTargetCreat ticks, walk tick, GetBackPosition, inherited");

var sameTarget = Target("same", 1, 0);
var sameHost = new FakeHost(new FakeMap(), [4000, 4001, 4002]);
var sameState = NewRunState(
    target: sameTarget,
    searchTick: 100,
    walkTick: 0,
    walkSpeed: 1000,
    walkDelay: 9,
    targetFocusTick: 55,
    setTargetCretTick: 66);
var sameResult = Axe.Run(sameState, [new(sameTarget)], 1, sameHost);
Check(sameResult.SearchGateOpened && sameResult.TargetFound &&
      !sameResult.TargetChanged &&
      sameHost.TickReads.SequenceEqual([4000u, 4001u, 4002u]) &&
      sameResult.State.TargetFocusTick == 55 &&
      sameResult.State.SetTargetCretTick == 66,
    "same target pointer makes SetTargetCreat a no-op without clock samples");
Check(sameResult.WalkGateOpened && sameResult.WalkDelayReset &&
      sameResult.State.WalkDelay == 0 && !sameResult.BackPositionRequested,
    "random 1 avoids back position for retained distance-one target");

var keepOldTarget = Target("keep-old", 2, 0);
var keepOldHost = new FakeHost(new FakeMap(), [4000, 4001, 4002]);
var keepOldState = NewRunState(
    target: keepOldTarget,
    searchTick: 100,
    walkTick: 0,
    walkSpeed: 1000,
    walkDelay: 4);
var keepOldResult = Axe.Run(
    keepOldState,
    [new(Target("dead-candidate", 0, 0, dead: true))],
    0,
    keepOldHost);
Check(keepOldResult.SearchGateOpened && !keepOldResult.TargetFound &&
      !keepOldResult.TargetChanged &&
      ReferenceEquals(keepOldResult.State.Target, keepOldTarget) &&
      keepOldHost.TickReads.SequenceEqual([4000u, 4001u, 4002u]),
    "empty search retains the previous target and skips SetTargetCreat");
Check(keepOldResult.WalkGateOpened && keepOldResult.WalkDelayReset &&
      keepOldResult.State.WalkDelay == 0 && keepOldResult.BackPositionRequested,
    "same Run walks against the retained target");

var ghostCandidate = Target("ghost-candidate", 1, 0, ghost: true);
var ghostOldTarget = Target("ghost-old", 20, 20);
var ghostRunHost = new FakeHost(new FakeMap(), [4000, 4001, 4002]);
var ghostRunState = NewRunState(
    target: ghostOldTarget,
    searchTick: 100,
    walkTick: 0,
    walkSpeed: 1000,
    walkDelay: 0,
    targetFocusTick: 1,
    setTargetCretTick: 2);
var ghostRunResult = Axe.Run(ghostRunState, [new(ghostCandidate)], 1, ghostRunHost);
Check(ghostRunResult.SearchGateOpened && ghostRunResult.TargetFound &&
      !ghostRunResult.TargetChanged &&
      ReferenceEquals(ghostRunResult.State.Target, ghostOldTarget) &&
      ghostRunResult.State.TargetFocusTick == 1 &&
      ghostRunResult.State.SetTargetCretTick == 2 &&
      ghostRunHost.TickReads.SequenceEqual([4000u, 4001u, 4002u]),
    "SetTargetCreat rejects ghost candidates without sampling target timestamps");

var namedMismatchTarget = Target("WrongName", 1, 0);
var namedMismatchHost = new FakeHost(new FakeMap(), [4000, 4001, 4002]);
var namedMismatchState = NewRunState(
    searchTick: 100,
    walkSpeed: 1000,
    requiredTargetName: "Archer");
var namedMismatchResult = Axe.Run(
    namedMismatchState,
    [new(namedMismatchTarget)],
    1,
    namedMismatchHost);
Check(namedMismatchResult.TargetFound && !namedMismatchResult.TargetChanged &&
      namedMismatchResult.State.Target is null &&
      namedMismatchHost.TickReads.Count == 3,
    "SetTargetCreat required-name mismatch rejects target without extra clock reads");

var namedMatchTarget = Target("aRcHeR", 1, 0);
var namedMatchHost = new FakeHost(new FakeMap(), [4000, 4001, 4002, 4003, 4004]);
var namedMatchResult = Axe.Run(
    namedMismatchState,
    [new(namedMatchTarget)],
    1,
    namedMatchHost);
Check(namedMatchResult.TargetFound && namedMatchResult.TargetChanged &&
      ReferenceEquals(namedMatchResult.State.Target, namedMatchTarget) &&
      namedMatchHost.TickReads.Count == 5,
    "SetTargetCreat required-name comparison folds ASCII case");

var namedUnicodeMismatchHost = new FakeHost(new FakeMap(), [4000, 4001, 4002]);
var namedUnicodeMismatchResult = Axe.Run(
    NewRunState(searchTick: 100, walkSpeed: 1000, requiredTargetName: "\u00C9"),
    [new(Target("\u00E9", 1, 0))],
    1,
    namedUnicodeMismatchHost);
Check(namedUnicodeMismatchResult.TargetFound &&
      !namedUnicodeMismatchResult.TargetChanged &&
      namedUnicodeMismatchResult.State.Target is null &&
      namedUnicodeMismatchHost.TickReads.Count == 3,
    "SetTargetCreat SameText follows Delphi CompareText ASCII-only folding for non-ASCII pairs");

var orderEvents = new List<string>();
var orderMap = new FakeMap(orderEvents);
var orderDead = Target("order-dead", 0, 0, dead: true);
var orderHidden = Target("order-hidden", 0, 1, hidden: true);
var orderVisible = Target("order-visible", 2, 0);
var orderHost = new FakeHost(orderMap, [4000, 4001, 4002, 4003, 4004], orderEvents);
var orderResult = Axe.Run(
    NewRunState(searchTick: 100, walkSpeed: 1000),
    [new(orderDead), new(orderHidden), new(orderVisible)],
    1,
    orderHost);
Check(orderHost.ProperTargetCalls.Count == 2 &&
      ReferenceEquals(orderHost.ProperTargetCalls[0], orderHidden) &&
      ReferenceEquals(orderHost.ProperTargetCalls[1], orderVisible) &&
      ReferenceEquals(orderResult.State.Target, orderVisible),
    "Run invokes IsProperTarget for hidden actors, skips dead actors, then filters hidden");

var coolEyeHost = new FakeHost(new FakeMap(), [4000, 4001, 4002, 4003, 4004]);
var coolEyeResult = Axe.Run(
    NewRunState(searchTick: 100, walkSpeed: 1000, coolEye: true),
    [new(orderDead), new(orderHidden), new(orderVisible)],
    1,
    coolEyeHost);
Check(ReferenceEquals(coolEyeResult.State.Target, orderHidden),
    "Run CoolEye permits a nearer hidden target");

// Walk branches with fake map output verification.
var walk36 = new FakeMap();
var result36 = ExecuteWalkGate(walk36, 0, 0, Target("t", 3, 2), 1);
Check(result36.BackPositionRequested && result36.State.WalkDelay == 0 &&
      walk36.GetBackPositionCalls.SequenceEqual([(0, 0, (byte)4)]),
    "dx=3, dy=2 requests GetBackPosition with current x/y and direction");

var walk22No = new FakeMap();
var result22No = ExecuteWalkGate(walk22No, 0, 0, Target("t", 2, 2), 1);
Check(!result22No.BackPositionRequested && result22No.State.WalkDelay == 0 &&
      walk22No.GetBackPositionCalls.Count == 0,
    "dx=2, dy=2 with random 1 resets delay but does not request back position");
var walk22Yes = new FakeMap();
var result22Yes = ExecuteWalkGate(walk22Yes, 0, 0, Target("t", 2, 2), 0);
Check(result22Yes.BackPositionRequested && walk22Yes.GetBackPositionCalls.Count == 1,
    "dx=2, dy=2 with random 0 requests back position");

var walk23 = new FakeMap();
var result23 = ExecuteWalkGate(walk23, 0, 0, Target("t", 2, 3), 1);
Check(result23.BackPositionRequested,
    "dx=2, dy=3 takes the unconditional distance-three/four branch");

var walk44 = new FakeMap();
var result44 = ExecuteWalkGate(walk44, 0, 0, Target("t", 4, 4), 2);
Check(result44.BackPositionRequested, "dx=4, dy=4 requests back position");

var walk45 = new FakeMap();
var result45 = ExecuteWalkGate(walk45, 0, 0, Target("t", 4, 5), 0);
Check(!result45.BackPositionRequested && result45.WalkDelayReset &&
      result45.State.WalkDelay == 0,
    "dx=4, dy=5 resets delay but skips back position");

var walkExtremeNo = new FakeMap();
var resultExtremeNo = ExecuteWalkGate(
    walkExtremeNo,
    0,
    0,
    Target("extreme", int.MinValue, 0),
    1);
Check(!resultExtremeNo.BackPositionRequested && resultExtremeNo.WalkDelayReset,
    "wrapped negative dx is treated as <=2 and still follows random when random != 0");
var walkExtremeYes = new FakeMap();
var resultExtremeYes = ExecuteWalkGate(
    walkExtremeYes,
    0,
    0,
    Target("extreme", int.MinValue, 0),
    0);
Check(resultExtremeYes.BackPositionRequested,
    "wrapped negative dx with random 0 requests back position");

var mapMutation = new FakeMap
{
    Width = 100,
    Height = 100,
    HasEnvironment = true
};
var mapMutationResult = ExecuteWalkGate(
    mapMutation,
    5,
    5,
    Target("t", 6, 6),
    0,
    direction: 1);
Check(mapMutationResult.BackPositionRequested &&
      mapMutationResult.State.TargetX == 4 &&
      mapMutationResult.State.TargetY == 6,
    "GetBackPosition(UPLEFT/UPRIGHT bounds) mutates TargetX/TargetY like var parameters");
Check(mapMutation.GetBackPositionCalls.Count == 1 &&
      mapMutation.GetBackPositionCalls[0] == (5, 5, (byte)1),
    "GetBackPosition receives current position and m_btDirection");

var noEnvironmentMap = new FakeMap { HasEnvironment = false };
var noEnvironmentResult = ExecuteWalkGate(
    noEnvironmentMap,
    7,
    8,
    Target("t", 8, 8),
    0,
    direction: 6);
Check(noEnvironmentResult.BackPositionRequested &&
      noEnvironmentResult.State.TargetX == 7 && noEnvironmentResult.State.TargetY == 8,
    "GetBackPosition with nil map still overwrites TargetX/TargetY with current position");

var inheritedEvents = new List<string>();
var inheritedMap = new FakeMap(inheritedEvents);
var inheritedHost = new FakeHost(inheritedMap, [5000, 5001], inheritedEvents);
var inheritedState = NewRunState(
    target: Target("t", 1, 0),
    searchTick: 5000,
    walkTick: 0,
    walkSpeed: 0,
    walkDelay: 5);
var inheritedResult = Axe.Run(inheritedState, [], 0, inheritedHost);
Check(inheritedHost.InheritedCalls.Count == 1 &&
      inheritedHost.InheritedCalls[0] == inheritedResult.State &&
      inheritedEvents[^1] == "inherited:target=t",
    "RunInherited receives final state after GetBackPosition and is invoked last");

// ---------------------------------------------------------------------------
// GetNextDirection regression (ordinary, extremes, and 13^4 literal model).
// ---------------------------------------------------------------------------

var ordinaryDirections = new (int SourceX, int SourceY, int TargetX, int TargetY, byte Expected)[]
{
    (5, 5, 5, 4, 0),
    (5, 5, 6, 4, 1),
    (5, 5, 6, 5, 2),
    (5, 5, 6, 6, 3),
    (5, 5, 5, 6, 4),
    (5, 5, 4, 6, 5),
    (5, 5, 4, 5, 6),
    (5, 5, 4, 4, 7)
};
foreach (var (sx, sy, tx, ty, expected) in ordinaryDirections)
{
    Check(Axe.GetNextDirection(sx, sy, tx, ty) == expected,
        $"ordinary direction ({sx},{sy}) -> ({tx},{ty})");
}

var boundaryDirections = new (int SourceX, int SourceY, int TargetX, int TargetY, byte Expected, string Name)[]
{
    (int.MinValue, 10, int.MaxValue, 11, 3, "sign comparison across X extremes"),
    (int.MaxValue, 10, int.MinValue, 10, 6, "reverse X extremes"),
    (int.MinValue, 0, 0, 0, 2, "Abs(Int32.MinValue) avoids throwing"),
    (0, int.MinValue, 0, 0, 4, "wrapped Y distance preserves down"),
    (int.MaxValue - 1, 10, int.MaxValue, 14, 3, "X upper bound wraps"),
    (int.MinValue + 1, 10, int.MinValue, 14, 5, "X lower bound wraps"),
    (14, int.MaxValue, 10, int.MaxValue, 6, "Y upper bound wraps"),
    (14, int.MinValue + 1, 10, int.MinValue, 7, "Y lower bound wraps"),
    (0, 0, int.MinValue, 1, 5, "wrapped subtraction to Int32.MinValue")
};
foreach (var (sx, sy, tx, ty, expected, name) in boundaryDirections)
{
    Check(Axe.GetNextDirection(sx, sy, tx, ty) == expected, name);
}

int[] directionCoordinates =
[
    int.MinValue, int.MinValue + 1, int.MinValue + 2, -3, -2, -1, 0, 1, 2, 3,
    int.MaxValue - 2, int.MaxValue - 1, int.MaxValue
];
foreach (int sx in directionCoordinates)
foreach (int sy in directionCoordinates)
foreach (int tx in directionCoordinates)
foreach (int ty in directionCoordinates)
{
    Check(Axe.GetNextDirection(sx, sy, tx, ty) == DelphiGetNextDirection(sx, sy, tx, ty),
        $"direction model mismatch ({sx},{sy}) -> ({tx},{ty})");
}

Console.WriteLine(
    "Wave 39/033 ObjAxeMon parity checks passed " +
    "(source anchors, profiles, search, attack, Run, fake map/host contract, 32-bit boundaries, direction grid).");

static int DelphiAbs(int value) =>
    value < 0 ? unchecked(-value) : value;

static byte DelphiGetNextDirection(int sourceX, int sourceY, int targetX, int targetY)
{
    int flagX = sourceX < targetX ? 1 : sourceX == targetX ? 0 : -1;
    int flagY = sourceY < targetY ? 1 : sourceY == targetY ? 0 : -1;

    if (DelphiAbs(unchecked(sourceY - targetY)) > 2 &&
        sourceX >= unchecked(targetX - 1) && sourceX <= unchecked(targetX + 1))
        flagX = 0;
    if (DelphiAbs(unchecked(sourceX - targetX)) > 2 &&
        sourceY > unchecked(targetY - 1) && sourceY <= unchecked(targetY + 1))
        flagY = 0;

    return (flagX, flagY) switch
    {
        (0, -1) => 0,
        (1, -1) => 1,
        (1, 0) => 2,
        (1, 1) => 3,
        (0, 1) => 4,
        (-1, 1) => 5,
        (-1, 0) => 6,
        (-1, -1) => 7,
        _ => 4
    };
}

sealed class FakeMap : Axe.IAxeMonsterMap
{
    public FakeMap(List<string>? events = null)
    {
        Events = events ?? new List<string>();
    }

    public List<string> Events { get; }

    public List<(int SourceX, int SourceY, int TargetX, int TargetY)> CanFlyCalls { get; } = new();

    public List<(int X, int Y, byte Direction)> GetBackPositionCalls { get; } = new();

    public Func<int, int, int, int, bool> CanFlyResult { get; set; } = (_, _, _, _) => true;

    public bool HasEnvironment { get; set; } = true;

    public int Width { get; set; } = 100;

    public int Height { get; set; } = 100;

    public bool CanFly(int sourceX, int sourceY, int targetX, int targetY)
    {
        CanFlyCalls.Add((sourceX, sourceY, targetX, targetY));
        Events.Add($"canfly:{sourceX},{sourceY}->{targetX},{targetY}");
        return CanFlyResult(sourceX, sourceY, targetX, targetY);
    }

    public bool GetBackPosition(int currentX, int currentY, byte direction, out int x, out int y)
    {
        GetBackPositionCalls.Add((currentX, currentY, direction));
        Events.Add($"getback:{currentX},{currentY},dir={direction}");
        x = currentX;
        y = currentY;
        if (!HasEnvironment)
            return false;

        switch (direction)
        {
            case 0:
                if (y < Height - 1)
                    y++;
                break;
            case 4:
                if (y > 0)
                    y--;
                break;
            case 6:
                if (x < Width - 1)
                    x++;
                break;
            case 2:
                if (x > 0)
                    x--;
                break;
            case 7:
                if (x < Width - 1 && y < Height - 1)
                {
                    x++;
                    y++;
                }

                break;
            case 1:
                if (x < Width - 1 && y > 0)
                {
                    x--;
                    y++;
                }

                break;
            case 5:
                if (x > 0 && y < Height - 1)
                {
                    x++;
                    y--;
                }

                break;
            case 3:
                if (x > 0 && y > 0)
                {
                    x--;
                    y--;
                }

                break;
        }

        return true;
    }
}

sealed class FakeHost : Axe.IAxeMonsterHost
{
    private readonly Queue<uint> _ticks;

    public FakeHost(FakeMap map, IEnumerable<uint> ticks, List<string>? events = null)
    {
        FakeMap = map;
        Events = events ?? map.Events;
        _ticks = new Queue<uint>(ticks);
    }

    public FakeMap FakeMap { get; }

    public List<string> Events { get; }

    public List<uint> TickReads { get; } = new();

    public List<Axe.Actor> ProperTargetCalls { get; } = new();

    public Func<Axe.Actor, bool> ProperTargetResult { get; set; } = _ => true;

    public List<Axe.RunState> InheritedCalls { get; } = new();

    Axe.IAxeMonsterMap Axe.IAxeMonsterHost.Map => FakeMap;

    public uint ReadTick()
    {
        if (_ticks.Count == 0)
            throw new InvalidOperationException("Unexpected ReadTick beyond the fake clock script.");

        uint tick = _ticks.Dequeue();
        TickReads.Add(tick);
        Events.Add($"tick:{tick}");
        return tick;
    }

    public bool IsProperTarget(Axe.Actor target)
    {
        ProperTargetCalls.Add(target);
        Events.Add($"proper:{target.Name ?? "<unnamed>"}");
        return ProperTargetResult(target);
    }

    public void RunInherited(Axe.RunState state)
    {
        InheritedCalls.Add(state);
        Events.Add($"inherited:target={state.Target?.Name ?? "<null>"}");
    }
}
