using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Behavior-focused port of M2Engine/ObjCustomMon.pas. The Delphi class depends on the
/// TMonster/TBaseObject hierarchy, map storage, global settings, event manager and message
/// transport. Those dependencies are represented by ICustomMonsterHost and
/// ICustomMonsterTarget; an application adapter must bind the original engine services.
/// The source also contains a much larger animation, summon and imprisonment pipeline. This
/// port implements attack selection, area geometry, damage and status effects, stone reveal,
/// protected movement decisions, and opt-in dispatch for protection operations; engine-specific
/// friend selection and buff effects remain the responsibility of an optional host adapter.
/// </summary>
public readonly record struct MonsterPosition(int X, int Y);

public enum MonsterPowerKind
{
    Physical = 0,
    Magic = 1,
    Taoist = 2,
    FromJob = 3
}
public enum MonsterAttackMode { Near, Far }
public enum CustomMonsterOperationMode { Attack, Protect }
public enum MonsterTargetShape { Single, Group, Line, SwordWide, Direction8, Direction16 }
public enum MonsterMoveMode { Normal, Stationary, Protect }
public enum MonsterSpecialType { Normal, Stone, DigUp }
public enum MonsterStatus
{
    GreenPoison, RedPoison, Paralysis, Frozen, Web, ZeroArmor, ZeroMagicArmor, ForeverFrozen
}

/// <summary>Mirrors TAdditionalDamage: Rate is Byte and Duration/Time is Word.</summary>
public sealed record MonsterAdditionalEffect(bool Enabled = false, int Rate = 3, int Duration = 3)
{
    public int Value { get; init; } = 3;
}

/// <summary>Protection-mode fields from TMonsterServerConfig.</summary>
public sealed class MonsterProtectionRuntimeConfig
{
    public int TargetRange { get; init; } = 3;
    public int SelfRate { get; init; } = 50;
    public bool AddHp { get; init; }
    public int AddHpRate { get; init; }
    public int AddHpPercent { get; init; } = 50;
    public bool AddDefense { get; init; }
    public int AddDefenseRate { get; init; }
    public int AddDefensePercent { get; init; } = 100;
    public int AddDefenseSeconds { get; init; } = 60;
    public bool AddMagicDefense { get; init; }
    public int AddMagicDefenseRate { get; init; }
    public int AddMagicDefensePercent { get; init; } = 100;
    public int AddMagicDefenseSeconds { get; init; } = 60;
    public bool AddDc { get; init; }
    public int AddDcRate { get; init; }
    public int AddDcPercent { get; init; } = 10;
    public int AddDcSeconds { get; init; } = 10;
    public bool AddMc { get; init; }
    public int AddMcRate { get; init; }
    public int AddMcPercent { get; init; } = 10;
    public int AddMcSeconds { get; init; } = 10;
    public bool AddSc { get; init; }
    public int AddScRate { get; init; }
    public int AddScPercent { get; init; } = 10;
    public int AddScSeconds { get; init; } = 10;
}

/// <summary>Runtime projection of the Delphi TMonsterServerConfig used by this unit.</summary>
public sealed class MonsterAttackRuntimeConfig
{
    public bool Enabled { get; init; }
    public CustomMonsterOperationMode OperationMode { get; init; } = CustomMonsterOperationMode.Attack;
    public MonsterProtectionRuntimeConfig Protection { get; init; } = new();
    // Compatibility projection; Delphi gates exclusively on OperateMode.
    public bool IsAttackOperation { get; init; } = true;
    public int HpPercent { get; init; } = 101;
    public int Rate { get; init; } = 100;
    public int TargetCount { get; init; }
    public MonsterAttackMode Mode { get; init; } = MonsterAttackMode.Near;
    public MonsterTargetShape Shape { get; init; } = MonsterTargetShape.Single;
    public MonsterPowerKind PowerKind { get; init; } = MonsterPowerKind.Physical;
    public int PowerRate { get; init; } = 100;
    public int NearRange { get; init; } = 1;
    public int GroupRange { get; init; } = 2;
    public bool GroupAroundPrimaryTarget { get; init; }
    public int PowerIncreasePerTarget { get; init; }
    public bool IgnoreDefense { get; init; }
    public int DelayMilliseconds { get; init; } = 400;
    public bool TeleportRush { get; init; }
    public int TeleportDistance { get; init; } = 4;
    public bool CanPushHigherLevel { get; init; }
    public int ImprisonRange { get; init; } = 3;
    public bool MoveTarget { get; init; }
    public int MoveTargetRate { get; init; }
    public bool MoveHigherLevelTarget { get; init; }
    public IReadOnlyList<MonsterAdditionalEffect> AdditionalEffects { get; init; } = Array.Empty<MonsterAdditionalEffect>();
}

/// <summary>Runtime projection of TMonsterServerBaseConfig and its attack array.</summary>
public sealed class CustomMonsterRuntimeConfig
{
    public int Race { get; init; }
    public MonsterSpecialType Type { get; init; }
    public MonsterMoveMode MoveMode { get; init; }
    public int ViewRange { get; init; } = 8;
    public int LightRange { get; init; }
    public int ProtectRange { get; init; }
    public int MinimumAttackRange { get; init; } = 1;
    public bool NoAttack { get; init; }
    public IReadOnlyList<MonsterAttackRuntimeConfig> Attacks { get; init; } = Array.Empty<MonsterAttackRuntimeConfig>();
}

/// <summary>Minimal mutable actor surface required by the custom-monster combat port.</summary>
public interface ICustomMonsterTarget
{
    int Race { get; }
    int ImageType { get; }
    int X { get; set; }
    int Y { get; set; }
    int Level { get; }
    int Hp { get; set; }
    int MaxHp { get; }
    int Mp { get; set; }
    int MaxMp { get; }
    int SpeedPoint { get; }
    bool IsDead { get; }
    bool IsGhost { get; }
    bool IsHidden { get; }
    bool IsOffline { get; }
    bool IsStationary { get; }
    bool IsPlayer { get; }
    bool IsHero { get; }
    bool UnPoison { get; }
    bool UnParalysis { get; }
    bool UnFrozen { get; }
    bool UnWeb { get; }
    bool UnForeverFrozen { get; }
    int ForeverFrozenResistance { get; }
    int DamageAbsorbPoints { get; set; }
    int DamageAbsorbRate { get; }
    int DamageAbsorbProbability { get; }

