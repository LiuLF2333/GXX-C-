using System.Reflection;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static MonsterActor NewActor(Random? random = null, int x = 0, int y = 0) =>
    new()
    {
        Position = new MonsterPoint(x, y),
        RandomSource = random ?? new ScriptedRandom()
    };

static MonsterGuild NewGuild(string name) => new() { Name = name };

// Source anchors and protocol constants.
string objMon2Pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjMon2.pas"));
string objBasePas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
string envirPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Envir.pas"));
string m2SharePas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
string grobal2Pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Grobal2.pas"));

string[] sourceAnchors =
[
    "if (m_LastHiter <> BaseObject.m_Master) and (m_LastHiter <> BaseObject) then",
    "if (m_TargetCret = nil) or (m_TargetCret.m_ObjGame <> Obj_Actor) then",
    "(m_nTargetX <> -1) and (m_nTargetY <> -1) then",
    "if Random(4) = 0 then",
    "m_dwSearchTime := Random(1500) + 2500;",
    "m_btRaceServer := RC_ARCHERGUARD;",
    "TMoveArcherGuard = class(TGuardUnit)",
    "TGuardMonster = class(TAnimalObject)",
    "m_boOpened := False;",
    "boSetMapFlaged := False;"
];
foreach (string anchor in sourceAnchors)
    Check(objMon2Pas.Contains(anchor, StringComparison.Ordinal), $"missing Delphi anchor: {anchor}");

foreach (string anchor in new[]
         {
             "procedure TAnimalObject.DelTargetCreat;",
             "m_dwFightExp: LongWord;",
             "m_dwWalkWait: LongWord;",
             "m_nTargetX := -1;",
             "m_nTargetY := -1;"
         })
    Check(objBasePas.Contains(anchor, StringComparison.Ordinal), $"missing ObjBase anchor: {anchor}");
Check(envirPas.Contains("if not BaseObject.m_boGhost and BaseObject.bo2B9 then", StringComparison.Ordinal),
    "Envir.GetMapBaseObjects ghost/bo2B9 filter anchor");
Check(grobal2Pas.Contains("HP: LongWord;", StringComparison.Ordinal) &&
      grobal2Pas.Contains("MaxHP: LongWord;", StringComparison.Ordinal),
    "TAbility HP/MaxHP are LongWord");
Check(m2SharePas.Contains("Result := High(Cardinal) - tick_start + tick_end;", StringComparison.Ordinal),
    "M2Share tick_diff wrap formula anchor");
foreach (string declaration in new[]
         {
             "RM_TURN = 20001", "RM_HIT = 20006", "RM_STRUCK = 20048", "RM_ITEMHIDE = 20082",
             "RM_DIGUP = 20099", "RM_DIGDOWN = 20100", "RM_FLYAXE = 20101", "RM_LIGHTING = 20102",
             "RM_ZEN_BEE = 20109", "RM_10205 = 20114", "RM_ALIVE = 20115", "RM_DELAYMAGIC = 30004"
         })
    Check(grobal2Pas.Contains(declaration, StringComparison.Ordinal), $"missing Delphi protocol constant: {declaration}");

var protocolConstants = new Dictionary<string, int>
{
    ["RM_TURN"] = 20001,
    ["RM_HIT"] = 20006,
    ["RM_STRUCK"] = 20048,
    ["RM_ITEMHIDE"] = 20082,
    ["RM_DIGUP"] = 20099,
    ["RM_DIGDOWN"] = 20100,
    ["RM_FLYAXE"] = 20101,
    ["RM_LIGHTING"] = 20102,
    ["RM_ZEN_BEE"] = 20109,
    ["RM_10205"] = 20114,
    ["RM_ALIVE"] = 20115,
    ["RM_DELAYMAGIC"] = 30004
};
foreach ((string name, int expected) in protocolConstants)
{
    FieldInfo? field = typeof(ObjMon2Rules).GetField(name, BindingFlags.Public | BindingFlags.Static);
    Check(field is not null && field.GetRawConstantValue() is int actual && actual == expected,
        $"C# protocol constant {name}");
}
Check(ObjMon2Rules.OBJ_ACTOR == 1 && ObjMon2Rules.POISON_DECHEALTH == 0 && ObjMon2Rules.POISON_STONE == 5,
    "Delphi Obj_Actor and poison ordinals");

// Timer, direction and 32-bit arithmetic boundaries.
Check(ObjMon2Rules.TickDiff(uint.MaxValue, 0) == 0, "tick_diff MaxValue -> 0 is zero");
Check(ObjMon2Rules.RawElapsed(uint.MaxValue, 0) == 1, "raw subtraction MaxValue -> 0 is one");
Check(ObjMon2Rules.TickDiff(0xFFFFFFF0, 0x10) == 0x1F &&
      ObjMon2Rules.RawElapsed(0xFFFFFFF0, 0x10) == 0x20,
    "tick_diff wrap is one lower than raw subtraction");
Check(ObjMon2Rules.AbsDifference32(int.MinValue, 0) == int.MinValue,
    "Delphi Integer Abs overflow stays 32-bit instead of throwing");
Check(ObjMon2Rules.AbsDifference32(int.MinValue, int.MaxValue) == 1,
    "coordinate subtraction wraps in 32 bits before Abs");
Check(!ObjMon2Rules.RawWaitElapsedGreater(100, 200, int.MinValue),
    "raw WalkWait treats 0x80000000 as unsigned and does not unlock early");
Check(ObjMon2Rules.RawWaitElapsedGreater(100, unchecked(100u + 0x80000000u + 1u), int.MinValue),
    "raw WalkWait unlocks strictly after 0x80000000 elapsed");
Check(ObjMon2Rules.RawWaitElapsedGreater(uint.MaxValue, 0, 0),
    "raw WalkWait wraps from MaxValue to zero");
Check(ObjMon2Rules.StructureFrame(unchecked((int)0x80000000u), -1, 3) == 1,
    "structure HP/MaxHP compare and ratio as raw unsigned 32-bit values");
Check(ObjMon2Rules.StructureFrame(1, 6, 99) == 3,
    "structure frame uses banker's rounding for 0.5");
Check(ObjMon2Rules.StructureFrame(5, 6, 99) == 1,
    "structure frame uses banker's rounding for 2.5");
Check(ObjMon2Rules.StructureFrame(0, -1, 4) == 4 &&
      ObjMon2Rules.StructureFrame(unchecked((int)0x80000000u), 0, 4) == 4,
    "structure frame retains empty-frame fallback for zero HP or MaxHP");

var damageRandom = new ScriptedRandom(2);
var damageActor = NewActor(damageRandom);
damageActor.DamageLow = 10;
damageActor.DamageHigh = 13;
Check(ObjMon2Rules.RollSourceDamage(damageActor) == 12 &&
      damageRandom.Bounds.SequenceEqual([4]),
    "source damage uses SmallInt width and one random roll");
damageActor.DamageLow = 10;
damageActor.DamageHigh = 8;
    Check(ObjMon2Rules.RollSourceDamage(damageActor) == 9,
    "non-positive SmallInt span is retained before adding DC1");
damageActor.DamageLow = int.MaxValue;
damageActor.DamageHigh = unchecked(int.MaxValue + 2);
damageActor.RandomSource = new ScriptedRandom(2);
Check(ObjMon2Rules.RollSourceDamage(damageActor) == unchecked(int.MaxValue + 2),
    "final source damage addition wraps as 32-bit");
damageActor.DamageLow = 0;
damageActor.DamageHigh = 32768;
Check(ObjMon2Rules.RollSourceDamage(damageActor) == -32767,
    "DC2-DC1 narrows to SmallInt before adding one");

Check(ObjMon2Rules.GetNextDirection(new(0, 0), new(0, 0)) == 4,
    "GetNextDirection equal coordinates defaults to DR_DOWN");
Check(ObjMon2Rules.GetNextDirection(new(0, 0), new(3, 5)) == 3,
    "GetNextDirection vertical-distance snapping");
Check(ObjMon2Rules.GetNextDirection(new(0, 0), new(1, 5)) == 4,
    "GetNextDirection near-column vertical facing");
Check(ObjMon2Rules.GetNextDirection(new(0, 0), new(2, 4)) == 3,
    "GetNextDirection does not snap at distance two");
Check(ObjMon2Rules.GetNextDirection(new(0, 0), new(0, int.MinValue)) == 0,
    "GetNextDirection keeps overflowed Abs at 32-bit width");
Check(ObjMon2Rules.GetNextDirection(new(int.MinValue, 0), new(int.MaxValue, 0)) == 2,
    "GetNextDirection coordinate subtraction wraps before Abs");
Check(ObjMon2Rules.GetNextDirection(new(int.MinValue, 0), new(int.MaxValue, 5)) == 3,
    "GetNextDirection snap bounds wrap as signed 32-bit coordinates");

// TStickMonster protocol, wrapping gates, reveal filter, cleanup exceptions, reentry.
{
    var host = new FakeRuntime { TickCount = 100 };
    var stick = new TStickMonster(host, NewActor());
    var visible = new MonsterActor();
    host.Visible.Add(visible);
    stick.Reveal();
    Check(!stick.State.FixedHideMode && host.Refs[^1].Message == ObjMon2Rules.RM_DIGUP,
        "stick reveal uses RM_DIGUP");
    stick.Hide();
    Check(stick.State.FixedHideMode && host.Refs[^1].Message == ObjMon2Rules.RM_DIGDOWN &&
          host.ClearVisibleCalls == 1 && host.Visible.Count == 0,
        "stick hide uses RM_DIGDOWN and clears the visible list");

    host.ClearVisibleActorsThrows = true;
    host.Visible.Add(visible);
    stick.Hide();
    Check(stick.State.FixedHideMode && host.Logs[^1] == "[Exception] TStickMonster.VisbleActors Dispose",
        "visible cleanup exception is logged and fixed-hide still enabled");

    host = new FakeRuntime { TickCount = 0 };
    var state = NewActor();
    state.WalkTick = uint.MaxValue;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.FixedHideMode = true;
    var wrappedStick = new TStickMonster(host, state);
    wrappedStick.Run();
    Check(state.WalkTick == uint.MaxValue,
        "stick walk gate uses tick_diff, so wrap MaxValue -> 0 is zero not one");

    host = new FakeRuntime { TickCount = 0, AttackDirection = true };
    state = NewActor();
    state.HitTick = uint.MaxValue;
    state.NextHitTime = 0;
    state.HitDelay = 0;
    state.Target = NewActor();
    var hitStick = new TStickMonster(host, state);
    Check(hitStick.AttackTarget() && host.AttackCount == 0,
        "stick strict attack gate uses tick_diff wrap value");

    host = new FakeRuntime { TickCount = 100, MonstersIgnoreOfflinePlayers = true };
    var offline = NewActor();
    offline.RaceServer = ObjMon2Rules.Player;
    offline.Offline = true;
    offline.Position = new MonsterPoint(1, 1);
    host.Visible.Add(offline);
    var revealing = new TStickMonster(host, NewActor());
    revealing.Run();
    Check(!revealing.State.FixedHideMode && host.Refs.Any(r => r.Message == ObjMon2Rules.RM_DIGUP),
        "TStickMonster reveal does not apply the Centipede-only offline suppression");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.FixedHideMode = false;
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.HitTick = 0;
    state.NextHitTime = 0;
    var searching = new TStickMonster(host, state);
    state.FixedHideMode = false;
    bool reentered = false;
    host.OnSearchTarget = _ =>
    {
        if (reentered) return;
        reentered = true;
        searching.Run();
    };
    searching.Run();
    Check(host.SearchTargetCalls == 1 && host.BaseRunCalls == 2,
        "stick updates WalkTick before SearchTarget callback and blocks duplicate search on reentry");

    host = new FakeRuntime();
    var admin = NewActor();
    admin.Admin = true;
    host.ProperTargetProvider = (_, _) => true;
    var delegatingStick = new TStickMonster(host, NewActor());
    Check(delegatingStick.IsProperTarget(admin) &&
          host.ProperTargetCalls.Count == 1 &&
          ReferenceEquals(host.ProperTargetCalls[0].Target, admin),
        "stick delegates inherited IsProperTarget policy to the optional host extension");

    host = new FakeRuntime { AttackDirection = false };
    state = NewActor();
    state.MapName = "source";
    state.TargetPosition = new MonsterPoint(7, 8);
    var otherMap = NewActor();
    otherMap.MapName = "target";
    state.Target = otherMap;
    hitStick = new TStickMonster(host, state);
    Check(!hitStick.AttackTarget() && state.Target is null &&
          state.TargetPosition == new MonsterPoint(-1, -1) && host.SetTargetCalls == 1,
        "stick wrong-map attack clears target and resets TAnimalObject destination coordinates");
}

