using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;

var failures = new List<string>();

void Run(string name, Action check)
{
    try
    {
        check();
        Console.WriteLine($"PASS  {name}");
    }
    catch (Exception ex)
    {
        failures.Add($"{name}: {ex.Message}");
        Console.WriteLine($"FAIL  {name}: {ex.Message}");
    }
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void CheckSequence(
    IReadOnlyList<string> expected,
    IReadOnlyList<string> actual,
    string message)
{
    if (!expected.SequenceEqual(actual, StringComparer.Ordinal))
    {
        throw new InvalidOperationException(
            $"{message}: expected [{string.Join(", ", expected)}], actual [{string.Join(", ", actual)}]");
    }
}

static string Normalize(string source) =>
    string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

static string Source(string basePath, string name) =>
    File.ReadAllText(Path.Combine(basePath, name));

static HeroMovementConfig MovementConfig() => new(500, 600, 600, 30);

static HeroAttackTimingConfig AttackConfig() =>
    new(700, 1200, 1200, 30, 30, true);

static HeroActorState Hero(HeroOwnerState? master = null) =>
    new() { Master = master };

static HeroMagicUseCondition EmptyMagicCondition(bool straightLine) =>
    new(
        new HeroLevelCheck(false, HeroCompareSymbol.Equal, HeroLevelCompareType.FixedLevel, 0),
        new HeroVitalCheck(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
        new HeroVitalCheck(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
        new HeroVitalCheck(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
        new HeroVitalCheck(false, HeroCompareSymbol.Equal, HeroHpCompareType.Number, 0),
        new HeroTargetStatusCheck(),
        new HeroActorCountCheck(false, 0, 0),
        new HeroActorCountCheck(false, 0, 0),
        straightLine);

string basePath = AppContext.BaseDirectory;

Run("Delphi source anchors match the recovered formulas and defaults", () =>
{
    string objHero = Normalize(Source(basePath, "ObjHero.pas"));
    string objBase = Normalize(Source(basePath, "ObjBase.pas"));
    string objPlayer = Normalize(Source(basePath, "ObjPlayer.pas"));
    string m2Share = Normalize(Source(basePath, "M2Share.pas"));
    string usrEngn = Normalize(Source(basePath, "UsrEngn.pas"));
    string grobal2 = Normalize(Source(basePath, "Grobal2.pas"));

    Check(objHero.Contains(
        "m_Master.m_boDeath or m_Master.m_boGhost", StringComparison.Ordinal) &&
        objHero.Contains(
            "MyGetTickCount - m_Master.m_dwDeathTick >= g_Config.dwHeroLogonTimeMasterDie * 1000",
            StringComparison.Ordinal),
        "ObjHero.pas must gate hero logout on master death/ghost and the configured timeout");
    Check(objHero.Contains(
        "nRunTime := Round(nRunTime / 100 * 90);", StringComparison.Ordinal) &&
        objHero.Contains("nMoveTick >= nRunTime", StringComparison.Ordinal) &&
        objHero.Contains("nMoveTick < nRunTime", StringComparison.Ordinal),
        "ObjHero.pas must scale run/walk time by 90 percent and preserve GotoNextOne's early true");
    Check(objHero.Contains(
        "tick_diff(m_dwPushedTick, MyGetTickCount) >= 1000", StringComparison.Ordinal),
        "ObjHero.pas must use tick_diff for the pushed lock");
    Check(objHero.Contains(
        "GetAttackIntervalTime(True) * 2 + GetMoveTime + 180 - m_MoveToAttackTick - m_AttackToMoveTick",
        StringComparison.Ordinal) &&
        objHero.Contains("m_HeroMoveTick < m_dwLastAttackTick", StringComparison.Ordinal),
        "ObjHero.pas must preserve the raw move/attack tick comparison and catch-up formula");
    Check(objHero.Contains(
        "if m_OPEnvir <> m_PEnvir then begin m_OPEnvir := m_PEnvir;", StringComparison.Ordinal) &&
        objHero.Contains(
            "SpaceMove(m_Master.m_PEnvir.sMapName, m_nTargetX, m_nTargetY, 1);",
            StringComparison.Ordinal),
        "ObjHero.pas updates m_OPEnvir only on the next Run after a cross-map transfer");
    Check(objHero.Contains(
        "if m_boLogOut then Exit; m_boLogOut := True;", StringComparison.Ordinal) &&
        objHero.Contains(
            "m_rLoyalPoint := Max(0, m_rLoyalPoint - g_Config.dwHeroFealtyCallBackDel / 100);",
            StringComparison.Ordinal) &&
        objHero.Contains("MakeGhost;", StringComparison.Ordinal),
        "ObjHero.LogOut must be idempotent, deduct loyalty, and call MakeGhost");
    Check(objHero.Contains(
        "TPlayObject(m_Master).m_MyHero := nil;", StringComparison.Ordinal) &&
        objHero.Contains(
            "TPlayObject(m_Master).m_dwRecallHeroTick := MyGetTickCount;", StringComparison.Ordinal) &&
        objHero.Contains(
            "TPlayObject(m_Master).m_dwRecallDeputyHeroTick := MyGetTickCount",
            StringComparison.Ordinal),
        "ObjHero.MakeGhost must clear the owner association and stamp the matching recall tick");
    Check(objHero.Contains(
        "m_boDeath := True; m_dwDeathTick := MyGetTickCount(); m_nIncSpell := 0; " +
        "m_nIncHealth := 0; m_nIncHealing := 0;", StringComparison.Ordinal),
        "ObjHero.Die must immediately stamp death and reset recovery accumulators");

    int restStart = objHero.LastIndexOf(
        "procedure THeroObject.RestHero();",
        StringComparison.Ordinal);
    int restEnd = objHero.IndexOf(
        "procedure THeroObject.SendDelItemList",
        restStart,
        StringComparison.Ordinal);
    Check(restStart >= 0 && restEnd > restStart, "RestHero implementation must be present");
    string restHero = objHero[restStart..restEnd];
    int relaxAssignment = restHero.IndexOf(
        "m_boSlaveRelax := m_btAttackMode = 2;",
        StringComparison.Ordinal);
    int statusScan = restHero.IndexOf(
        "for I := 0 to High(g_Config.boHeroStatus)",
        StringComparison.Ordinal);
    Check(relaxAssignment >= 0 && statusScan > relaxAssignment,
        "RestHero assigns SlaveRelax before scanning allowed extension modes");

    Check(m2Share.Contains(
        "if tick_end >= tick_start then Result := tick_end - tick_start else " +
        "Result := High(Cardinal) - tick_start + tick_end;", StringComparison.Ordinal),
        "M2Share.tick_diff must use High(Cardinal) across a wrap");
    Check(m2Share.Contains(
        "nRecallHeroTime: 60; nRecallDeputyHeroTime: 60 * 5; nClearHeroGhostTick: 3000;",
        StringComparison.Ordinal) &&
        m2Share.Contains("dwHeroLogonTimeMasterDie: 10;", StringComparison.Ordinal) &&
        m2Share.Contains(
            "dwHeroWarrorAttackTime: 700; dwHeroWizardAttackTime: 1200; dwHeroTaoistAttackTime: 1200;",
            StringComparison.Ordinal),
        "M2Share defaults must match the recovered hero config");
    Check(objBase.Contains(
        "m_btRaceServer = RC_HEROOBJECT", StringComparison.Ordinal) &&
        objBase.Contains(
            "MyGetTickCount() - m_dwDeathTick > g_Config.nClearHeroGhostTick",
            StringComparison.Ordinal) &&
        objBase.Contains("m_boGhost := True; m_dwGhostTick := MyGetTickCount();",
            StringComparison.Ordinal),
        "ObjBase must use strict greater-than for dead-hero cleanup and stamp GhostTick");
    Check(objPlayer.Contains(
        "MyGetTickCount - m_dwDeathTick >= g_Config.dwHeroLogonTimeMasterDie * 1000",
        StringComparison.Ordinal) &&
        objPlayer.Contains("if (t > g_Config.nRecallHeroTime * 1000)",
            StringComparison.Ordinal),
        "ObjPlayer recall must use direct subtraction, >= for death, and > for cooldown");
    Check(usrEngn.Contains(
        "if (MyGetTickCount - HeroObject.m_dwGhostTick) > g_Config.dwHumanFreeDelayTime",
        StringComparison.Ordinal),
        "UsrEngn ghost-free delay must be strict greater-than");
    Check(grobal2.Contains("RC_PLAYOBJECT = 0;", StringComparison.Ordinal) &&
        grobal2.Contains("RC_HEROOBJECT = 1;", StringComparison.Ordinal),
        "locked-target safe-zone checks rely on player/hero race constants 0 and 1");
});

Run("Tick arithmetic and 32-bit signed boundaries mirror Delphi", () =>
{
    Check(HeroTickMath.DirectElapsed(100, 250) == 150,
        "direct subtraction is ordinary before a wrap");
    Check(HeroTickMath.TickDiff(100, 250) == 150,
        "tick_diff is ordinary before a wrap");

    uint nearEnd = uint.MaxValue - 9;
    Check(HeroTickMath.DirectElapsed(nearEnd, 10) == 20,
        "unchecked LongWord subtraction spans a wrap with full distance");
    Check(HeroTickMath.TickDiff(nearEnd, 10) == 19,
        "Delphi tick_diff across a wrap is one less than unchecked subtraction");
    Check(HeroTickMath.TickDiff(nearEnd, nearEnd) == 0,
        "tick_diff equals zero when both ticks are equal");

    Check(HeroInt32Math.Subtract(int.MinValue, 1) == int.MaxValue,
        "32-bit subtraction wraps without overflow");
    Check(HeroInt32Math.Abs(int.MinValue) == int.MinValue,
        "Delphi abs(Int32.MinValue) remains Int32.MinValue");

    HeroMagicUseCondition straight = EmptyMagicCondition(straightLine: true);
    HeroVitals hero = new(1, 100, 100, 100, 100, 0, 0);
    HeroTarget wrappedTarget = new(
        1, 100, 100, 100, 100, int.MinValue, 0, new HeroTargetStatuses());
    Check(HeroBehavior.CheckHeroMagicUseCondition(
            straight, hero, wrappedTarget, new ConditionWorld()),
        "straight-line check must not throw when coordinate subtraction yields Int32.MinValue");
    HeroTarget wrappedOffLine = wrappedTarget with { Y = 1 };
    Check(!HeroBehavior.CheckHeroMagicUseCondition(
            straight, hero, wrappedOffLine, new ConditionWorld()),
        "wrapped straight-line offsets retain the source's 32-bit comparison");

    object map = new();
    var master = new HeroPosition(0, 0, map);
    Check(HeroBehavior.CheckInMasterRange(int.MinValue, 0, master, true),
        "CheckInMasterRange uses unchecked subtraction plus 32-bit abs");
    Check(HeroBehavior.CheckLastHitterRange(
            new HeroPosition(int.MinValue, 0, map),
            new HeroPosition(0, 0, map),
            master,
            false),
        "CheckLastHitterRange uses the same 32-bit range arithmetic");
});

Run("Master loss, master death timeout, terminal gates, and map reset", () =>
{
    object map = new();
    var host = new FakeHost();
    var orphan = new HeroActorState
    {
        MapIdentity = map,
        PreviousMapIdentity = map,
        Loyalty = 1.0
    };
    HeroRunPreambleResult orphanResult = HeroLifecyclePolicy.AdvanceRunPreamble(
        orphan, new HeroActorConfig(), host, 100);
    Check(orphanResult.Outcome == HeroRunPreambleOutcome.LoggedOutMasterMissing,
        "a hero without a master logs out in Run");
    Check(orphan.LoggedOut && orphan.Ghost && orphan.GhostTick == 100,
        "orphan logout completes MakeGhost");
    Check(!host.Events.Contains("logout-hint") && !host.Events.Contains("notify-npc-logout"),
        "CanSend suppresses the hint for a nil master and MakeGhost clears the NPC callback branch");

    var owner = new HeroOwnerState { MapIdentity = map, AttackMode = 3 };
    var hero = Hero(owner);
    owner.MyHero = hero;
    hero.MapIdentity = map;
    hero.PreviousMapIdentity = map;
    owner.Dead = true;
    owner.DeathTick = 100;
    var timeoutHost = new FakeHost();
    HeroRunPreambleResult notYet = HeroLifecyclePolicy.AdvanceRunPreamble(
        hero, new HeroActorConfig(), timeoutHost, 10_099);
    Check(notYet.Outcome == HeroRunPreambleOutcome.Proceed,
        "master death timeout is not reached one millisecond early");
    HeroRunPreambleResult expired = HeroLifecyclePolicy.AdvanceRunPreamble(
        hero, new HeroActorConfig(), timeoutHost, 10_100);
    Check(expired.Outcome == HeroRunPreambleOutcome.LoggedOutMasterDeathTimeout,
        "master death timeout uses >= at exact equality");
    Check(owner.MyHero is null && owner.RecallHeroTick == 10_100 && hero.Master is null,
        "master timeout logout clears ownership and stamps recall");
    Check(timeoutHost.Events.Contains("logout-hint"),
        "a dead but online non-dummy master still passes CanSend");

    var wrappedOwner = new HeroOwnerState
    {
        MapIdentity = map,
        Ghost = true,
        DeathTick = uint.MaxValue - 4_999
    };
    var wrappedHero = Hero(wrappedOwner);
    wrappedOwner.MyHero = wrappedHero;
    wrappedHero.MapIdentity = map;
    wrappedHero.PreviousMapIdentity = map;
    HeroRunPreambleResult wrapped = HeroLifecyclePolicy.AdvanceRunPreamble(
        wrappedHero, new HeroActorConfig(), new FakeHost(), 5_000);
    Check(wrapped.Outcome == HeroRunPreambleOutcome.LoggedOutMasterDeathTimeout,
        "master timeout uses direct unsigned subtraction across a wrap");

    var offlineOwner = new HeroOwnerState
    {
        MapIdentity = map,
        Dead = true,
        DeathTick = 0,
        Offline = true
    };
    var offlineHero = Hero(offlineOwner);
    offlineOwner.MyHero = offlineHero;
    offlineHero.MapIdentity = map;
    var offlineHost = new FakeHost();
    _ = HeroLifecyclePolicy.AdvanceRunPreamble(
        offlineHero, new HeroActorConfig(), offlineHost, 10_000);
    Check(!offlineHost.Events.Contains("logout-hint") &&
        offlineHost.Events.Contains("logout-ref") &&
        offlineHost.Events.Contains("logout-ok"),
        "offline master suppresses only the CanSend-gated hint");

    foreach (string terminal in new[] { "loggedout", "ghost", "dead" })
    {
        var terminalOwner = new HeroOwnerState { MapIdentity = map };
        var terminalHero = Hero(terminalOwner);
        terminalOwner.MyHero = terminalHero;
        terminalHero.MapIdentity = map;
        terminalHero.PreviousMapIdentity = map;
        if (terminal == "loggedout") terminalHero.LoggedOut = true;
        if (terminal == "ghost") terminalHero.Ghost = true;
        if (terminal == "dead") terminalHero.Dead = true;

        HeroRunPreambleResult stopped = HeroLifecyclePolicy.AdvanceRunPreamble(
            terminalHero, new HeroActorConfig(), new FakeHost(), 1);
        Check(stopped.Outcome == HeroRunPreambleOutcome.StoppedTerminalState,
            $"Run stops for terminal state {terminal}");
    }

    object mapB = new();
    var mappedOwner = new HeroOwnerState { MapIdentity = mapB };
    var mappedHero = Hero(mappedOwner);
    mappedOwner.MyHero = mappedHero;
    mappedHero.MapIdentity = mapB;
    mappedHero.PreviousMapIdentity = map;
    mappedHero.MoveIndex = 4;
    mappedHero.MovePath.Add(new HeroMapPoint(1, 1));
    mappedHero.MovePath.Add(new HeroMapPoint(2, 2));
    mappedHero.MoveSameCount = 6;
    mappedHero.OldLastDirection = 2;
    mappedHero.LastDirection = 5;
    HeroRunPreambleResult mapChange = HeroLifecyclePolicy.AdvanceRunPreamble(
        mappedHero, new HeroActorConfig(), new FakeHost(), 1);
    Check(mapChange.MapReset && mappedHero.MoveIndex == -1 && mappedHero.MovePath.Count == 0 &&
        mappedHero.MoveSameCount == 0 && mappedHero.OldLastDirection == -1 &&
        mappedHero.LastDirection == -1,
        "map change resets path state before any other Run branch");
});

Run("Extension timers, low-vital hints, and map transfer to master", () =>
{
    object mapA = new();
    object mapB = new();
    var owner = new HeroOwnerState { MapIdentity = mapB, AttackMode = 7 };
    var hero = Hero(owner);
    hero.AttackMode = 0;
    hero.CancelHeroForcePeaceMode = true;
    hero.CancelHeroForcePeaceModeTick = uint.MaxValue - 4;
    hero.CancelHeroForcePeaceModeTime = 10;
    hero.TargetCreature = new object();
    hero.TempMoveSet = true;
    var host = new FakeHost();
    var config = new HeroActorConfig { HeroExtKey = 1 };

    HeroExtensionTimerResult active = HeroLifecyclePolicy.ProcessExtensionTimers(
        hero, config, host, 5);
    Check(active.ForcePeaceActive && hero.AttackMode == 7 &&
        hero.TargetCreature is not null,
        "force-peace copies the master mode through exact duration equality across a wrap");

    HeroExtensionTimerResult expired = HeroLifecyclePolicy.ProcessExtensionTimers(
        hero, config, host, 6);
    Check(expired.ForcePeaceExpired && hero.AttackMode == 0 &&
        !hero.CancelHeroForcePeaceMode && hero.CancelHeroForcePeaceModeTime == 0 &&
        hero.TargetCreature is null && !hero.TempMoveSet &&
        host.Events.Contains("delete-target"),
        "force-peace expiry sets peace, clears timer state, and deletes the target");

    hero.CancelHeroForcePeaceMode = true;
    hero.CancelHeroForcePeaceModeTick = 100;
    hero.CancelHeroForcePeaceModeTime = 0;
    hero.AttackMode = 2;
    HeroExtensionTimerResult forever = HeroLifecyclePolicy.ProcessExtensionTimers(
        hero, config, host, 50_000);
    Check(forever.ForcePeaceActive && hero.AttackMode == owner.AttackMode,
        "a zero force-peace duration stays active without expiry");

    var disabledHero = Hero(owner);
    disabledHero.CancelHeroForcePeaceMode = true;
    HeroExtensionTimerResult disabled = HeroLifecyclePolicy.ProcessExtensionTimers(
        disabledHero, new HeroActorConfig { HeroExtKey = 0 }, host, 50_000);
    Check(!disabled.ForcePeaceActive && disabledHero.CancelHeroForcePeaceMode,
        "extension timers are ignored when HeroExtKey is zero");

    var angryHero = new HeroActorState
    {
        DecAddAngryValueTime = true,
        DecAddAngryValueTimeTick = uint.MaxValue - 4,
        DecAddAngryValueTimeTime = 10,
        DecAddAngryValueTimeValue = 4
    };
    HeroExtensionTimerResult angryAtEdge = HeroLifecyclePolicy.ProcessExtensionTimers(
        angryHero, config, host, 5);
    Check(!angryAtEdge.AngerExpired && angryHero.DecAddAngryValueTime &&
        angryHero.DecAddAngryValueTimeValue == 4,
        "anger timer is strict greater-than at duration equality");
    HeroExtensionTimerResult angryExpired = HeroLifecyclePolicy.ProcessExtensionTimers(
        angryHero, config, host, 6);
    Check(angryExpired.AngerExpired && !angryHero.DecAddAngryValueTime &&
        angryHero.DecAddAngryValueTimeValue == 0,
        "anger cleanup clears the flag and configured value after expiry");

    angryHero.DecAddAngryValueTime = true;
    angryHero.DecAddAngryValueTimeTime = 0;
    angryHero.DecAddAngryValueTimeValue = 9;
    HeroExtensionTimerResult zeroAnger = HeroLifecyclePolicy.ProcessExtensionTimers(
        angryHero, config, host, 1_000);
    Check(!zeroAnger.AngerExpired && angryHero.DecAddAngryValueTime &&
        angryHero.DecAddAngryValueTimeValue == 9,
        "zero-duration anger timer never expires");

    var hintHost = new FakeHost();
    var hintHero = new HeroActorState
    {
        Job = 1,
        Hp = 10,
        MaxHp = 100,
        Mp = 5,
        MaxMp = 100,
        HpLowHintTick = 0,
        MpLowHintTick = 0
    };
    var hintConfig = new HeroActorConfig
    {
        HasHeroHpLessMessage = true,
        HasHeroMpLessMessage = true
    };
    HeroLifecyclePolicy.ProcessLowVitalHints(hintHero, hintConfig, hintHost, 3_000);
    Check(hintHost.Events.Count == 0 && hintHero.HpLowHintTick == 0 &&
        hintHero.MpLowHintTick == 0,
        "low-vital hints wait for strict greater-than 3000");
    HeroLifecyclePolicy.ProcessLowVitalHints(hintHero, hintConfig, hintHost, 3_001);
    CheckSequence(
        new[] { "vital:Hp", "vital:Mp" },
        hintHost.Events,
        "both low-vital messages fire at their integer thresholds");
    hintHost.Events.Clear();
    hintHero.Hp = 11;
    hintHero.Mp = 6;
    HeroLifecyclePolicy.ProcessLowVitalHints(hintHero, hintConfig, hintHost, 6_002);
    Check(hintHost.Events.Count == 0 && hintHero.HpLowHintTick == 6_002 &&
        hintHero.MpLowHintTick == 6_002,
        "hint timestamps advance after the interval even when values are no longer low");
    hintHero.Job = 0;
    hintHero.MpLowHintTick = 0;
    HeroLifecyclePolicy.ProcessLowVitalHints(hintHero, hintConfig, hintHost, 20_000);
    Check(hintHero.MpLowHintTick == 0,
        "wizard/taoist MP hint and timestamp update are skipped for other jobs");

    var blockedBackMap = new FakeMap
    {
        CanWalkOverride = (x, y, _) => x == 1 && y == -1
    };
    var transferHost = new FakeHost(blockedBackMap)
    {
        BackPosition = _ => new HeroMapPoint(5, 5)
    };
    var transferOwner = new HeroOwnerState
    {
        MapIdentity = mapB,
        Position = new HeroMapPoint(0, 0)
    };
    var transferHero = Hero(transferOwner);
    transferOwner.MyHero = transferHero;
    transferHero.MapIdentity = mapA;
    transferHero.PreviousMapIdentity = mapA;
    transferHero.ProtectStatus = true;
    transferHero.TargetCreature = new object();
    transferHero.TempMoveSet = true;
    HeroRunPreambleResult transferred = HeroLifecyclePolicy.AdvanceRunPreamble(
        transferHero, new HeroActorConfig(), transferHost, 50);
    Check(transferred.ReturnedToMaster && !transferHero.ProtectStatus &&
        transferHero.TargetCreature is null && transferHero.MapIdentity == mapB &&
        transferHero.Position == new HeroMapPoint(1, -1) &&
        transferHero.TargetX == 1 && transferHero.TargetY == -1 &&
        transferHost.Events.Contains("space:1,-1:1"),
        "map mismatch transfers to the first walkable neighbor of the blocked back position");
    Check(ReferenceEquals(transferHero.PreviousMapIdentity, mapA),
        "cross-map SpaceMove leaves m_OPEnvir on the old map until the next Run tick");
    transferHero.MoveIndex = 2;
    transferHero.MovePath.Add(new HeroMapPoint(4, 4));
    HeroRunPreambleResult postTransfer = HeroLifecyclePolicy.AdvanceRunPreamble(
        transferHero, new HeroActorConfig(), transferHost, 51);
    Check(postTransfer.MapReset && transferHero.PreviousMapIdentity == mapB &&
        transferHero.MoveIndex == -1 && transferHero.MovePath.Count == 0,
        "the Run after a cross-map transfer resets path state");

    var sleepOwner = new HeroOwnerState { MapIdentity = mapB, Position = new HeroMapPoint(1, 1) };
    var sleepHero = Hero(sleepOwner);
    sleepHero.MapIdentity = mapA;
    sleepHero.PreviousMapIdentity = mapA;
    sleepHero.AttackMode = 2;
    var sleepHost = new FakeHost();
    HeroRunPreambleResult stayed = HeroLifecyclePolicy.AdvanceRunPreamble(
        sleepHero,
        new HeroActorConfig { HeroNoMoveOnSleep = true },
        sleepHost,
        1);
    Check(!stayed.ReturnedToMaster && sleepHero.MapIdentity == mapA &&
        !sleepHost.Events.Contains("space:1,1:1"),
        "NoMoveOnSleep suppresses the sleep-mode map transfer");

    var allBlockedMap = new FakeMap { CanWalkOverride = (_, _, _) => false };
    var allBlockedHost = new FakeHost(allBlockedMap)
    {
        BackPosition = _ => new HeroMapPoint(5, 5)
    };
    var blockedHero = Hero(sleepOwner);
    blockedHero.MapIdentity = mapA;
    blockedHero.PreviousMapIdentity = mapA;
    _ = HeroLifecyclePolicy.AdvanceRunPreamble(
        blockedHero, new HeroActorConfig(), allBlockedHost, 1);
    Check(blockedHero.Position == new HeroMapPoint(0, 0),
        "the 8-direction fallback retains the last GetNextPosition candidate when all are blocked");
});

Run("Owner recall gates, click throttle, and main/deputy branches", () =>
{
    var config = new HeroActorConfig();
    var host = new FakeHost();

    var locked = new HeroOwnerState
    {
        HeroName = "H",
        LockLogon = true,
        PasswordLocked = true,
        RecallHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(
            locked, false, new HeroActorConfig { LockSummonHero = true }, host, 100_000).Outcome ==
        HeroRecallOutcome.PasswordLocked,
        "locked password with LockSummonHero blocks recall");

    locked = new HeroOwnerState
    {
        HeroName = "H",
        ChangeModeLockTick = 1_000,
        RecallHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(locked, false, config, host, 1_000).Outcome ==
        HeroRecallOutcome.ChangeModeLocked,
        "change-mode lock blocks while now <= lock tick");
    Check(HeroRecallPolicy.TryRecall(locked, false, config, host, 1_001).Outcome !=
        HeroRecallOutcome.ChangeModeLocked,
        "change-mode lock releases after the exact tick");

    foreach (string unavailable in new[] { "offline", "wait", "map" })
    {
        var denied = new HeroOwnerState { HeroName = "H" };
        if (unavailable == "offline") denied.Offline = true;
        if (unavailable == "wait") denied.WaitHeroDate = true;
        if (unavailable == "map") denied.NoRecallHeroMap = true;
        Check(HeroRecallPolicy.TryRecall(denied, false, config, host, 100_000).Outcome ==
            HeroRecallOutcome.Unavailable,
            $"recall is unavailable for {unavailable}");
    }

    var dead = new HeroOwnerState { HeroName = "H", Dead = true, DeathTick = 0 };
    Check(HeroRecallPolicy.TryRecall(dead, false, config, host, 10_000).Outcome ==
        HeroRecallOutcome.MasterDeathTimeout,
        "master death recall timeout uses >= exact equality");
    Check(HeroRecallPolicy.TryRecall(dead, false, config, host, 9_999).Outcome ==
        HeroRecallOutcome.Cooldown,
        "master death recall is still allowed before the timeout");

    var throttle = new HeroOwnerState
    {
        HeroName = "H",
        RecallHeroTick = 0,
        ClickHeroBotTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(throttle, false, config, host, 500).Outcome ==
        HeroRecallOutcome.Throttled,
        "click throttle uses <= 500");
    Check(throttle.ClickHeroBotTick == 0,
        "a throttled click does not refresh the click tick");
    Check(HeroRecallPolicy.TryRecall(throttle, false, config, host, 501).Outcome ==
        HeroRecallOutcome.Cooldown,
        "501 ms passes the click throttle");
    Check(throttle.ClickHeroBotTick == 501,
        "an accepted click refreshes the click tick");

    var wrappedThrottle = new HeroOwnerState
    {
        HeroName = "H",
        RecallHeroTick = 0,
        ClickHeroBotTick = uint.MaxValue - 100
    };
    Check(HeroRecallPolicy.TryRecall(wrappedThrottle, false, config, host, 399).Outcome ==
        HeroRecallOutcome.Throttled,
        "click throttle spans a wrap at exact 500");
    Check(HeroRecallPolicy.TryRecall(wrappedThrottle, false, config, host, 400).Outcome ==
        HeroRecallOutcome.Cooldown,
        "click throttle uses direct unsigned elapsed across a wrap");

    var main = new HeroOwnerState
    {
        HeroName = "Main",
        RecallHeroTick = 0
    };
    var mainHost = new FakeHost();
    HeroRecallDecision loadedMain = HeroRecallPolicy.TryRecall(
        main, false, config, mainHost, 60_001);
    Check(loadedMain.Outcome == HeroRecallOutcome.RecallMainRequested &&
        loadedMain.HeroName == "Main" && !loadedMain.IsDeputy &&
        mainHost.Events.Contains("load:Main:False"),
        "main hero loads after strictly more than 60000 ms");

    main = new HeroOwnerState { HeroName = "Main", RecallHeroTick = 0 };
    Check(HeroRecallPolicy.TryRecall(main, false, config, new FakeHost(), 60_000).Outcome ==
        HeroRecallOutcome.Cooldown,
        "main hero cooldown is not satisfied at exact 60000 ms");

    var fixedDeputy = new HeroOwnerState
    {
        FixedHero = true,
        DeputyHeroName = "Deputy",
        RecallDeputyHeroTick = 0
    };
    var deputyHost = new FakeHost();
    HeroRecallDecision deputyLoad = HeroRecallPolicy.TryRecall(
        fixedDeputy, true, config, deputyHost, 300_001);
    Check(deputyLoad.Outcome == HeroRecallOutcome.RecallDeputyRequested &&
        deputyLoad.IsDeputy && deputyLoad.HeroName == "Deputy" &&
        deputyHost.Events.Contains("load:Deputy:True"),
        "fixed deputy loads after strictly more than 300000 ms");
    fixedDeputy = new HeroOwnerState
    {
        FixedHero = true,
        DeputyHeroName = "Deputy",
        RecallDeputyHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(
            fixedDeputy, true, config, new FakeHost(), 300_000).Outcome ==
        HeroRecallOutcome.Cooldown,
        "deputy cooldown is not satisfied at exact 300000 ms");

    var unfixedDeputy = new HeroOwnerState
    {
        FixedHero = false,
        DeputyHeroName = "Deputy",
        RecallDeputyHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(
            unfixedDeputy, true, config, new FakeHost(), 1_000_000).Outcome ==
        HeroRecallOutcome.NoAction,
        "deputy button requests do nothing when FixedHero is false");

    var fallbackDeputy = new HeroOwnerState
    {
        HeroName = string.Empty,
        DeputyHeroName = "Deputy",
        RecallHeroTick = 0,
        RecallDeputyHeroTick = 0
    };
    var fallbackHost = new FakeHost();
    HeroRecallDecision fallback = HeroRecallPolicy.TryRecall(
        fallbackDeputy, false, config, fallbackHost, 60_001);
    Check(fallback.Outcome == HeroRecallOutcome.RecallDeputyRequested &&
        fallbackHost.Events.Contains("load:Deputy:True"),
        "non-fixed deputy fallback has a 60000 ms cooldown and loads the deputy");

    fallbackDeputy = new HeroOwnerState
    {
        HeroName = string.Empty,
        DeputyHeroName = "Deputy",
        RecallHeroTick = 50_000,
        RecallDeputyHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(
            fallbackDeputy, false, config, new FakeHost(), 60_001).Outcome ==
        HeroRecallOutcome.Cooldown,
        "non-fixed deputy fallback reuses RecallHeroTick instead of RecallDeputyHeroTick");

    var storedMainWithDeputy = new HeroOwnerState
    {
        HeroName = "Stored",
        StorageHero = true,
        DeputyHeroName = "Deputy",
        RecallHeroTick = 0,
        RecallDeputyHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(
            storedMainWithDeputy, false, config, new FakeHost(), 60_001).Outcome ==
        HeroRecallOutcome.RecallDeputyRequested,
        "a stored main name falls through to the non-fixed deputy branch");

    var fixedStorage = new HeroOwnerState
    {
        FixedHero = true,
        HeroName = "Main",
        StorageHero = true,
        DeputyHeroName = "Deputy",
        RecallHeroTick = 0
    };
    Check(HeroRecallPolicy.TryRecall(
            fixedStorage, false, config, new FakeHost(), 60_001).Outcome ==
        HeroRecallOutcome.NoAction,
        "fixed main recall does not fall through to a deputy");

    var existingOwner = new HeroOwnerState { MapIdentity = new object(), ClickHeroBotTick = 0 };
    var existingHero = Hero(existingOwner);
    existingOwner.MyHero = existingHero;
    existingHero.MapIdentity = existingOwner.MapIdentity;
    existingHero.Loyalty = 1.0;
    HeroRecallDecision existingLogout = HeroRecallPolicy.TryRecall(
        existingOwner, false, config, new FakeHost(), 1_000);
    Check(existingLogout.Outcome == HeroRecallOutcome.ExistingHeroLoggedOut &&
        existingHero.LoggedOut && existingOwner.MyHero is null,
        "main recall request logs out any existing hero");

    var deputyOnlyOwner = new HeroOwnerState
    {
        FixedHero = true,
        ClickDeputyHeroBotTick = 0
    };
    var nonDeputyHero = Hero(deputyOnlyOwner);
    deputyOnlyOwner.MyHero = nonDeputyHero;
    HeroRecallDecision skip = HeroRecallPolicy.TryRecall(
        deputyOnlyOwner, true, config, new FakeHost(), 1_000);
    Check(skip.Outcome == HeroRecallOutcome.NoAction && !nonDeputyHero.LoggedOut,
        "deputy recall request does not log out an existing main hero");

    var deputyOnlyHeroOwner = new HeroOwnerState
    {
        FixedHero = true,
        ClickDeputyHeroBotTick = 0
    };
    var liveDeputy = Hero(deputyOnlyHeroOwner);
    liveDeputy.IsDeputy = true;
    deputyOnlyHeroOwner.MyHero = liveDeputy;
    HeroRecallDecision deputyLogout = HeroRecallPolicy.TryRecall(
        deputyOnlyHeroOwner, true, config, new FakeHost(), 1_000);
    Check(deputyLogout.Outcome == HeroRecallOutcome.ExistingHeroLoggedOut &&
        liveDeputy.LoggedOut && deputyOnlyHeroOwner.RecallDeputyHeroTick == 1_000,
        "deputy recall request logs out an existing deputy and stamps its recall tick");
});

Run("Logout and MakeGhost preserve callback order, items, loyalty, and recall state", () =>
{
    object map = new();
    var owner = new HeroOwnerState { MapIdentity = map };
    var hero = Hero(owner);
    owner.MyHero = hero;
    hero.MapIdentity = map;
    hero.Loyalty = 2.0;
    hero.CurrentTarget = new object();
    hero.CurrentTargetEx = new object();
    hero.TargetCreature = new object();

    hero.UseItems.AddRange(new[]
    {
        new HeroItemSlot { ItemIndex = 101 },
        new HeroItemSlot { ItemIndex = 102 },
        new HeroItemSlot { ItemIndex = 103 }
    });
    hero.JewelryBoxItems.AddRange(new[]
    {
        new HeroItemSlot { ItemIndex = 104 },
        new HeroItemSlot { ItemIndex = 0 }
    });
    hero.GodBlessItems.AddRange(new[]
    {
        new HeroItemSlot { ItemIndex = 0 },
        new HeroItemSlot { ItemIndex = 105 }
    });
    hero.BagItems.AddRange(new[]
    {
        new HeroItemSlot { ItemIndex = 106 },
        new HeroItemSlot { ItemIndex = 107 },
        new HeroItemSlot { ItemIndex = 108 }
    });

    var host = new FakeHost
    {
        Rule22 = item => item is 101 or 103 or 104 or 105 or 106 or 108,
        DropResult = drop => drop.ItemIndex != 103
    };
    var config = new HeroActorConfig { LoyaltyCallbackDeductionHundredths = 75 };
    Check(HeroLifecyclePolicy.LogOut(hero, config, host, 1_234),
        "first logout performs work");

    var expected = new[]
    {
        "loyalty:1.25",
        "logout-hint",
        "logout-ref",
        "logout-ok",
        "drop:UseItems:0:101",
        "drop:UseItems:2:103",
        "drop:JewelryBoxItems:0:104",
        "drop:GodBlessItems:1:105",
        "drop:BagItems:2:108",
        "drop:BagItems:0:106",
        "disappear-my-hero",
        "clear-ghost-targets",
        "disappear-actor",
        "hero-ghosted"
    };
    CheckSequence(expected, host.Events, "LogOut/MakeGhost callback order");
    Check(Math.Abs(hero.Loyalty - 1.25) < 0.000001,
        "loyalty deducts callback units divided by 100 as a real");
    Check(hero.UseItems[0].ItemIndex == 0 && hero.UseItems[1].ItemIndex == 102 &&
        hero.UseItems[2].ItemIndex == 103,
        "use items are scanned forward; only successful rule-22 drops clear the slot");
    Check(hero.JewelryBoxItems[0].ItemIndex == 0 &&
        hero.GodBlessItems[1].ItemIndex == 0,
        "jewelry and god-bless rule-22 drops clear only successful slots");
    Check(hero.BagItems.Count == 1 && hero.BagItems[0].ItemIndex == 107,
        "bag items scan in reverse and remove only successful rule-22 drops");
    Check(owner.MyHero is null && owner.RecallHeroTick == 1_234 &&
        owner.RecallDeputyHeroTick == 0 && hero.Master is null &&
        hero.LoggedOut && hero.Ghost && hero.GhostTick == 1_234,
        "MakeGhost clears ownership, stamps the main recall tick, and marks ghost state");
    Check(hero.CurrentTarget is null && hero.CurrentTargetEx is null &&
        !host.Events.Contains("notify-npc-logout"),
        "inherited ghost cleanup clears current targets and the post-MakeGhost NPC branch is unreachable");

    int countAfterFirst = host.Events.Count;
    Check(!HeroLifecyclePolicy.LogOut(hero, config, host, 9_999),
        "second logout is idempotent");
    Check(host.Events.Count == countAfterFirst,
        "idempotent logout emits no callbacks");

    var deputyOwner = new HeroOwnerState { MapIdentity = map };
    var deputy = Hero(deputyOwner);
    deputyOwner.MyHero = deputy;
    deputy.MapIdentity = map;
    deputy.IsDeputy = true;
    HeroLifecyclePolicy.LogOut(
        deputy, new HeroActorConfig(), new FakeHost(), 4_444);
    Check(deputyOwner.MyHero is null && deputyOwner.RecallDeputyHeroTick == 4_444 &&
        deputyOwner.RecallHeroTick == 0,
        "deputy logout stamps RecallDeputyHeroTick only");

    var offlineOwner = new HeroOwnerState { MapIdentity = map, Offline = true };
    var offlineHero = Hero(offlineOwner);
    offlineOwner.MyHero = offlineHero;
    offlineHero.MapIdentity = map;
    var offlineHost = new FakeHost();
    HeroLifecyclePolicy.LogOut(offlineHero, new HeroActorConfig(), offlineHost, 77);
    Check(!offlineHost.Events.Contains("logout-hint") &&
        offlineHost.Events.Contains("logout-ref") &&
        offlineHost.Events.Contains("logout-ok"),
        "offline owner suppresses only the SysMsg-style hint");

    var directOwner = new HeroOwnerState { MapIdentity = map };
    var directHero = Hero(directOwner);
    directOwner.MyHero = directHero;
    directHero.MapIdentity = map;
    var directHost = new FakeHost();
    HeroLifecyclePolicy.MakeGhost(directHero, directHost, 888);
    Check(!directHero.LoggedOut && directHero.Ghost &&
        directOwner.MyHero is null && directOwner.RecallHeroTick == 888 &&
        !directHost.Events.Contains("loyalty:0.00"),
        "direct MakeGhost updates owner recall without logout loyalty or outgoing logout messages");
});

Run("Death timestamp, recovery reset, dead cleanup, and free-list delay", () =>
{
    var hero = new HeroActorState
    {
        IncSpell = 3,
        IncHealth = 4,
        IncHealing = 5,
        DeathTick = 1
    };
    HeroLifecyclePolicy.Die(hero, 900);
    Check(hero.Dead && hero.DeathTick == 900 &&
        hero.IncSpell == 0 && hero.IncHealth == 0 && hero.IncHealing == 0,
        "Die immediately stamps death and resets recovery accumulators");

    var host = new FakeHost();
    var config = new HeroActorConfig();
    Check(!HeroLifecyclePolicy.TryCleanupDeadHero(hero, config, host, 3_900),
        "dead hero cleanup does not run at exact 3000 ms");
    Check(!hero.Ghost, "hero remains unghosted at exact cleanup delay");
    Check(HeroLifecyclePolicy.TryCleanupDeadHero(hero, config, host, 3_901),
        "dead hero cleanup runs after strictly more than 3000 ms");
    Check(hero.Ghost && hero.GhostTick == 3_901 &&
        host.Events.Contains("hero-ghosted"),
        "cleanup runs MakeGhost and stamps GhostTick");
    Check(!HeroLifecyclePolicy.TryCleanupDeadHero(hero, config, host, 9_000),
        "an already ghosted hero is not cleaned twice");

    var wrappedHero = new HeroActorState
    {
        Dead = true,
        DeathTick = uint.MaxValue - 999
    };
    Check(!HeroLifecyclePolicy.TryCleanupDeadHero(
            wrappedHero, config, new FakeHost(), 2_000),
        "wrapped dead cleanup still waits for elapsed > 3000");
    Check(HeroLifecyclePolicy.TryCleanupDeadHero(
            wrappedHero, config, new FakeHost(), 2_001),
        "wrapped dead cleanup uses direct unsigned subtraction");

    var freeHero = new HeroActorState { Ghost = true };
    HeroLifecyclePolicy.AddToGhostFreeList(freeHero, 100);
    Check(freeHero.GhostTick == 100, "free-list insertion resets GhostTick");
    Check(!HeroLifecyclePolicy.IsReadyForGhostFree(freeHero, config, 300_100),
        "ghost free delay is strict greater-than");
    Check(HeroLifecyclePolicy.IsReadyForGhostFree(freeHero, config, 300_101),
        "ghost free delay expires after 300001 ms");
});

Run("RestHero mode cycle, extension skipping, slaves, and SlaveRelax source quirks", () =>
{
    var host = new FakeHost();
    var slave = new HeroSlaveState { TargetCreature = new object() };
    var hero = new HeroActorState { AttackMode = 0, ProtectStatus = true };
    hero.Slaves.Add(slave);
    bool[] allowed3 = { true, true, true, false };

    HeroLifecyclePolicy.RestHero(hero, 0, allowed3, host);
    Check(hero.AttackMode == 1 && !hero.SlaveRelax && !hero.ProtectStatus &&
        slave.TargetCreature is null && host.Events.Contains("delete-slave-target") &&
        host.Events.Contains("rest:1:Follow"),
        "non-extension 0->1 enables follow and clears slave targets");

    slave.TargetCreature = new object();
    HeroLifecyclePolicy.RestHero(hero, 0, allowed3, host);
    Check(hero.AttackMode == 2 && hero.SlaveRelax && slave.TargetCreature is null &&
        host.Events.Contains("rest:2:Rest"),
        "non-extension 1->2 sets SlaveRelax and clears slave targets");

    slave.TargetCreature = new object();
    HeroLifecyclePolicy.RestHero(hero, 0, allowed3, host);
    Check(hero.AttackMode == 0 && !hero.SlaveRelax && slave.TargetCreature is not null &&
        host.Events.Contains("rest:0:Attack"),
        "non-extension 2->0 returns to attack without clearing slave targets");

    hero.AttackMode = 3;
    HeroLifecyclePolicy.RestHero(hero, 2, allowed3, host);
    Check(hero.AttackMode == 0,
        "only HeroExtKey == 1 uses the four-mode extension cycle");

    bool[] skipTwo = { true, true, false, true };
    slave.TargetCreature = new object();
    hero.AttackMode = 1;
    HeroLifecyclePolicy.RestHero(hero, 1, skipTwo, host);
    Check(hero.AttackMode == 3 && hero.SlaveRelax && slave.TargetCreature is not null &&
        host.Events.Contains("rest:3:FollowAttack"),
        "extension scan skips disallowed mode 2 but SlaveRelax stays assigned from the pre-scan mode");

    bool[] none = { false, false, false, false };
    hero.AttackMode = 1;
    HeroLifecyclePolicy.RestHero(hero, 1, none, host);
    Check(hero.AttackMode == 0 && hero.SlaveRelax,
        "when no extension mode is allowed the mode falls back to zero without recomputing SlaveRelax");

    bool[] wrap = { true, false, false, false };
    hero.AttackMode = 2;
    HeroLifecyclePolicy.RestHero(hero, 1, wrap, host);
    Check(hero.AttackMode == 0 && !hero.SlaveRelax,
        "extension scan wraps from 3 to 0 and finds the first enabled mode");

    hero.AttackMode = 2;
    HeroLifecyclePolicy.RestHero(hero, 1, new[] { true, true, true, true }, host);
    Check(hero.AttackMode == 3 && host.Events.Contains("rest:3:FollowAttack"),
        "extension 2->3 finds the enabled follow-attack mode");
});

Run("Move time, attack interval, 90 percent rounding, and 32-bit conversions", () =>
{
    HeroMovementConfig movement = MovementConfig();
    HeroAttackTimingConfig attack = AttackConfig();
    Check(HeroBehavior.GetMoveTime(0, 0, movement) == 500 &&
        HeroBehavior.GetMoveTime(1, 0, movement) == 600 &&
        HeroBehavior.GetMoveTime(2, 0, movement) == 600 &&
        HeroBehavior.GetMoveTime(9, 0, movement) == 500,
        "GetMoveTime maps jobs and unknown jobs to configured/default times");
    Check(HeroBehavior.GetMoveTime(0, 1, movement) == 470 &&
        HeroBehavior.GetMoveTime(1, 1, movement) == 570,
        "move speed subtracts the configured per-point interval");
    Check(HeroBehavior.GetMoveTime(0, 100, movement) == 50,
        "move speed reduction clamps to 50");
    Check(HeroBehavior.GetMoveTime(
            0, 30_000, new HeroMovementConfig(500, 600, 600, 100_000)) == 50,
        "move speed product uses wide arithmetic before clamping instead of overflowing Int32");

    Check(HeroBehavior.GetAttackIntervalTime(0, 0, 0, 0, true, attack) == 700 &&
        HeroBehavior.GetAttackIntervalTime(1, 0, 0, 0, true, attack) == 1_200 &&
        HeroBehavior.GetAttackIntervalTime(2, 0, 0, 0, true, attack) == 1_200,
        "attack intervals use class defaults");
    Check(HeroBehavior.GetAttackIntervalTime(0, 2, 0, 0, true, attack) == 640 &&
        HeroBehavior.GetAttackIntervalTime(1, 0, 2, 0, true, attack) == 1_140,
        "NPC and spell speed use their server/client reduction intervals");
    Check(HeroBehavior.GetAttackIntervalTime(0, 100, 0, 0, true, attack) == 50 &&
        HeroBehavior.GetAttackIntervalTime(0, 0, 0, 2, true, attack) == 640 &&
        HeroBehavior.GetAttackIntervalTime(
            0, 0, 0, 2, true, attack with { CalculateWeaponSpeed = false }) == 700,
        "attack speed clamps to 50 and weapon speed only applies when recalculating");
    Check(HeroBehavior.GetAttackIntervalTime(
            0, -1, 0, 0, false, attack with
            {
                WarriorAttackTime = uint.MaxValue,
                ServerSpeedReductionPerPoint = 1
            }) == 0,
        "LongWord assignment wraps after an Int64 attack expression instead of saturating");
    HeroAttackTimingConfig twoStageAttack = attack with
    {
        WarriorAttackTime = uint.MaxValue,
        ServerSpeedReductionPerPoint = 100
    };
    uint twoStageFirst = HeroBehavior.GetAttackIntervalTime(
        0, -1, 0, 0, false, twoStageAttack);
    uint twoStageSecond = HeroBehavior.GetAttackIntervalTime(
        0, -1, 0, 1, true, twoStageAttack);
    Check(twoStageFirst == 99 && twoStageSecond == 50,
        $"each attack-speed Max assignment truncates to LongWord before the weapon-speed branch " +
        $"(actual {twoStageFirst}, {twoStageSecond})");
    Check(HeroBehavior.GetAttackIntervalTime(
            0, -1, 0, 1, true, attack with
            {
                WarriorAttackTime = uint.MaxValue,
                ServerSpeedReductionPerPoint = 1
            }) == 0,
        "a zero value produced by intermediate LongWord truncation skips weapon-speed reduction");

    Check(HeroMovementPolicy.ScaleMoveDelay(500) == 450 &&
        HeroMovementPolicy.ScaleMoveDelay(600) == 540,
        "move delay scales by Round(time / 100 * 90)");
    Check(HeroMovementPolicy.ScaleMoveDelay(45) == 40 &&
        HeroMovementPolicy.ScaleMoveDelay(55) == 50,
        "scaled move delay uses banker's rounding at .5");
    HeroMovementConfig wrappedMoveConfig = new(-1, -1, -1, 0);
    var wrappedRunHero = new HeroActorState { Job = 0, HeroMoveTick = 0 };
    var wrappedRunHost = new FakeHost();
    Check(!HeroMovementPolicy.RunTo(
            wrappedRunHero, 1, false, wrappedMoveConfig, wrappedRunHost, 0) &&
        wrappedRunHost.Events.Count == 0,
        "RunTo assigns GetMoveTime to LongWord before 90 percent scaling");
    Check(HeroMovementPolicy.RunTo(
            wrappedRunHero, 1, false, wrappedMoveConfig, wrappedRunHost, 3_865_470_566),
        "RunTo uses the unsigned rounded delay at exact equality above Int32.MaxValue");

    var wrappedWalkHero = new HeroActorState { Job = 0, HeroMoveTick = 0 };
    var wrappedWalkHost = new FakeHost();
    Check(!HeroMovementPolicy.WalkTo(
            wrappedWalkHero, 1, false, wrappedMoveConfig, wrappedWalkHost, 0) &&
        wrappedWalkHost.Events.Count == 0,
        "WalkTo assigns GetMoveTime to LongWord before 90 percent scaling");
    Check(HeroMovementPolicy.WalkTo(
            wrappedWalkHero, 1, false, wrappedMoveConfig, wrappedWalkHost, 3_865_470_566),
        "WalkTo uses the unsigned rounded delay at exact equality above Int32.MaxValue");
});

Run("RunTo, WalkTo, pushed lock, target movement, and GotoNext paths", () =>
{
    HeroMovementConfig config = MovementConfig();
    var host = new FakeHost();
    var hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 10,
        LastAttackTick = 100,
        LastAvoidTarget = true,
        Transparent = true,
        HideMode = true,
        TransparentStatusTime = 9,
        TransparentStatusTick = 99
    };
    Check(!HeroMovementPolicy.RunTo(hero, 2, true, config, host, 459),
        "RunTo blocks one millisecond before scaled 450");
    Check(host.Events.Count == 0, "blocked RunTo emits no movement callback");
    Check(HeroMovementPolicy.RunTo(hero, 2, true, config, host, 460),
        "RunTo runs at exact scaled delay equality");
    Check(hero.HeroMoveTick == 460 && hero.AttackToMoveTick == 360 &&
        !hero.LastAvoidTarget && hero.TransparentStatusTime == 1 &&
        hero.TransparentStatusTick == 0 && host.Events.Contains("run:2:True"),
        "successful RunTo refreshes move/attack-to-move ticks and clears transparent hide state");

    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        LastAttackTick = 50,
        Transparent = true,
        HideMode = true,
        TransparentStatusTime = 5,
        TransparentStatusTick = 77
    };
    host = new FakeHost();
    Check(HeroMovementPolicy.WalkTo(hero, 4, false, config, host, 450),
        "WalkTo executes at exact scaled delay");
    Check(hero.HeroMoveTick == 450 && hero.TransparentStatusTime == 5 &&
        hero.TransparentStatusTick == 77 && host.Events.Contains("walk:4:False"),
        "WalkTo does not clear transparent hide state");

    hero = new HeroActorState { Job = 0, HeroMoveTick = 0, CanRun = false };
    host = new FakeHost();
    Check(!HeroMovementPolicy.RunTo(hero, 0, false, config, host, 1_000) &&
        host.Events.Count == 0,
        "CanRun=false blocks RunTo");
    hero.CanWalk = false;
    Check(!HeroMovementPolicy.WalkTo(hero, 0, false, config, host, 1_000) &&
        host.Events.Count == 0,
        "CanWalk=false blocks WalkTo");

    uint pushed = uint.MaxValue - 10;
    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        PushedTick = pushed
    };
    host = new FakeHost();
    Check(!HeroMovementPolicy.RunTo(hero, 1, false, config, host, 989),
        "pushed lock blocks at direct elapsed 1000 when tick_diff is 999 across wrap");
    Check(hero.PushedTick == pushed,
        "pushed lock remains set while tick_diff is below 1000");
    Check(!HeroMovementPolicy.RunTo(hero, 1, false, config, host, 990),
        "pushed lock still exits on the call that clears it");
    Check(hero.PushedTick == 0 && host.Events.Count == 0,
        "expiry clears PushedTick but performs no move on that call");
    Check(HeroMovementPolicy.RunTo(hero, 1, false, config, host, 990),
        "next call after pushed-lock expiry can move");

    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        TargetX = 3,
        TargetY = 3,
        MoveTimeTick = 100
    };
    host = new FakeHost();
    Check(!HeroMovementPolicy.GoToTargetXY(hero, config, host, 600),
        "HeroGotoTargetXY uses strict greater-than");
    Check(HeroMovementPolicy.GoToTargetXY(hero, config, host, 601) &&
        hero.MoveTimeTick == 601 && host.Events.Contains("goto-target"),
        "HeroGotoTargetXY moves at 501 elapsed and stamps MoveTimeTick");
    hero.TargetX = -1;
    Check(!HeroMovementPolicy.GoToTargetXY(hero, config, host, 9_000),
        "target X == -1 disables target movement");

    hero = new HeroActorState
    {
        Job = 0,
        TargetX = 3,
        TargetY = 3,
        MoveTimeTick = 100
    };
    host = new FakeHost();
    Check(HeroMovementPolicy.RunToTargetXY(hero, config, host, 600),
        "HeroRuntoTargetXY uses >= at exact move time equality");
    Check(hero.MoveTimeTick == 600 && host.Events.Contains("run-target"),
        "HeroRuntoTargetXY refreshes MoveTimeTick and calls RunToTargetXY");

    foreach (string movementBlock in new[] { "DuanJin", "CobwebWinding" })
    {
        hero = new HeroActorState
        {
            Job = 0,
            TargetX = 3,
            TargetY = 3,
            MoveTimeTick = 0,
            DuanJin = movementBlock == "DuanJin",
            CobwebWinding = movementBlock == "CobwebWinding"
        };
        host = new FakeHost();
        Check(!HeroMovementPolicy.RunToTargetXY(hero, config, host, 1_000),
            $"{movementBlock} forces run target movement to return false");
        Check(host.Events.Contains("goto-target") &&
            !host.Events.Contains("run-target") && hero.MoveTimeTick == 1_000,
            $"{movementBlock} delegates to HeroGotoTargetXY without changing the false result");
    }

    hero = new HeroActorState
    {
        Job = 0,
        Position = new HeroMapPoint(0, 0),
        TargetX = 3,
        TargetY = 0,
        MoveTimeTick = 0
    };
    host = new FakeHost();
    Check(HeroMovementPolicy.HeroAutoMove(hero, config, host, 500) ==
        HeroAutoMoveAction.None,
        "HeroAutoMove uses strict greater-than");
    Check(HeroMovementPolicy.HeroAutoMove(hero, config, host, 501) ==
        HeroAutoMoveAction.Run && hero.MoveTimeTick == 501 &&
        host.Events.Contains("run-target"),
        "HeroAutoMove chooses run when either axis distance is above 1");

    hero.Position = new HeroMapPoint(0, 0);
    hero.TargetX = 1;
    hero.TargetY = 1;
    hero.MoveTimeTick = 0;
    host = new FakeHost();
    Check(HeroMovementPolicy.HeroAutoMove(hero, config, host, 501) ==
        HeroAutoMoveAction.Goto && host.Events.Contains("goto-target"),
        "HeroAutoMove chooses walk when both axis distances are at most 1");

    hero.Position = new HeroMapPoint(0, 0);
    hero.TargetX = 3;
    hero.TargetY = 0;
    hero.MoveTimeTick = 0;
    hero.DuanJin = true;
    host = new FakeHost();
    Check(HeroMovementPolicy.HeroAutoMove(hero, config, host, 501) ==
        HeroAutoMoveAction.RunFallbackToWalk && host.Events.Contains("goto-target"),
        "HeroAutoMove reports the DuanJin run-to-walk fallback");

    hero = new HeroActorState
    {
        Job = 0,
        Position = new HeroMapPoint(5, 5),
        HeroMoveTick = 0,
        RunPositionAttackCount = 7
    };
    host = new FakeHost();
    Check(HeroMovementPolicy.GotoNextOne(hero, 5, 5, true, config, host, 0) &&
        hero.RunPositionAttackCount == 7 && host.Events.Count == 0,
        "GotoNextOne returns true immediately at the current position");
    Check(HeroMovementPolicy.GotoNextOne(hero, 6, 5, true, config, host, 449) &&
        host.Events.Count == 0 && hero.RunPositionAttackCount == 7,
        "GotoNextOne returns true before the scaled delay without moving");

    Check(HeroMovementPolicy.GotoNextOne(hero, 6, 5, true, config, host, 450) &&
        host.Events.Contains("walk-next:6,5") && hero.RunPositionAttackCount == 0,
        "GotoNextOne walks within one tile and resets RunPositionAttackCount");

    host.Events.Clear();
    hero.RunPositionAttackCount = 2;
    Check(HeroMovementPolicy.GotoNextOne(hero, 7, 6, true, config, host, 450) &&
        host.Events.Contains("run-next:7,6"),
        "GotoNextOne uses RunToNext for a 2-tile step when boRun is true");
    host.Events.Clear();
    Check(HeroMovementPolicy.GotoNextOne(hero, 7, 6, false, config, host, 450) &&
        host.Events.Contains("walk-next:7,6"),
        "GotoNextOne uses WalkToNext for a 2-tile step when boRun is false");
    host.Events.Clear();
    Check(HeroMovementPolicy.GotoNextOne(hero, 8, 5, false, config, host, 450) &&
        host.Events.Contains("fallback-next:8,5"),
        "GotoNextOne delegates distances outside the 2-tile direct range to fallback");

    host = new FakeHost { WalkToNextResult = false, FallbackResult = false };
    Check(!HeroMovementPolicy.GotoNextOne(hero, 6, 5, false, config, host, 450) &&
        host.Events.Contains("fallback-next:6,5"),
        "GotoNextOne falls back after a failed near step and propagates false");

    hero = new HeroActorState
    {
        Position = new HeroMapPoint(5, 5),
        MoveIndex = 1
    };
    hero.MovePath.Add(new HeroMapPoint(4, 4));
    hero.MovePath.Add(new HeroMapPoint(6, 6));
    host = new FakeHost();
    Check(!HeroMovementPolicy.HeroGotoNext(hero, host) &&
        hero.MoveIndex == -1 && hero.MovePath.Count == 0 && host.Events.Count == 0,
        "HeroGotoNext clears the path when already within one tile of the final step");

    hero = new HeroActorState
    {
        Position = new HeroMapPoint(5, 5),
        MoveIndex = 1
    };
    hero.MovePath.Add(new HeroMapPoint(4, 4));
    hero.MovePath.Add(new HeroMapPoint(7, 7));
    host = new FakeHost { GotoNextResult = true };
    Check(HeroMovementPolicy.HeroGotoNext(hero, host) &&
        host.Events.Contains("goto-next"),
        "HeroGotoNext delegates non-final-step proximity to GotoNext");
});

