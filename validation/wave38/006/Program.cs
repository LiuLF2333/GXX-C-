using GameOfGeeM2.CSharp.M2Engine;

ValidateSourceAnchors();
ValidateConstants();
ValidateBaseAndAuxiliaryEvents();
ValidateCustomAndMagicEffects();
ValidateEventManager();
ValidateRecentParityFixes();
ValidateStrictParityFixes();

Console.WriteLine("Wave 38 / 006 GameEvent Release audit passed.");
Console.WriteLine("Signed threshold widening, Extended-compatible steal rounding, and overflow narrowing now match Delphi.");

static void ValidateSourceAnchors()
{
    string pascal = Read("GameEvent.pas");
    string csharp = Read("GameEvent.cs");
    string compilerFlags = Read("M2Server.cfg");
    string globals = Read("Grobal2.pas");

    Check(compilerFlags.Contains("-$B-", StringComparison.Ordinal) &&
          compilerFlags.Contains("-$Q-", StringComparison.Ordinal) &&
          compilerFlags.Contains("-$R-", StringComparison.Ordinal),
        "M2Server enables short-circuit boolean evaluation and disables overflow and range checking");
    Check(pascal.Contains("if MyGetTickCount - m_dwOpenStartTick > m_dwContinueTime then", StringComparison.Ordinal) &&
          pascal.Contains("if MyGetTickCount - FCreateTick >= FShowTime * 1000 then", StringComparison.Ordinal) &&
          pascal.Contains("if ((MyGetTickCount - m_dwRunTick) > 3000) then", StringComparison.Ordinal) &&
          pascal.Contains("if (m_Envir <> nil) and ((MyGetTickCount - m_dwRunTick) >= FAttackTime * 1000) then", StringComparison.Ordinal) &&
          pascal.Contains("if (MyGetTickCount - Event.m_dwCloseTick) > 5 * 60 * 1000 then", StringComparison.Ordinal),
        "Delphi event timers use direct DWORD subtraction");
    Check(CountOccurrences(pascal, "if ((MyGetTickCount - m_dwRunTick) > FAttackInterval * 1000) then") == 2,
        "both custom event timers use direct DWORD subtraction");
    Check(csharp.Contains("Elapsed(m_dwOpenStartTick, now) > m_dwContinueTime", StringComparison.Ordinal) &&
          csharp.Contains("ElapsedAtLeast(_createTick, GameEventRuntime.Current.TickCount, _showTime)", StringComparison.Ordinal) &&
          csharp.Contains("Elapsed(m_dwRunTick, runtime.TickCount) > 3000", StringComparison.Ordinal) &&
          CountOccurrences(csharp, "ElapsedGreater(m_dwRunTick, runtime.TickCount, _attackInterval)") == 2 &&
          csharp.Contains("m_Envir is not null && ElapsedAtLeast(m_dwRunTick, runtime.TickCount, _attackTime)", StringComparison.Ordinal) &&
          csharp.Contains("TGameEvent.Elapsed(gameEvent.m_dwCloseTick, runtime.TickCount) > 5u * 60u * 1000u", StringComparison.Ordinal),
        "C# direct event timers use raw DWORD subtraction via Elapsed");
    Check(csharp.Contains("internal static uint Elapsed(uint start, uint end) => unchecked(end - start);", StringComparison.Ordinal),
        "C# Elapsed reproduces Delphi's raw DWORD subtraction");
    Check(csharp.Contains("unchecked((long)Elapsed(start, end)) >= unchecked(seconds * 1000)", StringComparison.Ordinal) &&
          csharp.Contains("unchecked((long)Elapsed(start, end)) > unchecked(seconds * 1000)", StringComparison.Ordinal),
        "C# widens wrapped signed thresholds to Int64 like the Delphi compiler");
    Check(csharp.Contains("end >= start ? end - start : unchecked(uint.MaxValue - start + end)", StringComparison.Ordinal),
        "C# TickDiff retains M2Share.tick_diff's one-less rollover formula");
    Check(csharp.Contains("TGameEvent.TickDiff(gameEvent.m_dwRunStart, runtime.TickCount) > 250", StringComparison.Ordinal) &&
          csharp.Contains("TGameEvent.TickDiff(gameEvent.m_dwAddTime, runtime.TickCount) >= 60u * 1000u * 60u", StringComparison.Ordinal) &&
          CountOccurrences(csharp, "TGameEvent.TickDiff(checkTime, runtime.TickCount) > 10") == 3,
        "C# retains tick_diff semantics for manager cadence and stone-mine age checks");

    string pascalFire = Slice(pascal, "TFireBurnEvent = class(TGameEvent)", "TSafeEvent = class(TGameEvent)");
    string csharpFire = Slice(csharp, "public sealed class TFireBurnEvent", "public sealed class TFlowerEvent");
    Check(pascalFire.Contains("m_dwRunTick: LongWord;", StringComparison.Ordinal),
        "Delphi TFireBurnEvent declares a derived run tick that shadows the base field");
    Check(csharpFire.Contains("private new uint m_dwRunTick;", StringComparison.Ordinal),
        "C# TFireBurnEvent shadows the base run tick like Delphi");

    Check(pascal.Contains("btGetBackHP, btGetBackMP: Integer;", StringComparison.Ordinal),
        "Delphi narrows rounded HP and MP steals to Integer locals");
    Check(pascal.Contains("Round(nDamage / 100 * FAdditionalDamages[5].Time)", StringComparison.Ordinal) &&
          pascal.Contains("Round(nDamage / 100 * FAdditionalDamages[6].Time)", StringComparison.Ordinal),
        "Delphi computes HP and MP steals through Win32 Extended division and multiplication");
    Check(csharp.Contains("internal static int RoundExtendedSteal(int damage, ushort time)", StringComparison.Ordinal) &&
          csharp.Contains("Binary80Value divided = Binary80Value.FromRational(damage, 100);", StringComparison.Ordinal) &&
          csharp.Contains("Binary80Value scaled = divided.Multiply(time);", StringComparison.Ordinal) &&
          csharp.Contains("return unchecked((int)scaled.RoundToInt64());", StringComparison.Ordinal),
        "C# models separate Win32 Extended division/multiplication steps and narrows the result to Integer without saturation");
    Check(csharp.Contains("int heal = RoundExtendedSteal(damage, _additionalDamages[5].Time);", StringComparison.Ordinal) &&
          csharp.Contains("int mana = RoundExtendedSteal(damage, _additionalDamages[6].Time);", StringComparison.Ordinal),
        "HP and MP steals both use the Win32 Extended-compatible rounding helper");
    Check(globals.Contains("MP: LongWord;", StringComparison.Ordinal) &&
          csharp.Contains("if (target.Abilities.MP < mana)", StringComparison.Ordinal) &&
          csharp.Contains("mana = (int)target.Abilities.MP;", StringComparison.Ordinal),
        "C# compares the positive Integer steal against LongWord-backed target MP");
    Check(csharp.Contains("uint UnForeverFrozenRate { get; }", StringComparison.Ordinal) &&
          csharp.Contains("runtime.Random(100) >= target.UnForeverFrozenRate", StringComparison.Ordinal),
        "C# stores the forever-frozen resistance rate as uint for Delphi-compatible widening");
    Check(csharp.Contains("(m_OwnBaseObject is { IsDead: true }) || (m_OwnBaseObject is { IsGhost: true })", StringComparison.Ordinal),
        "C# keeps its null-safe dead/ghost owner guard");
}