// TCentipedeKingMonster reveal, hide, attack dispatch, poison procs and reentry.
{
    var host = new FakeRuntime { TickCount = 10_101 };
    var state = NewActor();
    state.FixedHideMode = true;
    state.HitPoints = 1;
    state.MaxHitPoints = 50;
    state.WalkTick = 0;
    var far = NewActor(x: 20, y: 0);
    var hidden = NewActor(x: 1, y: 1);
    hidden.Hidden = true;
    var ghost = NewActor(x: 1, y: 1);
    ghost.Ghost = true;
    var edgeY = NewActor(x: 1, y: 4);
    var valid = NewActor(x: 3, y: 3);
    host.Visible.AddRange([far, hidden, ghost, edgeY, valid]);
    var centipede = new TCentipedeKingMonster(host, state);
    state.AttackTick = 100;
    centipede.Run();
    Check(!state.FixedHideMode && state.HitPoints == state.MaxHitPoints &&
          host.Refs.Any(r => r.Message == ObjMon2Rules.RM_DIGUP),
        "centipede reveals only when raw AttackTick > 10s and abs(dx/dy) < 4");

    host = new FakeRuntime { TickCount = 10_101 };
    state = NewActor();
    state.FixedHideMode = true;
    state.WalkTick = 0;
    state.CoolEye = true;
    hidden = NewActor(x: 1, y: 1);
    hidden.Hidden = true;
    host.Visible.Add(hidden);
    centipede = new TCentipedeKingMonster(host, state);
    state.AttackTick = 100;
    centipede.Run();
    Check(!state.FixedHideMode, "centipede CoolEye reveals a hidden target");

    // Delta 3000 is not enough; delta 3001 with no target hides only when raw delta exceeds 10s.
    host = new FakeRuntime { TickCount = 13_001 };
    state = NewActor();
    state.FixedHideMode = false;
    state.WalkTick = 0;
    centipede = new TCentipedeKingMonster(host, state);
    state.FixedHideMode = false;
    state.AttackTick = 10_000;
    centipede.Run();
    Check(!state.FixedHideMode && host.Refs.All(r => r.Message != ObjMon2Rules.RM_DIGDOWN) &&
          host.BaseRunCalls == 1,
        "centipede >3s with no target stays visible until >10s");

    host = new FakeRuntime { TickCount = 23_001 };
    state = NewActor();
    state.FixedHideMode = false;
    state.WalkTick = 0;
    centipede = new TCentipedeKingMonster(host, state);
    state.FixedHideMode = false;
    state.AttackTick = 10_000;
    centipede.Run();
    Check(state.FixedHideMode && host.Refs.Any(r => r.Message == ObjMon2Rules.RM_DIGDOWN) &&
          host.ClearVisibleCalls == 1 && host.BaseRunCalls == 1,
        "centipede hides and clears visible actors after 10s without a target");

    // AttackTarget uses tick_diff for hit cooldown.
    host = new FakeRuntime { TickCount = 0 };
    state = NewActor();
    state.FixedHideMode = false;
    state.HitTick = uint.MaxValue;
    state.NextHitTime = 0;
    state.HitDelay = 0;
    host.Visible.Add(NewActor(x: 1, y: 1));
    centipede = new TCentipedeKingMonster(host, state);
    state.FixedHideMode = false;
    Check(centipede.AttackTarget() && host.Delays.Count == 0,
        "centipede hit cooldown uses tick_diff and still returns true when in view");

    // Eight-by-eight view boundary, popup proc order and last-target assignment.
    var random = new ScriptedRandom(2, 0, 1, 0, 0, 0, 1);
    host = new FakeRuntime { TickCount = 5000 };
    state = NewActor();
    state.FixedHideMode = false;
    state.HitTick = 0;
    state.NextHitTime = 100;
    state.HitDelay = 0;
    state.DamageLow = 4;
    state.DamageHigh = 7;
    var targetA = NewActor(x: 8, y: 8);
    targetA.AntiPoison = 0;
    var targetOutside = NewActor(x: 9, y: 0);
    var targetDead = NewActor(x: 0, y: 0);
    targetDead.Dead = true;
    var targetOffline = NewActor(x: 0, y: 1);
    targetOffline.RaceServer = ObjMon2Rules.Player;
    targetOffline.Offline = true;
    var targetAdmin = NewActor(x: 1, y: 0);
    targetAdmin.Admin = true;
    var targetC = NewActor(x: -8, y: 0);
    var targetD = NewActor(x: 0, y: 8);
    host.Visible.AddRange([targetA, targetOutside, targetDead, targetOffline, targetAdmin, targetC, targetD]);
    centipede = new TCentipedeKingMonster(host, state);
    state.FixedHideMode = false;
    state.RandomSource = random;
    Check(centipede.AttackTarget(), "centipede AttackTarget reports an actionable target");
    Check(host.Refs.Count(r => r.Message == ObjMon2Rules.RM_HIT) == 1,
        "centipede sends one RM_HIT per attack pass");
    Check(host.Delays.Count == 3 &&
          host.Delays.Select(d => d.Target).SequenceEqual([targetA, targetC, targetD]) &&
          host.Delays.All(d => d.Message == ObjMon2Rules.RM_DELAYMAGIC && d.Power == 6 &&
                               d.DelayMs == 500 && d.Kind == 2),
        "centipede dispatches one 500ms kind-2 delay magic to each live 8x8 target with one damage roll");
    Check(host.Poisons.Count == 2 &&
          host.Poisons[0].Target == targetA &&
          host.Poisons[0].PoisonType == ObjMon2Rules.POISON_DECHEALTH &&
          host.Poisons[0].Seconds == 60 && host.Poisons[0].Power == 3 &&
          host.Poisons[1].Target == targetC &&
          host.Poisons[1].PoisonType == ObjMon2Rules.POISON_STONE &&
          host.Poisons[1].Seconds == 5 && host.Poisons[1].Power == 0,
        "centipede poison/stone proc ordering and parameters");
    Check(random.Bounds.SequenceEqual([4, 4, 3, 20, 4, 3, 4]),
        "centipede rolls damage, 1-in-4, 1-in-3 and poison resistance in source order");
    Check(ReferenceEquals(state.Target, targetD) && state.TargetFocusTick == 5000,
        "centipede records the last target after every proc branch");
    Check(host.BaseRunCalls == 0, "direct AttackTarget does not call BaseRun");

    // UnPoison still consumes the resistance random before suppressing poison.
    random = new ScriptedRandom(0, 0, 2, 0);
    host = new FakeRuntime { TickCount = 5000 };
    state = NewActor();
    state.DamageLow = 1;
    state.DamageHigh = 1;
    state.NextHitTime = 0;
    var immunePoison = NewActor(x: 1, y: 1);
    immunePoison.UnPoison = true;
    host.Visible.Add(immunePoison);
    centipede = new TCentipedeKingMonster(host, state);
    state.RandomSource = random;
    centipede.AttackTarget();
    Check(host.Poisons.Count == 0 && random.Bounds.SequenceEqual([1, 4, 3, 20]),
        "UnPoison suppresses damage poison after resistance roll");

    // Reentry from SendDelay must not send duplicate delayed attacks.
    host = new FakeRuntime { TickCount = 5000 };
    state = NewActor();
    state.FixedHideMode = false;
    state.WalkTick = 0;
    state.AttackTick = 0;
    state.HitTick = 0;
    state.NextHitTime = 100;
    state.DamageLow = 2;
    state.DamageHigh = 2;
    state.RandomSource = new ScriptedRandom(1); // Avoid proc branch.
    var reentryTarget = NewActor(x: 1, y: 1);
    host.Visible.Add(reentryTarget);
    centipede = new TCentipedeKingMonster(host, state);
    state.FixedHideMode = false;
    state.AttackTick = 0;
    centipede.State.RandomSource = state.RandomSource;
    bool reentered = false;
    host.OnSendDelay = _ =>
    {
        if (reentered) return;
        reentered = true;
        centipede.Run();
    };
    centipede.Run();
    Check(host.Delays.Count == 1 && host.BaseRunCalls == 2 && state.HitTick == 5000,
        "centipede updates HitTick before SendDelay callback; reentrant Run does not double-dispatch");
}

// TExplosionSpider constructor, raw lifespan timer and timeout explosion.
{
    var random = new ScriptedRandom(7);
    var host = new FakeRuntime { TickCount = 1234 };
    var state = NewActor(random);
    var spider = new TExplosionSpider(host, state);
    Check(state.SearchTime == 2507 && state.SearchTick == 0 && state.LifespanTick == 1234,
        "explosion spider initializes random SearchTime, SearchTick 0 and lifespan tick");

    host = new FakeRuntime { TickCount = 0 };
    state = NewActor();
    state.LifespanTick = uint.MaxValue;
    state.SearchTick = 1;
    state.SearchTime = 0;
    state.HitPoints = 10;
    state.DamageLow = 3;
    state.DamageHigh = 3;
    var initializer = new TExplosionSpider(host, state);
    state.LifespanTick = uint.MaxValue;
    state.SearchTick = 100;
    state.SearchTime = 0;
    initializer.Run();
    Check(state.HitPoints == 10 && host.AreaAttacks.Count == 0,
        "explosion lifespan uses raw subtraction, so MaxValue -> 0 is only one ms");

    host = new FakeRuntime { TickCount = 60_001 };
    state = NewActor();
    state.HitPoints = 10;
    state.DamageLow = 3;
    state.DamageHigh = 3;
    var adjacent = NewActor(x: 1, y: 1);
    var far = NewActor(x: 2, y: 0);
    var dead = NewActor(x: 0, y: 0);
    dead.Dead = true;
    host.Visible.AddRange([adjacent, far, dead]);
    spider = new TExplosionSpider(host, state);
    state.LifespanTick = 0;
    state.SearchTick = 60_001;
    state.SearchTime = 5000;
    spider.Run();
    Check(state.HitPoints == 0 && host.AreaAttacks.Count == 1 &&
          host.AreaAttacks[0].Power == 3 &&
          host.AreaAttacks[0].Targets.SequenceEqual([adjacent]) &&
          host.BaseRunCalls == 1,
        "explosion timeout calls the 3x3 source explosion rather than an empty area");

    host = new FakeRuntime { TickCount = 100, AttackDirection = false };
    state = NewActor();
    state.MapName = "a";
    state.TargetPosition = new MonsterPoint(8, 9);
    var otherMap = NewActor();
    otherMap.MapName = "b";
    state.Target = otherMap;
    spider = new TExplosionSpider(host, state);
    Check(!spider.AttackTarget() && state.Target is null &&
          state.TargetPosition == new MonsterPoint(-1, -1),
        "explosion spider wrong-map attack clears target destination through DelTargetCreat");

    host.ProperTargetProvider = (_, _) => true;
    var admin = NewActor();
    admin.Admin = true;
    Check(spider.IsProperTarget(admin) && host.ProperTargetCalls.Count == 1,
        "explosion spider delegates inherited IsProperTarget to the optional extension");
}