Run("Attack cooldown and movement catch-up gates use exact raw tick comparisons", () =>
{
    HeroMovementConfig movement = MovementConfig();
    HeroAttackTimingConfig attack = AttackConfig();
    var hero = new HeroActorState
    {
        Job = 0,
        LastAttackTick = 1_000,
        HeroMoveTick = 1_000,
        MoveTimeTick = 0
    };
    HeroAttackGateResult early = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 1_699);
    Check(early.EarlyCooldownBranch && !early.CanBasicAttack &&
        early.ElapsedSinceLastAttack == 699 && early.IsCanAttack,
        "hero attack cooldown takes the early branch below interval");
    HeroAttackGateResult ready = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 1_700);
    Check(!ready.EarlyCooldownBranch && ready.CanBasicAttack &&
        ready.ElapsedSinceLastAttack == 700,
        "attack cooldown leaves the early branch at exact interval equality");

    hero = new HeroActorState
    {
        Job = 0,
        LastAttackTick = uint.MaxValue - 299,
        HeroMoveTick = uint.MaxValue - 299
    };
    Check(HeroAttackGatePolicy.Evaluate(hero, attack, movement, 399)
        .EarlyCooldownBranch,
        "attack cooldown spans a wrap below equality");
    Check(!HeroAttackGatePolicy.Evaluate(hero, attack, movement, 400)
        .EarlyCooldownBranch,
        "attack cooldown reaches equality across a wrap");

    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        LastAttackTick = 1_000,
        MoveTimeTick = 0,
        MoveToAttackTick = 120,
        AttackToMoveTick = 80
    };
    HeroAttackGateResult catchUpEarly = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 1_879);
    Check(catchUpEarly.CatchUpThreshold == 1_880 && !catchUpEarly.IsCanAttack &&
        !catchUpEarly.CanBasicAttack,
        "post-run attack catch-up blocks one millisecond below the formula threshold");
    HeroAttackGateResult catchUpReady = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 1_880);
    Check(catchUpReady.IsCanAttack && catchUpReady.CanBasicAttack,
        "post-run attack catch-up uses >= at exact formula equality");

    hero.MoveTimeTick = uint.MaxValue - 999;
    HeroAttackGateResult wrapEarly = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 879);
    Check(wrapEarly.ElapsedSinceMoveTime == 1_879 && !wrapEarly.IsCanAttack,
        "post-run catch-up uses direct unsigned subtraction before wrap equality");
    HeroAttackGateResult wrapReady = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 880);
    Check(wrapReady.ElapsedSinceMoveTime == 1_880 && wrapReady.IsCanAttack,
        "post-run catch-up reaches equality across a wrap");

    HeroAttackTimingConfig shortAttack = attack with
    {
        WarriorAttackTime = 10,
        ServerSpeedReductionPerPoint = 0
    };
    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        LastAttackTick = 1_000,
        MoveTimeTick = 0,
        MoveToAttackTick = 500,
        AttackToMoveTick = 500
    };
    HeroAttackGateResult negativeThreshold = HeroAttackGatePolicy.Evaluate(
        hero, shortAttack, movement, 0);
    Check(negativeThreshold.CatchUpThreshold == -300 &&
        negativeThreshold.IsCanAttack && negativeThreshold.CanBasicAttack,
        "catch-up comparison widens mixed signed arithmetic so a negative threshold is satisfied");

    HeroAttackTimingConfig highAttack = attack with
    {
        WarriorAttackTime = 2_147_483_647,
        ServerSpeedReductionPerPoint = 0
    };
    HeroMovementConfig highMovement = new(int.MaxValue, 600, 600, 0);
    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        LastAttackTick = 1_000,
        MoveTimeTick = 1
    };
    HeroAttackGateResult highThreshold = HeroAttackGatePolicy.Evaluate(
        hero, highAttack, highMovement, 0);
    Check(highThreshold.CatchUpThreshold == 6_442_451_121L &&
        highThreshold.ElapsedSinceMoveTime == uint.MaxValue &&
        !highThreshold.IsCanAttack && !highThreshold.CanBasicAttack,
        "catch-up comparison widens elapsed to Int64 so a threshold above LongWord cannot wrap");

    HeroAttackTimingConfig doubledWrapAttack = attack with
    {
        WarriorAttackTime = 2_147_483_648,
        ServerSpeedReductionPerPoint = 0
    };
    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = 0,
        LastAttackTick = 1_000,
        MoveTimeTick = 0
    };
    HeroAttackGateResult doubledWrap = HeroAttackGatePolicy.Evaluate(
        hero, doubledWrapAttack, movement, 0);
    Check(doubledWrap.CatchUpThreshold == 680 && !doubledWrap.IsCanAttack,
        "interval * 2 wraps to LongWord before the catch-up sum widens to Int64");

    hero = new HeroActorState
    {
        Job = 0,
        HeroMoveTick = uint.MaxValue,
        LastAttackTick = 0,
        MoveTimeTick = 0
    };
    HeroAttackGateResult bypass = HeroAttackGatePolicy.Evaluate(
        hero, attack, movement, 1_000);
    Check(bypass.IsCanAttack && bypass.CanBasicAttack &&
        bypass.CatchUpThreshold == 0,
        "HeroMoveTick < LastAttackTick is a raw numeric comparison, not elapsed comparison");
});

