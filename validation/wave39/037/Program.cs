using GameOfGeeM2.CSharp.M2Engine;

CheckSourceAnchors();
VerifyPropertiesAndOwnerResolution();
VerifyThinkStateMachine();
VerifyAttackTargetAndDeathRules();
VerifyHostCallOrderAndPoison();
VerifyTickBoundaries();
Console.WriteLine("Wave 39/037 ObjMon base state, host order, and tick checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

static void CheckCalls(FakeMonsterHost host, params string[] expected)
{
    if (!host.Calls.SequenceEqual(expected, StringComparer.Ordinal))
    {
        throw new InvalidOperationException(
            "FAILED: host calls mismatch. Expected [" + string.Join(", ", expected) +
            "] actual [" + string.Join(", ", host.Calls) + "]");
    }
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static string ReadNormalized(string fileName) =>
    Normalize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName)));

static void CheckSourceAnchors()
{
    string objMon = ReadNormalized("ObjMon.pas");
    string objBase = ReadNormalized("ObjBase.pas");
    string m2Share = ReadNormalized("M2Share.pas");
    string m2Definition = ReadNormalized("M2Definition.pas");
    string serverConfig = ReadNormalized("M2Server.cfg");

    Check(objMon.Contains("TMonster = class(TAnimalObject)", StringComparison.Ordinal) &&
          objMon.Contains(
              "m_dwThinkTick := MyGetTickCount(); m_nViewRange := 5; m_nRunTime := 250; " +
              "m_dwSearchTime := 3000 + Random(2000); m_dwSearchTick := MyGetTickCount(); " +
              "m_btRaceServer := 80;",
              StringComparison.Ordinal),
        "TMonster.Create initializes duplicate mode, ticks, view/run/search timing, and race 80");
    Check(objMon.Contains(
              "if (MyGetTickCount - m_dwThinkTick) > 3 * 1000 then",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if ((m_Master = nil) or (not InSafeZone) or " +
              "((m_Master <> nil) and (Master.m_btRaceServer <> RC_PLAYOBJECT))) then",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if m_PEnvir.GetXYObjCount(m_nCurrX, m_nCurrY) >= 2 then m_boDupMode := True",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "else if (m_Master <> nil) and " +
              "(m_PEnvir.GetXYNpcObjCount(m_nCurrX, m_nCurrY) >= 1) then",
              StringComparison.Ordinal),
        "TMonster.Think uses direct m_Master presence, root Master race, and separate object/NPC counts");
    Check(objMon.Contains(
              "if not IsProperTarget { FFFF4 } (m_TargetCret) then DelTargetCreat;",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if m_boDupMode then begin nOldX := m_nCurrX; nOldY := m_nCurrY; " +
              "WalkTo(Random(8), False); if (nOldX <> m_nCurrX) or (nOldY <> m_nCurrY) then " +
              "begin m_boDupMode := False; Result := True; end; end;",
              StringComparison.Ordinal),
        "TMonster.Think validates targets every think interval and clears duplicate mode by coordinate movement");
    Check(objMon.Contains(
              "if (m_TargetCret <> nil) and (not m_TargetCret.m_boDeath) and " +
              "(not m_TargetCret.m_boGhost) then",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if (m_nSlaveAttackHumPowerRate = 0) and (Master <> nil) and " +
              "(m_TargetCret.m_btRaceServer = RC_PLAYOBJECT) then begin DelTargetCreat(); Exit;",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if tick_diff(m_dwHitTick, MyGetTickCount) > m_nNextHitTime + m_nHitDelay then",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "m_dwHitTick := MyGetTickCount(); m_nHitDelay := 0; " +
              "m_dwTargetFocusTick := MyGetTickCount(); Attack(m_TargetCret, bt06);",
              StringComparison.Ordinal),
        "TMonster.AttackTarget skips dead/ghost targets, gates player targets, and uses three tick reads around Attack");
    Check(objMon.Contains(
              "if m_wAppr = 622 then begin if Random(10) = 0 then begin " +
              "m_TargetCret.MakePosion(POISON_STONE, Random(3) + 2, 0);",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if m_TargetCret.m_PEnvir = m_PEnvir then begin " +
              "SetTargetXY(m_TargetCret.m_nCurrX, m_TargetCret.m_nCurrY);",
              StringComparison.Ordinal) &&
          objMon.Contains(
              "if not m_boGhost and not m_boDeath and not m_boFixedHideMode and " +
              "not m_boStoneMode and CanMove then",
              StringComparison.Ordinal),
        "TMonster uses stone poison constants, host-repositioning on same map, and a Run death/status gate");

    Check(objBase.Contains("property Master: TBaseObject read GetMaster;", StringComparison.Ordinal) &&
          objBase.Contains(
              "function TBaseObject.GetMaster: TBaseObject; var BaseObject: TBaseObject; begin " +
              "BaseObject := m_Master; if BaseObject <> nil then begin while True do begin " +
              "if BaseObject.m_Master = nil then Break; BaseObject := BaseObject.m_Master; end; end; " +
              "Result := BaseObject; end;",
              StringComparison.Ordinal) &&
          objBase.Contains(
              "procedure TAnimalObject.DelTargetCreat; begin inherited; " +
              "m_nTargetX := -1; m_nTargetY := -1; end;",
              StringComparison.Ordinal),
        "ObjBase resolves Master to the root owner and DelTargetCreat resets both destination coordinates");
    Check(objBase.Contains(
              "m_nWalkSpeed := 1400; m_nInitWalkSpeed := m_nWalkSpeed; " +
              "m_nNextHitTime := 2000; m_nInitNextHitTime := m_nNextHitTime;",
              StringComparison.Ordinal) &&
          objBase.Contains("m_nSlaveAttackHumPowerRate := 100;", StringComparison.Ordinal) &&
          objBase.Contains(
              "m_dwHitTick := MyGetTickCount; m_nHitDelay := -Random(3000); " +
              "m_dwWalkTick := MyGetTickCount; m_nWalkDelay := -Random(3000);",
              StringComparison.Ordinal),
        "ObjBase initializes next-hit/slave-rate defaults and negative initial hit/walk delays");

    Check(m2Share.Contains(
              "function tick_diff(tick_start, tick_end: Cardinal): Cardinal; begin " +
              "if tick_end >= tick_start then Result := tick_end - tick_start else " +
              "Result := High(Cardinal) - tick_start + tick_end; end;",
              StringComparison.Ordinal),
        "M2Share.tick_diff keeps the one-millisecond rollover shortfall");
    Check(m2Definition.Contains("POISON_STONE = 5;", StringComparison.Ordinal),
        "POISON_STONE remains the fixed poison type 5");
    Check(serverConfig.Contains("-$Q-", StringComparison.Ordinal) &&
          serverConfig.Contains("-$R-", StringComparison.Ordinal),
        "M2Server disables overflow and range checking for the source build");
}

static void VerifyPropertiesAndOwnerResolution()
{
    var defaults = new MonsterTargetState();
    Check(defaults.Target is null && defaults.DirectMaster is null && defaults.Master is null,
        "target and direct/root master start as nil");
    Check(defaults.RaceServer == 80 && defaults.RaceServer == ObjMonRules.MonsterRaceServer,
        "default monster race is TMonster.Create's 80");
    Check(defaults.NextHitTime == 2_000 &&
          defaults.NextHitTime == ObjMonRules.DefaultNextHitTime,
        "default next-hit time is TBaseObject's 2000 ms");
    Check(defaults.SlaveAttackHumanPowerRate == 100 &&
          defaults.SlaveAttackHumanPowerRate == ObjMonRules.DefaultSlaveAttackHumanPowerRate,
        "default slave human power rate is TBaseObject's 100, not zero");
    Check(defaults.TargetX == -1 && defaults.TargetY == -1,
        "default target destination is unset at -1,-1");
    Check(!defaults.Dead && !defaults.Ghost && !defaults.InSafeZone && !defaults.DuplicateTileMode,
        "default actor flags are false");
    Check(defaults.ThinkTick == 0 && defaults.HitTick == 0 && defaults.TargetFocusTick == 0,
        "explicit tick inputs start at zero");

    var player = new MonsterTargetState { RaceServer = 0, X = 20, Y = 20 };
    var intermediate = new MonsterTargetState
    {
        RaceServer = ObjMonRules.MonsterRaceServer,
        Master = player
    };
    var pet = new MonsterTargetState
    {
        Master = intermediate,
        InSafeZone = true,
        MapName = "zone",
        X = 5,
        Y = 5,
        ThinkTick = 0
    };

    Check(ReferenceEquals(pet.DirectMaster, intermediate),
        "DirectMaster keeps the immediate m_Master link");
    Check(ReferenceEquals(pet.Master, player) && ReferenceEquals(intermediate.Master, player),
        "Master walks the entire direct-master chain to the root owner");

    var directAssignment = new MonsterTargetState { Master = player };
    Check(ReferenceEquals(directAssignment.DirectMaster, player) &&
          ReferenceEquals(directAssignment.Master, player),
        "assigning Master stores the immediate link and resolves it when no chain exists");

    var host = new FakeMonsterHost { CurrentTick = 3_001 };
    host.SetObjects("zone", 5, 5, 2);
    host.SetNpcs("zone", 5, 5, 0);
    host.Walk = (state, _, _) =>
    {
        state.X++;
        return true;
    };
    pet.Target = null;
    pet.TargetX = 9;
    pet.TargetY = 10;
    Check(!ObjMonRules.Think(pet, host) && !pet.DuplicateTileMode && pet.X == 5,
        "safe-zone nested pet of a player checks NPC overlap, not generic object overlap");
    Check(pet.TargetX == -1 && pet.TargetY == -1,
        "nil target validation still applies TAnimalObject.DelTargetCreat coordinate reset");
    CheckCalls(host, "tick:3001", "tick:3001", "player-race", "npcs:5,5",
        "proper-target:null", "clear-target");

    host = new FakeMonsterHost { CurrentTick = 3_001 };
    host.SetObjects("zone", 5, 5, 0);
    host.SetNpcs("zone", 5, 5, 1);
    host.QueueRandom(2);
    host.Walk = (state, direction, _) =>
    {
        if (direction == 2)
            state.X++;
        return true;
    };
    pet.X = 5;
    pet.Y = 5;
    pet.ThinkTick = 0;
    pet.DuplicateTileMode = false;
    pet.Target = null;
    pet.TargetX = -1;
    pet.TargetY = -1;
    Check(ObjMonRules.Think(pet, host) && !pet.DuplicateTileMode && pet.X == 6,
        "safe-zone player-rooted pet moves off a stacked NPC");
    CheckCalls(host, "tick:3001", "tick:3001", "player-race", "npcs:5,5",
        "proper-target:null", "clear-target", "random:8:2", "walk:2:false");

    player.RaceServer = 80;
    host = new FakeMonsterHost { CurrentTick = 3_001 };
    host.SetObjects("zone", 5, 5, 2);
    host.SetNpcs("zone", 5, 5, 0);
    host.QueueRandom(0);
    host.Walk = (state, _, _) =>
    {
        state.Y++;
        return true;
    };
    pet.X = 5;
    pet.Y = 5;
    pet.ThinkTick = 0;
    pet.DuplicateTileMode = false;
    pet.Target = null;
    Check(ObjMonRules.Think(pet, host) && pet.Y == 6 && !pet.DuplicateTileMode,
        "safe-zone pet whose root master is not a player uses the generic object count");
    CheckCalls(host, "tick:3001", "tick:3001", "player-race", "objects:5,5",
        "proper-target:null", "clear-target", "random:8:0", "walk:0:false");

    var freeMonster = new MonsterTargetState
    {
        InSafeZone = true,
        MapName = "zone",
        X = 5,
        Y = 5,
        ThinkTick = 0
    };
    host = new FakeMonsterHost { CurrentTick = 3_001 };
    host.SetObjects("zone", 5, 5, 2);
    host.SetNpcs("zone", 5, 5, 1);
    host.QueueRandom(4);
    host.Walk = (state, _, _) =>
    {
        state.X--;
        return true;
    };
    Check(ObjMonRules.Think(freeMonster, host) && freeMonster.X == 4,
        "monster without a direct master uses the generic object count even inside a safe zone");
    CheckCalls(host, "tick:3001", "tick:3001", "objects:5,5",
        "proper-target:null", "clear-target", "random:8:4", "walk:4:false");

    player.RaceServer = 0;
    pet.InSafeZone = false;
    pet.X = 5;
    pet.Y = 5;
    pet.ThinkTick = 0;
    pet.DuplicateTileMode = false;
    pet.Target = null;
    host = new FakeMonsterHost { CurrentTick = 3_001 };
    host.SetObjects("zone", 5, 5, 2);
    host.SetNpcs("zone", 5, 5, 0);
    host.QueueRandom(1);
    host.Walk = (state, _, _) =>
    {
        state.Y++;
        return true;
    };
    Check(ObjMonRules.Think(pet, host) && pet.Y == 6,
        "out-of-safe-zone player pet uses generic object count before reading root race");
    CheckCalls(host, "tick:3001", "tick:3001", "objects:5,5",
        "proper-target:null", "clear-target", "random:8:1", "walk:1:false");
}

static void VerifyThinkStateMachine()
{
    var host = new FakeMonsterHost { CurrentTick = 3_000 };
    var monster = new MonsterTargetState { ThinkTick = 0 };
    Check(!ObjMonRules.Think(monster, host) && monster.ThinkTick == 0,
        "think interval is strict: exactly 3000 ms does not run or update ThinkTick");
    CheckCalls(host, "tick:3000");

    host = new FakeMonsterHost();
    host.QueueTicks(3_001, 3_500);
    host.SetObjects("map", 10, 10, 2);
    host.QueueRandom(7);
    host.Walk = (state, _, _) =>
    {
        state.X--;
        return false;
    };
    monster = new MonsterTargetState
    {
        ThinkTick = 0,
        MapName = "map",
        X = 10,
        Y = 10
    };
    Check(ObjMonRules.Think(monster, host) && monster.ThinkTick == 3_500 &&
          !monster.DuplicateTileMode && monster.X == 9,
        "Think reads the clock again for ThinkTick and clears duplicate mode by coordinate change even when WalkTo returns false");
    CheckCalls(host, "tick:3001", "tick:3500", "objects:10,10", "proper-target:null",
        "clear-target", "random:8:7", "walk:7:false");

    host = new FakeMonsterHost { CurrentTick = 3_000 };
    host.QueueRandom(0);
    host.Walk = (_, _, _) => true;
    monster = new MonsterTargetState
    {
        ThinkTick = 0,
        DuplicateTileMode = true,
        X = 4,
        Y = 5
    };
    Check(!ObjMonRules.Think(monster, host) && monster.DuplicateTileMode &&
          monster.X == 4 && monster.Y == 5,
        "failed coordinate movement retains duplicate-tile mode even if WalkTo reports true");
    CheckCalls(host, "tick:3000", "random:8:0", "walk:0:false");

    host.QueueRandom(1);
    host.Walk = (state, _, _) =>
    {
        state.Y++;
        return true;
    };
    Check(ObjMonRules.Think(monster, host) && !monster.DuplicateTileMode &&
          monster.ThinkTick == 0 && monster.Y == 6,
        "an already-set duplicate mode retries before the next think interval without touching ThinkTick");
    CheckCalls(host, "tick:3000", "random:8:0", "walk:0:false",
        "tick:3000", "random:8:1", "walk:1:false");

    host = new FakeMonsterHost { CurrentTick = 3_001 };
    monster = new MonsterTargetState
    {
        ThinkTick = 0,
        Target = new MonsterTargetState { Dead = true },
        TargetX = 7,
        TargetY = 8
    };
    Check(!ObjMonRules.Think(monster, host) && monster.Target is null &&
          !monster.DuplicateTileMode && monster.TargetX == -1 && monster.TargetY == -1,
        "dead target is cleared through host plus rules-layer destination reset");
    CheckCalls(host, "tick:3001", "tick:3001", "objects:0,0",
        "proper-target:dead", "clear-target");

    host = new FakeMonsterHost { CurrentTick = 3_001 };
    var liveTarget = new MonsterTargetState { MapName = "map", X = 2, Y = 3 };
    monster = new MonsterTargetState
    {
        ThinkTick = 0,
        Target = liveTarget,
        TargetX = 7,
        TargetY = 8
    };
    Check(!ObjMonRules.Think(monster, host) && ReferenceEquals(monster.Target, liveTarget) &&
          monster.TargetX == 7 && monster.TargetY == 8,
        "proper live target survives target validation and keeps its movement destination");
    CheckCalls(host, "tick:3001", "tick:3001", "objects:0,0", "proper-target:live");

    host = new FakeMonsterHost { CurrentTick = 1 };
    monster = new MonsterTargetState { ThinkTick = unchecked(1u - 3_000u) };
    Check(!ObjMonRules.Think(monster, host) &&
          monster.ThinkTick == unchecked(1u - 3_000u),
        "wrapped direct subtraction at exactly 3000 ms keeps ThinkTick unchanged");
    CheckCalls(host, "tick:1");

    host = new FakeMonsterHost { CurrentTick = 1 };
    monster = new MonsterTargetState { ThinkTick = unchecked(1u - 3_001u) };
    Check(!ObjMonRules.Think(monster, host) && monster.ThinkTick == 1,
        "Think uses wrapping direct Cardinal subtraction rather than tick_diff");
    CheckCalls(host, "tick:1", "tick:1", "objects:0,0",
        "proper-target:null", "clear-target");
}

static void VerifyAttackTargetAndDeathRules()
{
    var host = new FakeMonsterHost { CurrentTick = 5_000 };
    var monster = new MonsterTargetState();
    Check(!ObjMonRules.AttackTarget(monster, host) && host.Calls.Count == 0,
        "nil target returns false without any host call");

    var deadTarget = new MonsterTargetState { Dead = true };
    monster.Target = deadTarget;
    Check(!ObjMonRules.AttackTarget(monster, host) &&
          ReferenceEquals(monster.Target, deadTarget) && host.Calls.Count == 0,
        "dead target returns false and is neither cleared nor attacked");

    deadTarget.Dead = false;
    deadTarget.Ghost = true;
    Check(!ObjMonRules.AttackTarget(monster, host) &&
          ReferenceEquals(monster.Target, deadTarget) && host.Calls.Count == 0,
        "ghost target returns false and is neither cleared nor attacked");

    var playerTarget = new MonsterTargetState { RaceServer = 0 };
    monster = new MonsterTargetState
    {
        Master = new MonsterTargetState { RaceServer = 0 },
        SlaveAttackHumanPowerRate = 0,
        Target = playerTarget,
        TargetX = 4,
        TargetY = 5
    };
    host = new FakeMonsterHost { CurrentTick = 999, AttackDirection = true };
    Check(!ObjMonRules.AttackTarget(monster, host) && monster.Target is null &&
          monster.TargetX == -1 && monster.TargetY == -1 && host.AttackCount == 0,
        "zero-power slave drops a player target and resets target destination");
    CheckCalls(host, "player-race", "clear-target");

    var monsterTarget = new MonsterTargetState { RaceServer = 80 };
    monster = new MonsterTargetState
    {
        Master = new MonsterTargetState { RaceServer = 0 },
        SlaveAttackHumanPowerRate = 0,
        Target = monsterTarget,
        HitTick = 0
    };
    host = new FakeMonsterHost
    {
        CurrentTick = 1_000,
        AttackDirection = true,
        Direction = 2
    };
    Check(ObjMonRules.AttackTarget(monster, host) &&
          ReferenceEquals(monster.Target, monsterTarget) && host.AttackCount == 0,
        "zero-power slave rule only rejects player-race targets and still reports an in-range monster handled");
    CheckCalls(host, "player-race", "direction:2", "tick:1000");

    playerTarget = new MonsterTargetState { RaceServer = 0 };
    monster = new MonsterTargetState
    {
        Master = new MonsterTargetState { RaceServer = 0 },
        Target = playerTarget,
        HitTick = 1_000
    };
    host = new FakeMonsterHost
    {
        CurrentTick = 3_001,
        AttackDirection = true,
        Direction = 3
    };
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1 &&
          ReferenceEquals(monster.Target, playerTarget) && monster.HitTick == 3_001 &&
          monster.HitDelay == 0 && monster.TargetFocusTick == 3_001,
        "default slave rate 100 allows a player target and strict cooldown expiry 2001 > 2000 attacks");
    CheckCalls(host, "direction:3", "tick:3001", "tick:3001", "tick:3001",
        "attack:3", "break-holy-seize");

    var target = new MonsterTargetState { MapName = "same", X = 5, Y = 6 };
    monster = new MonsterTargetState
    {
        MapName = "same",
        Target = target,
        TargetX = -1,
        TargetY = -1
    };
    host = new FakeMonsterHost { AttackDirection = false };
    Check(!ObjMonRules.AttackTarget(monster, host) &&
          ReferenceEquals(monster.Target, target) &&
          monster.TargetX == 5 && monster.TargetY == 6 && host.AttackCount == 0,
        "out-of-range same-map target becomes the host movement destination and remains targeted");
    CheckCalls(host, "direction:false", "same-map:true", "target-position:5,6");

    target.MapName = "other";
    monster.TargetX = 7;
    monster.TargetY = 8;
    host = new FakeMonsterHost { AttackDirection = false };
    Check(!ObjMonRules.AttackTarget(monster, host) && monster.Target is null &&
          monster.TargetX == -1 && monster.TargetY == -1,
        "out-of-range different-map target is cleared and its destination reset");
    CheckCalls(host, "direction:false", "same-map:false", "clear-target");

    target = new MonsterTargetState();
    monster = new MonsterTargetState
    {
        Target = target,
        HitTick = 1_000,
        NextHitTime = 500,
        HitDelay = 0
    };
    host = new FakeMonsterHost
    {
        CurrentTick = 1_500,
        AttackDirection = true,
        Direction = 4
    };
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 0 &&
          monster.HitTick == 1_000 && monster.TargetFocusTick == 0,
        "attack cooldown equality does not attack but an adjacent target still returns true");
    CheckCalls(host, "direction:4", "tick:1500");

    monster.NextHitTime = 499;
    host.Calls.Clear();
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1 &&
          monster.HitTick == 1_500 && monster.TargetFocusTick == 1_500,
        "one millisecond beyond cooldown attacks and stamps both ticks");
    CheckCalls(host, "direction:4", "tick:1500", "tick:1500", "tick:1500",
        "attack:4", "break-holy-seize");

    target = new MonsterTargetState();
    monster = new MonsterTargetState
    {
        Target = target,
        HitTick = 1_000,
        HitDelay = -2_500
    };
    host = new FakeMonsterHost
    {
        CurrentTick = 1_000,
        AttackDirection = true,
        Direction = 1
    };
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1,
        "negative initial HitDelay makes 0 elapsed ms exceed 2000 + (-2500) and attack immediately");

    monster = new MonsterTargetState
    {
        Target = target,
        HitTick = 1_000,
        NextHitTime = int.MaxValue,
        HitDelay = 1
    };
    host = new FakeMonsterHost
    {
        CurrentTick = 1_000,
        AttackDirection = true,
        Direction = 6
    };
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1,
        "overflowed signed cooldown sum wraps to int.MinValue and permits the attack");

    monster = new MonsterTargetState
    {
        Target = target,
        HitTick = uint.MaxValue - 5,
        NextHitTime = 9,
        HitDelay = 0
    };
    host = new FakeMonsterHost
    {
        CurrentTick = 4,
        AttackDirection = true,
        Direction = 7
    };
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 0,
        "tick_diff rollover shortfall makes elapsed 9 equal cooldown 9 and blocks Attack");
    CheckCalls(host, "direction:7", "tick:4");

    monster.NextHitTime = 8;
    host.Calls.Clear();
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1 &&
          monster.HitTick == 4 && monster.TargetFocusTick == 4,
        "the same rollover elapsed value 9 exceeds cooldown 8 by one and attacks");
}