static void ValidateConstants()
{
    Check(GameEventConstants.RC_PLAYOBJECT == 0 &&
          GameEventConstants.RC_HEROOBJECT == 1 &&
          GameEventConstants.RC_PLAYMOSTER == 150 &&
          GameEventConstants.OBJ_EVENT == 3 &&
          GameEventConstants.OBJ_MAP_EFFECT == 9,
        "race and object constants match Delphi declarations");
    Check(GameEventConstants.RM_MAGSTRUCK_MINE == 30001 &&
          GameEventConstants.RM_STRUCK == 20048 &&
          GameEventConstants.RM_SHOWEVENT == 20108,
        "message constants match Grobal2.pas");
    Check(GameEventConstants.ET_ICEPEAK == 10 &&
          GameEventConstants.ET_MAPEFFECT == 100 &&
          GameEventConstants.ET_SPRINGS1 == 122 &&
          GameEventConstants.ET_SPRINGS2 == 123 &&
          GameEventConstants.ET_SPRINGS3 == 124 &&
          GameEventConstants.ET_SPRINGS_LIGHT == 125,
        "event-type constants match Grobal2.pas");
    Check(GameEventConstants.POISON_DECHEALTH == 0 &&
          GameEventConstants.POISON_DAMAGEARMOR == 1 &&
          GameEventConstants.POISON_STONE == 5 &&
          GameEventConstants.STATE_FROZEN == 12,
        "poison and status constants match M2Definition.pas");
    Check((int)TAdditionalFeatures.afNone == 0 &&
          (int)TAdditionalFeatures.afPalsy == 1 &&
          (int)TAdditionalFeatures.afGreenPoison == 2 &&
          (int)TAdditionalFeatures.afRedPoison == 3 &&
          (int)TAdditionalFeatures.afFreeze == 4 &&
          (int)TAdditionalFeatures.afCobweb == 5,
        "TAdditionalFeatures ordinals match Delphi");
}

static void ValidateBaseAndAuxiliaryEvents()
{
    var runtime = new ScriptedRuntime { TickCount = 1000, DisableChangeMapFireCross = false };
    WithRuntime(runtime, () =>
    {
        var environment = new FakeEnvironment();
        var gameEvent = new TGameEvent(environment, 2, 3, 4, 100, true);
        Check(gameEvent.ObjectGameType == GameEventConstants.OBJ_EVENT &&
              gameEvent.m_Envir is not null &&
              gameEvent.m_dwAddTime == 1000 &&
              gameEvent.m_dwOpenStartTick == 1000 &&
              gameEvent.m_dwRunStart == 1000 &&
              gameEvent.m_dwRunTick == 500 &&
              gameEvent.m_dwContinueTime == 100 &&
              gameEvent.m_boVisible &&
              gameEvent.m_boActive &&
              gameEvent.m_boAllowClose,
            "base event construction matches Delphi defaults");
        Check(environment.Added.SequenceEqual([(2, 3, gameEvent)]),
            "visible event registers with the map during construction");

        runtime.TickCount = 1100;
        gameEvent.Run();
        Check(!gameEvent.m_boClosed, "base event uses a strict > duration boundary");
        runtime.TickCount = 1101;
        gameEvent.Run();
        Check(gameEvent.m_boClosed &&
              !gameEvent.m_boVisible &&
              gameEvent.m_Envir is null &&
              gameEvent.m_dwCloseTick == 1101 &&
              environment.Deleted.SequenceEqual([(2, 3, gameEvent)]),
            "base event closes and removes itself from the map after expiry");
        gameEvent.Dispose();

        var invisible = new TGameEvent(environment, 5, 6, 7, 10, false);
        Check(!invisible.m_boVisible && invisible.m_Envir == environment,
            "invisible event is not added but retains its environment like Delphi");
        invisible.Dispose();
        Check(environment.Deleted[^1] == (5, 6, invisible),
            "destructor path removes even an invisible event when it retains an environment");

        var ghostOwner = new FakeActor { IsGhost = true };
        var ownedBase = new TGameEvent(null, 0, 0, 1, 0, false) { m_OwnBaseObject = ghostOwner };
        ownedBase.Run();
        Check(ownedBase.m_OwnBaseObject is null, "base Run clears a ghost owner");
        ownedBase.Dispose();

        runtime.TickCount = 2000;
        runtime.RandomResults.Enqueue(17);
        runtime.RandomResults.Enqueue(29);
        runtime.RandomBounds.Clear();
        int addedBeforeMine = environment.Added.Count;
        var mine = new TStoneMineEvent(environment, 1, 2, 5);
        Check(mine.m_nMineCount == 17 &&
              mine.m_nAddStoneCount == 29 &&
              mine.m_dwAddStoneMineTick == 2000 &&
              !mine.m_boVisible &&
              !mine.m_boActive &&
              !mine.m_boAllowClose &&
              environment.Added.Count == addedBeforeMine &&
              runtime.RandomBounds.SequenceEqual([200, 80]),
            "stone-mine construction preserves random order, flags, and tick");
        runtime.TickCount = 2500;
        mine.AddStoneMine();
        Check(mine.m_nMineCount == 29 && mine.m_dwAddStoneMineTick == 2500,
            "AddStoneMine copies the add count and refreshes its tick");
        mine.Dispose();

        runtime.TickCount = 3000;
        var pile = new TPileStones(environment, 3, 4, 6, 100);
        Check(pile.m_nEventParam == 1, "pile event starts with event parameter one");
        for (int i = 0; i < 8; i++) pile.AddEventParam();
        Check(pile.m_nEventParam == 5, "pile event increments its parameter only below five");
        pile.Dispose();

        runtime.TickCount = 4000;
        var mapEffectEx = new TMapEffectExEvent(null, 0, 0, 1);
        Check(mapEffectEx.m_dwContinueTime == 10_000, "map-effect-ex duration is ten seconds");
        mapEffectEx.Dispose();

        runtime.TickCount = 5000;
        var mapEffect = new TMapEffectEvent(
            null, null, 8, 9, fileIndex: 1, imageIndex: 2, imageCount: 3, loopCount: 4,
            speedTime: 10, blend: true, light: 7, id: 12);
        Check(mapEffect.ObjectGameType == GameEventConstants.OBJ_MAP_EFFECT &&
              mapEffect.m_nID == 12 &&
              mapEffect.m_nFileIndex == 1 &&
              mapEffect.m_nImageIndex == 2 &&
              mapEffect.m_nImageCount == 3 &&
              mapEffect.m_nLoopCount == 4 &&
              mapEffect.m_dwSpeedTime == 10 &&
              mapEffect.m_dwSpeedTick == 5120 &&
              mapEffect.m_btBlend == 1 &&
              mapEffect.m_btLight == 7 &&
              mapEffect.m_nEventParam == 1 &&
              mapEffect.m_boAllowClose,
            "map effect copies fields and computes speed tick");
        runtime.TickCount = 5120;
        mapEffect.Run();
        Check(!mapEffect.m_boClosed, "map effect uses a strict > end-tick boundary");
        runtime.TickCount = 5121;
        mapEffect.Run();
        Check(mapEffect.m_boClosed, "map effect closes one tick after its end tick");
        mapEffect.Dispose();

        var loopingEffect = new TMapEffectEvent(
            null, null, 0, 0, 0, 0, 1, -1, 10, false, 0, 0);
        runtime.TickCount = uint.MaxValue;
        loopingEffect.Run();
        Check(!loopingEffect.m_boAllowClose && !loopingEffect.m_boClosed,
            "negative map-effect loop count disables timed close");
        loopingEffect.Dispose();
    });
}