// TBigHeartMonster protocol and per-target delayed effects.
{
    var host = new FakeRuntime { TickCount = 0 };
    var state = NewActor();
    state.HitTick = uint.MaxValue;
    state.NextHitTime = 0;
    state.HitDelay = 0;
    var heart = new TBigHeartMonster(host, state);
    host.MapActors.Add(NewActor(x: 1, y: 1));
    Check(!heart.AttackTarget() && host.Refs.Count == 0,
        "big heart strict hit gate uses tick_diff wrap value");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor(new ScriptedRandom(0));
    state.DamageLow = 5;
    state.DamageHigh = 5;
    var edge = NewActor(x: 16, y: -16);
    var outside = NewActor(x: 17, y: 0);
    var offline = NewActor();
    offline.RaceServer = ObjMon2Rules.Player;
    offline.Offline = true;
    var stone = NewActor();
    stone.StoneMode = true;
    var ghost = NewActor();
    ghost.Ghost = true;
    var nonActor = NewActor();
    nonActor.ObjectGameKind = 2;
    var hiddenFromMap = NewActor();
    hiddenFromMap.Bo2B9 = false;
    var dead = NewActor();
    dead.Dead = true;
    host.MapActors.AddRange([edge, outside, offline, stone, ghost, nonActor,
        hiddenFromMap, dead, null]);
    host.Visible.Add(NewActor(x: 99, y: 99));
    heart = new TBigHeartMonster(host, state);
    Check(heart.AttackTarget() && state.HitTick == 2000 && host.Refs[0].Message == ObjMon2Rules.RM_HIT,
        "big heart sends RM_HIT before target effects");
    Check(host.MapQueries.Count == 1 &&
          ReferenceEquals(host.MapQueries[0].Actor, heart.State) &&
          host.MapQueries[0].Center == state.Position &&
          host.MapQueries[0].Range == 16 &&
          host.MapActors.Count == 9,
        "big heart queries the real map cell list at view range 16 instead of visible actors");
    Check(host.Delays.Count == 1 && host.Delays[0].Message == ObjMon2Rules.RM_DELAYMAGIC &&
          host.Delays[0].Power == 5 && host.Delays[0].Target == edge &&
          host.Delays[0].DelayMs == 200 && host.Delays[0].Kind == 1,
        "big heart filters ghost/non-actor/bo2B9=false and sends one 200ms kind-1 delay to the live edge target");
    Check(host.Refs.Count == 2 && host.Refs[1].Message == ObjMon2Rules.RM_10205 &&
          host.Refs[1].Point == edge.Position && host.Refs[1].Value == 1,
        "big heart sends RM_10205 target marker with type 1");
    IReadOnlyList<MonsterActor?> filteredMap = ObjMon2Rules.MapActorsInRange(
        host, heart.State, state.Position, 16);
    Check(filteredMap.Count == 6 &&
          filteredMap.Contains(edge) &&
          filteredMap.Contains(outside) &&
          filteredMap.Contains(offline) &&
          filteredMap.Contains(stone) &&
          filteredMap.Contains(dead) &&
          filteredMap.Contains(null) &&
          !filteredMap.Contains(ghost) &&
          !filteredMap.Contains(nonActor) &&
          !filteredMap.Contains(hiddenFromMap),
        "MapActorsInRange applies Envir Obj_Actor/!Ghost/bo2B9 filtering while retaining deaths and null slots");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor(new ScriptedRandom(0));
    state.DamageLow = 7;
    state.DamageHigh = 7;
    state.NextHitTime = 0;
    var reentryTarget = NewActor(x: 1, y: 1);
    host.MapActors.Add(reentryTarget);
    heart = new TBigHeartMonster(host, state);
    bool reentered = false;
    host.OnSendDelay = _ =>
    {
        if (reentered) return;
        reentered = true;
        heart.AttackTarget();
    };
    Check(heart.AttackTarget() && host.Delays.Count == 1 &&
          host.Refs.Count(r => r.Message == ObjMon2Rules.RM_HIT) == 1 &&
          host.Refs.Count(r => r.Message == ObjMon2Rules.RM_10205) == 1,
        "big heart updates HitTick before SendDelay reentry and emits one marker per attack");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor(new ScriptedRandom(0));
    state.DamageLow = 3;
    state.DamageHigh = 3;
    state.NextHitTime = 0;
    var admin = NewActor();
    admin.Admin = true;
    host.MapActors.Add(admin);
    host.ProperTargetProvider = (_, _) => true;
    heart = new TBigHeartMonster(host, state);
    Check(heart.AttackTarget() && host.Delays.Count == 1 &&
          host.Delays[0].Target == admin && host.ProperTargetCalls.Count == 1,
        "big heart uses the optional host IsProperTarget policy");
}

// Queen/spider delayed child messages and cap boundary.
{
    var host = new FakeRuntime { TickCount = 10 };
    var queen = new TSwarmQueen(host, NewActor(new ScriptedRandom(0)));
    queen.RequestChild();
    Check(host.Refs[^1].Message == ObjMon2Rules.RM_HIT &&
          host.Delays[^1].Message == ObjMon2Rules.RM_ZEN_BEE &&
          host.Delays[^1].Power == 0 &&
          host.Delays[^1].Point == new MonsterPoint(0, 0) &&
          host.Delays[^1].Target is null &&
          host.Delays[^1].DelayMs == 500 && host.Delays[^1].Kind == 0,
        "queen schedules kind-0 RM_ZEN_BEE at (0,0) with 500ms delay after RM_HIT");
    for (int i = 0; i < 15; i++) queen.State.Children.Add(new MonsterActor());
    int refsBefore = host.Refs.Count;
    int delaysBefore = host.Delays.Count;
    queen.RequestChild();
    Check(host.Refs.Count == refsBefore && host.Delays.Count == delaysBefore,
        "queen scheduling cap is 15 children");
    queen.State.Target = NewActor();
    queen.OnSpawnMessage();
    Check(queen.State.Children.Count == 16 && ReferenceEquals(queen.State.Children[^1].Target, queen.State.Target),
        "queued RM_ZEN_BEE handler still spawns after the scheduling cap is reached");

    host = new FakeRuntime { TickCount = 10 };
    var spiderHouse = new TSpiderHouseMonster(host, NewActor(new ScriptedRandom(0)));
    spiderHouse.RequestChild();
    Check(host.Delays.Count == 1 &&
          host.Delays[0].Message == ObjMon2Rules.RM_ZEN_BEE &&
          host.Delays[0].Point == new MonsterPoint(0, 0) &&
          host.Delays[0].Target is null &&
          host.Delays[0].DelayMs == 500 && host.Delays[0].Kind == 0,
        "spider house schedules the same kind-0 500ms child message");
    host.CanWalkResult = false;
    spiderHouse.OnSpawnMessage();
    Check(host.Spawned.Count == 0 && host.LastCanWalkPoint == new MonsterPoint(0, 1) &&
          host.LastCanWalkCheckObjects,
        "spider spawn checks y+1 with object collision");
    host.CanWalkResult = true;
    spiderHouse.OnSpawnMessage();
    Check(host.Spawned.Count == 1 && host.Spawned[0].Point == new MonsterPoint(0, 1),
        "spider spawns at y+1 when walkable");
    for (int i = 0; i < 15; i++) spiderHouse.State.Children.Add(new MonsterActor());
    spiderHouse.OnSpawnMessage();
    Check(host.Spawned.Count == 2,
        "spider queued handler does not re-check the 15-child scheduling cap");
}

// Guard guild branches and raw Bo2B4 timer.
{
    var host = new FakeRuntime { TickCount = 0, AllyResult = true };
    var castleGuild = NewGuild("castle");
    var alliedGuild = NewGuild("ally");
    var guardState = NewActor();
    guardState.Castle = new MonsterCastle { MasterGuild = castleGuild, UnderWar = true };
    var guard = new TGuardUnit(host, guardState);
    var owner = NewActor();
    owner.Guild = alliedGuild;
    var owned = NewActor();
    owned.Master = owner;
    Check(!guard.IsProperTarget(owned), "under-war ally master-owned target is suppressed for a non-attacker");
    guardState.LastHitter = owned;
    Check(guard.IsProperTarget(owned), "last hitter equal to the owned target cancels guild suppression");
    guardState.LastHitter = owner;
    Check(guard.IsProperTarget(owned), "last hitter equal to target master cancels guild suppression");
    guardState.LastHitter = null;
    var direct = NewActor();
    direct.Guild = alliedGuild;
    Check(!guard.IsProperTarget(direct), "direct allied guild target suppressed without attacker exception");
    guardState.LastHitter = direct;
    Check(guard.IsProperTarget(direct), "direct allied target remains proper when it is last hitter");

    host = new FakeRuntime { TickCount = 0 };
    guardState = NewActor();
    guardState.Castle = new MonsterCastle();
    guard = new TGuardUnit(host, guardState);
    var boTarget = NewActor();
    boTarget.Bo2B0 = true;
    boTarget.Bo2B4Tick = unchecked(0u - 120_000u);
    Check(!guard.IsProperTarget(boTarget) && !boTarget.Bo2B0,
        "Bo2B0 timer uses raw subtraction at the 120000ms boundary");
}

// Default inherited IsProperTarget baseline and host-extension boundary.
{
    var monster = NewActor();
    monster.RaceServer = ObjMon2Rules.Animal;
    var player = NewActor();
    player.RaceServer = ObjMon2Rules.Player;
    Check(ObjMon2Rules.DefaultIsProperTarget(monster, player),
        "default non-pet monster baseline accepts a player target");
    Check(!ObjMon2Rules.DefaultIsProperTarget(monster, monster),
        "default baseline rejects self");

    var devilking = NewActor();
    devilking.RaceServer = ObjMon2Rules.DevilkingMonster;
    var customDevilking = NewActor();
    customDevilking.RaceServer = ObjMon2Rules.CustomDevilkingMonster;
    customDevilking.RaceImage = ObjMon2Rules.CustomDevilkingImage;
    var admin = NewActor();
    admin.Admin = true;
    var stone = NewActor();
    stone.StoneMode = true;
    Check(!ObjMon2Rules.DefaultIsProperTarget(monster, devilking) &&
          !ObjMon2Rules.DefaultIsProperTarget(monster, customDevilking) &&
          !ObjMon2Rules.DefaultIsProperTarget(monster, admin) &&
          !ObjMon2Rules.DefaultIsProperTarget(monster, stone),
        "default baseline applies universal devilking/admin/stone exclusions");

    var master = NewActor();
    master.RaceServer = ObjMon2Rules.Animal;
    var pet = NewActor();
    pet.RaceServer = ObjMon2Rules.Animal;
    pet.Master = master;
    var unrelated = NewActor();
    unrelated.RaceServer = ObjMon2Rules.Animal;
    Check(!ObjMon2Rules.DefaultIsProperTarget(pet, master) &&
          !ObjMon2Rules.DefaultIsProperTarget(pet, unrelated),
        "default pet branch rejects its master and unrelated non-player targets");

    var child = NewActor();
    child.RaceServer = ObjMon2Rules.Animal;
    child.Master = pet;
    var sibling = NewActor();
    sibling.RaceServer = ObjMon2Rules.Animal;
    sibling.Master = master;
    Check(!ObjMon2Rules.DefaultIsProperTarget(pet, child) &&
          !ObjMon2Rules.DefaultIsProperTarget(pet, sibling),
        "default pet branch rejects its own pet and same-master siblings");

    var attackingActor = NewActor();
    attackingActor.RaceServer = ObjMon2Rules.Animal;
    attackingActor.Target = pet;
    var attackingMaster = NewActor();
    attackingMaster.RaceServer = ObjMon2Rules.Animal;
    attackingMaster.Target = master;
    var attackingRelative = NewActor();
    attackingRelative.RaceServer = ObjMon2Rules.Animal;
    var attackerMaster = NewActor();
    attackerMaster.RaceServer = ObjMon2Rules.Animal;
    attackerMaster.Master = master;
    attackingRelative.Target = attackerMaster;
    Check(ObjMon2Rules.DefaultIsProperTarget(pet, attackingActor) &&
          ObjMon2Rules.DefaultIsProperTarget(pet, attackingMaster) &&
          ObjMon2Rules.DefaultIsProperTarget(pet, attackingRelative),
        "default pet branch accepts targets attacking the pet, master or same-master unit");

    master.LastHitter = attackingActor;
    Check(ObjMon2Rules.DefaultIsProperTarget(pet, attackingActor),
        "default pet branch follows master's last hitter");
    master.LastHitter = null;
    master.Target = attackingActor;
    Check(ObjMon2Rules.DefaultIsProperTarget(pet, attackingActor),
        "default pet branch follows master's current target");
}