    int CalculateHitDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode);
    int CalculateMagicDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode);
    int ApplyAbilityPower(int kind, int damage);
    int AbsorbConfiguredDamage(string attackerName, int damage);
    int CapDamage(int damage);
    int ApplyDamage(int damage, CustomMonster attacker, int attackNumber);
    int GetDamageRebound(int damage);
    void ApplyReboundDamage(int damage, CustomMonster? attacker, int attackNumber);
    void ApplyStatus(MonsterStatus status, int durationMilliseconds, int value = 0);
    void HealthSpellChanged(int delayMilliseconds);
    void SendDelayedDamage(CustomMonster attacker, int damage, int hp, int maxHp, int attackNumber, string effect, int delayMilliseconds);
}

/// <summary>
/// Adapter for map lookup, timing/randomness, damage hooks, status events, movement and network
/// messages. Random uses Delphi's Random(N) convention: values in [0,N); nonpositive N returns 0.
/// </summary>
public interface ICustomMonsterHost
{
    uint TickCount { get; }
    int MagicAttackRange { get; }
    bool DoNotAttackOfflinePlayers { get; }
    int NextRandom(int exclusiveUpperBound);
    IReadOnlyList<ICustomMonsterTarget> GetObjectsNear(int x, int y, int range);
    int CountProperTargetsNear(CustomMonster monster, int x, int y, int range);
    IReadOnlyList<int> WideAttackOffsets { get; }
    ICustomMonsterTarget? GetObjectAt(int x, int y);
    bool TryGetPosition(int x, int y, int direction, int distance, out MonsterPosition position);
    bool IsProperTarget(CustomMonster attacker, ICustomMonsterTarget target);
    bool IsBaseProperTarget(CustomMonster attacker, ICustomMonsterTarget target);
    bool IsSameMap(ICustomMonsterTarget target);
    bool CanWalk(int x, int y);
    bool MoveTo(CustomMonster monster, int x, int y);
    void SetTargetPosition(CustomMonster monster, int x, int y);
    void DeleteTarget(CustomMonster monster);
    void SendReferenceMessage(CustomMonster monster, int message, int p1, int p2, int p3, string text);
    void SendAttackAnimation(CustomMonster monster, int attackIndexOneBased, int direction);
    void MoveTarget(ICustomMonsterTarget target, int x, int y);
    void SearchTarget(CustomMonster monster);
    void RunBase(CustomMonster monster);
    void RunMissionMonster(CustomMonster monster);
    void SchedulePersistentEffect(CustomMonster monster, int x, int y, int durationMilliseconds,
        int power, int attackIndex, int intervalMilliseconds, bool ignoreDefense);
    void Imprison(ICustomMonsterTarget primary, IReadOnlyList<ICustomMonsterTarget> targets,
        int durationMilliseconds, int range);
    int ApplyAttackerElementBonus(CustomMonster monster, int damage);
    int ApplyDamageRateBonus(CustomMonster monster, ICustomMonsterTarget target, int damage);
    int ApplyNextDamageModifier(CustomMonster monster, int damage);
    bool CanCloseDefense(CustomMonster monster);
    bool SlaveMayAttack(CustomMonster monster, ICustomMonsterTarget target);
    bool HasCoolEye(CustomMonster monster);
    void DigUpNearbyStoneMonsters(CustomMonster monster, int range);
    void PushTargets(CustomMonster monster, IReadOnlyList<ICustomMonsterTarget> targets, int range, bool canPushHigherLevel);
    void TryTeleportRush(CustomMonster monster, ICustomMonsterTarget target, int distance);
    void BasicAttack(CustomMonster monster, ICustomMonsterTarget target, int direction, int attackNumber);
    void DefaultRun(CustomMonster monster);
    void DefaultWondering(CustomMonster monster);
}

/// <summary>
/// Optional adapter capability for source protection-mode targeting and buffs. It is separate
/// from ICustomMonsterHost so existing adapters can keep their current implementation unchanged.
/// The host supplies the engine-specific friend relation and applies each configured effect.
/// </summary>
public interface ICustomMonsterProtectionHost
{
    ICustomMonsterTarget SelfTarget(CustomMonster monster);
    IReadOnlyList<ICustomMonsterTarget> GetProperFriends(CustomMonster monster, int x, int y, int range);
    void ApplyProtectionEffects(CustomMonster monster, ICustomMonsterTarget protectedTarget,
        ICustomMonsterTarget affectedFriend, MonsterProtectionRuntimeConfig protection);
}

/// <summary>
/// Optional facts owned by the inherited actor. Delphi checks m_boAnimal before
/// SearchTarget and m_Master.m_boSlaveRelax before invoking the search.
/// </summary>
public interface ICustomMonsterAiHost
{
    bool IsAnimal(CustomMonster monster);
    bool IsSlaveRelaxed(ICustomMonsterTarget master);
    bool CanMove(CustomMonster monster);
}

/// <summary>
/// Optional damage/map service for the protect-mode SpaceMove in
/// ObjCustomMon.pas:1013. Existing adapters retain the SetTargetPosition fallback.
/// </summary>
public interface ICustomMonsterSpaceMoveHost
{
    void SpaceMove(CustomMonster monster, int x, int y);
}

/// <summary>
/// Optional inherited TAnimalObject state. The source constructor starts its hit timestamp at
/// MyGetTickCount and sets the initial hit delay to -Random(3000). Existing adapters keep the
/// legacy zero defaults unless they implement this capability.
/// </summary>
public interface ICustomMonsterInheritedStateHost
{
    uint HitTick { get; }
    int HitDelay { get; }
}

/// <summary>Custom monster combat and AI state, independent of the Delphi object layout.</summary>
public sealed class CustomMonster
{
    public const int AttackConfigurationCount = 6;
    private static readonly MonsterAttackRuntimeConfig DefaultFallbackAttack = new();
    private static readonly int[] DefaultWideAttackOffsets = { 7, 1, 2 };