static void ValidateCustomAndMagicEffects()
{
    var runtime = new ScriptedRuntime { TickCount = 0, DisableChangeMapFireCross = false };
    WithRuntime(runtime, () =>
    {
        var environment = new FakeEnvironment();
        var owner = new FakeActor { Environment = environment };
        var target = new FakeActor { Environment = environment };
        environment.MovingObject = target;
        int struckCalls = 0;
        int powerCalls = 0;
        target.GetMagStruckDamageHandler = (attacker, damage) =>
        {
            struckCalls++;
            Check(ReferenceEquals(attacker, owner), "GetMagStruckDamage receives the event owner");
            return damage - 20;
        };
        target.NewAbilPowerHandler = (abilityIndex, damage) =>
        {
            powerCalls++;
            Check(abilityIndex == 3, "custom effect applies magic defense through NewAbilPower(3)");
            return damage + 7;
        };

        var damages = EmptyAdditionalDamages();
        damages[0] = new AdditionalDamage(true, 1, 5);
        damages[10] = new AdditionalDamage(true, 1, 10);
        target.UnForeverFrozen = true;
        target.UnForeverFrozenRate = 3_000_000_000;
        var effect = new TCustomEffectEvent(
            owner, 10, 11, 22, time: 100_000, damage: 100, attackIgnoreDefence: true,
            additionalHP0: 9, ownerAppr: 1, attackIndex: 2, attackRange: 0,
            attackInterval: 1, additionalDamages: damages);

        runtime.TickCount = 1500;
        effect.Run();
        Check(target.Messages.Count == 0 && struckCalls == 0 && powerCalls == 0,
            "custom effect remains idle at an interval equal to its configured delay");
        runtime.TickCount = 1501;
        runtime.RandomBounds.Clear();
        effect.Run();
        Check(struckCalls == 1 && powerCalls == 1 &&
              target.Messages.Count == 1 &&
              target.Messages[0].MessageId == GameEventConstants.RM_MAGSTRUCK_MINE &&
              target.Messages[0].Source == owner &&
              target.Messages[0].P1 == 0 &&
              target.Messages[0].P2 == 87 &&
              target.Messages[0].P3 == 0 &&
              target.Messages[0].P4 == 22,
            $"custom effect applies defence, NewAbilPower, then sends adjusted damage (struck={struckCalls}, power={powerCalls}, messages={target.Messages.Count})");
        Check(target.Poisons.SequenceEqual([new PoisonCall(GameEventConstants.POISON_DECHEALTH, 5, 9)]) &&
              target.ForeverFrozenCalls.Count == 0 &&
              runtime.RandomBounds.SequenceEqual([1, 100]),
            "custom effect rolls enabled effects and widens the unsigned forever-frozen rate like Delphi");

        owner.IsDead = true;
        runtime.TickCount = 2502;
        effect.Run();
        Check(effect.m_OwnBaseObject is null && target.Messages.Count == 1,
            "custom effect clears a dead owner and skips later targets");
        effect.Dispose();

        var safetyEnvironment = new FakeEnvironment();
        var safetyOwner = new FakeActor { Environment = safetyEnvironment, IsDead = true };
        var safetyTarget = new FakeActor { Environment = safetyEnvironment };
        safetyEnvironment.MovingObject = safetyTarget;
        runtime.TickCount = 0;
        var safetyEffect = new TCustomEffectEvent(
            safetyOwner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
            additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
            attackInterval: 1, additionalDamages: EmptyAdditionalDamages());
        runtime.TickCount = 1501;
        safetyEffect.Run();
        runtime.TickCount = 2502;
        safetyEffect.Run();
        Check(safetyEffect.m_OwnBaseObject is null &&
              safetyTarget.Messages.Count == 0 &&
              !safetyEffect.m_boClosed,
            "custom effect keeps a null-safe owner guard across a second due tick where Delphi would dereference nil");
        safetyEffect.Dispose();

        var magicEnvironment = new FakeEnvironment();
        var magicOwner = new FakeActor { Environment = magicEnvironment };
        var magicTarget = new FakeActor { Environment = magicEnvironment };
        magicEnvironment.MovingObject = magicTarget;
        magicTarget.GetMagStruckDamageHandler = (_, _) => throw new InvalidOperationException("magic path must not reduce damage");
        magicTarget.NewAbilPowerHandler = (_, _) => throw new InvalidOperationException("magic path must not call NewAbilPower");
        var magicDamages = EmptyAdditionalDamages();
        magicDamages[2] = new AdditionalDamage(true, 50, 7);
        runtime.TickCount = 0;
        var magic = new TCustomMagicEffectEvent(
            magicOwner, 5, 6, 23, time: 5000, damage: 100, attackIgnoreDefence: true,
            additionalHP0: 3, magicId: 42, newLevel: 9, attackRange: 0,
            attackInterval: 1, additionalDamages: magicDamages);

        runtime.TickCount = 1000;
        magic.Run();
        Check(magicTarget.Messages.Count == 0, "custom magic effect uses a strict > interval boundary");
        runtime.TickCount = 1001;
        runtime.RandomBounds.Clear();
        magic.Run();
        Check(magicTarget.Messages.Count == 1 &&
              magicTarget.Messages[0].MessageId == GameEventConstants.RM_MAGSTRUCK_MINE &&
              magicTarget.Messages[0].P2 == 100 &&
              magicTarget.Messages[0].P4 == 42,
            "custom magic effect sends unmodified damage and its magic id");
        Check(magicTarget.Poisons.SequenceEqual([new PoisonCall(GameEventConstants.POISON_STONE, 7, 0)]) &&
              runtime.RandomBounds.SequenceEqual([100]),
            "custom magic effect uses Random(100) < Rate for additional effects");
        magic.Dispose();

        var mapEnvironment = new FakeEnvironment();
        var player = new FakeActor
        {
            Environment = mapEnvironment,
            RaceServer = GameEventConstants.RC_PLAYOBJECT
        };
        player.Abilities.HP = 50;
        player.Abilities.MaxHP = 100;
        var monster = new FakeActor
        {
            Environment = mapEnvironment,
            RaceServer = 2
        };
        mapEnvironment.BaseObjects.Add(player);
        mapEnvironment.BaseObjects.Add(null!);
        mapEnvironment.BaseObjects.Add(monster);
        runtime.TickCount = 1000;
        var mapMagic = new TMapMagicGameEvent(mapEnvironment, 8, 9, GameEventConstants.ET_SPRINGS1)
        {
            AttackTime = 2,
            FAdditional = TAdditionalFeatures.afGreenPoison,
            m_nDamage = 25,
            m_nEventParam = 3
        };

        runtime.TickCount = 2499;
        mapMagic.Run();
        Check(player.DamageCalls.Count == 0, "map magic waits for its inclusive attack interval");
        runtime.TickCount = 2500;
        mapMagic.Run();
        Check(player.DamageCalls.SequenceEqual([25]) && monster.DamageCalls.Count == 0,
            "map magic damages only players at the inclusive boundary");
        ushort showWord = (ushort)((GameEventConstants.ET_SPRINGS1 & 0xff) | ((3 & 0xff) << 8));
        Check(player.RefMessages.Count == 3 &&
              player.RefMessages[0].MessageId == GameEventConstants.RM_SHOWEVENT &&
              player.RefMessages[0].P1 == showWord &&
              ReferenceEquals(player.RefMessages[0].P2, mapMagic) &&
              player.RefMessages[0].P3 == 8 &&
              player.RefMessages[0].P4 == 9 &&
              player.RefMessages[1].MessageId == GameEventConstants.RM_STRUCK &&
              player.RefMessages[1].P1 == 25 &&
              Equals(player.RefMessages[1].P2, 50L) &&
              Equals(player.RefMessages[1].P3, 100L) &&
              player.RefMessages[1].Delay == 200 &&
              player.RefMessages[2].MessageId == GameEventConstants.RM_SHOWEVENT &&
              player.RefMessages[2].P1 == GameEventConstants.ET_SPRINGS_LIGHT,
            "map magic sends show, struck, and spring-light reference messages in order");
        Check(player.Poisons.SequenceEqual([new PoisonCall(GameEventConstants.POISON_DECHEALTH, 25, 0)]),
            "map magic applies green poison using damage as the duration");
        mapMagic.Dispose();
    });
}