static void VerifyHostCallOrderAndPoison()
{
    var target = new MonsterTargetState { MapName = "arena", X = 6, Y = 7 };
    var monster = new MonsterTargetState
    {
        Target = target,
        Appearance = ObjMonRules.PoisonStoneAppearance,
        HitTick = 0,
        NextHitTime = 1_000,
        HitDelay = 0
    };
    var host = new FakeMonsterHost
    {
        AttackDirection = true,
        Direction = 5
    };
    host.QueueTicks(1_001, 1_002, 1_003);
    host.QueueRandom(0, 2);

    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1 &&
          monster.HitTick == 1_002 && monster.TargetFocusTick == 1_003 &&
          monster.HitDelay == 0,
        "cooldown check, HitTick stamp, and TargetFocus stamp use three independent tick reads");
    Check(ReferenceEquals(host.PoisonTarget, target) && host.PoisonType == 5 &&
          host.PoisonSeconds == 4 && host.PoisonPower == 0 &&
          host.StonePoisonQueries == 0,
        "appearance 622 poisons the target with fixed POISON_STONE=5 and Random(3)+2 seconds");
    CheckCalls(host, "direction:5", "tick:1001", "tick:1002", "tick:1003",
        "attack:5", "break-holy-seize", "random:10:0", "random:3:2", "poison:5:4:0");

    host = new FakeMonsterHost
    {
        AttackDirection = true,
        Direction = 6
    };
    host.QueueTicks(2_001, 2_002, 2_003);
    host.QueueRandom(1);
    monster = new MonsterTargetState
    {
        Target = target,
        Appearance = ObjMonRules.PoisonStoneAppearance,
        HitTick = 0,
        NextHitTime = 1_000,
        HitDelay = 0
    };
    Check(ObjMonRules.AttackTarget(monster, host) && host.AttackCount == 1 &&
          host.PoisonType == -1 && host.PoisonSeconds == -1 && host.PoisonTarget is null,
        "non-zero Random(10) skips Random(3) and MakePosion");
    CheckCalls(host, "direction:6", "tick:2001", "tick:2002", "tick:2003",
        "attack:6", "break-holy-seize", "random:10:1");
}

