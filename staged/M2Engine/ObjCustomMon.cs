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

public enum MonsterPowerKind { Physical, Magic, Taoist }
public enum MonsterAttackMode { Near, Far }
public enum CustomMonsterOperationMode { Attack, Protect }
public enum MonsterTargetShape { Single, Group, Line, SwordWide, Direction8, Direction16 }
public enum MonsterMoveMode { Normal, Stationary, Protect }
public enum MonsterSpecialType { Normal, Stone, DigUp }
public enum MonsterStatus
{
    GreenPoison, RedPoison, Paralysis, Frozen, Web, ZeroArmor, ZeroMagicArmor, ForeverFrozen
}

public sealed record MonsterAdditionalEffect(bool Enabled, int Rate, int Duration);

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
    public bool IsAttackOperation { get; init; } = true;
    public int HpPercent { get; init; }
    public int Rate { get; init; }
    public int TargetCount { get; init; }
    public MonsterAttackMode Mode { get; init; }
    public MonsterTargetShape Shape { get; init; }
    public MonsterPowerKind PowerKind { get; init; }
    public int PowerRate { get; init; } = 100;
    public int NearRange { get; init; }
    public int GroupRange { get; init; }
    public bool GroupAroundPrimaryTarget { get; init; }
    public int PowerIncreasePerTarget { get; init; }
    public bool IgnoreDefense { get; init; }
    public int DelayMilliseconds { get; init; }
    public bool TeleportRush { get; init; }
    public int TeleportDistance { get; init; }
    public bool CanPushHigherLevel { get; init; }
    public int ImprisonRange { get; init; }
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
    public int ViewRange { get; init; } = 13;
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

/// <summary>Custom monster combat and AI state, independent of the Delphi object layout.</summary>
public sealed class CustomMonster
{
    private readonly ICustomMonsterHost _host;
    private int _attackIndex = -1;
    private uint _lastHitTick;
    private uint _lastSearchTick;
    private uint _lastWalkTick;
    private int _hitDelay;
    private int _targetX = -1;
    private int _targetY;

