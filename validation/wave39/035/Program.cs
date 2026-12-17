using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static CustomMonster NewMonster(FakeHost host, CustomMonsterRuntimeConfig config, int x = 10, int y = 10)
{
    return new CustomMonster(host, config, x, y, x, y, 10, 10, 20)
    {
        Hp = 50,
        MaxHp = 100,
        Mp = 20,
        MaxMp = 100
    };
}

static MonsterAttackRuntimeConfig OneAttack(
    MonsterPowerKind kind = MonsterPowerKind.Physical,
    MonsterTargetShape shape = MonsterTargetShape.Single,
    int rate = 100,
    int hpPercent = 101,
    int targetCount = 0,
    int nearRange = 1,
    int groupRange = 2,
    int powerRate = 100,
    int powerIncrease = 0,
    bool ignoreDefense = false,
    MonsterAttackMode mode = MonsterAttackMode.Near,
    bool aroundPrimary = false,
    bool teleportRush = false,
    int delay = 400,
    bool moveTarget = false,
    int moveTargetRate = 0,
    bool moveHigher = false,
    CustomMonsterOperationMode operation = CustomMonsterOperationMode.Attack,
    MonsterProtectionRuntimeConfig? protection = null,
    IReadOnlyList<MonsterAdditionalEffect>? effects = null)
{
    return new MonsterAttackRuntimeConfig
    {
        Enabled = true,
        OperationMode = operation,
        Protection = protection ?? new MonsterProtectionRuntimeConfig(),
        HpPercent = hpPercent,
        Rate = rate,
        TargetCount = targetCount,
        Mode = mode,
        Shape = shape,
        PowerKind = kind,
        PowerRate = powerRate,
        NearRange = nearRange,
        GroupRange = groupRange,
        GroupAroundPrimaryTarget = aroundPrimary,
        PowerIncreasePerTarget = powerIncrease,
        IgnoreDefense = ignoreDefense,
        DelayMilliseconds = delay,
        TeleportRush = teleportRush,
        MoveTarget = moveTarget,
        MoveTargetRate = moveTargetRate,
        MoveHigherLevelTarget = moveHigher,
        AdditionalEffects = effects ?? Array.Empty<MonsterAdditionalEffect>()
    };
}

static MonsterAdditionalEffect[] Effects(params (int Index, MonsterAdditionalEffect Effect)[] items)
{
    var result = new MonsterAdditionalEffect[12];
    for (var i = 0; i < result.Length; i++)
        result[i] = new MonsterAdditionalEffect();
    foreach (var item in items)
        result[item.Index] = item.Effect;
    return result;
}

// Constructor defaults, Byte config projections, and inherited timestamp adapter.
{
    var host = new FakeHost { Now = 10_000, InheritedHitTick = 123, InheritedHitDelay = -25 };
    var config = new CustomMonsterRuntimeConfig
    {
        Race = 330,
        Type = MonsterSpecialType.Stone,
        ViewRange = 0x123,
        LightRange = 0x145
    };
    var monster = new CustomMonster(host, config, 10, 20, 30, 40, 7, 11, 19);
    Equal(74, monster.Race, "race narrows through Byte actor field");
    Equal(0x23, monster.ViewRange, "view range narrows through Byte config field");
    Equal(0x45, monster.LightRange, "light range narrows through Byte config field");
    Equal(7, monster.Level, "level construction");
    Equal(11, monster.DcMin, "DC minimum construction");
    Equal(19, monster.DcMax, "DC maximum construction");
    Equal(1, monster.McMin, "MC minimum default");
    Equal(2, monster.McMax, "MC maximum default");
    Equal(1, monster.ScMin, "SC minimum default");
    Equal(2, monster.ScMax, "SC maximum default");
    Equal(15, monster.Hp, "HP default");
    Equal(15, monster.MaxHp, "MaxHP default");
    Equal(15, monster.Mp, "MP default");
    Equal(15, monster.MaxMp, "MaxMP default");
    Equal(2000, monster.NextHitMilliseconds, "next-hit default");
    Equal(4, monster.Direction, "direction default");
    Equal(5, monster.HitPoint, "hit-point default");
    Equal(new MonsterPosition(30, 40), monster.ProtectPoint, "protect point");
    Equal(10_000u, monster.LastRunTick, "run timestamp starts at host tick");
    monster.Direction = 0x105;
    Equal(5, monster.Direction, "direction setter narrows Byte");
    monster.HitPoint = -1;
    Equal(65_535, monster.HitPoint, "hit point setter narrows Word");
    monster.ImageType = 0x101;
    Equal(1, monster.ImageType, "image setter narrows Byte");
    Check(monster.StoneMode && !monster.FixedHideMode, "stone mode flag");
    Check(!monster.IsDead && !monster.IsGhost && monster.Target is null, "initial actor state");
}

// DigUp message/flag ordering and wrapped +800 timestamps.
{
    var now = unchecked(uint.MaxValue - 100);
    var host = new FakeHost { Now = now };
    var config = new CustomMonsterRuntimeConfig
    {
        Type = MonsterSpecialType.DigUp,
        MinimumAttackRange = 1,
        Attacks = new[]
        {
            OneAttack(nearRange: 1)
        }
    };
    var monster = NewMonster(host, config, 10, 10);
    monster.Hp = 20;
    monster.Direction = 3;
    var fixedDuringMessage = true;
    host.OnReference = (actor, message, p1, p2, p3, text) =>
        fixedDuringMessage = actor.FixedHideMode;
    monster.DigUp();
    Check(!fixedDuringMessage, "DigUp clears fixed-hide before RM_DIGUP");
    var message = host.References.Single();
    Equal(20099, message.Message, "RM_DIGUP numeric id");
    Equal(3, message.P1, "RM_DIGUP direction");
    Equal(10, message.P2, "RM_DIGUP X");
    Equal(10, message.P3, "RM_DIGUP Y");
    Equal(string.Empty, message.Text, "RM_DIGUP empty text");
    Equal(unchecked(now + 800), monster.LastRunTick, "DigUp run tick wraps as UInt32");

    monster.NextHitMilliseconds = 800;
    var target = new MonsterTarget { X = 11, Y = 10, HitDamage = 11 };
    monster.SetTarget(target);
    host.Now = unchecked(now + 799);
    Check(monster.AttackTarget(),
        "future DigUp hit timestamp wraps through tick_diff and permits the first attack");
    Equal(1, target.DamageCalls.Count, "configured attack ran after DigUp delay");
    host.Now = unchecked(now + 800);
    Check(monster.AttackTarget(), "in-range fallback keeps AttackTarget true during custom cooldown");
    Equal(1, target.DamageCalls.Count, "accepted attack establishes the normal 800 ms cooldown");
    host.Now = unchecked(now + 1599);
    Check(monster.AttackTarget(), "cooldown equality at 800 ms permits the next attack");
    Equal(2, target.DamageCalls.Count, "second configured attack ran after cooldown equality");

    var stoneHost = new FakeHost { Now = 500 };
    var stone = NewMonster(stoneHost, new CustomMonsterRuntimeConfig { Type = MonsterSpecialType.Stone });
    var stoneDuringMessage = false;
    stoneHost.OnReference = (actor, _, _, _, _, _) => stoneDuringMessage = actor.StoneMode;
    stone.DigUp();
    Check(stoneDuringMessage && !stone.StoneMode, "stone mode clears after RM_DIGUP");
    Equal(1300u, stone.LastRunTick, "stone DigUp run tick");
}