Run("Target retention and range policies preserve 20/10-tile and map-identity boundaries", () =>
{
    object map = new();
    var hero = new HeroActorState
    {
        MapIdentity = map,
        Position = new HeroMapPoint(10, 10)
    };
    HeroTargetObservation baseline = new(
        false, false, 2, false, false, 0, map, 30, 30);
    Check(!HeroBehavior.ShouldDiscardLockedTarget(hero, baseline),
        "target at exactly 20 tiles per axis is retained");
    Check(HeroBehavior.ShouldDiscardLockedTarget(hero, baseline with { X = 31 }),
        "target beyond 20 tiles on X is discarded");
    Check(HeroBehavior.ShouldDiscardLockedTarget(hero, baseline with { MapIdentity = new object() }),
        "target on another map identity is discarded");
    Check(HeroBehavior.ShouldDiscardLockedTarget(hero, baseline with { Ghost = true }) &&
        HeroBehavior.ShouldDiscardLockedTarget(hero, baseline with { Dead = true }),
        "ghost/dead locked targets are discarded");
    Check(HeroBehavior.ShouldDiscardLockedTarget(
            hero, baseline with { RaceServer = 0, InSafeZone = true }) &&
        !HeroBehavior.ShouldDiscardLockedTarget(
            hero, baseline with { RaceServer = 2, InSafeZone = true }),
        "safe-zone invalidation applies to player/hero races only");
    Check(HeroBehavior.ShouldDiscardLockedTarget(
            hero,
            baseline with
            {
                RaceServer = 3,
                HasMaster = true,
                MasterRaceServer = 1,
                InSafeZone = true
            }),
        "safe-zone invalidation also checks a player/hero master");
    var wrappedHero = new HeroActorState
    {
        MapIdentity = map,
        Position = new HeroMapPoint(int.MinValue, 10)
    };
    Check(!HeroBehavior.ShouldDiscardLockedTarget(
            wrappedHero, baseline with { X = 0, Y = 30 }),
        "wrapped 32-bit abs of Int32.MinValue retains the exact Delphi comparison result");
});