    public CustomMonster(ICustomMonsterHost host, CustomMonsterRuntimeConfig config, int x, int y,
        int protectX, int protectY, int level, int dcMin, int dcMax, int mcMin = 0, int mcMax = 0, int scMin = 0, int scMax = 0)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Config = config ?? throw new ArgumentNullException(nameof(config));
        X = x; Y = y; ProtectPoint = new(protectX, protectY); Level = level;
        DcMin = dcMin; DcMax = dcMax; McMin = mcMin; McMax = mcMax; ScMin = scMin; ScMax = scMax;
        StoneMode = config.Type == MonsterSpecialType.Stone;
        FixedHideMode = config.Type == MonsterSpecialType.DigUp;
        ViewRange = config.ViewRange;
        NextHitMilliseconds = 50;
        _lastSearchTick = host.TickCount;
        _lastWalkTick = host.TickCount;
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
    public int HitPoint { get; set; } = 100;
    public int NextHitMilliseconds { get; set; } = 50;
    public int ViewRange { get; set; }
    public int Direction { get; set; }
    public int Race => Config.Race;
    public int ImageType { get; set; }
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
        var span = Math.Max(maximum - minimum, 1);
        return unchecked(minimum + _host.NextRandom(span));
    }

    private bool ValidAttackIndex => _attackIndex >= 0 && _attackIndex < Config.Attacks.Count;

    public void SetTarget(ICustomMonsterTarget? target) => Target = target;

    /// <summary>Wake this monster and, for stone mode, nearby stone-mode custom monsters.</summary>
    public void DigUp()
    {
        FixedHideMode = false;
        StoneMode = false;
        _host.SendReferenceMessage(this, CustomMonsterMessages.DigUp, Direction, X, Y, string.Empty);
        var now = _host.TickCount;
        _lastWalkTick = unchecked(now + 800);
        _lastHitTick = unchecked(now + 800);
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

        if (Race == 154) // Mission mobs are nonattacking, detached from masters, and disappear at the endpoint.
        {
            Target = null;
            Master = null;
            _host.RunMissionMonster(this);
            return;
        }

        if (IsDead || IsGhost)
            return;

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
        else if (Target is null && elapsed(_host.TickCount, _lastSearchTick) > 1_000)
        {
            _lastSearchTick = _host.TickCount;
            _host.SearchTarget(this);
        }

        if (Target is not null)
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

        for (var index = 0; index < Config.Attacks.Count; index++)
        {
            var attack = Config.Attacks[index];
            if (!attack.Enabled || !attack.IsAttackOperation || elapsed(_host.TickCount, _lastHitTick) < (uint)Math.Max(0, NextHitMilliseconds) ||
                Hp >= MaxHp / 100.0 * attack.HpPercent || attack.Rate <= 0 || _host.NextRandom(100) > attack.Rate)
                continue;

            if (attack.OperationMode == CustomMonsterOperationMode.Protect)
            {
                if (_host is not ICustomMonsterProtectionHost protectionHost)
                    return false;
                if (TryProtect(protectionHost, attack.Protection))
                    return true;
                continue;
            }

            var direction = DirectionTo(X, Y, primary.X, primary.Y);
            var nearRange = Math.Max(attack.NearRange, Config.MinimumAttackRange);
            var inRange = attack.Mode == MonsterAttackMode.Near
                ? Math.Abs(X - primary.X) <= nearRange && Math.Abs(Y - primary.Y) <= nearRange
                : Math.Abs(X - primary.X) <= Math.Max(nearRange, _host.MagicAttackRange) && Math.Abs(Y - primary.Y) <= Math.Max(nearRange, _host.MagicAttackRange);
            if (!inRange)
            {
                MoveToward(primary, attack);
                continue;
            }

            var adjacentCount = _host.CountProperTargetsNear(this, primary.X, primary.Y, 1);
            if (adjacentCount <= attack.TargetCount)
                continue; // Delphi uses strict > here.

            _attackIndex = index;
            Direction = direction;
            var power = GetAttackPower();
            if (attack.PowerRate >= 0)
                power = (int)Math.Round(power / 100.0 * attack.PowerRate, MidpointRounding.ToEven);

            var targets = SelectTargets(primary, attack, direction);
            if (attack.PowerIncreasePerTarget > 0 && targets.Count > 2)
                power = unchecked(power + (targets.Count - 1) * attack.PowerIncreasePerTarget);
            var healthChanged = false;
            foreach (var target in targets)
                healthChanged |= SingleAttack(target, attack, power, primary);

            if (attack.AdditionalEffects.Count > 11 && Roll(attack.AdditionalEffects[11].Rate, attack.AdditionalEffects[11].Enabled))
                _host.Imprison(primary, targets, attack.AdditionalEffects[11].Duration * 1000, attack.ImprisonRange);

            if (attack.TeleportRush && !IsImprisoned)
                _host.TryTeleportRush(this, primary, attack.TeleportDistance);
            var push = Effect(attack, 4);
            if (Roll(push.Rate, push.Enabled))
                _host.PushTargets(this, targets, push.Duration, attack.CanPushHigherLevel);

            _host.SendAttackAnimation(this, index + 1, direction);
            if (attack.MoveTarget && _host.NextRandom(100) < attack.MoveTargetRate &&
                (primary.Level < Level || attack.MoveHigherLevelTarget))
            {
                var front = Step(X, Y, Direction, 1);
                _host.MoveTarget(primary, front.X, front.Y);
            }
            if (healthChanged)
                _host.SendReferenceMessage(this, CustomMonsterMessages.HealthChanged, 0, 0, 0, string.Empty);
            _lastHitTick = _host.TickCount;
            return true;
        }

        return TryBasicAttack(primary);
    }

    private bool TryProtect(ICustomMonsterProtectionHost protectionHost, MonsterProtectionRuntimeConfig protection)
    {
        var friends = protectionHost.GetProperFriends(this, X, Y, ViewRange);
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
        return true;
    }

    private bool TryBasicAttack(ICustomMonsterTarget target)
    {
        var range = Config.MinimumAttackRange;
        if (Math.Abs(target.X - X) <= range && Math.Abs(target.Y - Y) <= range)
        {
            if (elapsed(_host.TickCount, _lastHitTick) > (uint)Math.Max(0, NextHitMilliseconds + _hitDelay))
            {
                _attackIndex = -1;
                _lastHitTick = _host.TickCount;
                _hitDelay = 0;
                _host.BasicAttack(this, target, DirectionTo(X, Y, target.X, target.Y), 1);
                HolySeizeMode = false;
            }
            return true;
        }
        MoveToward(target, null);
        return false;
    }

    private void MoveToward(ICustomMonsterTarget target, MonsterAttackRuntimeConfig? attack)
    {
        if (!_host.IsSameMap(target))
        {
            Target = null;
            _host.DeleteTarget(this);
            return;
        }
        var insideProtect = Math.Abs(target.X - ProtectPoint.X) <= Config.ProtectRange &&
                            Math.Abs(target.Y - ProtectPoint.Y) <= Config.ProtectRange;
        if (Config.MoveMode == MonsterMoveMode.Protect && !insideProtect)
        {
            _host.DeleteTarget(this);
            SetTargetPosition(ProtectPoint.X, ProtectPoint.Y);
            return;
        }

        var goal = target;
        var minRange = Math.Max(1, Config.MinimumAttackRange);
        if (attack?.Mode == MonsterAttackMode.Near && minRange > 1)
        {
            var awayDirection = DirectionTo(target.X, target.Y, X, Y);
            goal = null!;
            var pos = Step(target.X, target.Y, awayDirection, minRange);
            SetTargetPosition(pos.X, pos.Y);
        }
        else
            SetTargetPosition(goal.X, goal.Y);
    }

    private void SetTargetPosition(int x, int y)
    {
        _targetX = x;
        _targetY = y;
        _host.SetTargetPosition(this, x, y);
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
                 Math.Abs(_targetX - ProtectPoint.X) <= Config.ProtectRange &&
                 Math.Abs(_targetY - ProtectPoint.Y) <= Config.ProtectRange)
            _host.DefaultRun(this);
    }

    public void RunToTargetXY() => GotoTargetXY();

    public bool IsProperTarget(ICustomMonsterTarget? candidate)
    {
        if (candidate is null)
            return false;
        if (Race == 155)
            return IsRace155ProperTarget(candidate.Race, candidate.ImageType);
        if (candidate.IsDead || candidate.IsGhost)
            return false;
        if (Master is not null && ! _host.SlaveMayAttack(this, candidate))
            return false;
        return _host.IsBaseProperTarget(this, candidate);
    }

    /// <summary>
    /// The Delphi race-155 override only checks the target race/image pair. Death and ghost
    /// filtering is performed by the caller paths, not by TCustomMonster.IsProperTarget itself.
    /// </summary>
    public static bool IsRace155ProperTarget(int race, int imageType) =>
        race == 108 || (race == 154 && imageType == 156);

    private List<ICustomMonsterTarget> SelectTargets(ICustomMonsterTarget primary, MonsterAttackRuntimeConfig attack, int direction)
    {
        IEnumerable<ICustomMonsterTarget> candidates;
        var range = Math.Max(0, attack.GroupRange);
        switch (attack.Shape)
        {
            case MonsterTargetShape.Single:
                candidates = new[] { primary };
                break;
            case MonsterTargetShape.Group:
                var cx = attack.Mode == MonsterAttackMode.Near && !attack.GroupAroundPrimaryTarget ? X : primary.X;
                var cy = attack.Mode == MonsterAttackMode.Near && !attack.GroupAroundPrimaryTarget ? Y : primary.Y;
                candidates = _host.GetObjectsNear(cx, cy, range);
                break;
            case MonsterTargetShape.Line:
                var origin = attack.TeleportRush ? new MonsterPosition(X, Y) : new(primary.X, primary.Y);
                candidates = Enumerable.Range(1, Math.Max(0, range - 1))
                    .Select(step => TryStep(origin, direction, step))
                    .Where(point => point.HasValue)
                    .Select(point => _host.GetObjectAt(point!.Value.X, point.Value.Y))
                    .Where(target => target is not null)!;
                if (!attack.TeleportRush)
                    candidates = new[] { primary }.Concat(candidates);
                break;
            case MonsterTargetShape.SwordWide:
                var directions = new[] { direction }.Concat(_host.WideAttackOffsets.Take(3).Select(offset => (direction + offset + 8) % 8));
                candidates = directions.SelectMany(dir => Enumerable.Range(1, range).Select(step => TryStep(new(X, Y), dir, step)))
                    .Where(point => point.HasValue).Select(point => _host.GetObjectAt(point!.Value.X, point.Value.Y))
                    .Where(target => target is not null)!;
                break;
            case MonsterTargetShape.Direction8:
                candidates = Enumerable.Range(0, 8).SelectMany(dir => Enumerable.Range(1, range)
                    .Select(step => TryStep(new(X, Y), dir, step))).Where(point => point.HasValue)
                    .Select(point => _host.GetObjectAt(point!.Value.X, point.Value.Y)).Where(target => target is not null)!;
                break;
            case MonsterTargetShape.Direction16:
                candidates = Direction16Positions(range).Select(point => _host.GetObjectAt(point.X, point.Y)).Where(target => target is not null)!;
                break;
            default:
                candidates = Array.Empty<ICustomMonsterTarget>();
                break;
        }

        var unique = new HashSet<ICustomMonsterTarget>(ReferenceEqualityComparer.Instance);
        return candidates.OfType<ICustomMonsterTarget>().Where(t => unique.Add(t) && IsProperTarget(t) &&
            !(_host.DoNotAttackOfflinePlayers && t.IsPlayer && t.IsOffline)).ToList();
    }

    private IEnumerable<MonsterPosition> Direction16Positions(int range)
    {
        for (var direction = 0; direction < 8; direction++)
            for (var step = 1; step <= range; step++)
                if (_host.TryGetPosition(X, Y, direction, step, out var point))
                    yield return point;
        for (var direction = 0; direction < 8; direction++)
        {
            var angle = (direction * 2 + 1) * 22.5 * Math.PI / 180.0;
            for (var step = 1; step <= range; step++)
            {
                var x = X + (int)Math.Truncate(step * Math.Cos(angle));
                var y = Y + (int)Math.Truncate(step * Math.Sin(angle));
                yield return new(x, y);
            }
        }
    }

    private MonsterPosition? TryStep(MonsterPosition from, int direction, int distance) =>
        _host.TryGetPosition(from.X, from.Y, direction, distance, out var point) ? point : null;

    private bool SingleAttack(ICustomMonsterTarget target, MonsterAttackRuntimeConfig attack, int basePower, ICustomMonsterTarget primary)
    {
        if (!IsProperTarget(target))
            return false;
        if (Master is not null && (target.IsPlayer || target.IsHero) && !_host.SlaveMayAttack(this, target))
            return false;

        var physical = attack.PowerKind == MonsterPowerKind.Physical;
        var canCloseDefense = _host.CanCloseDefense(this);
        var shieldMode = physical ? (canCloseDefense || attack.IgnoreDefense ? 4 : 0) : (canCloseDefense ? 1 : 0);
        var damage = physical
            ? target.CalculateHitDamage(this, basePower, attack.IgnoreDefense, shieldMode)
            : target.CalculateMagicDamage(this, basePower, attack.IgnoreDefense, shieldMode);
        damage = target.ApplyAbilityPower(physical ? 2 : 3, damage);
        if (damage > 0)
            damage = _host.ApplyAttackerElementBonus(this, damage);
        damage = _host.ApplyDamageRateBonus(this, target, damage);
        if (damage <= 0)
        {
            ApplyAdditionalEffects(target, attack);
            return false;
        }

        // Additional 5/6 are life and mana leech. Delphi Round uses bankers' rounding.
        var changed = false;
        if (RollEffect(attack, 5, out var hpRate))
        {
            var amount = (int)Math.Round(damage / 100.0 * hpRate, MidpointRounding.ToEven);
            if (amount > 0) { Hp = Math.Min(MaxHp, Hp + amount); changed = true; }
        }
        if (RollEffect(attack, 6, out var mpRate))
        {
            var amount = Math.Min(target.Mp, (int)Math.Round(damage / 100.0 * mpRate, MidpointRounding.ToEven));
            if (amount > 0) { Mp = Math.Min(MaxMp, Mp + amount); target.Mp = Math.Max(0, target.Mp - amount); target.HealthSpellChanged(Math.Max(0, attack.DelayMilliseconds - 100)); changed = true; }
        }

        damage = _host.ApplyNextDamageModifier(this, damage);
        damage = target.AbsorbConfiguredDamage(Name, damage);
        if (target.DamageAbsorbPoints > 0 && damage > 0 && target.DamageAbsorbRate > 0 &&
            _host.NextRandom(100) < target.DamageAbsorbProbability)
        {
            var absorbed = Math.Min(target.DamageAbsorbPoints,
                (int)Math.Round(target.DamageAbsorbRate / 1000.0 * damage, MidpointRounding.ToEven));
            target.DamageAbsorbPoints -= absorbed;
            damage = Math.Max(0, damage - absorbed);
        }
        if (_host.NextRandom(target.SpeedPoint) >= HitPoint)
            damage = 0;
        if (damage > 0)
        {
            damage = target.CapDamage(damage);
            damage = target.ApplyDamage(damage, this, _attackIndex + 1);
        }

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
            if (Roll(Effect(attack, 0).Rate, Effect(attack, 0).Enabled)) target.ApplyStatus(MonsterStatus.GreenPoison, Effect(attack, 0).Duration * 1000);
            if (Roll(Effect(attack, 1).Rate, Effect(attack, 1).Enabled)) target.ApplyStatus(MonsterStatus.RedPoison, Effect(attack, 1).Duration * 1000);
        }
        if (!target.UnParalysis && Roll(Effect(attack, 2).Rate, Effect(attack, 2).Enabled)) target.ApplyStatus(MonsterStatus.Paralysis, Effect(attack, 2).Duration * 1000);
        if (!target.UnFrozen && Roll(Effect(attack, 3).Rate, Effect(attack, 3).Enabled)) target.ApplyStatus(MonsterStatus.Frozen, Effect(attack, 3).Duration * 1000);
        if (!target.UnWeb && Roll(Effect(attack, 7).Rate, Effect(attack, 7).Enabled)) target.ApplyStatus(MonsterStatus.Web, Effect(attack, 7).Duration * 1000);
        if (Roll(Effect(attack, 8).Rate, Effect(attack, 8).Enabled)) target.ApplyStatus(MonsterStatus.ZeroArmor, Effect(attack, 8).Duration * 1000);
        if (Roll(Effect(attack, 9).Rate, Effect(attack, 9).Enabled)) target.ApplyStatus(MonsterStatus.ZeroMagicArmor, Effect(attack, 9).Duration * 1000);
        if ((!target.UnForeverFrozen || _host.NextRandom(100) >= target.ForeverFrozenResistance) &&
            Roll(Effect(attack, 10).Rate, Effect(attack, 10).Enabled))
            target.ApplyStatus(MonsterStatus.ForeverFrozen, Effect(attack, 10).Duration * 1000);
    }

    private MonsterAdditionalEffect Effect(MonsterAttackRuntimeConfig attack, int index) =>
        index >= 0 && index < attack.AdditionalEffects.Count ? attack.AdditionalEffects[index] : new(false, 0, 0);

    private bool RollEffect(MonsterAttackRuntimeConfig attack, int index, out int rate)
    {
        var effect = Effect(attack, index);
        rate = effect.Duration;
        return Roll(effect.Rate, effect.Enabled);
    }

    private bool Roll(int rate, bool enabled) => enabled && rate > 0 && _host.NextRandom(rate) == 0;

    private MonsterPosition Step(int x, int y, int direction, int distance) =>
        _host.TryGetPosition(x, y, direction, distance, out var position) ? position : new(x, y);

    private static int DirectionTo(int x1, int y1, int x2, int y2)
    {
        var dx = Math.Sign(x2 - x1);
        var dy = Math.Sign(y2 - y1);
        return (dx, dy) switch
        {
            (0, -1) => 0, (1, -1) => 1, (1, 0) => 2, (1, 1) => 3,
            (0, 1) => 4, (-1, 1) => 5, (-1, 0) => 6, (-1, -1) => 7,
            _ => 0
        };
    }

    private static uint elapsed(uint now, uint then) => unchecked(now - then);
}

/// <summary>Small optional wrapper for an adapter that exposes nearby custom-monster instances.</summary>
public static class CustomMonsterMessages
{
    public const int DigUp = 0x100;
    public const int HealthChanged = 0x101;
}