// Attack power spans, integer-width arithmetic, and power-kind routing.
{
    var host = new FakeHost();
    var inverted = new CustomMonster(host, new CustomMonsterRuntimeConfig(), 0, 0, 0, 0, 1, 5, 3);
    Equal(5, inverted.GetAttackPower(), "inverted range uses span one");
    Equal(2, host.RandomRecords[^1].Bound, "inverted range random bound");

    host.RandomRecords.Clear();
    host.RandomValues.Enqueue(1);
    var negative = new CustomMonster(host, new CustomMonsterRuntimeConfig(), 0, 0, 0, 0, 1, -10, -20);
    Equal(0, negative.GetAttackPower(), "negative attack power clamps to zero");
    Equal(2, host.RandomRecords[0].Bound, "negative inverted range bound");

    host.RandomRecords.Clear();
    host.RandomValues.Enqueue(1);
    var high = new CustomMonster(host, new CustomMonsterRuntimeConfig(), 0, 0, 0, 0, 1, int.MaxValue, 0);
    Equal(int.MaxValue, high.GetAttackPower(), "power clamps to High(Integer)");
    Equal(2, host.RandomRecords[0].Bound, "inverted Int32.Max range bound");

    host.RandomRecords.Clear();
    var hugeSpan = new CustomMonster(host, new CustomMonsterRuntimeConfig(), 0, 0, 0, 0, 1, 0, int.MaxValue);
    Equal(0, hugeSpan.GetAttackPower(), "span Int32.Max wraps nPower + 1");
    Equal(int.MinValue, host.RandomRecords[0].Bound, "wrapped random upper bound");
    Equal(0, host.RandomRecords[0].Result, "nonpositive host random returns zero");

    foreach (var test in new[]
             {
                 (MonsterPowerKind.Physical, 5, 2, false),
                 (MonsterPowerKind.Magic, 3, 8, true),
                 (MonsterPowerKind.Taoist, 20, 11, true),
                 (MonsterPowerKind.FromJob, 5, 2, true)
             })
    {
        var kindHost = new FakeHost { Now = 3_000 };
        var kindMonster = new CustomMonster(kindHost,
            new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack(kind: test.Item1) } },
            10, 10, 10, 10, 10, 5, 6, 3, 10, 20, 30)
        {
            Hp = 50,
            MaxHp = 100
        };
        var kindTarget = new MonsterTarget { X = 11, Y = 10, HitDamage = 9, MagicDamage = 9 };
        kindMonster.SetTarget(kindTarget);
        Check(kindMonster.AttackTarget(), $"power-kind {test.Item1} attack");
        Equal(test.Item2, kindTarget.CapturedPower, $"power-kind {test.Item1} base power");
        Equal(test.Item3, kindHost.RandomRecords[1].Bound, $"power-kind {test.Item1} random span");
        if (test.Item4)
        {
            Equal(0, kindTarget.HitCalls.Count, $"power-kind {test.Item1} uses magic route");
            Equal(1, kindTarget.MagicCalls.Count, $"power-kind {test.Item1} magic damage call");
        }
        else
        {
            Equal(1, kindTarget.HitCalls.Count, "physical damage call");
            Equal(0, kindTarget.MagicCalls.Count, "physical has no magic call");
        }
    }
}

// Search timing: unsigned subtraction, exact thresholds, short-circuit reads, and race/animal gates.
{
    var start = 0xFFFF_FF00u;
    var wrapHost = new FakeHost { Now = start };
    var wrapMonster = NewMonster(wrapHost, new CustomMonsterRuntimeConfig());
    wrapMonster.SetTarget(new MonsterTarget());
    wrapHost.Now = 0x1E40;
    wrapMonster.Run();
    Equal(0, wrapHost.SearchCalls, "unsigned subtraction 8000 does not search");
    wrapHost.Now = 0x1E41;
    wrapMonster.Run();
    Equal(1, wrapHost.SearchCalls, "unsigned subtraction 8001 searches");
    Equal(0x1E41u, wrapHost.LastSearchAssignedNow, "search timestamp refresh");

    var thousandHost = new FakeHost { Now = 1000 };
    var thousand = NewMonster(thousandHost, new CustomMonsterRuntimeConfig());
    thousandHost.Now = 2000;
    thousand.Run();
    Equal(0, thousandHost.SearchCalls, "targetless search at 1000 ms is strict");
    thousandHost.Now = 2001;
    thousand.Run();
    Equal(1, thousandHost.SearchCalls, "targetless search after 1000 ms");
    var target = new MonsterTarget();
    thousand.SetTarget(target);
    thousandHost.Now = 4000;
    thousand.Run();
    Equal(1, thousandHost.SearchCalls, "existing target suppresses >1000 branch");
    thousandHost.Now = 2001 + 8001;
    thousand.Run();
    Equal(2, thousandHost.SearchCalls, "existing target still searches after 8000 ms");

    var tickHost = new FakeHost { Now = 10_000 };
    var tickMonster = NewMonster(tickHost, new CustomMonsterRuntimeConfig());
    tickHost.ResetTickReads(18_001, 18_001, 18_001);
    tickMonster.Run();
    Equal(2, tickHost.TickReads, "due >8000 search reads clock in condition and after callback");
    Equal(1, tickHost.SearchCalls, "due search callback");

    tickHost = new FakeHost { Now = 10_000 };
    tickMonster = NewMonster(tickHost, new CustomMonsterRuntimeConfig());
    tickHost.ResetTickReads(18_000, 18_001, 18_001);
    tickMonster.Run();
    Equal(3, tickHost.TickReads, "second short-circuit clock read and refresh are preserved");
    Equal(1, tickHost.SearchCalls, "second condition read enables search");

    var relaxedHost = new FakeHost { Now = 1000, AiSlaveRelaxed = true };
    var relaxed = NewMonster(relaxedHost, new CustomMonsterRuntimeConfig());
    relaxed.Master = new MonsterTarget();
    relaxedHost.Now = 9002;
    relaxed.Run();
    Equal(0, relaxedHost.SearchCalls, "relaxed slave suppresses SearchTarget");

    var animalHost = new FakeHost { Now = 1000, AiAnimal = true };
    var animal = NewMonster(animalHost, new CustomMonsterRuntimeConfig());
    animalHost.Now = 9002;
    animal.Run();
    Equal(0, animalHost.SearchCalls, "animal suppresses SearchTarget");
    Equal(1, animalHost.BaseRunCalls, "ordinary animal falls through to inherited Run");

    var missionHost = new FakeHost { Now = 1000, AiAnimal = true };
    var mission = NewMonster(missionHost, new CustomMonsterRuntimeConfig { Race = 154 });
    mission.Master = new MonsterTarget();
    mission.SetTarget(new MonsterTarget());
    missionHost.Now = 9002;
    mission.Run();
    Equal(1, missionHost.SearchCalls, "race 154 searches despite animal flag");
    Check(mission.Master is null && mission.Target is null, "race 154 clears master and target");
    Equal(1, missionHost.MissionRuns, "race 154 dispatches mission run");
    Equal(0, missionHost.BaseRunCalls, "race 154 does not run inherited base");

    var box2Host = new FakeHost();
    var box2 = NewMonster(box2Host, new CustomMonsterRuntimeConfig { Race = 159 });
    var boxTarget = new MonsterTarget();
    box2.SetTarget(boxTarget);
    box2.Run();
    Check(ReferenceEquals(box2.Target, boxTarget) && box2Host.Callbacks == 0, "race 159 Run exits untouched");

    var ghostHost = new FakeHost { IsSameMapValue = false };
    var ghost = NewMonster(ghostHost, new CustomMonsterRuntimeConfig { Race = 155 });
    ghost.Master = new MonsterTarget();
    ghost.Run();
    Check(ghost.IsGhost && ghostHost.DeleteCalls == 1 && ghostHost.BaseRunCalls == 0, "race 155 leaves master map");

    var stoneHost = new FakeHost { Now = 500 };
    var stone = NewMonster(stoneHost, new CustomMonsterRuntimeConfig { Type = MonsterSpecialType.Stone });
    var nearby = new MonsterTarget { X = 11, Y = 10 };
    stoneHost.Nearest = new ICustomMonsterTarget[] { nearby };
    stone.Run();
    Equal(2, stoneHost.NearQueries[^1].PositionRange.Range, "stone visibility query uses range 2, not radius 1");
    Check(stoneHost.NearQueries[^1].Legend.Contains("range=2"), "stone scan records range");
    Equal(1, stoneHost.DigUpNearbyCalls, "stone scan dispatches DigUpNearby");
    Equal(7, stoneHost.DigUpNearbyRange, "DigUpAll radius is seven");
    Check(!stone.StoneMode, "stone wakes");
}