Console.WriteLine();
if (failures.Count == 0)
{
    Console.WriteLine("Wave39/036 ObjHero parity checks passed.");
    return 0;
}

Console.WriteLine($"{failures.Count} check(s) failed:");
foreach (string failure in failures)
    Console.WriteLine("  " + failure);
return 1;

sealed class ConditionWorld : IHeroConditionWorld
{
    public int CountFriends(HeroTarget center, int range) => 0;
    public int CountEnemies(HeroVitals hero, HeroTarget center, int range) => 0;
}

sealed class FakeMap : IHeroMap
{
    private static readonly int[] Dx = { 0, 1, 1, 1, 0, -1, -1, -1 };
    private static readonly int[] Dy = { -1, -1, 0, 1, 1, 1, 0, -1 };

    public Func<int, int, bool, bool>? CanWalkOverride { get; set; }
    public Func<int, int, int, int, HeroMapPoint?>? NextOverride { get; set; }
    public List<(int X, int Y, bool IgnoreOccupants)> CanWalkCalls { get; } = new();

    public bool CanWalk(int x, int y, bool ignoreOccupants)
    {
        CanWalkCalls.Add((x, y, ignoreOccupants));
        return CanWalkOverride?.Invoke(x, y, ignoreOccupants) ?? true;
    }

