using GameOfGeeM2.CSharp.M2Engine;

var host = new ProtectionHost();
var protection = new MonsterProtectionRuntimeConfig { TargetRange = 2, SelfRate = 0 };
var config = new CustomMonsterRuntimeConfig
{
    MoveMode = MonsterMoveMode.Stationary,
    Attacks = new[]
    {
        new MonsterAttackRuntimeConfig
        {
            Enabled = true,
            OperationMode = CustomMonsterOperationMode.Protect,
            HpPercent = 101,
            Rate = 100,
            Protection = protection
        }
    }
};
var monster = new CustomMonster(host, config, 10, 20, 10, 20, 1, 5, 8) { Hp = 100, MaxHp = 100 };
var target = new ProtectionTarget { X = 10, Y = 21 };
monster.SetTarget(target);

if (!monster.AttackTarget()) throw new Exception("protection operation must consume the hit interval");
if (!ReferenceEquals(host.Selected, host.Friend)) throw new Exception("self rate zero selects a friend when friends exist");
if (host.FriendCalls != 2 || host.Applied.Count != 1) throw new Exception("friend range discovery and applications must occur at selected target");
if (!host.Applied.All(x => ReferenceEquals(x.Target, host.Friend) && ReferenceEquals(x.Friend, host.AffectedFriend) &&
                           ReferenceEquals(x.Config, protection)))
    throw new Exception("all nearby friends receive selected protection config");
if (host.RandomBounds.SequenceEqual(new[] { 100, 1 }) is false)
    throw new Exception("self chance then friend selection use Delphi Random upper bounds");
target.X = 20;
if (monster.AttackTarget() || host.FriendCalls != 2) throw new Exception("protection obeys hit cooldown and does not redispatch friend effects");

var fallbackHost = new ProtectionHost { Friends = Array.Empty<ICustomMonsterTarget>() };
var fallback = new CustomMonster(fallbackHost, config, 10, 20, 10, 20, 1, 5, 8) { Hp = 100, MaxHp = 100 };
fallback.SetTarget(new ProtectionTarget { X = 10, Y = 21 });
if (!fallback.AttackTarget() || !ReferenceEquals(fallbackHost.Selected, fallbackHost.Self))
    throw new Exception("empty friend list falls back to self");

var selfConfig = new CustomMonsterRuntimeConfig
{
    MoveMode = MonsterMoveMode.Stationary,
    Attacks = new[]
    {
        new MonsterAttackRuntimeConfig
        {
            Enabled = true,
            OperationMode = CustomMonsterOperationMode.Protect,
            HpPercent = 101,
            Rate = 100,
            Protection = new MonsterProtectionRuntimeConfig { TargetRange = 2, SelfRate = 100 }
        }
    }
};
var selfHost = new ProtectionHost();
var selfSelect = new CustomMonster(selfHost, selfConfig, 10, 20, 10, 20, 1, 5, 8) { Hp = 100, MaxHp = 100 };
selfSelect.SetTarget(new ProtectionTarget { X = 10, Y = 21 });
if (!selfSelect.AttackTarget() || !ReferenceEquals(selfHost.Selected, selfHost.Self))
    throw new Exception("successful self-rate roll selects self even when friends exist");

var incompatibleHost = new BareHost();
var incompatible = new CustomMonster(incompatibleHost, config, 10, 20, 10, 20, 1, 5, 8) { Hp = 100, MaxHp = 100 };
incompatible.SetTarget(new ProtectionTarget { X = 10, Y = 21 });
if (incompatible.AttackTarget()) throw new Exception("protect mode without optional adapter is not faked as an attack");

Console.WriteLine("Custom monster protection selection and adapter dispatch passed.");

sealed class ProtectionTarget : ICustomMonsterTarget
{
    public int Race => 80;
    public int ImageType => 0;
    public int X { get; set; }
    public int Y { get; set; }
    public int Level => 1;
    public int Hp { get; set; } = 100;
    public int MaxHp => 100;
    public int Mp { get; set; }
    public int MaxMp => 100;
    public int SpeedPoint => 1;
    public bool IsDead => false;
    public bool IsGhost => false;
    public bool IsHidden => false;
    public bool IsOffline => false;
    public bool IsStationary => false;
    public bool IsPlayer => false;
    public bool IsHero => false;
    public bool UnPoison => false;
    public bool UnParalysis => false;
    public bool UnFrozen => false;
    public bool UnWeb => false;
    public bool UnForeverFrozen => false;
    public int ForeverFrozenResistance => 0;
    public int DamageAbsorbPoints { get; set; }
    public int DamageAbsorbRate => 0;
    public int DamageAbsorbProbability => 0;
    public int CalculateHitDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode) => 0;
    public int CalculateMagicDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode) => 0;
    public int ApplyAbilityPower(int kind, int damage) => damage;
    public int AbsorbConfiguredDamage(string attackerName, int damage) => damage;
    public int CapDamage(int damage) => damage;
    public int ApplyDamage(int damage, CustomMonster attacker, int attackNumber) => damage;
    public int GetDamageRebound(int damage) => 0;
    public void ApplyReboundDamage(int damage, CustomMonster? attacker, int attackNumber) { }
    public void ApplyStatus(MonsterStatus status, int durationMilliseconds, int value = 0) { }
    public void HealthSpellChanged(int delayMilliseconds) { }
    public void SendDelayedDamage(CustomMonster attacker, int damage, int hp, int maxHp, int attackNumber, string effect, int delayMilliseconds) { }
}