// Attack gate boundaries, cooldown equalities, target clearing, and fallback.
{
    var hpHost = new FakeHost { Now = 3_000 };
    var hpMonster = NewMonster(hpHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(hpPercent: 100) }
        });
    hpMonster.Hp = -1;
    hpMonster.MaxHp = -1;
    var hpTarget = new MonsterTarget { X = 11, Y = 10 };
    hpMonster.SetTarget(hpTarget);
    hpMonster.AttackTarget();
    Equal(0, hpHost.RandomRecords.Count, "HP == threshold fails before random");
    Equal(0, hpTarget.DamageCalls.Count, "HP == threshold does not damage");
    hpMonster.Hp = -2;
    hpHost.Now = 5_001;
    Check(hpMonster.AttackTarget(), "unsigned HP below threshold attacks");
    Equal(1, hpTarget.DamageCalls.Count, "unsigned HP comparison reaches damage");

    var rateHost = new FakeHost { Now = 3_000 };
    var rateMonster = NewMonster(rateHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack(rate: 100) } });
    rateHost.RandomValues.Enqueue(99);
    var rateTarget = new MonsterTarget { X = 11, Y = 10 };
    rateMonster.SetTarget(rateTarget);
    Check(rateMonster.AttackTarget(), "inclusive rate 100 accepts Random(100) == 99");
    Equal(100, rateHost.RandomRecords[0].Bound, "attack rate roll");

    var zeroHost = new FakeHost { Now = 3_000 };
    var zeroRate = NewMonster(zeroHost,
        new CustomMonsterRuntimeConfig { MinimumAttackRange = 0, Attacks = new[] { OneAttack(rate: 0, nearRange: 0) } });
    zeroRate.SetTarget(new MonsterTarget { X = 20, Y = 20 });
    Check(!zeroRate.AttackTarget(), "rate zero skips custom and fallback out-of-range");
    Equal(0, zeroHost.RandomRecords.Count, "rate zero consumes no random");

    var cooldownHost = new FakeHost { Now = 11_999, InheritedHitTick = 10_000 };
    var cooldown = NewMonster(cooldownHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack() } });
    cooldown.NextHitMilliseconds = 2000;
    var cooldownTarget = new MonsterTarget { X = 11, Y = 10 };
    cooldown.SetTarget(cooldownTarget);
    Check(cooldown.AttackTarget(), "fallback in-range contract still returns true on custom cooldown");
    Equal(0, cooldownTarget.DamageCalls.Count, "custom cooldown below threshold is rejected");
    cooldownHost.Now = 12_000;
    Check(cooldown.AttackTarget(), "custom attack reaches cooldown equality");
    Equal(1, cooldownTarget.DamageCalls.Count, "custom cooldown uses inclusive >=");

    var basicHost = new FakeHost { Now = 12_000, InheritedHitTick = 10_000 };
    var basic = NewMonster(basicHost, new CustomMonsterRuntimeConfig());
    basic.NextHitMilliseconds = 2000;
    var basicTarget = new MonsterTarget { X = 11, Y = 10 };
    basic.SetTarget(basicTarget);
    Check(basic.AttackTarget(), "basic in-range returns true");
    Equal(0, basicHost.BasicCalls, "basic cooldown equality is rejected");
    basicHost.Now = 12_001;
    Check(basic.AttackTarget(), "basic attack after cooldown");
    Equal(1, basicHost.BasicCalls, "basic cooldown uses strict >");
    Equal(2, basicHost.BasicRecords.Single().Direction, "basic direction");

    basic.HolySeizeMode = true;
    Check(!basic.AttackTarget() && ReferenceEquals(basic.Target, basicTarget), "HolySeize blocks without clearing");
    var noAttack = NewMonster(new FakeHost(), new CustomMonsterRuntimeConfig { NoAttack = true });
    noAttack.SetTarget(basicTarget);
    Check(!noAttack.AttackTarget() && noAttack.Target is null, "NoAttack clears target");
    var missionTarget = new MonsterTarget();
    var missionMaster = new MonsterTarget();
    var mission = NewMonster(new FakeHost(), new CustomMonsterRuntimeConfig { Race = 154 });
    mission.Master = missionMaster;
    mission.SetTarget(missionTarget);
    Check(!mission.AttackTarget() && mission.Target is null && ReferenceEquals(mission.Master, missionMaster),
        "race 154 AttackTarget clears only target");
}

// Protection selection is not gated by AttackTargetCount; RNG short-circuit and
// the attack-only protect-mode SpaceMove branch match Delphi.
{
    var protection = new MonsterProtectionRuntimeConfig { TargetRange = 2, SelfRate = 0 };
    var config = new CustomMonsterRuntimeConfig
    {
        ViewRange = 0x105,
        MoveMode = MonsterMoveMode.Stationary,
        Attacks = new[]
        {
            OneAttack(targetCount: 2, operation: CustomMonsterOperationMode.Protect, protection: protection)
        }
    };
    var host = new ProtectionHost { Now = 3_000, ProperCount = 0 };
    var monster = NewMonster(host, config);
    var target = new MonsterTarget { X = 12, Y = 10 };
    var friend = new MonsterTarget { X = 30, Y = 40 };
    host.Friends = new ICustomMonsterTarget[] { friend };
    monster.SetTarget(target);
    Check(monster.AttackTarget(), "protection branch bypasses attack target-count gate");
    Equal(0, host.CountCalls.Count, "protection branch does not query attack target count");
    Equal(2, host.FriendCalls, "friend discovery and affected-target queries each run once");
    Equal(0x05, host.FriendRanges[0], "friend discovery uses Byte-narrowed ViewRange");
    Equal(2, host.FriendRanges[1], "affected query uses ProtectTargetRange");
    Check(!host.Order.Contains("count"), "protection order omits attack target-count query");
    Check(ReferenceEquals(host.Selected, friend), "SelfRate zero chooses friend");
    Check(host.RandomRecords.Select(r => r.Bound).SequenceEqual(new[] { 100, 1 }),
        "attack rate rolls Random(100); SelfRate zero skips protection Random(100)");
    Equal(1, host.Applied.Count, "protection effect applied once");

    var selfHost = new ProtectionHost { Now = 3_000, ProperCount = 3 };
    selfHost.Friends = new ICustomMonsterTarget[] { friend };
    var selfProtection = new MonsterProtectionRuntimeConfig { SelfRate = 100 };
    var selfConfig = new CustomMonsterRuntimeConfig
    {
        MoveMode = MonsterMoveMode.Stationary,
        Attacks = new[]
        {
            OneAttack(operation: CustomMonsterOperationMode.Protect, protection: selfProtection)
        }
    };
    var selfMonster = NewMonster(selfHost, selfConfig);
    selfMonster.SetTarget(new MonsterTarget { X = 11, Y = 10 });
    Check(selfMonster.AttackTarget() && ReferenceEquals(selfHost.Selected, selfHost.Self), "self selection");
    Check(selfHost.RandomRecords.Select(r => r.Bound).SequenceEqual(new[] { 100, 100 }),
        "attack rate and self rate each roll Random(100)");

    var countHost = new FakeHost { Now = 3_000, ProperCount = 2 };
    var countConfig = new CustomMonsterRuntimeConfig
    {
        MoveMode = MonsterMoveMode.Stationary,
        Attacks = new[] { OneAttack(targetCount: 2) }
    };
    var countMonster = NewMonster(countHost, countConfig);
    countMonster.SetTarget(new MonsterTarget { X = 12, Y = 10 });
    Check(!countMonster.AttackTarget(), "attack branch rejects target count equality");
    Equal(1, countHost.CountCalls.Count, "attack branch performs target count query");
    Equal(2, countHost.CountCalls[0].TargetCount, "count threshold comes from attack config");
    Equal(12, countHost.CountCalls[0].X, "count query is centered on the primary target");
    Equal(10, countHost.CountCalls[0].Y, "count query keeps horizontal axis");

    var missingHost = new FakeHost { Now = 3_000, ProperCount = 3 };
    var missing = NewMonster(missingHost, selfConfig);
    missing.SetTarget(new MonsterTarget { X = 11, Y = 10 });
    Check(!missing.AttackTarget(), "missing protection adapter cannot fake dispatch");

    var spaceHost = new ProtectionHost { Now = 3_000, ProperCount = 3 };
    var spaceMonster = new CustomMonster(spaceHost,
        new CustomMonsterRuntimeConfig
        {
            MoveMode = MonsterMoveMode.Protect,
            ProtectRange = 1,
            Attacks = new[]
            {
                OneAttack()
            }
        }, 1, 1, 0, 0, 10, 10, 10)
    {
        Hp = 50,
        MaxHp = 100
    };
    spaceMonster.SetTarget(new MonsterTarget { X = 11, Y = 10 });
    Check(!spaceMonster.AttackTarget(), "attack-mode protect SpaceMove returns false");
    Equal(1, spaceHost.SpaceMoves.Count, "SpaceMove capability used");
    Equal(new MonsterPosition(0, 0), spaceHost.SpaceMoves[0].Position, "SpaceMove target is protect point");
    Check(spaceMonster.Target is null, "SpaceMove clears current target");
}