static void ValidateEventManager()
{
    var runtime = new ScriptedRuntime { TickCount = 0, DisableChangeMapFireCross = false };
    WithRuntime(runtime, () =>
    {
        var environment = new FakeEnvironment();
        var manager = new TEventManager();
        var gameEvent = new RecordingEvent(environment, 7, 8, 9, 1000);
        manager.AddEvent(gameEvent);
        Check(ReferenceEquals(manager.GetGameEvent(environment, 7, 8, 9), gameEvent) &&
              manager.GetGameEvent(environment, 7, 8, 10) is null,
            "manager lookup matches environment, coordinates, and type");

        runtime.TickCount = 250;
        manager.Run();
        Check(gameEvent.RunCount == 0 && manager.m_EventList.Count == 1,
            "manager cadence uses a strict > 250 tick gate");
        runtime.TickCount = 251;
        manager.Run();
        Check(gameEvent.RunCount == 1 &&
              manager.m_EventList.Count == 0 &&
              manager.m_ClosedEventList.Count == 1,
            "manager moves a closed event to the closed list");
        manager.Dispose();

        runtime.TickCount = 0;
        var mineEnvironment = new FakeEnvironment();
        var mine = new TStoneMineEvent(mineEnvironment, 1, 2, 5);
        var mineManager = new TEventManager();
        mineManager.AddEvent(mine, notMine: false);
        runtime.TickCount = 3_600_000;
        mineManager.Run();
        Check(mineManager.m_StoneMineEventList.Count == 0 &&
              mineManager.m_ClosedEventList.SequenceEqual([mine]) &&
              mine.m_dwCloseTick == 3_600_000 &&
              mineEnvironment.Deleted.Count(item => ReferenceEquals(item.Event, mine)) == 1,
            "manager expires an hour-old stone-mine event with the source's inclusive boundary");

        runtime.TickCount = 3_900_000;
        mineManager.Run();
        Check(mineManager.m_ClosedEventList.Count == 1,
            "closed-event retention uses a strict > five-minute boundary");
        runtime.TickCount = 3_900_001;
        mineManager.Run();
        Check(mineManager.m_ClosedEventList.Count == 0 &&
              mineEnvironment.Deleted.Count(item => ReferenceEquals(item.Event, mine)) == 2,
            "closed events are disposed after five minutes and retain destructor map removal");
    });
}

static void ValidateRecentParityFixes()
{
    var runtime = new ScriptedRuntime { TickCount = 0, DisableChangeMapFireCross = false };
    WithRuntime(runtime, () =>
    {
        ValidateFireBurnShadowedRunTick(runtime);
        ValidateRawTickRolloverParity(runtime);
        ValidateLargeTargetManaCapParity(runtime);
        ValidateNonPositiveAttackIntervalFloor(runtime);
    });
}

static void ValidateStrictParityFixes()
{
    var runtime = new ScriptedRuntime { TickCount = 0, DisableChangeMapFireCross = false };
    WithRuntime(runtime, () =>
    {
        ValidateSignedThresholdWideningParity(runtime);
        ValidateExtendedRoundingParity(runtime);
        ValidateIntegerStealNarrowingParity(runtime);
    });
}

static void ValidateFireBurnShadowedRunTick(ScriptedRuntime runtime)
{
    runtime.TickCount = 0;
    var environment = new FakeEnvironment();
    var owner = new FakeActor { Environment = environment, RaceServer = 99 };
    var target = new FakeActor { Environment = environment };
    environment.BaseObjects.Add(target);
    environment.BaseObjects.Add(null!);
    var fire = new TFireBurnEvent(owner, 1, 1, 123, time: 100_000, damage: 40);

    Check(DelphiRawDelta(0, 3000) == 3000u &&
          DelphiRawDelta(0, 3001) == 3001u &&
          DelphiRawDelta(500, 3001) == 2501u,
        "Delphi's shadowed fire run tick starts at zero instead of the base field's 500");
    runtime.TickCount = 3000;
    fire.Run();
    Check(target.Messages.Count == 0, "fire uses a strict > 3000 tick gate");
    runtime.TickCount = 3001;
    fire.Run();
    Check(target.Messages.Count == 1 && target.Messages[0].P2 == 40,
        "fire first fires at tick 3001 from its shadowed zero initial run tick");
    runtime.TickCount = 6001;
    fire.Run();
    Check(target.Messages.Count == 1, "fire preserves the strict 3000-tick boundary after firing");
    runtime.TickCount = 6002;
    fire.Run();
    Check(target.Messages.Count == 2, "fire refreshes the shadowed run tick to the firing tick");
    fire.Dispose();
}