sealed class ProtectionHost : BareHost, ICustomMonsterProtectionHost
{
    public ProtectionTarget Self { get; } = new() { X = 10, Y = 20 };
    public ProtectionTarget Friend { get; } = new() { X = 30, Y = 40 };
    public ProtectionTarget AffectedFriend { get; } = new() { X = 30, Y = 41 };
    public IReadOnlyList<ICustomMonsterTarget> Friends { get; init; } = Array.Empty<ICustomMonsterTarget>();
    public ICustomMonsterTarget? Selected { get; private set; }
    public int FriendCalls { get; private set; }
    public List<int> RandomBounds { get; } = new();
    public List<(ICustomMonsterTarget Target, ICustomMonsterTarget Friend, MonsterProtectionRuntimeConfig Config)> Applied { get; } = new();
    private int _random;

    public ProtectionHost() => Friends = [Friend];
    public override int NextRandom(int exclusiveUpperBound)
    {
        RandomBounds.Add(exclusiveUpperBound);
        return _random++ == 0 ? exclusiveUpperBound > 0 ? exclusiveUpperBound - 1 : 0 : 0;
    }
    public ICustomMonsterTarget SelfTarget(CustomMonster monster) => Self;
    public IReadOnlyList<ICustomMonsterTarget> GetProperFriends(CustomMonster monster, int x, int y, int range)
    {
        FriendCalls++;
        if (FriendCalls == 1) return Friends;
        if (range != 2 || (x, y) is not ((30, 40) or (10, 20)))
            throw new Exception("affected friend query should center on selected target and use ProtectTargetRange");
        return [AffectedFriend];
    }
    public void ApplyProtectionEffects(CustomMonster monster, ICustomMonsterTarget protectedTarget,
        ICustomMonsterTarget affectedFriend, MonsterProtectionRuntimeConfig protection)
    {
        Selected = protectedTarget;
        Applied.Add((protectedTarget, affectedFriend, protection));
    }
}

class BareHost : ICustomMonsterHost
{
    public uint TickCount => 10_000;
    public int MagicAttackRange => 8;
    public bool DoNotAttackOfflinePlayers => false;
    public virtual int NextRandom(int exclusiveUpperBound) => 0;
    public IReadOnlyList<ICustomMonsterTarget> GetObjectsNear(int x, int y, int range) => Array.Empty<ICustomMonsterTarget>();
    public int CountProperTargetsNear(CustomMonster monster, int x, int y, int range) => 0;
    public IReadOnlyList<int> WideAttackOffsets => Array.Empty<int>();
    public ICustomMonsterTarget? GetObjectAt(int x, int y) => null;
    public bool TryGetPosition(int x, int y, int direction, int distance, out MonsterPosition position) { position = new(x, y); return false; }
    public bool IsProperTarget(CustomMonster attacker, ICustomMonsterTarget target) => true;
    public bool IsBaseProperTarget(CustomMonster attacker, ICustomMonsterTarget target) => true;
    public bool IsSameMap(ICustomMonsterTarget target) => true;
    public bool CanWalk(int x, int y) => false;
    public bool MoveTo(CustomMonster monster, int x, int y) => false;
    public void SetTargetPosition(CustomMonster monster, int x, int y) { }
    public void DeleteTarget(CustomMonster monster) { }
    public void SendReferenceMessage(CustomMonster monster, int message, int p1, int p2, int p3, string text) { }
    public void SendAttackAnimation(CustomMonster monster, int attackIndexOneBased, int direction) { }
    public void MoveTarget(ICustomMonsterTarget target, int x, int y) { }
    public void SearchTarget(CustomMonster monster) { }
    public void RunBase(CustomMonster monster) { }
    public void RunMissionMonster(CustomMonster monster) { }
    public void SchedulePersistentEffect(CustomMonster monster, int x, int y, int durationMilliseconds, int power, int attackIndex, int intervalMilliseconds, bool ignoreDefense) { }
    public void Imprison(ICustomMonsterTarget primary, IReadOnlyList<ICustomMonsterTarget> targets, int durationMilliseconds, int range) { }
    public int ApplyAttackerElementBonus(CustomMonster monster, int damage) => damage;
    public int ApplyDamageRateBonus(CustomMonster monster, ICustomMonsterTarget target, int damage) => damage;
    public int ApplyNextDamageModifier(CustomMonster monster, int damage) => damage;
    public bool CanCloseDefense(CustomMonster monster) => false;
    public bool SlaveMayAttack(CustomMonster monster, ICustomMonsterTarget target) => true;
    public bool HasCoolEye(CustomMonster monster) => false;
    public void DigUpNearbyStoneMonsters(CustomMonster monster, int range) { }
    public void PushTargets(CustomMonster monster, IReadOnlyList<ICustomMonsterTarget> targets, int range, bool canPushHigherLevel) { }
    public void TryTeleportRush(CustomMonster monster, ICustomMonsterTarget target, int distance) { }
    public void BasicAttack(CustomMonster monster, ICustomMonsterTarget target, int direction, int attackNumber) { }
    public void DefaultRun(CustomMonster monster) { }
    public void DefaultWondering(CustomMonster monster) { }
}