// Movement coordinates, Byte Step narrowing, Delphi's right/down back-position quirk, map cleanup.
{
    var diagonalHost = new FakeHost();
    var diagonal = NewMonster(diagonalHost,
        new CustomMonsterRuntimeConfig
        {
            MinimumAttackRange = 2,
            Attacks = new[] { OneAttack(nearRange: 1) }
        }, 0, 0);
    diagonal.SetTarget(new MonsterTarget { X = 5, Y = 4 });
    Check(!diagonal.AttackTarget(), "out-of-range custom attack moves");
    Equal(new MonsterPosition(3, 2), diagonalHost.TargetPositions[^1].Position,
        "diagonal back position subtracts Step");
    Equal((5, 4, 7, 2), diagonalHost.PositionQueries[^1], "back direction and distance");

    var rightHost = new FakeHost();
    var right = NewMonster(rightHost,
        new CustomMonsterRuntimeConfig
        {
            MinimumAttackRange = 3,
            Attacks = new[] { OneAttack(nearRange: 1) }
        }, 0, 0);
    right.SetTarget(new MonsterTarget { X = 10, Y = 0 });
    right.AttackTarget();
    Equal(new MonsterPosition(9, 0), rightHost.TargetPositions[^1].Position,
        "DR_RIGHT quirk decrements only one cell");
    Equal(0, rightHost.PositionQueries.Count, "cardinal back-position quirk bypasses GetNextPosition");

    var downHost = new FakeHost();
    var down = NewMonster(downHost,
        new CustomMonsterRuntimeConfig
        {
            MinimumAttackRange = 3,
            Attacks = new[] { OneAttack(nearRange: 1) }
        }, 0, 0);
    down.SetTarget(new MonsterTarget { X = 0, Y = 10 });
    down.AttackTarget();
    Equal(new MonsterPosition(0, 9), downHost.TargetPositions[^1].Position,
        "DR_DOWN quirk decrements only one cell");

    var zeroStepHost = new FakeHost();
    var zeroStep = NewMonster(zeroStepHost,
        new CustomMonsterRuntimeConfig
        {
            MinimumAttackRange = 256,
            Attacks = new[] { OneAttack(nearRange: 1) }
        }, 0, 0);
    zeroStep.SetTarget(new MonsterTarget { X = 300, Y = 0 });
    zeroStep.AttackTarget();
    Equal(new MonsterPosition(300, 0), zeroStepHost.TargetPositions[^1].Position, "Step 256 narrows to zero");
    Equal(0, zeroStepHost.PositionQueries.Count, "Step zero returns target coordinates without map query");

    var mapHost = new FakeHost { IsSameMapValue = false };
    var mapMonster = NewMonster(mapHost, new CustomMonsterRuntimeConfig());
    var otherMapTarget = new MonsterTarget { X = 12, Y = 10 };
    mapMonster.SetTarget(otherMapTarget);
    Check(!mapMonster.AttackTarget(), "fallback target on another map returns false");
    Check(mapMonster.Target is null && mapHost.DeleteCalls == 1, "other-map fallback clears target");
    Equal(0, mapHost.TargetPositions.Count, "other-map fallback does not move");
}

// Area shapes: two-pass revalidation, centers, boosting, Line origin, SwordWide offsets, Dir8/Dir16.
{
    var groupHost = new FakeHost { ProperCount = 1 };
    var a = new MonsterTarget { X = 11, Y = 10 };
    var b = new MonsterTarget { X = 10, Y = 11 };
    var c = new MonsterTarget { X = 9, Y = 10 };
    var dead = new MonsterTarget { X = 12, Y = 10, IsDead = true };
    groupHost.Nearest = new ICustomMonsterTarget[] { a, b, c, dead };
    var group = NewMonster(groupHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[]
            {
                OneAttack(shape: MonsterTargetShape.Group, groupRange: 2, powerIncrease: 4)
            }
        });
    group.SetTarget(b);
    Check(group.AttackTarget(), "group attack");
    Equal((10, 10, 2), groupHost.NearQueries[^1].PositionRange, "Near group centers on self by default");
    Check(new[] { a, b, c }.All(t => t.DamageCalls.Count == 1 && t.CapturedPower == 18),
        "group three-target boost is (3 - 1) * increase");
    Equal(0, dead.DamageCalls.Count, "group second pass filters dead targets");

    var revalidateHost = new FakeHost { ProperCount = 1 };
    var revalidate = new MonsterTarget { X = 11, Y = 10 };
    var primary = new MonsterTarget { X = 10, Y = 11 };
    revalidateHost.Nearest = new ICustomMonsterTarget[] { revalidate, primary };
    var seen = 0;
    revalidateHost.BaseProper = (_, target) =>
        !ReferenceEquals(target, revalidate) || seen++ == 0;
    var secondPass = NewMonster(revalidateHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(shape: MonsterTargetShape.Group, groupRange: 2) }
        });
    secondPass.SetTarget(primary);
    secondPass.AttackTarget();
    Equal(0, revalidate.DamageCalls.Count, "group rechecks predicate in attack pass");
    Equal(1, primary.DamageCalls.Count, "primary attacked in second pass");

    var rushHost = new FakeHost();
    var rushRay = new MonsterTarget { X = 11, Y = 10 };
    var rushPast = new MonsterTarget { X = 12, Y = 10 };
    var rushPrimary = new MonsterTarget { X = 15, Y = 10 };
    rushHost.Map[(11, 10)] = rushRay;
    rushHost.Map[(12, 10)] = rushPast;
    var rush = NewMonster(rushHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[]
            {
                OneAttack(shape: MonsterTargetShape.Line, nearRange: 6, groupRange: 3, teleportRush: true)
            }
        });
    rush.SetTarget(rushPrimary);
    rush.AttackTarget();
    Equal(0, rushPrimary.DamageCalls.Count, "rush Line starts at caster and does not pre-hit primary");
    Equal(1, rushRay.DamageCalls.Count, "rush Line ray target 1");
    Equal(1, rushPast.DamageCalls.Count, "rush Line ray target 2");

    var lineHost = new FakeHost();
    var linePrimary = new MonsterTarget { X = 15, Y = 10 };
    var lineOldOrigin = new MonsterTarget { X = 16, Y = 10 };
    var linePast = new MonsterTarget { X = 18, Y = 10 };
    linePrimary.DamageOverride = (_, _) => { linePrimary.X = 17; linePrimary.Y = 10; return 10; };
    lineHost.Map[(16, 10)] = lineOldOrigin;
    lineHost.Map[(18, 10)] = linePast;
    var line = NewMonster(lineHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(shape: MonsterTargetShape.Line, nearRange: 6, groupRange: 2) }
        });
    line.SetTarget(linePrimary);
    line.AttackTarget();
    Equal(1, linePrimary.DamageCalls.Count, "non-rush Line attacks primary first");
    Equal(1, linePast.DamageCalls.Count, "non-rush Line origin uses primary coordinates after primary attack");
    Equal(0, lineOldOrigin.DamageCalls.Count, "non-rush Line does not use pre-attack primary coordinates");

    var swordHost = new FakeHost();
    var swordTargets = new[]
    {
        new MonsterTarget { X = 11, Y = 10 },
        new MonsterTarget { X = 11, Y = 9 },
        new MonsterTarget { X = 11, Y = 11 },
        new MonsterTarget { X = 10, Y = 11 }
    };
    foreach (var target in swordTargets)
        swordHost.Map[(target.X, target.Y)] = target;
    var sword = NewMonster(swordHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(shape: MonsterTargetShape.SwordWide, groupRange: 1) }
        });
    sword.SetTarget(swordTargets[0]);
    Check(sword.AttackTarget(), "SwordWide attack");
    Check(swordTargets.All(t => t.DamageCalls.Count == 1), "SwordWide default offsets 7, 1, 2 cover four rays");

    var dir8Host = new FakeHost();
    var dir8Primary = new MonsterTarget { X = 10, Y = 11 };
    var dir8Dead = new MonsterTarget { X = 11, Y = 10, IsDead = true };
    dir8Host.Map[(11, 10)] = dir8Dead;
    var dir8 = NewMonster(dir8Host,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(shape: MonsterTargetShape.Direction8, groupRange: 1) }
        });
    dir8.SetTarget(dir8Primary);
    dir8.AttackTarget();
    Equal(1, dir8Dead.DamageCalls.Count, "Dir8 has no explicit alive filter after host lookup");

    var dir16Host = new FakeHost();
    var dir16Primary = new MonsterTarget { X = 10, Y = 11 };
    var dir16Duplicate = new MonsterTarget { X = 11, Y = 10 };
    var dir16Extended = new MonsterTarget { X = 12, Y = 11 };
    dir16Host.Map[(11, 10)] = dir16Duplicate;
    dir16Host.Map[(12, 11)] = dir16Extended;
    var dir16 = NewMonster(dir16Host,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(shape: MonsterTargetShape.Direction16, groupRange: 3) }
        });
    dir16.SetTarget(dir16Primary);
    dir16.AttackTarget();
    Equal(1, dir16Duplicate.DamageCalls.Count, "Dir16 deduplicates extended hit against standard rays");
    Equal(1, dir16Extended.DamageCalls.Count, "Dir16 extended non-standard coordinate");
}