// TArcherGuard target selection, idle direction, wrap gate and reentrant attack.
{
    var host = new FakeRuntime { TickCount = 0 };
    var state = NewActor(x: 0, y: 0);
    state.Castle = new MonsterCastle();
    state.GuardDirection = 4;
    state.ViewRange = 1;
    state.WantRefMessage = false;
    state.RaceServer = 99;
    state.Name = "archer-a";
    var archer = new TArcherGuard(host, state);
    Check(state.Castle is null && state.GuardDirection == -1 &&
          state.ViewRange == 12 && state.WantRefMessage &&
          state.RaceServer == ObjMon2Rules.ArcherGuard &&
          !archer.PkMode && archer.PkThreshold == 0,
        "archer constructor clears castle and applies view/ref/race/guard-direction/PK defaults");
    string? resolvedName = null;
    int initialThreshold = -1;
    archer.Initialize((name, threshold) =>
    {
        resolvedName = name;
        initialThreshold = threshold;
        return (true, 17);
    });
    Check(resolvedName == "archer-a" && initialThreshold == 0 &&
          archer.PkMode && archer.PkThreshold == 17,
        "archer Initialize hook mirrors GetArcherGuardPKMon(name, threshold)");
    archer.Initialize();
    Check(archer.PkMode && archer.PkThreshold == 17,
        "empty-source Initialize overload preserves resolved PK policy");

    host = new FakeRuntime();
    state = NewActor();
    archer = new TArcherGuard(host, state);
    archer.Initialize(true, 10);
    var pkAllowed = NewActor();
    pkAllowed.RaceServer = ObjMon2Rules.Player;
    pkAllowed.PkPoint = 10;
    var pkRejected = NewActor();
    pkRejected.RaceServer = ObjMon2Rules.Player;
    pkRejected.PkPoint = 11;
    var archerAttacker = NewActor();
    archerAttacker.RaceServer = 99;
    archerAttacker.Target = NewActor();
    archerAttacker.Target.RaceServer = ObjMon2Rules.ArcherGuard;
    Check(archer.IsProperTarget(pkAllowed) &&
          !archer.IsProperTarget(pkRejected) &&
          archer.IsProperTarget(archerAttacker),
        "archer PK-attack mode uses inclusive threshold and archer-attacker exception");
    state.LastHitter = pkRejected;
    Check(archer.IsProperTarget(pkRejected),
        "archer PK-attack mode accepts its last hitter above threshold");
    pkAllowed.Admin = true;
    Check(!archer.IsProperTarget(pkAllowed),
        "archer PK-attack mode still rejects admin targets");

    state.WalkTick = uint.MaxValue;
    state.WalkSpeed = 0;
    state.WalkDelay = 1;
    host = new FakeRuntime { TickCount = 0 };
    archer = new TArcherGuard(host, state);
    host.Visible.Add(NewActor(x: 1, y: 0));
    archer.Run();
    Check(state.WalkTick == uint.MaxValue && host.SetTargetCalls == 0,
        "archer walk gate uses tick_diff wrap value");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor(x: 0, y: 0);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.NextHitTime = 1000;
    var dead = NewActor(x: 0, y: 0);
    dead.Dead = true;
    var ghost = NewActor(x: 0, y: 0);
    ghost.Ghost = true;
    var truck = NewActor(x: 1, y: 0);
    truck.RaceServer = ObjMon2Rules.Truck;
    var archerOther = NewActor(x: 1, y: 0);
    archerOther.RaceServer = ObjMon2Rules.ArcherGuard;
    var movingOther = NewActor(x: 1, y: 0);
    movingOther.RaceServer = ObjMon2Rules.MoveArcherGuard;
    var tieFirst = NewActor(x: 2, y: 0);
    tieFirst.PkLevel = 2;
    var tieSecond = NewActor(x: 0, y: 2);
    tieSecond.PkLevel = 2;
    host.Visible.AddRange([dead, ghost, truck, archerOther, movingOther, tieFirst, tieSecond]);
    archer = new TArcherGuard(host, state);
    archer.Run();
    Check(ReferenceEquals(state.Target, tieFirst) && state.WalkTick == 100,
        "archer selects first proper candidate at minimum Manhattan distance and excludes races");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.WalkTick = 0;
    state.TargetPosition = new MonsterPoint(4, 5);
    state.Target = NewActor(x: 20, y: 20);
    host.Visible.Add(NewActor(x: 9999, y: 0));
    archer = new TArcherGuard(host, state);
    archer.Run();
    Check(state.Target is null && state.TargetPosition == new MonsterPoint(-1, -1) &&
          host.SetTargetCalls == 1,
        "archer ignores radius-9999 candidates and DelTargetCreat resets destination coordinates");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.Direction = 0;
    archer = new TArcherGuard(host, state);
    state.GuardDirection = 3;
    archer.Run();
    Check(state.Direction == 3 && host.TurnToCalls.SequenceEqual([3]),
        "archer idle restores GuardDirection through TurnTo");

    // Attack direction, RM_FLYAXE and reentry after HitTick is updated.
    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor();
    state.WalkTick = 2000;
    state.NextHitTime = 1000;
    state.HitTick = 0;
    var target = NewActor(x: 5, y: 1);
    target.PkLevel = 2;
    target.NativeId = 0x1234_5678L;
    host.Visible.Add(target);
    archer = new TArcherGuard(host, state);
    bool once = false;
    host.OnPerformAttack = (_, _, _) =>
    {
        if (once) return;
        once = true;
        archer.Run();
    };
    archer.Run();
    Check(host.AttackCount == 1 && state.HitTick == 2000 &&
          host.Refs.Any(r => r.Message == ObjMon2Rules.RM_FLYAXE &&
                             r.Value == target.NativeId),
        "archer updates HitTick before attack callback and emits RM_FLYAXE with target pointer");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    host.Visible.Add(NewActor(x: 1, y: 0));
    archer = new ThrowingArcherGuard(host, state);
    archer.Run();
    Check(host.Logs[^1] == "[Exception] TArcherGuard:Run Error; Code=9",
        "archer Run reports source scan code 9 without appending exception text");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor();
    state.WalkTick = 2000;
    state.WalkSpeed = 1;
    state.HitTick = 0;
    state.NextHitTime = 0;
    state.Target = NewActor(x: 1, y: 0);
    host.OnPerformAttack = (_, _, _) => throw new InvalidOperationException("attack");
    archer = new TArcherGuard(host, state);
    archer.Run();
    Check(host.Logs[^1] == "[Exception] TArcherGuard:Run Error; Code=17",
        "archer Run reports code 17 when guard attack throws");
}

// TArcherPolice inherits TArcherGuard and overrides only its race.
{
    var host = new FakeRuntime();
    var state = NewActor();
    state.Castle = new MonsterCastle();
    state.GuardDirection = 6;
    var police = new TArcherPolice(host, state);
    Check(typeof(TArcherGuard).IsAssignableFrom(typeof(TArcherPolice)) &&
          !typeof(TMoveArcherGuard).IsAssignableFrom(typeof(TArcherPolice)) &&
          state.RaceServer == ObjMon2Rules.ArcherPolice &&
          state.RaceServer == 20 &&
          state.Castle is null && state.GuardDirection == -1,
        "archer police inherits archer guard defaults and overrides race to 20");
}