static void VerifyTickBoundaries()
{
    Check(ObjMonRules.Elapsed(0, 3_000) == 3_000 &&
          ObjMonRules.Elapsed(0, 3_001) == 3_001,
        "direct non-wrapped elapsed values preserve 3000/3001 boundary inputs");
    Check(ObjMonRules.Elapsed(uint.MaxValue - 5, 4) == 10 &&
          ObjMonRules.Elapsed(uint.MaxValue, 0) == 1 &&
          ObjMonRules.Elapsed(100, 99) == uint.MaxValue,
        "Elapsed is plain modulo-2^32 Cardinal subtraction");

    Check(ObjMonRules.TickDiff(100, 100) == 0 &&
          ObjMonRules.TickDiff(100, 101) == 1,
        "tick_diff uses ordinary subtraction when now is not before start");
    Check(ObjMonRules.TickDiff(uint.MaxValue - 5, 4) == 9 &&
          ObjMonRules.TickDiff(uint.MaxValue, 0) == 0 &&
          ObjMonRules.TickDiff(uint.MaxValue, 1) == 1 &&
          ObjMonRules.TickDiff(100, 99) == uint.MaxValue - 1,
        "tick_diff wrap branch computes High(Cardinal) - start + end, one less than unsigned wrap subtraction");

    Check(ObjMonRules.HasAttackCooldownElapsed(1_000, 1_000, 2_000, -2_500),
        "negative cooldown threshold is compared signed");
    Check(!ObjMonRules.HasAttackCooldownElapsed(1_000, 1_000, 100, -1),
        "positive wrapped cooldown threshold still uses strict greater-than");
    Check(!ObjMonRules.HasAttackCooldownElapsed(1_000, 1_100, 100, 0) &&
          ObjMonRules.HasAttackCooldownElapsed(1_000, 1_101, 100, 0),
        "ordinary cooldown threshold blocks equality and accepts one millisecond more");
    Check(!ObjMonRules.HasAttackCooldownElapsed(uint.MaxValue - 5, 4, 9, 0) &&
          ObjMonRules.HasAttackCooldownElapsed(uint.MaxValue - 5, 4, 8, 0),
        "signed comparison retains tick_diff's rollover equality/one-over boundary");
    Check(!ObjMonRules.HasAttackCooldownElapsed(uint.MaxValue, 0, 0, 0) &&
          ObjMonRules.HasAttackCooldownElapsed(uint.MaxValue, 0, -1, 0),
        "tick_diff(MaxValue, 0) is zero and still compare-widens against signed negative thresholds");
    Check(ObjMonRules.HasAttackCooldownElapsed(1_000, 1_000, int.MaxValue, 1) &&
          !ObjMonRules.HasAttackCooldownElapsed(1_000, 1_000, int.MinValue, -1),
        "32-bit signed cooldown addition wraps before signed 64-bit widening");
    Check(!ObjMonRules.HasAttackCooldownElapsed(1, 0x80000000u, int.MaxValue, 0) &&
          ObjMonRules.HasAttackCooldownElapsed(1, 0x80000000u, int.MaxValue - 1, 0),
        "unsigned elapsed values above Int32.MaxValue are widened to signed 64-bit rather than narrowed");
}