    private readonly ICustomMonsterHost _host;
    private int _attackIndex = -1;
    private uint _lastHitTick;
    private uint _lastSearchTick;
    private uint _lastRunTick;
    private int _hitDelay;
    private int _targetX = -1;
    private int _targetY;
    private byte _direction = 4;
    private byte _imageType;
    private ushort _hitPoint = 5;

    public CustomMonster(ICustomMonsterHost host, CustomMonsterRuntimeConfig config, int x, int y,
        int protectX, int protectY, int level, int dcMin, int dcMax, int mcMin = 1, int mcMax = 2, int scMin = 1, int scMax = 2)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Config = config ?? throw new ArgumentNullException(nameof(config));
        X = x; Y = y; ProtectPoint = new(protectX, protectY); Level = level;
        DcMin = dcMin; DcMax = dcMax; McMin = mcMin; McMax = mcMax; ScMin = scMin; ScMax = scMax;
        Hp = 15; MaxHp = 15; Mp = 15; MaxMp = 15;
        StoneMode = config.Type == MonsterSpecialType.Stone;
        FixedHideMode = config.Type == MonsterSpecialType.DigUp;
        ViewRange = unchecked((byte)config.ViewRange);
        LightRange = unchecked((byte)config.LightRange);
        if (host is ICustomMonsterInheritedStateHost inheritedState)
        {
            _lastHitTick = inheritedState.HitTick;
            _hitDelay = inheritedState.HitDelay;
        }
        _lastSearchTick = host.TickCount;
        _lastRunTick = host.TickCount;
    }

    public CustomMonsterRuntimeConfig Config { get; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Level { get; }
    public int DcMin { get; }
    public int DcMax { get; }
    public int McMin { get; }
    public int McMax { get; }
    public int ScMin { get; }
    public int ScMax { get; }
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public int Mp { get; set; }
    public int MaxMp { get; set; }
    public int HitPoint { get => _hitPoint; set => _hitPoint = unchecked((ushort)value); }
    public int NextHitMilliseconds { get; set; } = 2000;
    public int ViewRange { get; set; }
    public int LightRange { get; }
    public int Direction { get => _direction; set => _direction = unchecked((byte)value); }
    public int Race => unchecked((byte)Config.Race);
    public int ImageType { get => _imageType; set => _imageType = unchecked((byte)value); }
    public uint LastRunTick => _lastRunTick;
    public MonsterPosition ProtectPoint { get; }
    public ICustomMonsterTarget? Master { get; set; }
    public ICustomMonsterTarget? Target { get; private set; }
    public bool IsDead { get; set; }
    public bool IsGhost { get; set; }
    public bool StoneMode { get; private set; }
    public bool FixedHideMode { get; private set; }
    public bool IsHidden { get; set; }
    public bool IsImprisoned { get; set; }
    public bool HolySeizeMode { get; set; }
    public bool CanCloseDefenseValue { get; set; }
    public string Name { get; set; } = string.Empty;
    public int AttackIndex => _attackIndex;

    public int GetAttackPower()
    {
        var kind = ValidAttackIndex ? Config.Attacks[_attackIndex].PowerKind : MonsterPowerKind.Physical;
        var (minimum, maximum) = kind switch
        {
            MonsterPowerKind.Magic => (McMin, McMax),
            MonsterPowerKind.Taoist => (ScMin, ScMax),
            _ => (DcMin, DcMax)
        };
        // TBaseObject.GetAttackPower uses Random(nPower + 1), then clamps the
        // Int64 sum first to zero and then to High(Integer).
        var span = Math.Max(unchecked(maximum - minimum), 1);
        var offset = _host.NextRandom(unchecked(span + 1));
        var value = (long)minimum + offset;
        if (value < 0)
            return 0;
        if (value > int.MaxValue)
            return int.MaxValue;
        return (int)value;
    }

    private int ConfiguredAttackCount => Math.Min(Config.Attacks.Count, AttackConfigurationCount);
    private bool ValidAttackIndex => _attackIndex >= 0 && _attackIndex < ConfiguredAttackCount;
    private MonsterAttackRuntimeConfig FallbackAttack =>
        Config.Attacks.Count > AttackConfigurationCount - 1
            ? Config.Attacks[AttackConfigurationCount - 1]
            : DefaultFallbackAttack;

    public void SetTarget(ICustomMonsterTarget? target) => Target = target;

    /// <summary>Wake this monster and, for stone mode, nearby stone-mode custom monsters.</summary>
    public void DigUp()
    {
        if (Config.Type == MonsterSpecialType.DigUp && FixedHideMode)
            FixedHideMode = false;
        _host.SendReferenceMessage(this, CustomMonsterMessages.DigUp, Direction, X, Y, string.Empty);
        if (Config.Type == MonsterSpecialType.Stone && StoneMode)
            StoneMode = false;
        _lastRunTick = unchecked(_host.TickCount + 800);
        _lastHitTick = unchecked(_host.TickCount + 800);
    }

    public void DigUpNearby()
    {
        DigUp();
        _host.DigUpNearbyStoneMonsters(this, 7);
    }

    /// <summary>One tick of the source class's high-level behavior, with map services supplied by the host.</summary>
    public void Run()
    {
        if (Race == 155 && Master is not null && !_host.IsSameMap(Master))
        {
            IsGhost = true;
            _host.DeleteTarget(this);
            return;
        }

        // RC_BOX2 is a script-trigger monster, not an autonomous actor.
        if (Race == 159)
            return;

        var aiHost = _host as ICustomMonsterAiHost;
        var canRun = !IsDead && !IsGhost && (aiHost is null || aiHost.CanMove(this));
        if (canRun)
        {
            if (StoneMode || FixedHideMode)
            {
                foreach (var candidate in _host.GetObjectsNear(X, Y, 2))
                {
                    if (!candidate.IsDead && IsProperTarget(candidate) &&
                        (!candidate.IsHidden || _host.HasCoolEye(this)))
                    {
                        DigUpNearby();
                        break;
                    }
                }
            }
            else
            {
                // TBaseObject initializes m_boAnimal to False; only an adapter can expose
                // the game-specific flag when it has been changed elsewhere.
                var isAnimal = aiHost is not null && aiHost.IsAnimal(this);
                // Delphi explicitly lets mission monsters (race 154) run this search block
                // even though animal monsters normally skip it.
                if (!isAnimal || Race == 154)
                {
                    if (Elapsed(_lastSearchTick, _host.TickCount) > 8_000 ||
                        (Elapsed(_lastSearchTick, _host.TickCount) > 1_000 && Target is null))
                    {
                        var slaveRelaxed = Master is not null && aiHost is not null &&
                                           aiHost.IsSlaveRelaxed(Master);
                        if (!slaveRelaxed)
                        {
                            _host.SearchTarget(this);
                            _lastSearchTick = _host.TickCount;
                        }
                    }
                }
            }
        }

        if (Race == 154)
        {
            Target = null;
            Master = null;
            if (!IsDead && !IsGhost && !FixedHideMode && !StoneMode &&
                (aiHost is null || aiHost.CanMove(this)))
                _host.RunMissionMonster(this);
            return;
        }

        if (canRun && Target is not null)
            AttackTarget();
        _host.RunBase(this);
    }

    /// <summary>
    /// Tries configured attacks in source order. A chosen in-range attack returns true even if
    /// its damage is absorbed or the target is immune, matching the Delphi AttackTarget contract.
    /// </summary>
    public bool AttackTarget()
    {
        var primary = Target;
        if (primary is null)
            return false;
        if (Race == 154 || Race == 159 || Config.NoAttack)
        {
            Target = null;
            return false;
        }
        if (HolySeizeMode)
            return false;

        for (var index = 0; index < ConfiguredAttackCount; index++)
        {
            var attack = Config.Attacks[index];
            var hpThreshold = (decimal)Unsigned32(MaxHp) / 100m * attack.HpPercent;
            if (!attack.Enabled ||
                (long)TickDiff(_lastHitTick, _host.TickCount) < NextHitMilliseconds ||
                Unsigned32(Hp) >= hpThreshold ||
                attack.Rate <= 0 ||
                _host.NextRandom(100) > attack.Rate)
                continue;

            var direction = DirectionTo(X, Y, primary.X, primary.Y);
            if (attack.OperationMode != CustomMonsterOperationMode.Attack)
            {
                if (_host is not ICustomMonsterProtectionHost protectionHost)
                    return false;
                if (TryProtect(protectionHost, attack.Protection, index + 1, direction))
                    return true;
                continue;
            }

            var adjacentCount = _host.CountProperTargetsNear(this, primary.X, primary.Y, 1);
            if (adjacentCount <= attack.TargetCount)
                continue; // Delphi's strict count gate is inside the attack-only branch.

            if (Config.MoveMode == MonsterMoveMode.Protect &&
                !WithinSquare(primary.X, primary.Y, ProtectPoint.X, ProtectPoint.Y, Config.ProtectRange) &&
                X != ProtectPoint.X && Y != ProtectPoint.Y)
            {
                DeleteCurrentTarget();
                if (_host is ICustomMonsterSpaceMoveHost spaceMoveHost)
                    spaceMoveHost.SpaceMove(this, ProtectPoint.X, ProtectPoint.Y);
                else
                    SetTargetPosition(ProtectPoint.X, ProtectPoint.Y);
                return false;
            }

            var nearRange = Math.Max(attack.NearRange, Config.MinimumAttackRange);
            var farRange = Math.Max(nearRange, _host.MagicAttackRange);
            var inRange =
                (attack.Mode == MonsterAttackMode.Near &&
                 WithinSquare(X, Y, primary.X, primary.Y, nearRange)) ||
                (attack.Mode == MonsterAttackMode.Far &&
                 WithinSquare(X, Y, primary.X, primary.Y, farRange));
            if (!inRange)
            {
                MoveToward(primary, attack, deleteTargetWhenOtherMap: false);
                return false;
            }

            _attackIndex = index;
            Direction = direction;
            var basePower = GetAttackPower();
            if (attack.PowerRate >= 0)
                basePower = RoundScaled(basePower, attack.PowerRate, 100);

            var healthChanged = false;
            var secondaryTargets = new List<ICustomMonsterTarget>();
            healthChanged |= ExecuteShapeAttack(primary, attack, direction, basePower, secondaryTargets);

            var imprison = Effect(attack, 11);
            // ImprisonRange itself rejects an already-imprisoned target after the roll;
            // IsImprisoned on the attacker only gates TeleportRush below.
            if (Roll(imprison, out var imprisonSeconds))
                _host.Imprison(primary, secondaryTargets, EffectMilliseconds(imprisonSeconds), attack.ImprisonRange);

            _host.SendAttackAnimation(this, index + 1, direction);
            if (attack.TeleportRush && !IsImprisoned)
                _host.TryTeleportRush(this, primary, attack.TeleportDistance);
            var push = Effect(attack, 4);
            if (Roll(push, out var pushRange))
                _host.PushTargets(this, secondaryTargets, pushRange, attack.CanPushHigherLevel);

            if (attack.MoveTarget && _host.NextRandom(100) < attack.MoveTargetRate &&
                (Unsigned32(primary.Level) < Unsigned32(Level) || attack.MoveHigherLevelTarget))
            {
                var front = Step(X, Y, Direction, 1);
                _host.MoveTarget(primary, front.X, front.Y);
            }
            if (healthChanged)
                _host.SendReferenceMessage(this, CustomMonsterMessages.HealthChanged, 2, 0, 0, string.Empty);
            _lastHitTick = _host.TickCount;
            return true;
        }

        return TryBasicAttack(primary, FallbackAttack);
    }

    private bool TryProtect(ICustomMonsterProtectionHost protectionHost,
        MonsterProtectionRuntimeConfig protection, int attackIndexOneBased, int direction)
    {
        var friends = protectionHost.GetProperFriends(this, X, Y, unchecked((byte)Config.ViewRange));
        var selfTarget = protectionHost.SelfTarget(this);
        ICustomMonsterTarget protectedTarget;
        if ((protection.SelfRate > 0 && _host.NextRandom(100) <= protection.SelfRate) || friends.Count == 0)
            protectedTarget = selfTarget;
        else
            protectedTarget = friends[_host.NextRandom(friends.Count)];

        var affectedFriends = protectionHost.GetProperFriends(this, protectedTarget.X, protectedTarget.Y,
            protection.TargetRange);
        foreach (var friend in affectedFriends)
            protectionHost.ApplyProtectionEffects(this, protectedTarget, friend, protection);

        _lastHitTick = _host.TickCount;
        _host.SendAttackAnimation(this, attackIndexOneBased, direction);
        return true;
    }

    private bool TryBasicAttack(ICustomMonsterTarget target, MonsterAttackRuntimeConfig fallbackAttack)
    {
        var range = Config.MinimumAttackRange;
        if (WithinSquare(X, Y, target.X, target.Y, range))
        {
            var threshold = unchecked(NextHitMilliseconds + _hitDelay);
            if ((long)TickDiff(_lastHitTick, _host.TickCount) > threshold)
            {
                _attackIndex = -1;
                _lastHitTick = _host.TickCount;
                _hitDelay = 0;
                _host.BasicAttack(this, target, DirectionTo(X, Y, target.X, target.Y), 1);
                HolySeizeMode = false;
            }
            return true;
        }
        MoveToward(target, fallbackAttack, deleteTargetWhenOtherMap: true);
        return false;
    }

    private void MoveToward(ICustomMonsterTarget target, MonsterAttackRuntimeConfig attack,
        bool deleteTargetWhenOtherMap)
    {
        if (deleteTargetWhenOtherMap && !_host.IsSameMap(target))
        {
            Target = null;
            _host.DeleteTarget(this);
            return;
        }

        var minRange = Math.Max(1, Config.MinimumAttackRange);
        if (Config.MoveMode == MonsterMoveMode.Normal)
        {
            if (attack.Mode == MonsterAttackMode.Near && minRange > 1)
            {
                var forwardDirection = DirectionTo(X, Y, target.X, target.Y);
                var step = unchecked((byte)minRange);
                var pos = BackPosition(target, forwardDirection, step);
                SetTargetPosition(pos.X, pos.Y);
            }
            else
                SetTargetPosition(target.X, target.Y);
        }
        else if (Config.MoveMode == MonsterMoveMode.Protect)
        {
            if (WithinSquare(ProtectPoint.X, ProtectPoint.Y, target.X, target.Y, Config.ProtectRange))
            {
                if (attack.Mode == MonsterAttackMode.Near && minRange > 1)
                {
                    var forwardDirection = DirectionTo(X, Y, target.X, target.Y);
                    var step = unchecked((byte)minRange);
                    var pos = BackPosition(target, forwardDirection, step);
                    SetTargetPosition(pos.X, pos.Y);
                }
                else
                    SetTargetPosition(target.X, target.Y);
            }
            else
            {
                DeleteCurrentTarget();
                SetTargetPosition(ProtectPoint.X, ProtectPoint.Y);
            }
        }
    }

    private void SetTargetPosition(int x, int y)
    {
        _targetX = x;
        _targetY = y;
        _host.SetTargetPosition(this, x, y);
    }

    private void DeleteCurrentTarget()
    {
        Target = null;
        _host.DeleteTarget(this);
    }

    public void Wondering()
    {
        if (Config.MoveMode == MonsterMoveMode.Normal)
            _host.DefaultWondering(this);
    }

    public void GotoTargetXY()
    {
        if (Config.MoveMode == MonsterMoveMode.Normal)
            _host.DefaultRun(this);
        else if (Config.MoveMode == MonsterMoveMode.Protect &&
                 WithinSquare(ProtectPoint.X, ProtectPoint.Y, _targetX, _targetY, Config.ProtectRange))
            _host.DefaultRun(this);
    }

    public void RunToTargetXY() => GotoTargetXY();

    public bool IsProperTarget(ICustomMonsterTarget? candidate)
    {
        if (candidate is null)
            return false;
        if (Race == 155)
            return IsRace155ProperTarget(candidate.Race, candidate.ImageType);
        if (!_host.IsBaseProperTarget(this, candidate))
            return false;
        if (Master is not null)
        {
            var masterRace = NarrowRace(Master.Race);
            var targetRace = NarrowRace(candidate.Race);
            if (Race >= 50 &&
                (masterRace == 0 || masterRace == 1) && (targetRace == 0 || targetRace == 1) &&
                !_host.SlaveMayAttack(this, candidate))
                return false;
        }
        return true;
    }

    /// <summary>
    /// The Delphi race-155 override only checks the target race/image pair. Death and ghost
    /// filtering is performed by the caller paths, not by TCustomMonster.IsProperTarget itself.
    /// </summary>
    public static bool IsRace155ProperTarget(int race, int imageType)
    {
        var narrowedRace = unchecked((byte)race);
        var narrowedImageType = unchecked((byte)imageType);
        return narrowedRace == 108 || (narrowedRace == 154 && narrowedImageType == 156);
    }

    private bool ExecuteShapeAttack(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack,
        int direction, int basePower, List<ICustomMonsterTarget> secondaryTargets)
    {
        switch (attack.Shape)
        {
            case MonsterTargetShape.Single:
                return SingleAttack(primary, attack, basePower, out _);

            case MonsterTargetShape.Group:
                return ExecuteGroupAttack(primary, attack, basePower, secondaryTargets);

            case MonsterTargetShape.Line:
                return ExecuteLineAttack(primary, attack, direction, basePower, secondaryTargets);

            case MonsterTargetShape.SwordWide:
                return ExecuteSwordWideAttack(primary, attack, direction, basePower, secondaryTargets);

            case MonsterTargetShape.Direction8:
                return ExecuteDirection8Attack(primary, attack, basePower, secondaryTargets);

            case MonsterTargetShape.Direction16:
                return ExecuteDirection16Attack(primary, attack, basePower, secondaryTargets);

            default:
                return false;
        }
    }

    private bool ExecuteGroupAttack(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack,
        int basePower, List<ICustomMonsterTarget> secondaryTargets)
    {
        if (attack.GroupRange < 0)
            return false;
        var cx = attack.Mode == MonsterAttackMode.Near && !attack.GroupAroundPrimaryTarget ? X : primary.X;
        var cy = attack.Mode == MonsterAttackMode.Near && !attack.GroupAroundPrimaryTarget ? Y : primary.Y;
        var near = _host.GetObjectsNear(cx, cy, attack.GroupRange);
        var targetCount = 0;
        foreach (var candidate in near)
        {
            if (IsEligibleAttackTarget(candidate, requireAlive: true))
                targetCount++;
        }
        var power = BoostPower(basePower, targetCount, attack);
        var changed = false;
        foreach (var candidate in near)
        {
            if (IsEligibleAttackTarget(candidate, requireAlive: true))
                changed |= AttackCandidate(candidate!, primary, attack, power, secondaryTargets);
        }
        return changed;
    }

    private bool ExecuteLineAttack(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack,
        int direction, int basePower, List<ICustomMonsterTarget> secondaryTargets)
    {
        var changed = false;
        MonsterPosition origin;
        if (attack.TeleportRush)
        {
            origin = new(X, Y);
        }
        else
        {
            changed |= SingleAttack(primary, attack, basePower, out _);
            origin = new(primary.X, primary.Y);
        }

        var targetCount = 0;
        for (var step = 1; step < attack.GroupRange; step++)
        {
            var candidate = ObjectAlongRay(origin, direction, step);
            if (IsEligibleAttackTarget(candidate, requireAlive: true))
                targetCount++;
        }
        var power = BoostPower(basePower, targetCount, attack);
        for (var step = 1; step < attack.GroupRange; step++)
        {
            var candidate = ObjectAlongRay(origin, direction, step);
            if (IsEligibleAttackTarget(candidate, requireAlive: true))
                changed |= AttackCandidate(candidate!, primary, attack, power, secondaryTargets);
        }
        return changed;
    }

    private bool ExecuteSwordWideAttack(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack,
        int direction, int basePower, List<ICustomMonsterTarget> secondaryTargets)
    {
        var targetCount = CountRayTargets(direction, attack.GroupRange);
        for (var offsetIndex = 0; offsetIndex < 3; offsetIndex++)
            targetCount += CountRayTargets(DirectionWithOffset(direction, WideAttackOffset(offsetIndex)), attack.GroupRange);

        var power = BoostPower(basePower, targetCount, attack);
        var changed = AttackRayTargets(primary, attack, direction, attack.GroupRange, power, secondaryTargets);
        for (var offsetIndex = 0; offsetIndex < 3; offsetIndex++)
        {
            changed |= AttackRayTargets(primary, attack,
                DirectionWithOffset(direction, WideAttackOffset(offsetIndex)), attack.GroupRange, power, secondaryTargets);
        }
        return changed;
    }

    private bool ExecuteDirection8Attack(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack,
        int basePower, List<ICustomMonsterTarget> secondaryTargets)
    {
        var targetCount = 0;
        for (var currentDirection = 0; currentDirection < 8; currentDirection++)
            targetCount += CountRayTargets(currentDirection, attack.GroupRange, requireAlive: false);

        var power = BoostPower(basePower, targetCount, attack);
        var changed = false;
        for (var currentDirection = 0; currentDirection < 8; currentDirection++)
        {
            foreach (var step in PositiveSteps(attack.GroupRange))
            {
                var point = TryStep(new MonsterPosition(X, Y), currentDirection, step);
                if (point is null)
                    continue;
                var candidate = _host.GetObjectAt(point.Value.X, point.Value.Y);
                if (IsEligibleAttackTarget(candidate, requireAlive: false))
                    changed |= AttackCandidate(candidate!, primary, attack, power, secondaryTargets);
            }
        }
        return changed;
    }

    private bool ExecuteDirection16Attack(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack,
        int basePower, List<ICustomMonsterTarget> secondaryTargets)
    {
        var targets = new List<ICustomMonsterTarget>();
        var seen = new HashSet<ICustomMonsterTarget>(ReferenceEqualityComparer.Instance);
        for (var currentDirection = 0; currentDirection < 8; currentDirection++)
        {
            foreach (var step in PositiveSteps(attack.GroupRange))
            {
                var point = TryStep(new MonsterPosition(X, Y), currentDirection, step);
                if (point is null)
                    continue;
                var candidate = _host.GetObjectAt(point.Value.X, point.Value.Y);
                if (!IsEligibleAttackTarget(candidate, requireAlive: false))
                    continue;
                targets.Add(candidate!);
                seen.Add(candidate!);
            }
        }
        foreach (var point in Direction16ExtendedPositions(attack.GroupRange))
        {
            var candidate = _host.GetObjectAt(point.X, point.Y);
            if (candidate is null || !IsProperTarget(candidate) || seen.Contains(candidate))
                continue;
            if (_host.DoNotAttackOfflinePlayers && candidate.IsPlayer && candidate.IsOffline)
                continue;
            targets.Add(candidate);
            seen.Add(candidate);
        }

        var power = BoostPower(basePower, targets.Count, attack);
        var changed = false;
        foreach (var target in targets)
            changed |= AttackCandidate(target, primary, attack, power, secondaryTargets);
        return changed;
    }

    private int CountRayTargets(int direction, int range, bool requireAlive = true)
    {
        var count = 0;
        foreach (var step in PositiveSteps(range))
        {
            var candidate = ObjectAlongRay(new MonsterPosition(X, Y), direction, step);
            if (IsEligibleAttackTarget(candidate, requireAlive))
                count++;
        }
        return count;
    }

    private bool AttackRayTargets(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack, int direction,
        int range, int power, List<ICustomMonsterTarget> secondaryTargets)
    {
        var changed = false;
        foreach (var step in PositiveSteps(range))
        {
            var candidate = ObjectAlongRay(new MonsterPosition(X, Y), direction, step);
            if (IsEligibleAttackTarget(candidate, requireAlive: true))
                changed |= AttackCandidate(candidate!, primary, attack, power, secondaryTargets);
        }
        return changed;
    }

    private ICustomMonsterTarget? ObjectAlongRay(MonsterPosition origin, int direction, int step)
    {
        var point = TryStep(origin, direction, step);
        return point is null ? null : _host.GetObjectAt(point.Value.X, point.Value.Y);
    }

    private static int BoostPower(int basePower, int targetCount, MonsterAttackRuntimeConfig attack) =>
        attack.PowerIncreasePerTarget > 0 && targetCount > 2
            ? unchecked(basePower + unchecked((targetCount - 1) * attack.PowerIncreasePerTarget))
            : basePower;

    private bool AttackCandidate(ICustomMonsterTarget candidate, ICustomMonsterTarget primary,
        MonsterAttackRuntimeConfig attack, int power, List<ICustomMonsterTarget> secondaryTargets)
    {
        var changed = SingleAttack(candidate, attack, power, out var accepted);
        if (accepted && !ReferenceEquals(candidate, primary))
            secondaryTargets.Add(candidate);
        return changed;
    }

    private bool IsEligibleAttackTarget(ICustomMonsterTarget? candidate, bool requireAlive)
    {
        if (candidate is null)
            return false;
        if (requireAlive && (candidate.IsDead || candidate.IsGhost))
            return false;
        if (!IsProperTarget(candidate))
            return false;
        return !(_host.DoNotAttackOfflinePlayers && candidate.IsPlayer && candidate.IsOffline);
    }

    private IEnumerable<MonsterPosition> Direction16ExtendedPositions(int range)
    {
        for (var direction = 0; direction < 8; direction++)
        {
            var angle = (direction * 2 + 1) * 22.5 / 180.0 * Math.PI;
            foreach (var step in PositiveSteps(range))
            {
                var x = unchecked(X + (int)Math.Truncate(step * Math.Cos(angle)));
                var y = unchecked(Y + (int)Math.Truncate(step * Math.Sin(angle)));
                yield return new(x, y);
            }
        }
    }

    private MonsterPosition? TryStep(MonsterPosition from, int direction, int distance) =>
        _host.TryGetPosition(from.X, from.Y, direction, distance, out var point) ? point : null;

    private bool SingleAttack(ICustomMonsterTarget target, MonsterAttackRuntimeConfig attack, int basePower,
        out bool accepted)
    {
        accepted = false;
        var targetRace = NarrowRace(target.Race);
        if (Master is not null)
        {
            var masterRace = NarrowRace(Master.Race);
            if ((masterRace == 0 || masterRace == 1) && (targetRace == 0 || targetRace == 1) &&
                !_host.SlaveMayAttack(this, target))
                return false;
        }
        accepted = true;

        var physical = attack.PowerKind == MonsterPowerKind.Physical;
        var canCloseDefense = _host.CanCloseDefense(this);
        var shieldMode = physical ? (canCloseDefense || attack.IgnoreDefense ? 4 : 0) : (canCloseDefense ? 1 : 0);
        var damage = physical
            ? target.CalculateHitDamage(this, basePower, attack.IgnoreDefense, shieldMode)
            // ObjCustomMon.pas:194-207 keeps GetMagStruckDamage's normal defense
            // path even when AttackIgnoreDefence is enabled.
            : target.CalculateMagicDamage(this, basePower, false, shieldMode);
        damage = target.ApplyAbilityPower(physical ? 2 : 3, damage);
        if (damage > 0)
            damage = _host.ApplyAttackerElementBonus(this, damage);
        damage = _host.ApplyDamageRateBonus(this, target, damage);
        if (damage <= 0)
        {
            ApplyAdditionalEffects(target, attack);
            return false;
        }

        // Additional 5/6 are life and mana leech. Delphi Round uses bankers' rounding
        // and the HP/MP ability fields are LongWord values.
        var changed = false;
        if (RollEffect(attack, 5, out var hpPercent))
        {
            var amount = RoundScaled(damage, hpPercent, 100);
            if (amount > 0)
            {
                var value = (long)Unsigned32(Hp) + amount;
                var maxHp = Unsigned32(MaxHp);
                Hp = unchecked((int)(value <= maxHp ? (uint)value : maxHp));
                changed = true;
            }
        }
        if (RollEffect(attack, 6, out var mpPercent))
        {
            var rounded = RoundScaled(damage, mpPercent, 100);
            var targetMp = Unsigned32(target.Mp);
            var amount = rounded > 0 && targetMp < (uint)rounded
                ? unchecked((int)targetMp)
                : rounded;
            if (amount > 0)
            {
                var value = (long)Unsigned32(Mp) + amount;
                var maxMp = Unsigned32(MaxMp);
                Mp = unchecked((int)(value <= maxMp ? (uint)value : maxMp));
                target.Mp = unchecked((int)(targetMp - (uint)amount));
                target.HealthSpellChanged(Math.Max(0, unchecked(attack.DelayMilliseconds - 100)));
                changed = true;
            }
        }

        damage = _host.ApplyNextDamageModifier(this, damage);
        // Only the smart-object races receive configured and point-based damage absorption.
        if (targetRace is 0 or 1 or 150)
        {
            damage = target.AbsorbConfiguredDamage(Name, damage);
            if (target.DamageAbsorbPoints > 0 && damage > 0 && target.DamageAbsorbRate > 0 &&
                _host.NextRandom(100) < target.DamageAbsorbProbability)
            {
                var absorbed = Math.Min(target.DamageAbsorbPoints,
                    RoundScaled(damage, target.DamageAbsorbRate, 1000));
                target.DamageAbsorbPoints = unchecked(target.DamageAbsorbPoints - absorbed);
                damage = Math.Max(unchecked(damage - absorbed), 0);
            }
        }

        // TBaseObject stores both accuracy fields as Word values.
        var speedPoint = unchecked((ushort)target.SpeedPoint);
        var hitPoint = unchecked((ushort)HitPoint);
        if (_host.NextRandom(speedPoint) >= hitPoint)
            damage = 0;

        if (damage > 0)
        {
            damage = target.CapDamage(damage);
            damage = target.ApplyDamage(damage, this, _attackIndex + 1);
        }

        // Delphi still sends the delayed struck message and asks for rebound power
        // even when absorption or the accuracy roll reduced nDamage to zero.
        var effect = physical ? (_attackIndex + 1).ToString() : $"MAG:{_attackIndex + 1}";
        target.SendDelayedDamage(this, damage, target.Hp, target.MaxHp, _attackIndex + 1, effect, attack.DelayMilliseconds);
        var rebound = target.GetDamageRebound(damage);
        if (rebound > 0)
            target.ApplyReboundDamage(rebound, this, _attackIndex + 1);

        ApplyAdditionalEffects(target, attack);
        return changed;
    }

    private void ApplyAdditionalEffects(ICustomMonsterTarget target, MonsterAttackRuntimeConfig attack)
    {
        if (!target.UnPoison)
        {
            var green = Effect(attack, 0);
            if (Roll(green, out var greenSeconds))
                target.ApplyStatus(MonsterStatus.GreenPoison, EffectMilliseconds(greenSeconds), green.Value);
            var red = Effect(attack, 1);
            if (Roll(red, out var redSeconds))
                target.ApplyStatus(MonsterStatus.RedPoison, EffectMilliseconds(redSeconds));
        }
        var paralysis = Effect(attack, 2);
        if (!target.UnParalysis && Roll(paralysis, out var paralysisSeconds))
            target.ApplyStatus(MonsterStatus.Paralysis, EffectMilliseconds(paralysisSeconds));
        var frozen = Effect(attack, 3);
        if (!target.UnFrozen && Roll(frozen, out var frozenSeconds))
            target.ApplyStatus(MonsterStatus.Frozen, EffectMilliseconds(frozenSeconds));
        var foreverFrozen = Effect(attack, 10);
        if ((!target.UnForeverFrozen ||
             unchecked((uint)_host.NextRandom(100)) >= Unsigned32(target.ForeverFrozenResistance)) &&
            Roll(foreverFrozen, out var foreverSeconds))
            target.ApplyStatus(MonsterStatus.ForeverFrozen, EffectMilliseconds(foreverSeconds));
        var web = Effect(attack, 7);
        if (!target.UnWeb && Roll(web, out var webSeconds))
            target.ApplyStatus(MonsterStatus.Web, EffectMilliseconds(webSeconds));
        var zeroArmor = Effect(attack, 8);
        if (Roll(zeroArmor, out var zeroArmorSeconds))
            target.ApplyStatus(MonsterStatus.ZeroArmor, EffectMilliseconds(zeroArmorSeconds));
        var zeroMagicArmor = Effect(attack, 9);
        if (Roll(zeroMagicArmor, out var zeroMagicArmorSeconds))
            target.ApplyStatus(MonsterStatus.ZeroMagicArmor, EffectMilliseconds(zeroMagicArmorSeconds));
    }

    private MonsterAdditionalEffect Effect(MonsterAttackRuntimeConfig attack, int index) =>
        index >= 0 && index < attack.AdditionalEffects.Count ? attack.AdditionalEffects[index] : new MonsterAdditionalEffect();

    private bool RollEffect(MonsterAttackRuntimeConfig attack, int index, out int percent)
    {
        var effect = Effect(attack, index);
        return Roll(effect, out percent);
    }

    private bool Roll(MonsterAdditionalEffect effect, out int durationSeconds)
    {
        durationSeconds = unchecked((ushort)effect.Duration);
        var rate = unchecked((byte)effect.Rate);
        return effect.Enabled && _host.NextRandom(rate) == 0 && durationSeconds > 0;
    }

    private static int EffectMilliseconds(int seconds) => seconds * 1_000;

    private static int RoundScaled(int value, int multiplier, int denominator)
    {
        var rounded = Math.Round((decimal)value * multiplier / denominator, MidpointRounding.ToEven);
        return unchecked((int)(long)rounded);
    }

    private static IEnumerable<int> PositiveSteps(int range)
    {
        if (range < 1)
            yield break;
        for (var step = 1; ; step++)
        {
            yield return step;
            if (step == range)
                yield break;
        }
    }

    private int WideAttackOffset(int index)
    {
        var offsets = _host.WideAttackOffsets;
        return offsets is not null && index < offsets.Count
            ? offsets[index]
            : DefaultWideAttackOffsets[index];
    }

    private static int DirectionWithOffset(int direction, int offset) =>
        (unchecked((byte)direction) + unchecked((byte)offset)) % 8;

    private MonsterPosition Step(int x, int y, int direction, int distance) =>
        _host.TryGetPosition(x, y, direction, distance, out var position) ? position : new(x, y);

    private MonsterPosition BackPosition(ICustomMonsterTarget target, int forwardDirection, int step)
    {
        if (step == 0)
            return new(target.X, target.Y);
        // TBaseObject.GetBackPosition has a cardinal-axis quirk for DR_RIGHT and
        // DR_DOWN when Step is greater than one: it validates against Step but
        // decrements the coordinate by only one.
        if (forwardDirection == 2 && target.X >= step)
            return new(unchecked(target.X - 1), target.Y);
        if (forwardDirection == 4 && target.Y >= step)
            return new(target.X, unchecked(target.Y - 1));
        var backDirection = (forwardDirection + 4) % 8;
        return Step(target.X, target.Y, backDirection, step);
    }

    private static int DirectionTo(int x1, int y1, int x2, int y2)
    {
        int flagX;
        if (x1 < x2)
            flagX = 1;
        else if (x1 == x2)
            flagX = 0;
        else
            flagX = -1;

        if (DelphiAbs(unchecked(y1 - y2)) > 2 &&
            x1 >= unchecked(x2 - 1) && x1 <= unchecked(x2 + 1))
            flagX = 0;

        int flagY;
        if (y1 < y2)
            flagY = 1;
        else if (y1 == y2)
            flagY = 0;
        else
            flagY = -1;

        if (DelphiAbs(unchecked(x1 - x2)) > 2 &&
            y1 > unchecked(y2 - 1) && y1 <= unchecked(y2 + 1))
            flagY = 0;

        return (flagX, flagY) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
            (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 4
        };
    }

    private static bool WithinSquare(int x, int y, int targetX, int targetY, int range) =>
        DelphiAbs(unchecked(targetX - x)) <= range && DelphiAbs(unchecked(targetY - y)) <= range;

    private static int DelphiAbs(int value) => value < 0 ? unchecked(-value) : value;
    private static int NarrowRace(int race) => unchecked((byte)race);
    private static uint Unsigned32(int value) => unchecked((uint)value);

    // ObjCustomMon.Run uses direct Cardinal subtraction for search timing.
    private static uint Elapsed(uint start, uint end) => unchecked(end - start);

    // M2Share.tick_diff omits the normal +1 in its wrap branch.
    private static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(unchecked(uint.MaxValue - start) + end);
}

/// <summary>Small optional wrapper for an adapter that exposes nearby custom-monster instances.</summary>
public static class CustomMonsterMessages
{
    public const int DigUp = 20099; // RM_DIGUP
    public const int HealthChanged = 20065; // RM_HEALTHSPELLCHANGED
}