// TMoveArcherGuard race, pickup/unlock boundaries, patrol selection and reentry.
{
    var host = new FakeRuntime { TickCount = 0, MoveGuardPicksItems = true };
    var state = NewActor();
    state.Castle = new MonsterCastle();
    state.GuardDirection = 5;
    state.ViewRange = 1;
    state.WantRefMessage = false;
    state.TargetPosition = new MonsterPoint(9, 9);
    state.PatrolIndex = 7;
    state.KeepCount = 8;
    state.KeepMaxCount = 9;
    state.Name = "patrol-a";
    state.PatrolPoints.AddRange([new MonsterPoint(0, 0), new MonsterPoint(10, 0), new MonsterPoint(20, 0)]);
    state.WalkWaitLocked = true;
    state.WalkWaitTick = uint.MaxValue;
    state.WalkWait = 0;
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    var mover = new TMoveArcherGuard(host, state);
    Check(typeof(TGuardUnit).IsAssignableFrom(typeof(TMoveArcherGuard)) &&
          !typeof(TArcherGuard).IsAssignableFrom(typeof(TMoveArcherGuard)) &&
          state.Castle is null && state.GuardDirection == -1 &&
          state.ViewRange == 12 && state.WantRefMessage &&
          state.RaceServer == ObjMon2Rules.ArcherGuard &&
          state.TargetPosition == new MonsterPoint(-1, -1) &&
          state.PatrolIndex == 0 && state.KeepCount == 0 && state.KeepMaxCount == 0 &&
          !mover.PkMode && mover.PkThreshold == 0,
        "moving archer directly inherits TGuardUnit and applies source constructor defaults");
    string? resolvedName = null;
    mover.Initialize((name, threshold) =>
    {
        resolvedName = name;
        Check(threshold == 0, "moving archer Initialize receives initial PK threshold");
        return (true, 11);
    });
    Check(resolvedName == "patrol-a" && mover.PkMode && mover.PkThreshold == 11,
        "moving archer Initialize hook mirrors GetArcherGuardPKMon");
    mover.Initialize(false, 0);
    mover.Run();
    Check(!state.WalkWaitLocked && host.PickUpCalls == 1 && state.WalkTick == 0,
        "unlock and item pickup use raw wait timer before strict inner walk gate");

    host.TickCount = 1;
    mover.Run();
    Check(state.PatrolIndex == 1 && state.TargetPosition == new MonsterPoint(10, 0) &&
          state.KeepMaxCount == 15 && state.KeepCount == 1 && host.GotoTargetCalls == 1,
        "first patrol step advances index to 1, computes KeepMax Max+Round(0.5Max), and calls GotoTarget");

    host = new FakeRuntime { TickCount = 1, MoveGuardPicksItems = true };
    mover = new TMoveArcherGuard(host, state);
    state.TargetPosition = new MonsterPoint(10, 0);
    state.KeepCount = 16;
    state.KeepMaxCount = 15;
    state.PatrolIndex = 1;
    state.Position = new MonsterPoint(5, 0);
    state.WalkTick = 0;
    state.WalkWaitLocked = false;
    mover.RunPatrolStep();
    Check(state.PatrolIndex == 2 && state.TargetPosition == new MonsterPoint(20, 0) &&
          state.KeepMaxCount == 23 && state.KeepCount == 1,
        "KeepCount > KeepMaxCount discards target and advances to next patrol point");

    host = new FakeRuntime { TickCount = 1, MoveGuardPicksItems = true };
    state = NewActor();
    state.PatrolPoints.Add(new MonsterPoint(1, 1));
    state.WalkWaitLocked = true;
    state.WalkWaitTick = uint.MaxValue;
    mover = new TMoveArcherGuard(host, state);
    mover.RunPatrolStep();
    Check(state.WalkWaitLocked && host.PickUpCalls == 0,
        "single-point patrol skips wait unlock and pickup entirely");

    host = new FakeRuntime { TickCount = 1, MoveGuardPicksItems = false };
    state = NewActor();
    state.PatrolPoints.AddRange([new MonsterPoint(0, 0), new MonsterPoint(10, 0)]);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    bool patrolReentered = false;
    mover = new TMoveArcherGuard(host, state);
    host.OnGotoTarget = _ =>
    {
        if (patrolReentered) return;
        patrolReentered = true;
        mover.RunPatrolStep();
    };
    mover.RunPatrolStep();
    Check(host.GotoTargetCalls == 1 && state.KeepCount == 1,
        "patrol updates WalkTick before GotoTarget callback and blocks duplicate step on reentry");

    host = new FakeRuntime { TickCount = 200, MoveGuardPicksItems = true };
    state = NewActor();
    state.PatrolPoints.AddRange([new MonsterPoint(0, 0), new MonsterPoint(10, 0)]);
    state.WalkWaitLocked = true;
    state.WalkWaitTick = 100;
    state.WalkWait = int.MinValue;
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.WalkStep = 10;
    mover = new TMoveArcherGuard(host, state);
    mover.RunPatrolStep();
    uint equalWaitTick = unchecked(100u + 0x80000000u);
    Check(state.WalkWaitLocked && host.PickUpCalls == 1 && host.GotoTargetCalls == 0,
        "moving archer treats raw WalkWait as unsigned LongWord");
    host.TickCount = equalWaitTick;
    mover.RunPatrolStep();
    Check(state.WalkWaitLocked && host.PickUpCalls == 2 && host.GotoTargetCalls == 0,
        "moving archer unlock gate is strict greater even at 0x80000000 elapsed");
    host.TickCount = unchecked(equalWaitTick + 1);
    mover.RunPatrolStep();
    Check(!state.WalkWaitLocked && host.GotoTargetCalls == 1,
        "moving archer unlocks once raw unsigned elapsed exceeds WalkWait");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.Position = new MonsterPoint(0, 0);
    state.PatrolPoints.AddRange([
        new MonsterPoint(0, 0),
        new MonsterPoint(int.MinValue, int.MinValue)
    ]);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    mover = new TMoveArcherGuard(host, state);
    mover.RunPatrolStep();
    int expectedOverflowKeepMax = unchecked(
        int.MinValue + (int)Math.Round(int.MinValue * 0.5, MidpointRounding.ToEven));
    Check(state.KeepMaxCount == expectedOverflowKeepMax && state.KeepMaxCount == 1_073_741_824,
        "patrol KeepMax addition preserves unchecked 32-bit overflow");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.PatrolPoints.AddRange([new MonsterPoint(0, 0), new MonsterPoint(4, 0)]);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.WalkCount = int.MaxValue;
    state.WalkStep = int.MaxValue;
    mover = new TMoveArcherGuard(host, state); // Constructor resets patrol counts, not WalkCount.
    mover.RunPatrolStep();
    Check(state.WalkCount == int.MinValue,
        "patrol Inc(m_nWalkCount) wraps from Int32.MaxValue to Int32.MinValue");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.NextHitTime = 1000;
    var guardRace = NewActor(x: 0, y: 0);
    guardRace.RaceServer = ObjMon2Rules.Guard;
    var ghost = NewActor(x: 1, y: 0);
    ghost.Ghost = true;
    ghost.PkLevel = 2;
    var tieFirst = NewActor(x: 3, y: 0);
    tieFirst.PkLevel = 2;
    var tieSecond = NewActor(x: 0, y: 3);
    tieSecond.PkLevel = 2;
    host.Visible.AddRange([guardRace, ghost, tieFirst, tieSecond]);
    mover = new TMoveArcherGuard(host, state);
    mover.Run();
    Check(ReferenceEquals(state.Target, ghost) && state.TargetPosition == new MonsterPoint(-1, -1),
        "moving archer target scan skips Guard but not Ghost; target bypasses patrol");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor();
    state.WalkTick = 2000;
    state.NextHitTime = 1000;
    state.HitTick = 0;
    var target = NewActor(x: 5, y: 1);
    target.PkLevel = 2;
    target.NativeId = 0x1020_3040L;
    host.Visible.Add(target);
    mover = new TMoveArcherGuard(host, state);
    bool once = false;
    host.OnPerformAttack = (_, _, _) =>
    {
        if (once) return;
        once = true;
        mover.Run();
    };
    mover.Run();
    Check(host.AttackCount == 1 && state.HitTick == 2000 &&
          host.Refs.Any(r => r.Message == ObjMon2Rules.RM_FLYAXE &&
                             r.Value == target.NativeId),
        "moving archer reentrant attack is suppressed by pre-callback HitTick update");
}

// Devilking archer and icicle guard.
{
    var host = new FakeRuntime { TickCount = 100 };
    var state = NewActor();
    state.MapName = "a";
    state.Castle = new MonsterCastle();
    state.GuardDirection = 4;
    state.ViewRange = 1;
    state.WantRefMessage = false;
    var master = NewActor();
    master.MapName = "b";
    state.Master = master;
    var devil = new TDevilkingArcherGuard(host, state);
    Check(state.Castle is null && state.GuardDirection == -1 &&
          state.ViewRange == 12 && state.WantRefMessage &&
          state.RaceServer == ObjMon2Rules.DevilkingArcher,
        "devilking archer constructor clears castle and sets view/ref/guard-direction/race");
    devil.Run();
    Check(host.MakeGhostCalls == 1 && host.BaseRunCalls == 0,
        "devilking archer makes ghost and exits before inherited Run when master is on another map");

    host = new FakeRuntime { TickCount = 100, MonstersIgnoreOfflinePlayers = true };
    state = NewActor(x: 0, y: 0);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.NextHitTime = 1000;
    var offline = NewActor(x: 0, y: 0);
    offline.RaceServer = ObjMon2Rules.Player;
    offline.Offline = true;
    var custom = NewActor(x: 4, y: 0);
    custom.RaceServer = ObjMon2Rules.CustomDevilkingMonster;
    custom.RaceImage = ObjMon2Rules.CustomDevilkingImage;
    var standard = NewActor(x: 2, y: 0);
    standard.RaceServer = ObjMon2Rules.DevilkingMonster;
    var far = NewActor(x: 9999, y: 0);
    far.RaceServer = ObjMon2Rules.DevilkingMonster;
    host.Visible.AddRange([offline, custom, standard, far]);
    devil = new TDevilkingArcherGuard(host, state);
    devil.Run();
    Check(ReferenceEquals(state.Target, standard),
        "devilking scanner suppresses offline and chooses nearest 108 or 154/img156 target");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.TargetPosition = new MonsterPoint(3, 4);
    state.Target = NewActor(x: 7, y: 7);
    devil = new TDevilkingArcherGuard(host, state);
    devil.Run();
    Check(state.Target is null && state.TargetPosition == new MonsterPoint(-1, -1),
        "devilking archer DelTargetCreat resets target destination when scan finds nobody");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor();
    state.WalkTick = 2000;
    state.HitTick = 0;
    state.NextHitTime = 1000;
    var devilTarget = NewActor(x: 3, y: 2);
    devilTarget.RaceServer = ObjMon2Rules.DevilkingMonster;
    devilTarget.NativeId = 0x2222_3333L;
    host.Visible.Add(devilTarget);
    devil = new TDevilkingArcherGuard(host, state);
    devil.Run();
    Check(host.AttackCount == 1 && state.HitTick == 2000 &&
          host.Refs.Any(r => r.Message == ObjMon2Rules.RM_FLYAXE &&
                             r.Value == devilTarget.NativeId),
        "devilking archer attacks and emits RM_FLYAXE with target pointer");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor();
    state.WalkTick = 2000;
    state.HitTick = 0;
    state.NextHitTime = 1000;
    devilTarget = NewActor(x: 2, y: 0);
    devilTarget.RaceServer = ObjMon2Rules.DevilkingMonster;
    host.Visible.Add(devilTarget);
    devil = new TDevilkingArcherGuard(host, state);
    bool devilReentered = false;
    host.OnPerformAttack = (_, _, _) =>
    {
        if (devilReentered) return;
        devilReentered = true;
        devil.Run();
    };
    devil.Run();
    Check(host.AttackCount == 1 && state.HitTick == 2000,
        "devilking archer updates HitTick before attack callback and blocks reentrant repeat");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.Direction = 0;
    devil = new TDevilkingArcherGuard(host, state);
    state.GuardDirection = 5;
    devil.Run();
    Check(state.Direction == 5 && host.BaseRunCalls == 1, "devilking idle restores GuardDirection then runs base");

    // TIcicleMonster inherits TGuardUnit, not TArcherGuard.
    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.Castle = new MonsterCastle();
    state.RaceServer = 77;
    state.GuardDirection = 5;
    var icicle = new TIcicleMonster(host, state);
    Check(icicle is TGuardUnit && !typeof(TArcherGuard).IsAssignableFrom(typeof(TIcicleMonster)) &&
          state.RaceServer == 77 &&
          state.Castle is null && state.ViewRange == 8 && state.GuardDirection == -1,
        "icicle inherits TGuardUnit, clears castle and preserves host race value");

    var admin = NewActor();
    admin.Admin = true;
    Check(!icicle.IsProperTarget(admin), "icicle immune filter rejects admin");
    var smart = NewActor();
    smart.RaceServer = ObjMon2Rules.Player;
    Check(icicle.IsProperTarget(smart), "icicle accepts smart actors");
    var attacksArcher = NewActor();
    attacksArcher.RaceServer = 99;
    attacksArcher.Target = NewActor();
    attacksArcher.Target.RaceServer = ObjMon2Rules.ArcherGuard;
    Check(icicle.IsProperTarget(attacksArcher), "icicle accepts a target attacking an archer");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor(x: 0, y: 0);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.NextHitTime = 1000;
    state.TargetPosition = new MonsterPoint(5, 6);
    state.Target = NewActor(x: 20, y: 20);
    var distanceTen = NewActor(x: 10, y: 0);
    distanceTen.RaceServer = ObjMon2Rules.Player;
    host.Visible.Add(distanceTen);
    icicle = new TIcicleMonster(host, state);
    icicle.Run();
    Check(state.Target is null && state.TargetPosition == new MonsterPoint(-1, -1),
        "icicle strict radius-10 scan excludes distance 10 and resets target destination on miss");

    host = new FakeRuntime { TickCount = 2000 };
    state = NewActor(x: 0, y: 0);
    state.WalkTick = 2000;
    state.HitTick = 0;
    state.NextHitTime = 1000;
    var target = NewActor(x: 9, y: 0);
    target.RaceServer = ObjMon2Rules.Player;
    target.NativeId = 0x4444_5555L;
    host.Visible.Add(target);
    icicle = new TIcicleMonster(host, state);
    bool once = false;
    host.OnPerformAttack = (_, _, _) =>
    {
        if (once) return;
        once = true;
        icicle.Run();
    };
    icicle.Run();
    Check(host.AttackCount == 1 && state.HitTick == 2000 &&
          host.Refs.Any(r => r.Message == ObjMon2Rules.RM_LIGHTING &&
                             r.Direction == 1 && r.Value == target.NativeId),
        "icicle reentrant attack is suppressed and emits RM_LIGHTING with direction 1");
}