sealed class FakeMap
{
    private readonly Dictionary<(int X, int Y), int> _objects = new();
    private readonly Dictionary<(int X, int Y), int> _npcs = new();

    public void SetObjects(int x, int y, int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        _objects[(x, y)] = count;
    }

    public void SetNpcs(int x, int y, int count)
    {
        if (count < 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        _npcs[(x, y)] = count;
    }

    public int GetObjects(int x, int y) =>
        _objects.TryGetValue((x, y), out int count) ? count : 0;

    public int GetNpcs(int x, int y) =>
        _npcs.TryGetValue((x, y), out int count) ? count : 0;
}

sealed class FakeMonsterHost : IMonsterTargetRuntime
{
    private readonly Dictionary<string, FakeMap> _maps = new(StringComparer.Ordinal);
    private readonly Queue<uint> _ticks = new();
    private readonly Queue<int> _randomValues = new();

    public List<string> Calls { get; } = [];
    public uint CurrentTick { get; set; }
    public bool AttackDirection { get; set; }
    public byte Direction { get; set; } = 3;
    public int AttackCount { get; private set; }
    public MonsterTargetState? PoisonTarget { get; private set; }
    public int PoisonType { get; private set; } = -1;
    public int PoisonSeconds { get; private set; } = -1;
    public int PoisonPower { get; private set; } = -1;
    public int StonePoisonQueries { get; private set; }
    public Func<MonsterTargetState, int, bool, bool> Walk { get; set; } = (_, _, _) => false;
    public Func<MonsterTargetState, MonsterTargetState?, bool> ProperTarget { get; set; } =
        (_, target) => target is not null && !target.Dead && !target.Ghost;