    public bool TryGetNextPosition(
        int x,
        int y,
        int direction,
        int distance,
        out HeroMapPoint point)
    {
        if (NextOverride is not null)
        {
            HeroMapPoint? overridden = NextOverride(x, y, direction, distance);
            if (overridden is { } value)
            {
                point = value;
                return true;
            }

            point = default;
            return false;
        }

        int normalized = ((direction % 8) + 8) % 8;
        point = new HeroMapPoint(
            x + Dx[normalized] * distance,
            y + Dy[normalized] * distance);
        return true;
    }
}

sealed class FakeHost : IHeroLifecycleHost, IHeroMovementHost
{
    public FakeHost(IHeroMap? map = null)
    {
        Map = map ?? new FakeMap();
    }

    public IHeroMap Map { get; }
    public List<string> Events { get; } = new();
    public Func<int, bool>? Rule22 { get; set; }
    public Func<HeroGhostDrop, bool>? DropResult { get; set; }
    public Func<HeroOwnerState, HeroMapPoint>? BackPosition { get; set; }
    public bool RunResult { get; set; } = true;
    public bool WalkResult { get; set; } = true;
    public bool WalkToNextResult { get; set; } = true;
    public bool RunToNextResult { get; set; } = true;
    public bool FallbackResult { get; set; } = true;
    public bool GotoNextResult { get; set; } = true;