static void ValidateRawTickRolloverParity(ScriptedRuntime runtime)
{
    const uint start = 0xFFFFFFF0u;
    const uint rollover = unchecked(start + 101u);
    Check(DelphiRawDelta(start, rollover) == 101u &&
          TGameEvent.Elapsed(start, rollover) == 101u &&
          TGameEvent.TickDiff(start, rollover) == 100u,
        "raw DWORD Elapsed subtraction matches Delphi across rollover and remains distinct from tick_diff");

    runtime.TickCount = start;
    var gameEvent = new TGameEvent(null, 0, 0, 1, 100, false);
    runtime.TickCount = unchecked(start + 100u);
    gameEvent.Run();
    Check(!gameEvent.m_boClosed, "base event keeps its strict duration boundary at raw delta 100");
    runtime.TickCount = rollover;
    gameEvent.Run();
    Check(gameEvent.m_boClosed, "base event expires at raw rollover delta 101");
    gameEvent.Dispose();

    runtime.TickCount = start;
    var safeEvent = new TSafeEventEx(null, 0, 0, 1, 0, showTime: 1);
    runtime.TickCount = unchecked(start + 999u);
    safeEvent.Run();
    Check(!safeEvent.m_boClosed, "safe event stays open below raw rollover delta 1000");
    runtime.TickCount = unchecked(start + 1000u);
    safeEvent.Run();
    Check(safeEvent.m_boClosed, "safe event closes at inclusive raw rollover delta 1000");
    safeEvent.Dispose();

    runtime.TickCount = start;
    var fireEnvironment = new FakeEnvironment();
    var fireOwner = new FakeActor { Environment = fireEnvironment, RaceServer = 99 };
    var fireTarget = new FakeActor { Environment = fireEnvironment };
    fireEnvironment.BaseObjects.Add(fireTarget);
    var fire = new TFireBurnEvent(fireOwner, 0, 0, 1, time: 100_000, damage: 10);
    fire.Run();
    Check(fireTarget.Messages.Count == 1,
        "fire's first run seeds its shadowed run tick to the pre-rollover clock");
    fireTarget.Messages.Clear();
    runtime.TickCount = unchecked(start + 3000u);
    fire.Run();
    Check(fireTarget.Messages.Count == 0, "fire stays idle at raw rollover delta 3000");
    runtime.TickCount = unchecked(start + 3001u);
    fire.Run();
    Check(fireTarget.Messages.Count == 1, "fire triggers at raw rollover delta 3001");
    fire.Dispose();

    runtime.TickCount = start;
    var customEnvironment = new FakeEnvironment();
    var customOwner = new FakeActor { Environment = customEnvironment };
    var customTarget = new FakeActor { Environment = customEnvironment };
    customEnvironment.MovingObject = customTarget;
    var custom = new TCustomEffectEvent(
        customOwner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
        additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
        attackInterval: 1, additionalDamages: EmptyAdditionalDamages()) { m_dwRunTick = start };
    runtime.TickCount = unchecked(start + 1000u);
    custom.Run();
    Check(customTarget.Messages.Count == 0, "custom effect stays idle at raw rollover delta 1000");
    runtime.TickCount = unchecked(start + 1001u);
    custom.Run();
    Check(customTarget.Messages.Count == 1, "custom effect triggers at raw rollover delta 1001");
    custom.Dispose();

    runtime.TickCount = start;
    var magicEnvironment = new FakeEnvironment();
    var magicOwner = new FakeActor { Environment = magicEnvironment };
    var magicTarget = new FakeActor { Environment = magicEnvironment };
    magicEnvironment.MovingObject = magicTarget;
    var magic = new TCustomMagicEffectEvent(
        magicOwner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
        additionalHP0: 0, magicId: 1, newLevel: 0, attackRange: 0,
        attackInterval: 1, additionalDamages: EmptyAdditionalDamages());
    runtime.TickCount = unchecked(start + 1000u);
    magic.Run();
    Check(magicTarget.Messages.Count == 0, "custom magic stays idle at raw rollover delta 1000");
    runtime.TickCount = unchecked(start + 1001u);
    magic.Run();
    Check(magicTarget.Messages.Count == 1, "custom magic triggers at raw rollover delta 1001");
    magic.Dispose();

    runtime.TickCount = start;
    var mapEnvironment = new FakeEnvironment();
    var player = new FakeActor
    {
        Environment = mapEnvironment,
        RaceServer = GameEventConstants.RC_PLAYOBJECT
    };
    mapEnvironment.BaseObjects.Add(player);
    var mapMagic = new TMapMagicGameEvent(mapEnvironment, 0, 0, GameEventConstants.ET_SPRINGS1)
    {
        AttackTime = 1,
        m_nDamage = 1,
        m_dwRunTick = start
    };
    runtime.TickCount = unchecked(start + 999u);
    mapMagic.Run();
    Check(player.DamageCalls.Count == 0, "map magic stays idle below raw rollover delta 1000");
    runtime.TickCount = unchecked(start + 1000u);
    mapMagic.Run();
    Check(player.DamageCalls.Count == 1, "map magic triggers at inclusive raw rollover delta 1000");
    mapMagic.Dispose();

    runtime.TickCount = start;
    var cadenceManager = new TEventManager();
    var cadenceEvent = new RecordingEvent(null, 0, 0, 1, 1000);
    cadenceManager.AddEvent(cadenceEvent);
    runtime.TickCount = unchecked(start + 251u);
    cadenceManager.Run();
    Check(cadenceEvent.RunCount == 0,
        "manager cadence retains tick_diff's one-less rollover delta (raw 251 -> tick_diff 250)");
    runtime.TickCount = unchecked(start + 252u);
    cadenceManager.Run();
    Check(cadenceEvent.RunCount == 1, "manager runs an event once tick_diff exceeds 250");
    cadenceManager.Dispose();

    runtime.TickCount = start;
    var mineEnvironment = new FakeEnvironment();
    var mine = new TStoneMineEvent(mineEnvironment, 1, 2, 5);
    var mineManager = new TEventManager();
    mineManager.AddEvent(mine, notMine: false);
    runtime.TickCount = unchecked(start + 3_600_000u);
    mineManager.Run();
    Check(mineManager.m_StoneMineEventList.Count == 1,
        "stone-mine age retains tick_diff's one-less rollover delta");
    runtime.TickCount = unchecked(start + 3_600_001u);
    mineManager.Run();
    Check(mineManager.m_StoneMineEventList.Count == 0,
        "stone mine expires when tick_diff reaches one hour across rollover");
    mineManager.Dispose();

    runtime.TickCount = start;
    var closedManager = new TEventManager();
    var closed = new TGameEvent(null, 0, 0, 1, 0, false) { m_dwCloseTick = start };
    closedManager.m_ClosedEventList.Add(closed);
    runtime.TickCount = unchecked(start + 300_000u);
    closedManager.Run();
    Check(closedManager.m_ClosedEventList.Count == 1,
        "closed-event cleanup keeps its strict > five-minute boundary at raw rollover delta 300000");
    runtime.TickCount = unchecked(start + 300_001u);
    closedManager.Run();
    Check(closedManager.m_ClosedEventList.Count == 0,
        "closed-event cleanup uses direct raw DWORD subtraction at rollover delta 300001");
    closedManager.Dispose();
}