    public void QueueTicks(params uint[] ticks)
    {
        foreach (uint tick in ticks)
            _ticks.Enqueue(tick);
    }

    public void QueueRandom(params int[] values)
    {
        foreach (int value in values)
            _randomValues.Enqueue(value);
    }

    public void SetObjects(string mapName, int x, int y, int count) =>
        GetMap(mapName).SetObjects(x, y, count);

    public void SetNpcs(string mapName, int x, int y, int count) =>
        GetMap(mapName).SetNpcs(x, y, count);

    public uint TickCount
    {
        get
        {
            uint value = _ticks.Count > 0 ? _ticks.Dequeue() : CurrentTick;
            Calls.Add("tick:" + value);
            return value;
        }
    }

    public int PlayerRaceServer
    {
        get
        {
            Calls.Add("player-race");
            return 0;
        }
    }

    public int StonePoisonType
    {
        get
        {
            StonePoisonQueries++;
            Calls.Add("stone-type");
            return 99;
        }
    }

    public bool IsProperTarget(MonsterTargetState monster, MonsterTargetState? target)
    {
        string description = target is null
            ? "null"
            : target.Dead
                ? "dead"
                : target.Ghost
                    ? "ghost"
                    : "live";
        Calls.Add("proper-target:" + description);
        return ProperTarget(monster, target);
    }