// SingleAttack routes, ignore-defense behavior, damage pipeline, absorption, accuracy, and narrowing.
{
    foreach (var canClose in new[] { false, true })
    {
        var physicalHost = new FakeHost { CanCloseDefenseValue = canClose };
        var physicalTarget = new MonsterTarget { X = 11, Y = 10, HitDamage = 10, MagicDamage = 10 };
        var physical = NewMonster(physicalHost,
            new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack(ignoreDefense: true) } });
        physical.SetTarget(physicalTarget);
        physical.AttackTarget();
        Equal((true, 4), physicalTarget.HitCalls.Single(), "physical ignore/close always uses shield mode 4");

        var magicHost = new FakeHost { CanCloseDefenseValue = canClose };
        var magicTarget = new MonsterTarget { X = 11, Y = 10, HitDamage = 10, MagicDamage = 10 };
        var magic = NewMonster(magicHost,
            new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack(kind: MonsterPowerKind.Magic, ignoreDefense: true) } });
        magic.SetTarget(magicTarget);
        magic.AttackTarget();
        Equal((false, canClose ? 1 : 0), magicTarget.MagicCalls.Single(),
            "magic route ignores AttackIgnoreDefence and only close-defense changes shield mode");
    }

    var pipelineHost = new FakeHost();
    var pipelineEffects = Effects(
        (5, new MonsterAdditionalEffect(true, 1, 50)),
        (6, new MonsterAdditionalEffect(true, 1, 50)));
    var pipeline = NewMonster(pipelineHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[] { OneAttack(delay: 150, effects: pipelineEffects) }
        });
    pipeline.Hp = -1;
    pipeline.MaxHp = -1;
    pipeline.Mp = 98;
    pipeline.MaxMp = 100;
    var pipelineTarget = new MonsterTarget
    {
        X = 11,
        Y = 10,
        Hp = 10,
        MaxHp = 100,
        Mp = 1,
        MaxMp = 100,
        SpeedPoint = 1,
        HitDamage = 5,
        Rebound = 3
    };
    pipeline.SetTarget(pipelineTarget);
    Check(pipeline.AttackTarget(), "damage pipeline attack");
    Equal(-1, pipeline.Hp, "HP leech clamps to LongWord MaxHP and narrows to -1");
    Equal(99, pipeline.Mp, "MP leech banker's rounding 2.5 -> 2, clamp by target MP");
    Equal(0, pipelineTarget.Mp, "target MP drained by actual transferred amount");
    Equal(50, pipelineTarget.HealthDelays.Single(), "HealthSpellChanged delay is AttackDelay - 100");
    Equal(5, pipelineTarget.Delayed.Single().Damage, "delayed struck damage");
    Equal("1", pipelineTarget.Delayed.Single().Effect, "physical attack effect string");
    Equal(150, pipelineTarget.Delayed.Single().Delay, "delayed struck delay");
    Equal(3, pipelineTarget.Rebounds.Single(), "rebound callback");
    var healthMessage = pipelineHost.References.Single(r => r.Message == 20065);
    Equal(2, healthMessage.P1, "RM_HEALTHSPELLCHANGED wParam is 2");
    Check(pipelineHost.RandomRecords.Take(5).SequenceEqual(new[]
    {
        new RandomRecord(100, 0),
        new RandomRecord(11, 0),
        new RandomRecord(1, 0),
        new RandomRecord(1, 0),
        new RandomRecord(1, 0)
    }), "RNG order: rate, power, HP leech, MP leech, accuracy");

    var zeroHost = new FakeHost { ProperCount = 1 };
    var zeroPrimary = new MonsterTarget { X = 10, Y = 11, HitDamage = 0 };
    var zeroSecondary = new MonsterTarget { X = 11, Y = 10, HitDamage = 0 };
    zeroHost.Nearest = new ICustomMonsterTarget[] { zeroPrimary, zeroSecondary };
    var zeroEffects = Effects(
        (0, new MonsterAdditionalEffect(true, 1, 2) { Value = 7 }),
        (4, new MonsterAdditionalEffect(true, 1, 1)));
    var zeroDamage = NewMonster(zeroHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[]
            {
                OneAttack(shape: MonsterTargetShape.Group, groupRange: 2, effects: zeroEffects)
            }
        });
    zeroDamage.SetTarget(zeroPrimary);
    Check(zeroDamage.AttackTarget(), "selected attack remains consumed even when damage is zero");
    Equal(1, zeroHost.PushRecords.Single().Targets.Count,
        "non-primary accepted target enters secondary list; primary is excluded");
    Equal(2, zeroPrimary.Statuses.Count + zeroSecondary.Statuses.Count, "additional effects still run at zero damage");
    Equal(0, zeroPrimary.Delayed.Count + zeroSecondary.Delayed.Count, "zero initial damage skips delayed message");
    Equal(0, zeroPrimary.Rebounds.Count + zeroSecondary.Rebounds.Count, "zero initial damage skips rebound");

    var accuracyHost = new FakeHost();
    var accuracy = NewMonster(accuracyHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack() } });
    accuracy.HitPoint = 0;
    var accuracyTarget = new MonsterTarget
    {
        X = 11,
        Y = 10,
        SpeedPoint = 0x10000,
        HitDamage = 10
    };
    accuracy.SetTarget(accuracyTarget);
    Check(accuracy.AttackTarget(), "accuracy-zero attack consumed");
    Check(accuracyHost.RandomRecords.Any(r => r.Bound == 0), "target speed point narrows through Word before Random");
    Equal(0, accuracyTarget.DamageCalls.Count, "missed accuracy skips StruckDamage");
    Equal(0, accuracyTarget.Delayed.Single().Damage, "zeroed damage still sends delayed message");
    Equal(1, accuracyTarget.ReboundChecks.Count, "zeroed damage still asks rebound power");

    var absorbHost = new FakeHost();
    var absorb = NewMonster(absorbHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack() } });
    var absorbTarget = new MonsterTarget
    {
        X = 11,
        Y = 10,
        Race = 256,
        SpeedPoint = 1,
        HitDamage = 10,
        DamageAbsorbPoints = 100,
        DamageAbsorbRate = 500,
        DamageAbsorbProbability = 100
    };
    absorb.SetTarget(absorbTarget);
    absorb.AttackTarget();
    Equal(1, absorbTarget.ConfiguredAbsorbCalls, "race 256 narrows to player and uses configured absorption");
    Equal(2, absorbHost.RandomRecords.Count(r => r.Bound == 100),
        "attack rate and point absorption probability each roll Random(100)");
    Equal(5, absorbTarget.DamageCalls.Single().Damage, "point absorption rounds 50% damage");
    Equal(95, absorbTarget.DamageAbsorbPoints, "absorb points decrement");

    var noAbsorbHost = new FakeHost();
    var noAbsorb = NewMonster(noAbsorbHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack() } });
    var noAbsorbTarget = new MonsterTarget
    {
        X = 11,
        Y = 10,
        Race = 80,
        SpeedPoint = 1,
        HitDamage = 10,
        DamageAbsorbPoints = 100,
        DamageAbsorbRate = 500,
        DamageAbsorbProbability = 100
    };
    noAbsorb.SetTarget(noAbsorbTarget);
    noAbsorb.AttackTarget();
    Equal(0, noAbsorbTarget.ConfiguredAbsorbCalls, "non-smart race skips configured absorption");
    Equal(1, noAbsorbHost.RandomRecords.Count(r => r.Bound == 100),
        "non-smart race consumes only the attack rate Random(100)");

    var narrowHost = new FakeHost();
    var narrowEffects = Effects(
        (0, new MonsterAdditionalEffect(true, 256, 1)),
        (10, new MonsterAdditionalEffect(true, 1, 65536)));
    var narrow = NewMonster(narrowHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack(effects: narrowEffects) } });
    var narrowTarget = new MonsterTarget { X = 11, Y = 10, SpeedPoint = 1, HitDamage = 10 };
    narrow.SetTarget(narrowTarget);
    narrow.AttackTarget();
    Check(narrowHost.RandomRecords.Any(r => r.Bound == 0), "Rate 256 narrows to Byte zero before Random");
    Equal(1, narrowTarget.Statuses.Count, "Rate zero always rolls zero and green poison applies");
    Check(!narrowTarget.Statuses.Any(s => s.Status == MonsterStatus.ForeverFrozen),
        "Duration 65536 narrows to Word zero and skips status");

    var foreverHost = new FakeHost();
    var foreverEffects = Effects((10, new MonsterAdditionalEffect(true, 1, 2)));
    var forever = NewMonster(foreverHost,
        new CustomMonsterRuntimeConfig { Attacks = new[] { OneAttack(effects: foreverEffects) } });
    var foreverTarget = new MonsterTarget
    {
        X = 11,
        Y = 10,
        SpeedPoint = 1,
        UnForeverFrozen = true,
        ForeverFrozenResistance = 100
    };
    forever.SetTarget(foreverTarget);
    forever.AttackTarget();
    Equal(0, foreverTarget.Statuses.Count, "unsigned resistance comparison blocks equal roll");
    Check(foreverHost.RandomRecords.Any(r => r.Bound == 100), "resistance roll uses 100");
    Equal(1, foreverHost.RandomRecords.Count(r => r.Bound == 1), "blocked resistance short-circuits effect roll");

    var callbackHost = new FakeHost();
    var callbackEffects = Effects(
        (4, new MonsterAdditionalEffect(true, 1, 1)),
        (5, new MonsterAdditionalEffect(true, 1, 10)),
        (11, new MonsterAdditionalEffect(true, 1, 2)));
    var callback = NewMonster(callbackHost,
        new CustomMonsterRuntimeConfig
        {
            Attacks = new[]
            {
                OneAttack(effects: callbackEffects, moveTarget: true, moveTargetRate: 100)
            }
        });
    var callbackTarget = new MonsterTarget(callbackHost)
    {
        X = 11, Y = 10, Race = 256, Level = 9, SpeedPoint = 1, HitDamage = 10
    };
    callback.SetTarget(callbackTarget);
    Check(callback.AttackTarget(), "ordered callback attack");
    var expectedOrder = new[]
    {
        "HitDamage", "AbilityPower", "AttackerElement", "DamageRate", "NextDamage",
        "ConfiguredAbsorb", "TargetDamage", "DelayedDamage", "ReboundCheck",
        "Imprison", "AttackAnimation", "Push", "MoveTarget", "Reference:20065"
    };
    var actualRelevant = callbackHost.Order.Where(item => expectedOrder.Contains(item)).Distinct().ToArray();
    Check(expectedOrder.SequenceEqual(actualRelevant),
        $"callback ordering expected {string.Join(',', expectedOrder)}, got {string.Join(',', actualRelevant)}");
    Equal(2000, callbackHost.ImprisonRecords.Single().Duration, "imprison Word seconds * 1000");
    Equal(3, callbackHost.ImprisonRecords.Single().Range, "imprison range");
    Equal(new MonsterPosition(11, 10), callbackHost.MoveTargets.Single().Position, "MoveTarget front cell");
    Equal(1, callbackTarget.DamageCalls.Count, "callback setup hit once");
    callback.AttackTarget();
    Equal(1, callbackTarget.DamageCalls.Count, "hit timestamp suppresses immediate re-entry");
}