static void ValidateLargeTargetManaCapParity(ScriptedRuntime runtime)
{
    runtime.TickCount = 0;
    var manaEnvironment = new FakeEnvironment();
    var manaOwner = new FakeActor { Environment = manaEnvironment };
    manaOwner.Abilities.MaxMP = 4_000_000_000;
    var manaTarget = new FakeActor { Environment = manaEnvironment };
    manaTarget.Abilities.MP = 3_000_000_000;
    manaEnvironment.MovingObject = manaTarget;
    var manaDamages = EmptyAdditionalDamages();
    manaDamages[6] = new AdditionalDamage(true, 1, 10);
    var manaEffect = new TCustomEffectEvent(
        manaOwner, 0, 0, 1, time: 100_000, damage: 10_000, attackIgnoreDefence: false,
        additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
        attackInterval: 1, additionalDamages: manaDamages);
    runtime.TickCount = 1501;
    manaEffect.Run();
    Check(unchecked((int)3_000_000_000L) < 0 &&
          manaOwner.Abilities.MP == 1_000 &&
          manaTarget.Abilities.MP == 2_999_999_000 &&
          manaTarget.HealthSpellCalls.SequenceEqual([50]) &&
          manaTarget.Messages.Count == 1,
        "target MP above Int32.MaxValue participates in unsigned comparison and subtracts the positive steal");
    manaEffect.Dispose();

    var capEnvironment = new FakeEnvironment();
    var capOwner = new FakeActor { Environment = capEnvironment };
    capOwner.Abilities.MaxMP = 4_000_000;
    var capTarget = new FakeActor { Environment = capEnvironment };
    capTarget.Abilities.MP = 500;
    capEnvironment.MovingObject = capTarget;
    var capDamages = EmptyAdditionalDamages();
    capDamages[6] = new AdditionalDamage(true, 1, 1_000);
    var capEffect = new TCustomEffectEvent(
        capOwner, 0, 0, 1, time: 100_000, damage: 10_000, attackIgnoreDefence: false,
        additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
        attackInterval: 1, additionalDamages: capDamages);
    runtime.TickCount = 1501;
    capEffect.Run();
    Check(capOwner.Abilities.MP == 500 &&
          capTarget.Abilities.MP == 0 &&
          capTarget.HealthSpellCalls.SequenceEqual([50]),
        "a steal larger than target MP is capped to the target's remaining MP");
    capEffect.Dispose();
}

static void ValidateNonPositiveAttackIntervalFloor(ScriptedRuntime runtime)
{
    foreach (int configuredInterval in new[] { 0, -7 })
    {
        foreach (bool magic in new[] { false, true })
        {
            runtime.TickCount = 0;
            var environment = new FakeEnvironment();
            var owner = new FakeActor { Environment = environment };
            var target = new FakeActor { Environment = environment };
            environment.MovingObject = target;
            TGameEvent effect = magic
                ? new TCustomMagicEffectEvent(
                    owner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
                    additionalHP0: 0, magicId: 1, newLevel: 0, attackRange: 0,
                    attackInterval: configuredInterval, additionalDamages: EmptyAdditionalDamages())
                : new TCustomEffectEvent(
                    owner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
                    additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
                    attackInterval: configuredInterval, additionalDamages: EmptyAdditionalDamages())
                {
                    m_dwRunTick = 0
                };
            effect.m_dwRunTick = 0;
            runtime.TickCount = 1000;
            effect.Run();
            Check(target.Messages.Count == 0,
                $"{effect.GetType().Name} interval {configuredInterval} floors to one second and is not due at tick 1000");
            runtime.TickCount = 1001;
            effect.Run();
            Check(target.Messages.Count == 1,
                $"{effect.GetType().Name} interval {configuredInterval} floors to one second and is due at tick 1001");
            effect.Dispose();
        }
    }
}

static void ValidateSignedThresholdWideningParity(ScriptedRuntime runtime)
{
    runtime.TickCount = 0;
    var negativeSafe = new TSafeEventEx(null, 0, 0, 1, 0, showTime: -1);
    negativeSafe.Run();
    int negativeThreshold = unchecked(-1 * 1000);
    Check(negativeThreshold == -1000 && 0L >= (long)negativeThreshold && negativeSafe.m_boClosed,
        "a negative safe-event threshold widens to Int64 and closes immediately");
    negativeSafe.Dispose();

    runtime.TickCount = 0;
    const int overflowSeconds = 2_147_484;
    int overflowThreshold = unchecked(overflowSeconds * 1000);
    var overflowSafe = new TSafeEventEx(null, 0, 0, 1, 0, showTime: overflowSeconds);
    overflowSafe.Run();
    Check(overflowThreshold == -2_147_483_296 &&
          0L >= (long)overflowThreshold &&
          overflowSafe.m_boClosed,
        "a spilled negative safe-event threshold closes immediately");
    overflowSafe.Dispose();

    runtime.TickCount = 0;
    var customEnvironment = new FakeEnvironment();
    var customOwner = new FakeActor { Environment = customEnvironment };
    var customTarget = new FakeActor { Environment = customEnvironment };
    customEnvironment.MovingObject = customTarget;
    var custom = new TCustomEffectEvent(
        customOwner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
        additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
        attackInterval: overflowSeconds, additionalDamages: EmptyAdditionalDamages()) { m_dwRunTick = 0 };
    runtime.TickCount = 1;
    custom.Run();
    Check(1L > (long)overflowThreshold && customTarget.Messages.Count == 1,
        "a custom-effect interval whose *1000 spills negative is immediately due");
    custom.Dispose();

    runtime.TickCount = 0;
    var magicEnvironment = new FakeEnvironment();
    var magicOwner = new FakeActor { Environment = magicEnvironment };
    var magicTarget = new FakeActor { Environment = magicEnvironment };
    magicEnvironment.MovingObject = magicTarget;
    var magic = new TCustomMagicEffectEvent(
        magicOwner, 0, 0, 1, time: 100_000, damage: 10, attackIgnoreDefence: false,
        additionalHP0: 0, magicId: 1, newLevel: 0, attackRange: 0,
        attackInterval: overflowSeconds, additionalDamages: EmptyAdditionalDamages());
    runtime.TickCount = 1;
    magic.Run();
    Check(magicTarget.Messages.Count == 1,
        "a custom-magic interval whose *1000 spills negative is immediately due");
    magic.Dispose();

    runtime.TickCount = 0;
    var mapEnvironment = new FakeEnvironment();
    var player = new FakeActor
    {
        Environment = mapEnvironment,
        RaceServer = GameEventConstants.RC_PLAYOBJECT
    };
    mapEnvironment.BaseObjects.Add(player);
    var mapMagic = new TMapMagicGameEvent(mapEnvironment, 0, 0, GameEventConstants.ET_SPRINGS1)
    {
        AttackTime = -1,
        m_nDamage = 1
    };
    mapMagic.Run();
    mapMagic.Run();
    Check(DelphiRawDelta(0, 0) >= (long)negativeThreshold &&
          player.DamageCalls.Count == 2,
        "a negative map-magic AttackTime remains due on every run like Delphi's widened comparison");
    mapMagic.Dispose();
}