    public bool AreOnSameMap(MonsterTargetState first, MonsterTargetState second)
    {
        bool same = ReferenceEquals(GetMap(first.MapName), GetMap(second.MapName));
        Calls.Add("same-map:" + (same ? "true" : "false"));
        return same;
    }

    public int GetObjectCountAt(MonsterTargetState monster, int x, int y)
    {
        Calls.Add("objects:" + x + "," + y);
        return GetMap(monster.MapName).GetObjects(x, y);
    }

    public int GetNpcObjectCountAt(MonsterTargetState monster, int x, int y)
    {
        Calls.Add("npcs:" + x + "," + y);
        return GetMap(monster.MapName).GetNpcs(x, y);
    }

    public int NextRandom(int exclusiveUpperBound)
    {
        if (exclusiveUpperBound <= 0)
            throw new InvalidOperationException("Random bound must be positive.");
        if (_randomValues.Count == 0)
            throw new InvalidOperationException(
                "No queued random value for bound " + exclusiveUpperBound + ".");
        int value = _randomValues.Dequeue();
        if (value < 0 || value >= exclusiveUpperBound)
            throw new InvalidOperationException(
                "Queued random value " + value + " is outside bound " + exclusiveUpperBound + ".");
        Calls.Add("random:" + exclusiveUpperBound + ":" + value);
        return value;
    }