// IsProperTarget override, base ordering, and slave guard narrowing.
{
    Check(CustomMonster.IsRace155ProperTarget(364, 0), "race 155 target race narrows to 108");
    Check(CustomMonster.IsRace155ProperTarget(410, 412), "race 155/154 and image/156 narrow through Byte");
    Check(!CustomMonster.IsRace155ProperTarget(154, 0), "race 154 requires image 156");

    var host = new FakeHost { BaseProperValue = true, SlaveAllowed = false };
    var race155 = NewMonster(host, new CustomMonsterRuntimeConfig { Race = 155 });
    Check(race155.IsProperTarget(new MonsterTarget { Race = 364 }), "race 155 override bypasses base");
    Equal(0, host.BaseProperCalls, "race 155 does not call inherited predicate");
    Check(!race155.IsProperTarget(null), "null target still rejected");

    host = new FakeHost { BaseProperValue = false, SlaveAllowed = false };
    var guarded = NewMonster(host, new CustomMonsterRuntimeConfig { Race = 80 });
    guarded.Master = new MonsterTarget { Race = 256 };
    Check(!guarded.IsProperTarget(new MonsterTarget { Race = 257 }), "base predicate evaluated before slave guard");
    Equal(0, host.SlaveMayAttackCalls, "false base predicate short-circuits slave guard");

    host.BaseProperValue = true;
    Check(!guarded.IsProperTarget(new MonsterTarget { Race = 257 }), "race 256/257 narrow to player/hero for slave guard");
    Equal(1, host.SlaveMayAttackCalls, "slave guard called after true base");

    host.ResetSlaveMayAttackCalls();
    var lowRace = NewMonster(host, new CustomMonsterRuntimeConfig { Race = 49 });
    lowRace.Master = new MonsterTarget { Race = 0 };
    Check(lowRace.IsProperTarget(new MonsterTarget { Race = 0 }), "race 49 skips slave guard");
    Equal(0, host.SlaveMayAttackCalls, "race >= 50 gate");

    var wrappedRace = NewMonster(host, new CustomMonsterRuntimeConfig { Race = 256 });
    wrappedRace.Master = new MonsterTarget { Race = 0 };
    wrappedRace.IsProperTarget(new MonsterTarget { Race = 0 });
    Equal(0, host.SlaveMayAttackCalls, "actor race 256 narrows to zero and skips >= 50 guard");
}

Console.WriteLine(
    "Wave 39/035 ObjCustomMon config, inheritance, target, timing, effects, area, protection, and narrowing checks passed.");

sealed record RandomRecord(int Bound, int Result);
sealed record ReferenceRecord(int Message, int P1, int P2, int P3, string Text);
sealed record NearQuery((int X, int Y, int Range) PositionRange, string Legend);
sealed record TargetPositionRecord(int X, int Y, MonsterPosition Position);
sealed record BasicRecord(ICustomMonsterTarget Target, int Direction, int AttackNumber);
sealed record ImprisonRecord(ICustomMonsterTarget Primary, IReadOnlyList<ICustomMonsterTarget> Targets, int Duration, int Range);
sealed record PushRecord(IReadOnlyList<ICustomMonsterTarget> Targets, int Range, bool HighLevel);
sealed record MoveTargetRecord(ICustomMonsterTarget Target, MonsterPosition Position);
sealed record DelayedRecord(int Damage, int Hp, int MaxHp, int AttackNumber, string Effect, int Delay);
sealed record StatusRecord(MonsterStatus Status, int Duration, int Value);
sealed record SpaceMoveRecord(MonsterPosition Position);