// TGuardMonster Obj_Actor gate, map branches, first-match selection and possess reentry.
{
    var host = new FakeRuntime { TickCount = 0, AttackDirection = true };
    host.BackPositionProvider = _ => new MonsterPoint(1, 1);
    var state = NewActor(x: 0, y: 0);
    state.Direction = 6;
    var target = NewActor(x: 5, y: 4);
    target.ObjectGameKind = 0;
    state.Target = target;
    var guard = new TGuardMonster(host, state);
    Check(!typeof(TGuardUnit).IsAssignableFrom(typeof(TGuardMonster)) &&
          state.ViewRange == 7 && !state.CanMoveMode,
        "guard monster inherits TAnimalObject semantics, not TGuardUnit, and applies view/move defaults");
    Check(!guard.AttackTarget() && ReferenceEquals(state.Target, target) && host.Refs.Count == 0,
        "guard rejects non-Obj_Actor targets without clearing or messaging");

    var wrongMap = NewActor();
    wrongMap.MapName = "other";
    state.MapName = "home";
    state.TargetPosition = new MonsterPoint(7, 8);
    state.Target = wrongMap;
    Check(!guard.AttackTarget() && state.Target is null &&
          state.TargetPosition == new MonsterPoint(-1, -1),
        "guard AttackTarget clears wrong-map target and resets TAnimalObject destination");
    state.Target = target;
    state.MapName = string.Empty;

    target.ObjectGameKind = ObjMon2Rules.OBJ_ACTOR;
    state.HitTick = uint.MaxValue;
    state.NextHitTime = 0;
    state.HitDelay = 0;
    Check(guard.AttackTarget() && host.AttackCount == 0,
        "guard hit cooldown uses tick_diff wrap and returns true for a same-map actor");

    host = new FakeRuntime { TickCount = 100 };
    host.BackPositionProvider = _ => new MonsterPoint(1, 1);
    state = NewActor(x: 0, y: 0);
    state.Direction = 6;
    target = NewActor(x: 5, y: 4);
    target.LastHitter = NewActor();
    target.ExperienceHitter = NewActor();
    state.Target = target;
    guard = new TGuardMonster(host, state);
    MonsterPoint seenPosition = default;
    byte seenDirection = 255;
    host.OnPerformAttack = (actor, _, _) =>
    {
        seenPosition = actor.Position;
        seenDirection = (byte)actor.Direction;
    };
    Check(guard.AttackTarget(), "guard attack succeeds");
    Check(seenPosition == new MonsterPoint(1, 1) && seenDirection == 3 &&
          state.Position == new MonsterPoint(0, 0) && state.Direction == 6 &&
          host.Refs.Any(r => r.Message == ObjMon2Rules.RM_HIT) &&
          ReferenceEquals(target.LastHitter, state) && target.ExperienceHitter is null &&
          host.TurnToCalls.SequenceEqual([6]) && host.BreakHolySeizeCalls == 1,
        "guard attack uses temporary back position/direction, restores state, sets hitter and breaks seize");

    // Inherited TBaseObject.IsProperTarget policy is supplied by the host extension.
    host = new FakeRuntime { TickCount = 0 };
    state = NewActor();
    state.Castle = new MonsterCastle { UnderWar = true };
    guard = new TGuardMonster(host, state);
    var adminTarget = NewActor();
    adminTarget.Admin = true;
    var playerTarget = NewActor();
    playerTarget.RaceServer = ObjMon2Rules.Player;
    Check(!guard.IsProperTarget(adminTarget) && guard.IsProperTarget(playerTarget),
        "guard monster uses inherited default proper-target exclusions instead of castle guard rules");
    int callsBeforeOverride = host.ProperTargetCalls.Count;
    host.ProperTargetProvider = (_, _) => false;
    bool delegatedResult = guard.IsProperTarget(playerTarget);
    Check(!delegatedResult && host.ProperTargetCalls.Count == callsBeforeOverride + 1 &&
          ReferenceEquals(host.ProperTargetCalls[^1].Target, playerTarget),
        "guard monster delegates its full inherited target policy to the optional extension");

    // Stale cleanup runs after BaseRun and before the guarded section.
    host = new FakeRuntime { TickCount = 100 };
    state = NewActor(x: 0, y: 0);
    state.TargetPosition = new MonsterPoint(4, 5);
    state.Target = NewActor(x: 9, y: 0);
    state.HitTick = 100;
    state.NextHitTime = 1000;
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(state.Target is null && state.TargetPosition == new MonsterPoint(-1, -1) &&
          host.BaseRunCalls == 1,
        "guard stale target cleanup runs after BaseRun and resets destination coordinates");

    // First visible proper candidate, not closest.
    host = new FakeRuntime { TickCount = 100 };
    state = NewActor(x: 0, y: 0);
    state.HitTick = 0;
    state.NextHitTime = 0;
    var first = NewActor(x: 5, y: 0);
    first.PkLevel = 2;
    var closer = NewActor(x: 1, y: 0);
    closer.PkLevel = 2;
    var truck = NewActor(x: 0, y: 0);
    truck.RaceServer = ObjMon2Rules.Truck;
    var protectedPet = NewActor(x: 0, y: 0);
    protectedPet.IsGamePet = true;
    protectedPet.DisableAttackPet = true;
    protectedPet.PkLevel = 2;
    host.Visible.AddRange([truck, protectedPet, first, closer]);
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(ReferenceEquals(state.Target, first),
        "guard monster takes first proper visible target rather than ClosestTarget");

    // Walk wrap / raw wait timer in one run.
    host = new FakeRuntime { TickCount = 0 };
    state = NewActor();
    state.WalkTick = uint.MaxValue;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.WalkWaitLocked = true;
    state.WalkWaitTick = uint.MaxValue;
    state.WalkWait = 0;
    state.HitTick = uint.MaxValue;
    state.NextHitTime = 0;
    guard = new TGuardMonster(host, state);
    state.CanMoveMode = true;
    guard.Run();
    Check(!state.WalkWaitLocked && state.WalkTick == uint.MaxValue && state.WalkCount == 0,
        "guard wait unlock is raw subtraction while walk gate is tick_diff");

    host = new FakeRuntime { TickCount = 200 };
    state = NewActor();
    state.WalkTick = 200;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.WalkStep = 10;
    state.WalkWaitLocked = true;
    state.WalkWaitTick = 100;
    state.WalkWait = int.MinValue;
    state.HitTick = 200;
    state.NextHitTime = 1000;
    guard = new TGuardMonster(host, state);
    state.CanMoveMode = true;
    guard.Run();
    uint equalWaitTick = unchecked(100u + 0x80000000u);
    Check(state.WalkWaitLocked && state.WalkTick == 200,
        "guard monster treats raw WalkWait as unsigned LongWord");
    host.TickCount = equalWaitTick;
    state.HitTick = equalWaitTick;
    guard.Run();
    Check(state.WalkWaitLocked && state.WalkTick == 200,
        "guard monster wait unlock remains locked at exactly 0x80000000 elapsed");
    host.TickCount = unchecked(equalWaitTick + 1);
    state.HitTick = host.TickCount;
    guard.Run();
    Check(!state.WalkWaitLocked && state.WalkTick == host.TickCount,
        "guard monster unlocks after unsigned elapsed exceeds raw WalkWait");

    // GuardianLevel and Mirror map branches.
    host = new FakeRuntime { TickCount = 100, GuardianLevelMap = true };
    state = NewActor();
    state.MapName = "field";
    state.TargetPosition = new MonsterPoint(7, 8);
    var owner = NewActor();
    owner.MapName = "mirror";
    state.Master = owner;
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(host.MakeGhostCalls == 1 && host.SpaceMoveCalls.Count == 0 && host.BaseRunCalls == 1,
        "guardian-level mismatch makes ghost and exits");

    host = new FakeRuntime { TickCount = 100, MirrorMap = true };
    state = NewActor();
    state.MapName = "field";
    state.TargetPosition = new MonsterPoint(7, 8);
    owner = NewActor();
    owner.MapName = "mirror";
    state.Master = owner;
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(host.MakeGhostCalls == 0 && host.SpaceMoveCalls.Count == 1 &&
          host.SpaceMoveCalls[0].MapName == "mirror" &&
          host.SpaceMoveCalls[0].Point == new MonsterPoint(7, 8) &&
          host.SpaceMoveCalls[0].Range == 1,
        "mirror map mismatch uses existing TargetPosition and exits");

    // Far-from-master SpaceMove uses existing TargetPosition even when target is nonnull.
    host = new FakeRuntime { TickCount = 100 };
    state = NewActor(x: 25, y: 0);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.TargetPosition = new MonsterPoint(7, 8);
    state.HitTick = 100;
    state.NextHitTime = 1000;
    owner = NewActor(x: 0, y: 0);
    state.Master = owner;
    state.Target = NewActor(x: 18, y: 0); // Within 8 of pet and 20 of master, so it survives cleanup.
    host.BackPositionProvider = _ => new MonsterPoint(19, 0);
    guard = new TGuardMonster(host, state);
    state.CanMoveMode = true;
    guard.Run();
    Check(host.SpaceMoveCalls.Count == 1 && host.SpaceMoveCalls[0].Point == new MonsterPoint(7, 8),
        "far pet SpaceMove uses stored TargetPosition instead of recomputed back position");

    // Anti-stack occupancy check.
    host = new FakeRuntime { TickCount = 100, HasMovingObjectResult = true };
    host.BackPositionProvider = _ => new MonsterPoint(3, 4);
    state = NewActor(x: 4, y: 4);
    state.WalkTick = 0;
    state.WalkSpeed = 0;
    state.WalkDelay = 0;
    state.HitTick = 100;
    state.NextHitTime = 1000;
    owner = NewActor(x: 5, y: 5);
    state.Master = owner;
    guard = new TGuardMonster(host, state);
    state.CanMoveMode = true;
    guard.Run();
    Check(host.MovingObjectCalls.Count == 1 && state.TargetPosition == new MonsterPoint(4, 4) &&
          host.GotoTargetCalls == 1,
        "guard anti-stack check redirects target to current tile when moving object occupies back position");

    // SlaveRelax returns after base and stale-target cleanup.
    host = new FakeRuntime { TickCount = 100 };
    state = NewActor(x: 0, y: 0);
    owner = NewActor();
    owner.SlaveRelax = true;
    state.Master = owner;
    guard = new TGuardMonster(host, state);
    state.CanMoveMode = true;
    guard.Run();
    Check(host.BaseRunCalls == 1 && host.GotoTargetCalls == 0 && host.AttackCount == 0,
        "slave-relax exits after inherited Run");

    // Reentry during PerformAttack does not reuse cooldown.
    host = new FakeRuntime { TickCount = 2000 };
    host.BackPositionProvider = _ => new MonsterPoint(1, 1);
    state = NewActor(x: 5, y: 5);
    state.HitTick = 0;
    state.NextHitTime = 1000;
    target = NewActor(x: 6, y: 5);
    state.Target = target;
    guard = new TGuardMonster(host, state);
    bool once = false;
    host.OnPerformAttack = (_, _, _) =>
    {
        if (once) return;
        once = true;
        guard.Run();
    };
    guard.AttackTarget();
    Check(host.AttackCount == 1 && state.HitTick == 2000,
        "guard HitTick update precedes PerformAttack and blocks reentrant repeat");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.HitTick = 0;
    state.NextHitTime = 0;
    host.Visible.Add(NewActor(x: 1, y: 0));
    host.ProperTargetProvider = (_, _) => throw new InvalidOperationException("proper");
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(host.Logs[^1] == "TGuardMonster.Run Error, ErrCode = 3",
        "guard monster logs source ErrCode 3 when IsProperTarget throws");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.HitTick = 0;
    state.NextHitTime = 0;
    host.Visible.Add(NewActor(x: 1, y: 0));
    host.OnSetTarget = (_, selected) =>
    {
        if (selected is not null) throw new InvalidOperationException("set target");
    };
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(host.Logs[^1] == "TGuardMonster.Run Error, ErrCode = 4",
        "guard monster logs source ErrCode 4 when SetTargetCreat throws");

    host = new FakeRuntime { TickCount = 100 };
    state = NewActor();
    state.HitTick = 0;
    state.NextHitTime = 0;
    state.Target = NewActor(x: 1, y: 0);
    host.OnPerformAttack = (_, _, _) => throw new InvalidOperationException("attack");
    guard = new TGuardMonster(host, state);
    guard.Run();
    Check(host.Logs[^1] == "TGuardMonster.Run Error, ErrCode = 5",
        "guard monster logs source ErrCode 5 when AttackTarget throws");
}