    public bool WalkTo(MonsterTargetState monster, int direction, bool allowOccupied)
    {
        Calls.Add("walk:" + direction + ":" + (allowOccupied ? "true" : "false"));
        return Walk(monster, direction, allowOccupied);
    }

    public bool TryGetAttackDirection(
        MonsterTargetState monster, MonsterTargetState target, out byte direction)
    {
        if (AttackDirection)
        {
            direction = Direction;
            Calls.Add("direction:" + direction);
            return true;
        }

        direction = 0;
        Calls.Add("direction:false");
        return false;
    }

    public void ClearTarget(MonsterTargetState monster)
    {
        Calls.Add("clear-target");
        monster.Target = null;
    }

    public void SetTargetPosition(MonsterTargetState monster, int x, int y)
    {
        Calls.Add("target-position:" + x + "," + y);
        monster.TargetX = x;
        monster.TargetY = y;
    }

    public void Attack(MonsterTargetState monster, MonsterTargetState target, byte direction)
    {
        Calls.Add("attack:" + direction);
        AttackCount++;
    }

    public void BreakHolySeizeMode(MonsterTargetState monster) => Calls.Add("break-holy-seize");

    public void ApplyPoison(MonsterTargetState target, int poisonType, int seconds, int power)
    {
        Calls.Add("poison:" + poisonType + ":" + seconds + ":" + power);
        PoisonTarget = target;
        PoisonType = poisonType;
        PoisonSeconds = seconds;
        PoisonPower = power;
    }

    private FakeMap GetMap(string name)
    {
        if (_maps.TryGetValue(name, out FakeMap? existing) && existing is not null)
            return existing;
        var created = new FakeMap();
        _maps[name] = created;
        return created;
    }
}