static void ValidateExtendedRoundingParity(ScriptedRuntime runtime)
{
    Check(TCustomEffectEvent.RoundExtendedSteal(810, 945) == 7655 &&
          TCustomEffectEvent.RoundExtendedSteal(-810, 945) == -7655,
        "810 / 100 * 945 rounds above the exact 7654.5 tie after separate x87 Extended operations");

    runtime.TickCount = 0;
    var roundingEnvironment = new FakeEnvironment();
    var roundingOwner = new FakeActor { Environment = roundingEnvironment };
    roundingOwner.Abilities.MaxHP = 3_000_000_000;
    roundingOwner.Abilities.MaxMP = 3_000_000_000;
    var roundingTarget = new FakeActor { Environment = roundingEnvironment };
    roundingTarget.Abilities.MP = 1_000_000_000;
    roundingEnvironment.MovingObject = roundingTarget;
    var roundingDamages = EmptyAdditionalDamages();
    roundingDamages[5] = new AdditionalDamage(true, 1, 25);
    roundingDamages[6] = new AdditionalDamage(true, 1, 25);
    var roundingEffect = new TCustomEffectEvent(
        roundingOwner, 0, 0, 1, time: 100_000, damage: 2_147_483_642,
        attackIgnoreDefence: false, additionalHP0: 0, ownerAppr: 0, attackIndex: 0,
        attackRange: 0, attackInterval: 1, additionalDamages: roundingDamages);
    runtime.TickCount = 1501;
    roundingEffect.Run();
    const int delphiRoundedSteal = 536_870_910;
    Check(roundingOwner.Abilities.HP == delphiRoundedSteal &&
          roundingOwner.Abilities.MP == delphiRoundedSteal &&
          roundingTarget.Abilities.MP == 1_000_000_000 - delphiRoundedSteal,
        "HP and MP steals round the 2147483642*25/100 half-value to even 536870910");
    roundingEffect.Dispose();

    var x87Environment = new FakeEnvironment();
    var x87Owner = new FakeActor { Environment = x87Environment };
    x87Owner.Abilities.MaxHP = 100_000;
    x87Owner.Abilities.MaxMP = 100_000;
    var x87Target = new FakeActor { Environment = x87Environment };
    x87Target.Abilities.MP = 100_000;
    x87Environment.MovingObject = x87Target;
    var x87Damages = EmptyAdditionalDamages();
    x87Damages[5] = new AdditionalDamage(true, 1, 945);
    x87Damages[6] = new AdditionalDamage(true, 1, 945);
    var x87Effect = new TCustomEffectEvent(
        x87Owner, 0, 0, 1, time: 100_000, damage: 810,
        attackIgnoreDefence: false, additionalHP0: 0, ownerAppr: 0, attackIndex: 0,
        attackRange: 0, attackInterval: 1, additionalDamages: x87Damages);
    runtime.TickCount = 1501;
    x87Effect.Run();
    Check(x87Owner.Abilities.HP == 7655 &&
          x87Owner.Abilities.MP == 7655 &&
          x87Target.Abilities.MP == 100_000 - 7655 &&
          x87Target.HealthSpellCalls.Count == 1,
        "full HP/MP steal branch uses the x87 intermediate result 7655 rather than decimal 7654");
    x87Effect.Dispose();
}

static void ValidateIntegerStealNarrowingParity(ScriptedRuntime runtime)
{
    runtime.TickCount = 0;
    var environment = new FakeEnvironment();
    var owner = new FakeActor { Environment = environment };
    owner.Abilities.MaxHP = 3_000_000_000;
    owner.Abilities.MaxMP = 4_000_000_000;
    var target = new FakeActor { Environment = environment };
    target.Abilities.MP = 3_000_000_000;
    environment.MovingObject = target;
    var damages = EmptyAdditionalDamages();
    damages[5] = new AdditionalDamage(true, 1, ushort.MaxValue);
    damages[6] = new AdditionalDamage(true, 1, ushort.MaxValue);
    var effect = new TCustomEffectEvent(
        owner, 0, 0, 1, time: 100_000, damage: 2_147_483_642, attackIgnoreDefence: false,
        additionalHP0: 0, ownerAppr: 0, attackIndex: 0, attackRange: 0,
        attackInterval: 1, additionalDamages: damages);
    runtime.TickCount = 1501;
    effect.Run();

    // Delphi 37 Win32 probe: Round(...) = 1407353404785, then Integer = -1395868303.
    const long roundedSteal = 1_407_353_404_785L;
    const int delphiNarrowed = unchecked((int)roundedSteal);
    Check(TCustomEffectEvent.RoundExtendedSteal(2_147_483_642, 65_535) == delphiNarrowed &&
          delphiNarrowed == -1_395_868_303 &&
          delphiNarrowed <= 0 &&
          owner.Abilities.HP == 0 &&
          owner.Abilities.MP == 0 &&
          target.Abilities.MP == 3_000_000_000 &&
          target.HealthSpellCalls.Count == 0 &&
          target.Messages.Count == 1,
        "overflowed steal counts wrap to a negative Integer and skip both restores like Delphi");
    effect.Dispose();
}

static AdditionalDamage[] EmptyAdditionalDamages() => new AdditionalDamage[12];

static uint DelphiRawDelta(uint start, uint end) => unchecked(end - start);

static void WithRuntime(IGameEventRuntime runtime, Action action)
{
    IGameEventRuntime previous = GameEventRuntime.Current;
    GameEventRuntime.Current = runtime;
    try
    {
        action();
    }
    finally
    {
        GameEventRuntime.Current = previous;
    }
}