    public bool IsRule22Item(int itemIndex) =>
        Rule22?.Invoke(itemIndex) ?? false;

    public bool DropItem(HeroGhostDrop drop)
    {
        Events.Add($"drop:{drop.Container}:{drop.Slot}:{drop.ItemIndex}");
        return DropResult?.Invoke(drop) ?? true;
    }

    public void SendLoyaltyPoint(double loyalty) =>
        Events.Add("loyalty:" + loyalty.ToString("0.00", CultureInfo.InvariantCulture));

    public void SendLogoutHint() => Events.Add("logout-hint");
    public void SendHeroLogoutRef() => Events.Add("logout-ref");
    public void SendHeroLogoutOk() => Events.Add("logout-ok");
    public void SendDisappearMyHero() => Events.Add("disappear-my-hero");

    public void DeleteTarget(HeroActorState hero)
    {
        hero.TargetCreature = null;
        Events.Add("delete-target");
    }

    public void DeleteSlaveTarget(HeroSlaveState slave)
    {
        slave.TargetCreature = null;
        Events.Add("delete-slave-target");
    }

    public void SendRestMode(byte attackMode, HeroRestModeMessage message) =>
        Events.Add($"rest:{attackMode}:{message}");

    public void SendVitalHint(HeroVitalHintKind kind) =>
        Events.Add("vital:" + kind);