class FakeHost : ICustomMonsterHost, ICustomMonsterAiHost, ICustomMonsterInheritedStateHost
{
    private uint _now = 3_000;
    private readonly Queue<uint> _tickQueue = new();

    public uint Now
    {
        get
        {
            TickReads++;
            return _tickQueue.Count > 0 ? _tickQueue.Dequeue() : _now;
        }
        set => _now = value;
    }

    public int TickReads { get; private set; }
    public uint TickCount => Now;
    public int MagicAttackRange { get; set; } = 8;
    public bool DoNotAttackOfflinePlayers { get; set; }
    public List<RandomRecord> RandomRecords { get; } = new();
    public Queue<int> RandomValues { get; } = new();
    public Dictionary<(int X, int Y), ICustomMonsterTarget> Map { get; } = new();
    public IReadOnlyList<ICustomMonsterTarget> Nearest { get; set; } = Array.Empty<ICustomMonsterTarget>();
    public List<NearQuery> NearQueries { get; } = new();
    public int ProperCount { get; set; } = 1;
    public List<(int X, int Y, int TargetCount)> CountCalls { get; } = new();
    public IReadOnlyList<int> WideAttackOffsets { get; set; } = new[] { 7, 1, 2 };
    public List<(int X, int Y, int Direction, int Distance)> PositionQueries { get; } = new();
    public bool BaseProperValue { get; set; } = true;
    public Func<CustomMonster, ICustomMonsterTarget, bool>? BaseProper { get; set; }
    public int BaseProperCalls { get; private set; }
    public bool IsSameMapValue { get; set; } = true;
    public bool CanCloseDefenseValue { get; set; }
    public bool AiAnimal { get; set; }
    public bool AiSlaveRelaxed { get; set; }
    public bool AiCanMove { get; set; } = true;
    public bool SlaveAllowed { get; set; } = true;
    public int SlaveMayAttackCalls { get; private set; }
    public void ResetSlaveMayAttackCalls() => SlaveMayAttackCalls = 0;
    public uint InheritedHitTick { get; set; }
    public int InheritedHitDelay { get; set; }
    public uint LastSearchAssignedNow { get; private set; }
    public Action<CustomMonster, int, int, int, int, string>? OnReference { get; set; }
    public List<string> Order { get; } = new();
    public List<ReferenceRecord> References { get; } = new();
    public List<int> AttackAnimations { get; } = new();
    public List<(ICustomMonsterTarget Target, MonsterPosition Position)> MoveTargets { get; } = new();
    public int SearchCalls { get; private set; }
    public int BaseRunCalls { get; private set; }
    public int MissionRuns { get; private set; }
    public int DeleteCalls { get; private set; }
    public int Callbacks { get; private set; }
    public int DigUpNearbyCalls { get; private set; }
    public int DigUpNearbyRange { get; private set; }
    public List<ImprisonRecord> ImprisonRecords { get; } = new();
    public List<PushRecord> PushRecords { get; } = new();
    public List<TargetPositionRecord> TargetPositions { get; } = new();
    public List<BasicRecord> BasicRecords { get; } = new();
    public int BasicCalls => BasicRecords.Count;

    public void ResetTickReads(params uint[] values)
    {
        TickReads = 0;
        _tickQueue.Clear();
        foreach (var value in values)
            _tickQueue.Enqueue(value);
    }

    public void ResetOrder()
    {
        Order.Clear();
        RandomRecords.Clear();
    }

    public virtual int NextRandom(int exclusiveUpperBound)
    {
        var result = exclusiveUpperBound > 0 && RandomValues.Count > 0 ? RandomValues.Dequeue() : 0;
        if (exclusiveUpperBound <= 0)
            result = 0;
        RandomRecords.Add(new RandomRecord(exclusiveUpperBound, result));
        return result;
    }

    public IReadOnlyList<ICustomMonsterTarget> GetObjectsNear(int x, int y, int range)
    {
        NearQueries.Add(new NearQuery((x, y, range), $"x={x};y={y};range={range}"));
        Callbacks++;
        return Nearest;
    }

    public int CountProperTargetsNear(CustomMonster monster, int x, int y, int range)
    {
        Order.Add("count");
        CountCalls.Add((x, y, ProperCount));
        Callbacks++;
        return ProperCount;
    }

    public ICustomMonsterTarget? GetObjectAt(int x, int y) =>
        Map.TryGetValue((x, y), out var target) ? target : null;

    public bool TryGetPosition(int x, int y, int direction, int distance, out MonsterPosition position)
    {
        PositionQueries.Add((x, y, direction, distance));
        var nx = x;
        var ny = y;
        const int width = 10_000;
        const int height = 10_000;
        switch (direction)
        {
            case 0: if (ny > distance - 1) ny -= distance; break;
            case 1: if (nx < width - distance && ny > distance - 1) { nx += distance; ny -= distance; } break;
            case 2: if (nx < width - distance) nx += distance; break;
            case 3: if (nx < width - distance && ny < height - distance) { nx += distance; ny += distance; } break;
            case 4: if (ny < height - distance) ny += distance; break;
            case 5: if (nx > distance - 1 && ny < height - distance) { nx -= distance; ny += distance; } break;
            case 6: if (nx > distance - 1) nx -= distance; break;
            case 7: if (nx > distance - 1 && ny > distance - 1) { nx -= distance; ny -= distance; } break;
        }
        position = new MonsterPosition(nx, ny);
        return nx != x || ny != y;
    }

    public virtual bool IsProperTarget(CustomMonster attacker, ICustomMonsterTarget target) => true;

    public virtual bool IsBaseProperTarget(CustomMonster attacker, ICustomMonsterTarget target)
    {
        BaseProperCalls++;
        Order.Add("base-proper");
        return BaseProper?.Invoke(attacker, target) ?? BaseProperValue;
    }

    public bool IsSameMap(ICustomMonsterTarget target) => IsSameMapValue;
    public bool CanWalk(int x, int y) => true;
    public bool MoveTo(CustomMonster monster, int x, int y) => true;

    public void SetTargetPosition(CustomMonster monster, int x, int y)
    {
        TargetPositions.Add(new TargetPositionRecord(x, y, new MonsterPosition(x, y)));
        Order.Add("SetTargetPosition");
    }

    public void DeleteTarget(CustomMonster monster)
    {
        DeleteCalls++;
        Order.Add("DeleteTarget");
    }

    public void SendReferenceMessage(CustomMonster monster, int message, int p1, int p2, int p3, string text)
    {
        Order.Add($"Reference:{message}");
        References.Add(new ReferenceRecord(message, p1, p2, p3, text));
        OnReference?.Invoke(monster, message, p1, p2, p3, text);
    }

    public void SendAttackAnimation(CustomMonster monster, int attackIndexOneBased, int direction)
    {
        Order.Add("AttackAnimation");
        AttackAnimations.Add(attackIndexOneBased);
    }

    public void MoveTarget(ICustomMonsterTarget target, int x, int y)
    {
        Order.Add("MoveTarget");
        MoveTargets.Add((target, new MonsterPosition(x, y)));
    }

    public void SearchTarget(CustomMonster monster)
    {
        SearchCalls++;
        LastSearchAssignedNow = _now;
        Order.Add("SearchTarget");
    }

    public void RunBase(CustomMonster monster)
    {
        BaseRunCalls++;
        Order.Add("RunBase");
    }

    public void RunMissionMonster(CustomMonster monster)
    {
        MissionRuns++;
        Order.Add("RunMission");
    }

    public void SchedulePersistentEffect(CustomMonster monster, int x, int y, int durationMilliseconds,
        int power, int attackIndex, int intervalMilliseconds, bool ignoreDefense) =>
        Order.Add("PersistentEffect");

    public void Imprison(ICustomMonsterTarget primary, IReadOnlyList<ICustomMonsterTarget> targets,
        int durationMilliseconds, int range)
    {
        Order.Add("Imprison");
        ImprisonRecords.Add(new ImprisonRecord(primary, targets, durationMilliseconds, range));
    }

    public int ApplyAttackerElementBonus(CustomMonster monster, int damage)
    {
        Order.Add("AttackerElement");
        return damage;
    }