static string Read(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static string Slice(string text, string start, string end)
{
    int startIndex = text.IndexOf(start, StringComparison.Ordinal);
    if (startIndex < 0) throw new InvalidOperationException($"Missing source anchor: {start}");
    int endIndex = text.IndexOf(end, startIndex + start.Length, StringComparison.Ordinal);
    if (endIndex < 0) throw new InvalidOperationException($"Missing source anchor: {end}");
    return text[startIndex..endIndex];
}

static int CountOccurrences(string text, string value)
{
    int count = 0;
    for (int index = 0; (index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0; index += value.Length)
        count++;
    return count;
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ScriptedRuntime : IGameEventRuntime
{
    public uint TickCount { get; set; }
    public bool DisableChangeMapFireCross { get; set; } = true;
    public Queue<int> RandomResults { get; } = new();
    public List<int> RandomBounds { get; } = new();
    public List<string> Logs { get; } = new();

    public int Random(int exclusiveUpperBound)
    {
        RandomBounds.Add(exclusiveUpperBound);
        if (exclusiveUpperBound < 0)
            throw new ArgumentOutOfRangeException(nameof(exclusiveUpperBound));
        int value = RandomResults.Count > 0 ? RandomResults.Dequeue() : 0;
        if (exclusiveUpperBound == 0)
        {
            if (value != 0) throw new InvalidOperationException("Random(0) must consume zero");
            return 0;
        }
        if (value < 0 || value >= exclusiveUpperBound)
            throw new InvalidOperationException($"Queued random value {value} is outside [0, {exclusiveUpperBound})");
        return value;
    }

    public int GetFireWallDamage(int damage, IGameEventActor source, IGameEventActor target, int magicIndex) => damage;

    public void LogException(string message) => Logs.Add(message);
}

sealed class FakeEnvironment : IGameEventEnvironment
{
    public List<(int X, int Y, TGameEvent Event)> Added { get; } = new();
    public List<(int X, int Y, TGameEvent Event)> Deleted { get; } = new();
    public List<IGameEventActor> BaseObjects { get; } = new();
    public List<IGameEventActor> RangeObjects { get; } = new();
    public IGameEventActor? MovingObject { get; set; }

    public void AddToMap(int x, int y, TGameEvent gameEvent) => Added.Add((x, y, gameEvent));

    public void DeleteFromMap(int x, int y, TGameEvent gameEvent) => Deleted.Add((x, y, gameEvent));

    public IReadOnlyList<IGameEventActor> GetBaseObjects(int x, int y, bool includeAll) => BaseObjects;

    public IGameEventActor? GetMovingObject(int x, int y, bool includeAll) => MovingObject;

    public IReadOnlyList<IGameEventActor> GetRangeBaseObjects(int x, int y, int range, bool includeAll) => RangeObjects;
}

sealed class FakeActor : IGameEventActor
{
    public IGameEventEnvironment? Environment { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Direction { get; set; }
    public int RaceServer { get; set; }
    public bool IsGhost { get; set; }
    public bool IsDead { get; set; }
    public bool UnFireCross { get; set; }
    public bool UnPoison { get; set; }
    public bool UnParalysis { get; set; }
    public bool UnFrozen { get; set; }
    public bool UnCobwebWinding { get; set; }
    public bool UnForeverFrozen { get; set; }
    public uint UnForeverFrozenRate { get; set; }
    public bool CobwebWindingStatus { get; set; }
    public GameEventAbilities Abilities { get; } = new();
    public bool ProperTarget { get; set; } = true;
    public Func<IGameEventActor, int, int>? GetMagStruckDamageHandler { get; set; }
    public Func<int, int, int>? NewAbilPowerHandler { get; set; }
    public Dictionary<int, int> StatusTimes { get; } = new();
    public List<ActorMessage> Messages { get; } = new();
    public List<ActorReferenceMessage> RefMessages { get; } = new();
    public List<PoisonCall> Poisons { get; } = new();
    public List<int> FrozenCalls { get; } = new();
    public List<int> ForeverFrozenCalls { get; } = new();
    public List<int> ZeroACCs { get; } = new();
    public List<int> ZeroMACs { get; } = new();
    public List<int> CobwebCalls { get; } = new();
    public List<int> DamageCalls { get; } = new();
    public List<int> HealthSpellCalls { get; } = new();

    public bool IsProperTarget(IGameEventActor target) => ProperTarget;

    public object? UserMagicAt(int index) => null;

    public int GetMagStruckDamage(IGameEventActor attacker, int damage) =>
        GetMagStruckDamageHandler is null ? damage : GetMagStruckDamageHandler(attacker, damage);

    public int NewAbilPower(int abilityIndex, int damage) =>
        NewAbilPowerHandler is null ? damage : NewAbilPowerHandler(abilityIndex, damage);

    public void SendMsg(IGameEventActor? source, int messageId, int p1, int p2, int p3, int p4, string text) =>
        Messages.Add(new ActorMessage(source, messageId, p1, p2, p3, p4, text));

    public void SendRefMsg(int messageId, long p1, object? p2, long p3, long p4, string text, int delay = 0) =>
        RefMessages.Add(new ActorReferenceMessage(messageId, p1, p2, p3, p4, text, delay));

    public void OpenCobwebWinding(int seconds) => CobwebCalls.Add(seconds);

    public void OpenForeverFrozen(int seconds) => ForeverFrozenCalls.Add(seconds);

    public void OpenZeroAC(int seconds) => ZeroACCs.Add(seconds);

    public void OpenZeroMAC(int seconds) => ZeroMACs.Add(seconds);

    public void MakePosion(int poisonType, int seconds, int power) => Poisons.Add(new PoisonCall(poisonType, seconds, power));

    public void MakeFrozen(int seconds) => FrozenCalls.Add(seconds);

    public void DamageHealth(int damage) => DamageCalls.Add(damage);

    public void HealthSpellChanged(int value) => HealthSpellCalls.Add(value);

    public int StatusTime(int statusType) => StatusTimes.GetValueOrDefault(statusType);
}

sealed class RecordingEvent : TGameEvent
{
    public RecordingEvent(IGameEventEnvironment? environment, int x, int y, int type, int duration)
        : base(environment, x, y, type, duration, false)
    {
    }

    public int RunCount { get; private set; }

    public override void Run()
    {
        RunCount++;
        m_boClosed = true;
    }
}

sealed record ActorMessage(
    IGameEventActor? Source,
    int MessageId,
    int P1,
    int P2,
    int P3,
    int P4,
    string Text);

sealed record ActorReferenceMessage(
    int MessageId,
    long P1,
    object? P2,
    long P3,
    long P4,
    string Text,
    int Delay);

sealed record PoisonCall(int Type, int Seconds, int Power);