    public void ClearGhostTargets(HeroActorState hero) =>
        Events.Add("clear-ghost-targets");

    public void DisappearActor(HeroActorState hero) =>
        Events.Add("disappear-actor");

    public void OnHeroGhosted(HeroActorState hero) =>
        Events.Add("hero-ghosted");

    public void NotifyNpcHeroLogout(HeroOwnerState owner) =>
        Events.Add("notify-npc-logout");

    public HeroMapPoint GetMasterBackPosition(HeroOwnerState master)
    {
        Events.Add("get-back");
        return BackPosition?.Invoke(master) ?? master.Position;
    }

    public void SpaceMove(
        HeroActorState hero,
        HeroOwnerState master,
        HeroMapPoint destination,
        int range)
    {
        Events.Add($"space:{destination.X},{destination.Y}:{range}");
        hero.MapIdentity = master.MapIdentity;
        hero.Position = destination;
    }

    public void LoadHero(HeroOwnerState owner, string heroName, bool isDeputy) =>
        Events.Add($"load:{heroName}:{isDeputy}");

    public bool TryRun(HeroActorState hero, byte direction, bool flag)
    {
        Events.Add($"run:{direction}:{flag}");
        Advance(hero, direction);
        return RunResult;
    }

    public bool TryWalk(HeroActorState hero, byte direction, bool flag)
    {
        Events.Add($"walk:{direction}:{flag}");
        Advance(hero, direction);
        return WalkResult;
    }

    public void GoToTargetXY(HeroActorState hero) =>
        Events.Add("goto-target");

    public void RunToTargetXY(HeroActorState hero) =>
        Events.Add("run-target");

    public bool WalkToNext(HeroActorState hero, int x, int y)
    {
        Events.Add($"walk-next:{x},{y}");
        return WalkToNextResult;
    }

    public bool RunToNext(HeroActorState hero, int x, int y)
    {
        Events.Add($"run-next:{x},{y}");
        return RunToNextResult;
    }

    public bool TryFallbackGotoNextOne(HeroActorState hero, int x, int y, bool run)
    {
        Events.Add($"fallback-next:{x},{y}");
        return FallbackResult;
    }

    public bool GotoNext(HeroActorState hero)
    {
        Events.Add("goto-next");
        return GotoNextResult;
    }

    private void Advance(HeroActorState hero, byte direction)
    {
        if (Map.TryGetNextPosition(
                hero.Position.X,
                hero.Position.Y,
                direction,
                1,
                out HeroMapPoint next) &&
            Map.CanWalk(next.X, next.Y, true))
        {
            hero.Position = next;
        }
    }
}