// Castle door/wall protocol constants and soccer/experience behavior.
{
    var host = new FakeRuntime { TickCount = 50 };
    var state = NewActor(x: 10, y: 10);
    state.Opened = true;
    state.Animal = true;
    state.StickMode = false;
    state.AntiPoison = 0;
    state.Direction = 5;
    var door = new TCastleDoor(host, state);
    Check(door is TGuardUnit && !state.Opened && !state.Animal && state.StickMode &&
          state.AntiPoison == 200 && state.Direction == 5,
        "castle door constructor resets opened/animal/stick/anti-poison without changing direction");
    door.Initialize();
    Check(state.Direction == 5,
        "castle door Initialize keeps source-commented direction untouched");
    door.Open();
    Check(state.Opened && state.StoneMode && !state.Bo2B9 &&
          host.Refs[^1].Message == ObjMon2Rules.RM_DIGUP,
        "castle door open emits RM_DIGUP and disables bo2B9 map visibility");
    door.Close();
    Check(!state.Opened && !state.StoneMode && state.Bo2B9 &&
          host.Refs[^1].Message == ObjMon2Rules.RM_DIGDOWN,
        "castle door close emits RM_DIGDOWN and restores bo2B9 map visibility");
    door.RefStatus();
    Check(host.Refs[^1].Message == ObjMon2Rules.RM_ALIVE, "castle door RefStatus emits RM_ALIVE");
    state.HitPoints = 1;
    state.MaxHitPoints = 4;
    state.Direction = 0;
    door.Run();
    Check(host.Refs[^1].Message == ObjMon2Rules.RM_TURN, "castle door frame update emits RM_TURN");

    host = new FakeRuntime { TickCount = 50 };
    state = NewActor(x: 10, y: 10);
    state.HitPoints = unchecked((int)0x80000000u);
    state.MaxHitPoints = -1;
    door = new TCastleDoor(host, state);
    door.Close();
    Check(state.Direction == 1 && state.Bo2B9 &&
          host.Refs[^1].Message == ObjMon2Rules.RM_DIGDOWN &&
          host.Refs[^1].Direction == 1,
        "castle door Close computes HP/MaxHP ratio as LongWord with banker's rounding");
    state.Direction = 7;
    door.RefStatus();
    Check(state.Direction == 1 && host.Refs[^1].Message == ObjMon2Rules.RM_ALIVE &&
          host.Refs[^1].Direction == 1,
        "castle door RefStatus uses raw unsigned HP/MaxHP frame");
    state.Direction = 0;
    door.Run();
    Check(state.Direction == 1 && host.Refs[^1].Message == ObjMon2Rules.RM_TURN,
        "castle door Run emits the unsigned-frame direction");

    host = new FakeRuntime { TickCount = 50 };
    state = NewActor();
    state.MapFlagSet = true;
    state.Direction = 7;
    var wall = new TWallStructure(host, state);
    Check(wall is TGuardUnit && !state.MapFlagSet && state.Direction == 7,
        "wall constructor clears boSetMapFlaged without changing direction");
    wall.Initialize();
    Check(state.Direction == 0, "wall Initialize resets direction to zero");
    state.HitPoints = unchecked((int)0x80000000u);
    state.MaxHitPoints = -1;
    wall.RefStatus();
    Check(state.Direction == 1 && host.Refs[^1].Message == ObjMon2Rules.RM_ALIVE &&
          host.Refs[^1].Direction == 1,
        "wall RefStatus computes unsigned HP/MaxHP frame");
    state.Direction = 0;
    wall.Run();
    Check(state.Direction == 1 && host.Refs[^1].Message == ObjMon2Rules.RM_DIGUP,
        "wall Run computes unsigned HP/MaxHP frame");
    wall.RefStatus();
    Check(host.Refs[^1].Message == ObjMon2Rules.RM_ALIVE, "wall RefStatus emits RM_ALIVE");
    state.HitPoints = 1;
    state.MaxHitPoints = 10;
    wall.Run();
    Check(host.Refs[^1].Message == ObjMon2Rules.RM_DIGUP, "wall run frame update emits RM_DIGUP");
    wall.Die();
    Check(host.Refs[^1].Message == ObjMon2Rules.RM_DIGUP, "wall death emits RM_DIGUP");

    var random = new ScriptedRandom(3, 3, 3);
    host = new FakeRuntime { TickCount = 50 };
    state = NewActor(random);
    var ball = new TSoccerBall(host, state);
    var hitter = NewActor();
    hitter.Direction = 2;
    ball.Struck(hitter);
    Check(ball.RemainingSteps == 7, "soccer ball first strike adds random+4");
    ball.Struck(hitter);
    ball.Struck(hitter);
    Check(ball.RemainingSteps == 20 && host.NextPositionSteps[^1] == 20,
        "soccer ball step count caps at 20");
    state.TargetPosition = new MonsterPoint(3, 3);
    ball.Run();
    Check(state.Direction == 6 && host.GotoTargetCalls == 1,
        "soccer ball reverses direction by four and follows target");

    host = new FakeRuntime { TickCount = 1 };
    state = NewActor();
    ball = new TSoccerBall(host, state);
    ball.Struck(hitter);
    state.TargetPosition = new MonsterPoint(1, 1);
    host.OnGotoTarget = _ => throw new InvalidOperationException("boom");
    ball.Run();
    Check(host.Logs.Contains("TSoccerBall.Run") && host.BaseRunCalls == 1,
        "soccer ball logs T'SoccerBall.Run' and still runs base after caught exception");

    random = new ScriptedRandom(3);
    host = new FakeRuntime { TickCount = 50 };
    state = NewActor(random);
    ball = new TSoccerBall(host, state);
    FieldInfo remainingField = typeof(TSoccerBall).GetField(
        "<RemainingSteps>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic) ??
        throw new InvalidOperationException("TSoccerBall.RemainingSteps backing field missing");
    remainingField.SetValue(ball, int.MaxValue);
    hitter.Direction = 2;
    ball.Struck(hitter);
    int wrappedSteps = Math.Min(20, unchecked(3 + unchecked(int.MaxValue + 4)));
    Check(ball.RemainingSteps == wrappedSteps && wrappedSteps < 0 &&
          host.NextPositionSteps[^1] == wrappedSteps &&
          random.Bounds.SequenceEqual([4]),
        "soccer ball Struck computes Random(4)+(RemainingSteps+4) with unchecked 32-bit overflow");
    state.TargetPosition = new MonsterPoint(4, 7);
    ball.Run();
    Check(state.TargetPosition == new MonsterPoint(-1, 7) && host.GotoTargetCalls == 0,
        "soccer ball empty-step branch resets only target X as in source");

    // Experience AC1 0/1/2/otherwise.
    var expected = new Dictionary<(int Mode, bool Magic), int>
    {
        [(0, false)] = 1, [(0, true)] = 1,
        [(1, false)] = 1, [(1, true)] = 0,
        [(2, false)] = 0, [(2, true)] = 1,
        [(3, false)] = 0, [(3, true)] = 0
    };
    foreach (var pair in expected)
    {
        int mode = pair.Key.Mode;
        bool magic = pair.Key.Magic;
        int count = pair.Value;
        host = new FakeRuntime();
        state = NewActor();
        state.FightExperience = 25;
        state.ExperienceMode = mode;
        var experience = new TExperienceMon(host, state);
        var player = NewActor();
        player.RaceServer = ObjMon2Rules.Player;
        experience.GiveHitterExp(player, magic);
        Check(host.Awards.Count == count, $"experience mode {mode}, magic={magic}");
        if (count == 1)
            Check(host.Awards[0].Player == player && host.Awards[0].Experience == 25 &&
                  !host.Awards[0].HeroShare &&
                  host.RawAwards[0].Experience == 25u, "player award shape");
    }
    host = new FakeRuntime();
    state = NewActor();
    state.FightExperience = 25;
    state.ExperienceMode = 0;
    var experienceMon = new TExperienceMon(host, state);
    var hero = NewActor();
    hero.RaceServer = ObjMon2Rules.Hero;
    hero.Master = NewActor();
    experienceMon.GiveHitterExp(hero, true);
    Check(host.Awards.Count == 1 && host.Awards[0].Player == hero.Master &&
          host.Awards[0].Experience == 25 && host.Awards[0].HeroShare,
        "hero award goes to master with heroShare");

    host = new FakeRuntime();
    state = NewActor();
    state.FightExperience = unchecked((int)0x80000000u);
    state.ExperienceMode = 0;
    experienceMon = new TExperienceMon(host, state);
    var highBitPlayer = NewActor();
    highBitPlayer.RaceServer = ObjMon2Rules.Player;
    experienceMon.GiveHitterExp(highBitPlayer, false);
    Check(host.RawAwards.Count == 1 &&
          host.RawAwards[0].Player == highBitPlayer &&
          host.RawAwards[0].Experience == 0x80000000u &&
          !host.RawAwards[0].HeroShare &&
          host.Awards[0].Experience == int.MinValue,
        "FightExperience is unsigned LongWord; extension receives exact uint and legacy record wraps int");

    host = new FakeRuntime();
    state = NewActor();
    state.FightExperience = 0;
    experienceMon = new TExperienceMon(host, state);
    experienceMon.GiveHitterExp(highBitPlayer, false);
    Check(host.RawAwards.Count == 0 && host.Awards.Count == 0,
        "zero FightExperience does not award");
}

// Legacy host compatibility: no extension interface implementation required.
{
    var legacy = new LegacyRuntime { TickCount = 100 };
    legacy.BackPositionProvider = _ => new MonsterPoint(1, 1);
    var state = NewActor();
    state.Target = NewActor(x: 1, y: 1);
    var guard = new TGuardMonster(legacy, state);
    Check(guard.AttackTarget() && legacy.AttackCount == 1 && legacy.BaseRunCalls == 0,
        "existing IObjMon2Runtime hosts compile and run without optional extensions");

    state = NewActor();
    state.FixedHideMode = false;
    var sticky = new TStickMonster(legacy, state);
    legacy.Visible.Add(new MonsterActor());
    sticky.Hide();
    Check(state.FixedHideMode && legacy.Visible.Count == 1,
        "legacy host without extension retains visible-list ownership while hide state still updates");

    legacy = new LegacyRuntime { TickCount = 2000 };
    state = NewActor(new ScriptedRandom(0));
    state.DamageLow = 5;
    state.DamageHigh = 5;
    state.NextHitTime = 0;
    var fallbackTarget = NewActor(x: 1, y: 1);
    fallbackTarget.RaceServer = ObjMon2Rules.Player;
    legacy.Visible.Add(fallbackTarget);
    var heart = new TBigHeartMonster(legacy, state);
    Check(heart.AttackTarget() && legacy.Delays.Count == 1 &&
          legacy.Delays[0].Target == fallbackTarget &&
          legacy.Delays[0].Kind == -1 && legacy.Delays[0].DelayMs == 200,
        "legacy host falls back from map query to VisibleActors and from kinded delay to SendDelay");

    legacy = new LegacyRuntime();
    state = NewActor();
    state.FightExperience = unchecked((int)0x80000000u);
    var experience = new TExperienceMon(legacy, state);
    var player = NewActor();
    player.RaceServer = ObjMon2Rules.Player;
    experience.GiveHitterExp(player, false);
    Check(legacy.Awards.Count == 1 && legacy.Awards[0].Experience == int.MinValue,
        "legacy host receives FightExperience through the existing int award API");
}

Console.WriteLine("Wave 39 / 038 ObjMon2 parity checks passed.");

sealed class ThrowingArcherGuard : TArcherGuard
{
    public ThrowingArcherGuard(IObjMon2Runtime runtime, MonsterActor? state = null)
        : base(runtime, state) { }
    public override bool IsProperTarget(MonsterActor target) =>
        throw new InvalidOperationException("proper target");
}

sealed class ScriptedRandom : Random
{
    private readonly Queue<int> _values;
    public List<int> Bounds { get; } = [];

    public ScriptedRandom(params int[] values)
    {
        _values = new Queue<int>(values);
    }

    public override int Next(int maxValue)
    {
        Bounds.Add(maxValue);
        int value = _values.Count > 0 ? _values.Dequeue() : 0;
        if (maxValue == 0) return 0;
        if (maxValue < 0 || value < 0 || value >= maxValue)
            throw new InvalidOperationException($"Scripted random {value} outside [0,{maxValue})");
        return value;
    }
}

sealed record RefRecord(int Message, int Direction, MonsterPoint Point, long Value, string Text);
sealed record DelayRecord(int Message, int Power, MonsterPoint Point, MonsterActor? Target, int DelayMs, int Kind);
sealed record AwardRecord(MonsterActor Player, int Experience, bool HeroShare);
sealed record RawAwardRecord(MonsterActor Player, uint Experience, bool HeroShare);
sealed record MapQueryRecord(MonsterActor Actor, MonsterPoint Center, int Range);
sealed record ProperTargetCall(MonsterActor Actor, MonsterActor Target);
sealed record SpaceMoveRecord(string MapName, MonsterPoint Point, int Range);
sealed record SpawnRecord(string Name, MonsterPoint Point, MonsterActor? Target);
sealed record MapFlagRecord(MonsterPoint Point, bool Blocked);
sealed record MovingObjectRecord(MonsterPoint Point, bool CheckObjects);
sealed record PoisonRecord(MonsterActor Target, int PoisonType, int Seconds, int Power);
sealed record AreaAttackRecord(MonsterActor Actor, IReadOnlyList<MonsterActor> Targets, int Power);

class RuntimeCore
{
    public uint TickCount { get; set; }
    public bool MonstersIgnoreOfflinePlayers { get; set; } = true;
    public bool GuardIgnoresPlayerMonsters { get; set; }
    public bool DisableGuardAttackPets { get; set; }
    public bool PetSleepControlledBySlave { get; set; }
    public bool MoveGuardPicksItems { get; set; }
    public bool CanMoveResult { get; set; } = true;
    public bool AttackDirection { get; set; } = true;
    public bool CanWalkResult { get; set; } = true;
    public bool NextPositionResult { get; set; } = true;
    public Func<MonsterActor, MonsterPoint, bool, bool>? CanWalkProvider { get; set; }
    public Func<MonsterActor, MonsterPoint, int, int, MonsterPoint>? NextPositionProvider { get; set; }
    public Func<MonsterGuild, MonsterGuild?, bool>? AllyPredicate { get; set; }
    public Func<MonsterActor, MonsterPoint>? BackPositionProvider { get; set; }
    public Action<MonsterActor, MonsterActor, byte>? OnPerformAttack { get; set; }
    public Action<MonsterActor>? OnSearchTarget { get; set; }
    public Action<MonsterActor>? OnGotoTarget { get; set; }
    public Action<MonsterActor>? OnPickUp { get; set; }
    public Action<MonsterActor>? OnSendDelay { get; set; }
    public Action<MonsterActor, MonsterActor?>? OnSetTarget { get; set; }

    public List<MonsterActor?> Visible { get; } = [];
    public List<RefRecord> Refs { get; } = [];
    public List<DelayRecord> Delays { get; } = [];
    public List<MonsterActor> AttackTargets { get; } = [];
    public List<AreaAttackRecord> AreaAttacks { get; } = [];
    public List<AwardRecord> Awards { get; } = [];
    public List<SpaceMoveRecord> SpaceMoveCalls { get; } = [];
    public List<SpawnRecord> Spawned { get; } = [];
    public List<MapFlagRecord> MapFlags { get; } = [];
    public List<MovingObjectRecord> MovingObjectCalls { get; } = [];
    public List<MonsterPoint> TargetPointCalls { get; } = [];
    public List<int> TurnToCalls { get; } = [];
    public List<int> NextPositionSteps { get; } = [];
    public List<string> Logs { get; } = [];
    public List<(MonsterActor Actor, MonsterActor? Target)> SetTargets { get; } = [];

    public int BaseRunCalls { get; private set; }
    public int BaseStruckCalls { get; private set; }
    public int BaseDieCalls { get; private set; }
    public int MakeGhostCalls { get; private set; }
    public int GotoTargetCalls { get; private set; }
    public int PickUpCalls { get; private set; }
    public int SearchTargetCalls { get; private set; }
    public int WonderCalls { get; private set; }
    public int SetTargetCalls { get; private set; }
    public int AttackCount => AttackTargets.Count;
    public MonsterPoint? LastCanWalkPoint { get; private set; }
    public bool LastCanWalkCheckObjects { get; private set; }

    public bool CanMove(MonsterActor actor) => CanMoveResult;
    public IReadOnlyList<MonsterActor?> VisibleActors(MonsterActor actor) => Visible;
    public bool GetAttackDirection(MonsterActor actor, MonsterActor target, out byte direction)
    {
        direction = 2;
        return AttackDirection;
    }
    public bool CanWalk(MonsterActor actor, MonsterPoint point, bool checkObjects)
    {
        LastCanWalkPoint = point;
        LastCanWalkCheckObjects = checkObjects;
        return CanWalkProvider?.Invoke(actor, point, checkObjects) ?? CanWalkResult;
    }
    public bool GetNextPosition(MonsterActor actor, MonsterPoint from, int direction, int steps, out MonsterPoint point)
    {
        NextPositionSteps.Add(steps);
        point = NextPositionProvider?.Invoke(actor, from, direction, steps) ??
                new MonsterPoint(from.X + direction - 2, from.Y + steps);
        return NextPositionResult;
    }
    public bool IsAllyGuild(MonsterGuild guild, MonsterGuild? other) =>
        AllyPredicate?.Invoke(guild, other) ?? false;
    public MonsterPoint GetBackPosition(MonsterActor actor) =>
        BackPositionProvider?.Invoke(actor) ?? actor.Position;
    public void SetTarget(MonsterActor actor, MonsterActor? target)
    {
        SetTargetCalls++;
        SetTargets.Add((actor, target));
        actor.Target = target;
        OnSetTarget?.Invoke(actor, target);
    }
    public void SetTargetPoint(MonsterActor actor, MonsterPoint point)
    {
        TargetPointCalls.Add(point);
        actor.TargetPosition = point;
    }
    public void GotoTarget(MonsterActor actor)
    {
        GotoTargetCalls++;
        OnGotoTarget?.Invoke(actor);
    }
    public void SearchTarget(MonsterActor actor)
    {
        SearchTargetCalls++;
        OnSearchTarget?.Invoke(actor);
    }
    public void Wonder(MonsterActor actor) => WonderCalls++;
    public void TurnTo(MonsterActor actor, int direction)
    {
        TurnToCalls.Add(direction);
        actor.Direction = direction;
    }
    public void MakeGhost(MonsterActor actor)
    {
        MakeGhostCalls++;
        actor.Ghost = true;
    }
    public void SpaceMove(MonsterActor actor, string mapName, MonsterPoint point, int range) =>
        SpaceMoveCalls.Add(new SpaceMoveRecord(mapName, point, range));
    public void SendRef(MonsterActor actor, int message, int direction, MonsterPoint point, long value = 0, string text = "") =>
        Refs.Add(new RefRecord(message, direction, point, value, text));
    public void SendDelay(MonsterActor actor, int message, int power, MonsterPoint point, MonsterActor? target, int delayMs)
    {
        Delays.Add(new DelayRecord(message, power, point, target, delayMs, -1));
        OnSendDelay?.Invoke(actor);
    }
    public void PerformAttack(MonsterActor actor, MonsterActor target, byte direction)
    {
        AttackTargets.Add(target);
        OnPerformAttack?.Invoke(actor, target, direction);
    }
    public void PerformAreaAttack(MonsterActor actor, IReadOnlyList<MonsterActor> targets, int effectKind) =>
        AreaAttacks.Add(new AreaAttackRecord(actor, targets.ToArray(), effectKind));
    public void SpawnMonster(MonsterActor summoner, string monsterName, MonsterPoint position, MonsterActor? target)
    {
        Spawned.Add(new SpawnRecord(monsterName, position, target));
        summoner.Children.Add(new MonsterActor { Name = monsterName, Target = target, MapName = summoner.MapName });
    }
    public void PickUpGuardItem(MonsterActor actor)
    {
        PickUpCalls++;
        OnPickUp?.Invoke(actor);
    }
    public void MovePatrolStep(MonsterActor actor, MonsterPoint destination) { }
    public void SetMapFlag(MonsterActor actor, MonsterPoint point, bool blocked) =>
        MapFlags.Add(new MapFlagRecord(point, blocked));
    public void SetActorTarget(MonsterActor actor, MonsterActor target) => actor.Target = target;
    public void AwardExperience(MonsterActor player, int experience, bool heroShare) =>
        Awards.Add(new AwardRecord(player, experience, heroShare));
    public void BaseRun(MonsterActor actor) => BaseRunCalls++;
    public void BaseStruck(MonsterActor actor, MonsterActor? hitter) => BaseStruckCalls++;
    public void BaseDie(MonsterActor actor)
    {
        BaseDieCalls++;
        actor.Dead = true;
    }
    public void LogError(string message) => Logs.Add(message);
}

sealed class LegacyRuntime : RuntimeCore, IObjMon2Runtime
{
}

sealed class FakeRuntime : RuntimeCore, IObjMon2Runtime, IObjMon2RuntimeExtension
{
    public bool AllyResult { get; set; }
    public bool GuardianLevelMap { get; set; }
    public bool MirrorMap { get; set; }
    public bool HasMovingObjectResult { get; set; }
    public bool CanStoneResult { get; set; } = true;
    public bool ClearVisibleActorsThrows { get; set; }
    public int ClearVisibleCalls { get; private set; }
    public int BreakHolySeizeCalls { get; private set; }
    public Func<MonsterActor, MonsterActor, bool>? ProperTargetProvider { get; set; }
    public List<PoisonRecord> Poisons { get; } = [];
    public List<MonsterActor?> MapActors { get; } = [];
    public List<MapQueryRecord> MapQueries { get; } = [];
    public List<ProperTargetCall> ProperTargetCalls { get; } = [];
    public List<RawAwardRecord> RawAwards { get; } = [];

    public bool IsGuardianLevelMap(MonsterActor actor) => GuardianLevelMap;
    public bool IsMirrorMap(MonsterActor actor) => MirrorMap;
    public bool HasMovingObject(MonsterActor actor, MonsterPoint point, bool checkObjects)
    {
        MovingObjectCalls.Add(new MovingObjectRecord(point, checkObjects));
        return HasMovingObjectResult;
    }
    public IReadOnlyList<MonsterActor?> GetMapActorsInRange(MonsterActor actor, MonsterPoint center, int range)
    {
        MapQueries.Add(new MapQueryRecord(actor, center, range));
        return MapActors;
    }
    public void SendDelayWithKind(MonsterActor actor, int message, int power, MonsterPoint point,
        int delayKind, MonsterActor? target, int delayMs)
    {
        Delays.Add(new DelayRecord(message, power, point, target, delayMs, delayKind));
        OnSendDelay?.Invoke(actor);
    }
    public void BreakHolySeizeMode(MonsterActor actor) => BreakHolySeizeCalls++;
    public void ApplyPoison(MonsterActor target, int poisonType, int seconds, int power) =>
        Poisons.Add(new PoisonRecord(target, poisonType, seconds, power));
    public bool CanStone(MonsterActor target) => CanStoneResult;
    public void ClearVisibleActors(MonsterActor actor)
    {
        ClearVisibleCalls++;
        if (ClearVisibleActorsThrows) throw new InvalidOperationException("visible cleanup");
        Visible.Clear();
    }
    public bool IsProperTarget(MonsterActor actor, MonsterActor target)
    {
        ProperTargetCalls.Add(new ProperTargetCall(actor, target));
        return ProperTargetProvider?.Invoke(actor, target) ??
               ObjMon2Rules.DefaultIsProperTarget(actor, target);
    }
    public void AwardExperienceRaw(MonsterActor player, uint experience, bool heroShare)
    {
        RawAwards.Add(new RawAwardRecord(player, experience, heroShare));
        Awards.Add(new AwardRecord(player, unchecked((int)experience), heroShare));
    }

    public new bool IsAllyGuild(MonsterGuild guild, MonsterGuild? other) =>
        AllyResult || (AllyPredicate?.Invoke(guild, other) ?? false);
}