    public int ApplyDamageRateBonus(CustomMonster monster, ICustomMonsterTarget target, int damage)
    {
        Order.Add("DamageRate");
        return damage;
    }

    public int ApplyNextDamageModifier(CustomMonster monster, int damage)
    {
        Order.Add("NextDamage");
        return damage;
    }

    public bool CanCloseDefense(CustomMonster monster)
    {
        Order.Add("CanCloseDefense");
        return CanCloseDefenseValue;
    }

    public bool SlaveMayAttack(CustomMonster monster, ICustomMonsterTarget target)
    {
        SlaveMayAttackCalls++;
        Order.Add("slave");
        return SlaveAllowed;
    }

    public bool HasCoolEye(CustomMonster monster) => false;

    public void DigUpNearbyStoneMonsters(CustomMonster monster, int range)
    {
        DigUpNearbyCalls++;
        DigUpNearbyRange = range;
        Order.Add("DigUpNearby");
    }

    public void PushTargets(CustomMonster monster, IReadOnlyList<ICustomMonsterTarget> targets,
        int range, bool canPushHigherLevel)
    {
        Order.Add("Push");
        PushRecords.Add(new PushRecord(targets.ToArray(), range, canPushHigherLevel));
    }

    public void TryTeleportRush(CustomMonster monster, ICustomMonsterTarget target, int distance) =>
        Order.Add("TeleportRush");

    public void BasicAttack(CustomMonster monster, ICustomMonsterTarget target, int direction, int attackNumber)
    {
        Order.Add("BasicAttack");
        BasicRecords.Add(new BasicRecord(target, direction, attackNumber));
    }

    public void DefaultRun(CustomMonster monster) => Order.Add("DefaultRun");
    public void DefaultWondering(CustomMonster monster) => Order.Add("DefaultWondering");
    public bool IsAnimal(CustomMonster monster) => AiAnimal;
    public bool IsSlaveRelaxed(ICustomMonsterTarget master) => AiSlaveRelaxed;
    public bool CanMove(CustomMonster monster) => AiCanMove;
    public uint HitTick => InheritedHitTick;
    public int HitDelay => InheritedHitDelay;
}

class ProtectionHost : FakeHost, ICustomMonsterProtectionHost, ICustomMonsterSpaceMoveHost
{
    public MonsterTarget Self { get; } = new MonsterTarget { X = 10, Y = 10 };
    public IReadOnlyList<ICustomMonsterTarget> Friends { get; set; } = Array.Empty<ICustomMonsterTarget>();
    public List<int> FriendRanges { get; } = new();
    public List<(ICustomMonsterTarget Target, ICustomMonsterTarget Friend, MonsterProtectionRuntimeConfig Config)> Applied { get; } = new();
    public List<SpaceMoveRecord> SpaceMoves { get; } = new();
    public ICustomMonsterTarget? Selected { get; private set; }
    public int FriendCalls => FriendRanges.Count;

    public ICustomMonsterTarget SelfTarget(CustomMonster monster) => Self;

    public IReadOnlyList<ICustomMonsterTarget> GetProperFriends(CustomMonster monster, int x, int y, int range)
    {
        Order.Add(x == monster.X && y == monster.Y ? "friends" : "affected");
        FriendRanges.Add(range);
        if (FriendRanges.Count == 1)
            return Friends;
        return Friends;
    }

    public void ApplyProtectionEffects(CustomMonster monster, ICustomMonsterTarget protectedTarget,
        ICustomMonsterTarget affectedFriend, MonsterProtectionRuntimeConfig protection)
    {
        Selected = protectedTarget;
        Applied.Add((protectedTarget, affectedFriend, protection));
        Order.Add("apply");
    }

    public void SpaceMove(CustomMonster monster, int x, int y)
    {
        Order.Add("SpaceMove");
        SpaceMoves.Add(new SpaceMoveRecord(new MonsterPosition(x, y)));
    }
}

sealed class MonsterTarget : ICustomMonsterTarget
{
    private readonly FakeHost? _host;

    public MonsterTarget(FakeHost? host = null) => _host = host;
    public int Race { get; set; } = 80;
    public int ImageType { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Level { get; set; } = 10;
    public int Hp { get; set; } = 100;
    public int MaxHp { get; set; } = 100;
    public int Mp { get; set; } = 100;
    public int MaxMp { get; set; } = 100;
    public int SpeedPoint { get; set; } = 1;
    public bool IsDead { get; set; }
    public bool IsGhost { get; set; }
    public bool IsHidden { get; set; }
    public bool IsOffline { get; set; }
    public bool IsStationary { get; set; }
    public bool IsPlayer { get; set; }
    public bool IsHero { get; set; }
    public bool UnPoison { get; set; }
    public bool UnParalysis { get; set; }
    public bool UnFrozen { get; set; }
    public bool UnWeb { get; set; }
    public bool UnForeverFrozen { get; set; }
    public int ForeverFrozenResistance { get; set; }
    public int DamageAbsorbPoints { get; set; }
    public int DamageAbsorbRate { get; set; }
    public int DamageAbsorbProbability { get; set; }
    public int HitDamage { get; set; } = 10;
    public int MagicDamage { get; set; } = 10;
    public int Rebound { get; set; }
    public Func<CustomMonster, int, int>? DamageOverride { get; set; }
    public List<(bool IgnoreDefense, int ShieldMode)> HitCalls { get; } = new();
    public List<(bool IgnoreDefense, int ShieldMode)> MagicCalls { get; } = new();
    public int CapturedPower { get; private set; }
    public List<(int Damage, int AttackNumber)> DamageCalls { get; } = new();
    public List<int> ConfiguredAbsorbDamage { get; set; } = new();
    public int ConfiguredAbsorbCalls => ConfiguredAbsorbDamage.Count;
    public List<DelayedRecord> Delayed { get; } = new();
    public List<int> Rebounds { get; } = new();
    public List<int> ReboundChecks { get; } = new();
    public List<int> HealthDelays { get; } = new();
    public List<StatusRecord> Statuses { get; } = new();

    private void Log(string value) => _host?.Order.Add(value);

    public int CalculateHitDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode)
    {
        CapturedPower = power;
        HitCalls.Add((ignoreDefense, shieldMode));
        Log("HitDamage");
        return HitDamage;
    }

    public int CalculateMagicDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode)
    {
        CapturedPower = power;
        MagicCalls.Add((ignoreDefense, shieldMode));
        Log("MagicDamage");
        return MagicDamage;
    }

    public int ApplyAbilityPower(int kind, int damage)
    {
        Log("AbilityPower");
        return damage;
    }

    public int AbsorbConfiguredDamage(string attackerName, int damage)
    {
        ConfiguredAbsorbDamage.Add(damage);
        Log("ConfiguredAbsorb");
        return damage;
    }

    public int CapDamage(int damage)
    {
        Log("CapDamage");
        return damage;
    }

    public int ApplyDamage(int damage, CustomMonster attacker, int attackNumber)
    {
        Log("TargetDamage");
        DamageCalls.Add((damage, attackNumber));
        if (DamageOverride is not null)
            return DamageOverride(attacker, damage);
        Hp -= damage;
        return damage;
    }

    public int GetDamageRebound(int damage)
    {
        Log("ReboundCheck");
        ReboundChecks.Add(damage);
        return damage > 0 ? Rebound : 0;
    }

    public void ApplyReboundDamage(int damage, CustomMonster? attacker, int attackNumber)
    {
        Log("ReboundApply");
        Rebounds.Add(damage);
    }

    public void ApplyStatus(MonsterStatus status, int durationMilliseconds, int value = 0)
    {
        Log("Status");
        Statuses.Add(new StatusRecord(status, durationMilliseconds, value));
    }

    public void HealthSpellChanged(int delayMilliseconds)
    {
        Log("HealthSpellChanged");
        HealthDelays.Add(delayMilliseconds);
    }

    public void SendDelayedDamage(CustomMonster attacker, int damage, int hp, int maxHp,
        int attackNumber, string effect, int delayMilliseconds)
    {
        Log("DelayedDamage");
        Delayed.Add(new DelayedRecord(damage, hp, maxHp, attackNumber, effect, delayMilliseconds));
    }
}
