using GameOfGeeM2.CSharp.M2Engine;

var host = new Box2Host();
var config = new CustomMonsterRuntimeConfig
{
    Race = 159, // Delphi RC_BOX2: script-trigger monster, not an autonomous actor.
    MinimumAttackRange = 1,
    Attacks = new[]
    {
        new MonsterAttackRuntimeConfig
        {
            Enabled = true,
            HpPercent = 100,
            Rate = 100,
            TargetCount = 1,
            Mode = MonsterAttackMode.Near,
            Shape = MonsterTargetShape.Single,
            NearRange = 1,
            PowerKind = MonsterPowerKind.Physical
        }
    }
};
var monster = new CustomMonster(host, config, x: 10, y: 10, protectX: 10, protectY: 10,
    level: 10, dcMin: 5, dcMax: 10) { Hp = 0, MaxHp = 100 };
var target = new Box2Target { X = 10, Y = 11 };
monster.SetTarget(target);

if (monster.AttackTarget())
    throw new InvalidOperationException("RC_BOX2 must never execute configured or basic attacks.");
if (monster.Target is not null)
    throw new InvalidOperationException("RC_BOX2 AttackTarget must clear the current target.");
if (host.Callbacks != 0 || target.Callbacks != 0)
    throw new InvalidOperationException("RC_BOX2 AttackTarget must return before host or target behavior.");

monster.SetTarget(target);
monster.Run();
if (monster.Target is null)
    throw new InvalidOperationException("RC_BOX2 Run must return before AttackTarget clears its target.");
if (host.Callbacks != 0 || target.Callbacks != 0)
    throw new InvalidOperationException("RC_BOX2 Run must return before autonomous AI or combat callbacks.");

Console.WriteLine("RC_BOX2 attack suppression and Run early exit match Delphi.");

sealed class Box2Host : ICustomMonsterHost
{
    public int Callbacks { get; private set; }
    public uint TickCount => 10_000;
    public int MagicAttackRange => 8;
    public bool DoNotAttackOfflinePlayers => false;
    private T Called<T>(T value) { Callbacks++; return value; }
    private void Called() => Callbacks++;
    public int NextRandom(int exclusiveUpperBound) => Called(0);
    public IReadOnlyList<ICustomMonsterTarget> GetObjectsNear(int x, int y, int range) => Called<IReadOnlyList<ICustomMonsterTarget>>(Array.Empty<ICustomMonsterTarget>());
    public int CountProperTargetsNear(CustomMonster monster, int x, int y, int range) => Called(2);
    public IReadOnlyList<int> WideAttackOffsets => Called<IReadOnlyList<int>>(Array.Empty<int>());
    public ICustomMonsterTarget? GetObjectAt(int x, int y) => Called<ICustomMonsterTarget?>(null);
    public bool TryGetPosition(int x, int y, int direction, int distance, out MonsterPosition position) { Called(); position = new(x, y); return false; }
    public bool IsProperTarget(CustomMonster attacker, ICustomMonsterTarget target) => Called(true);
    public bool IsBaseProperTarget(CustomMonster attacker, ICustomMonsterTarget target) => Called(true);
    public bool IsSameMap(ICustomMonsterTarget target) => Called(true);
    public bool CanWalk(int x, int y) => Called(true);
    public bool MoveTo(CustomMonster monster, int x, int y) => Called(true);
    public void SetTargetPosition(CustomMonster monster, int x, int y) => Called();
    public void DeleteTarget(CustomMonster monster) => Called();
    public void SendReferenceMessage(CustomMonster monster, int message, int p1, int p2, int p3, string text) => Called();
    public void SendAttackAnimation(CustomMonster monster, int attackIndexOneBased, int direction) => Called();
    public void MoveTarget(ICustomMonsterTarget target, int x, int y) => Called();
    public void SearchTarget(CustomMonster monster) => Called();
    public void RunBase(CustomMonster monster) => Called();
    public void RunMissionMonster(CustomMonster monster) => Called();
    public void SchedulePersistentEffect(CustomMonster monster, int x, int y, int durationMilliseconds, int power, int attackIndex, int intervalMilliseconds, bool ignoreDefense) => Called();
    public void Imprison(ICustomMonsterTarget primary, IReadOnlyList<ICustomMonsterTarget> targets, int durationMilliseconds, int range) => Called();
    public int ApplyAttackerElementBonus(CustomMonster monster, int damage) => Called(damage);
    public int ApplyDamageRateBonus(CustomMonster monster, ICustomMonsterTarget target, int damage) => Called(damage);
    public int ApplyNextDamageModifier(CustomMonster monster, int damage) => Called(damage);
    public bool CanCloseDefense(CustomMonster monster) => Called(false);
    public bool SlaveMayAttack(CustomMonster monster, ICustomMonsterTarget target) => Called(true);
    public bool HasCoolEye(CustomMonster monster) => Called(false);
    public void DigUpNearbyStoneMonsters(CustomMonster monster, int range) => Called();
    public void PushTargets(CustomMonster monster, IReadOnlyList<ICustomMonsterTarget> targets, int range, bool canPushHigherLevel) => Called();
    public void TryTeleportRush(CustomMonster monster, ICustomMonsterTarget target, int distance) => Called();
    public void BasicAttack(CustomMonster monster, ICustomMonsterTarget target, int direction, int attackNumber) => Called();
    public void DefaultRun(CustomMonster monster) => Called();
    public void DefaultWondering(CustomMonster monster) => Called();
}

sealed class Box2Target : ICustomMonsterTarget
{
    public int Callbacks { get; private set; }
    private T Called<T>(T value) { Callbacks++; return value; }
    private void Called() => Callbacks++;
    public int Race => 80;
    public int ImageType => 0;
    public int X { get; set; }
    public int Y { get; set; }
    public int Level => 1;
    public int Hp { get; set; } = 100;
    public int MaxHp => 100;
    public int Mp { get; set; } = 10;
    public int MaxMp => 10;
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
    public int CalculateHitDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode) => Called(power);
    public int CalculateMagicDamage(CustomMonster attacker, int power, bool ignoreDefense, int shieldMode) => Called(power);
    public int ApplyAbilityPower(int kind, int damage) => Called(damage);
    public int AbsorbConfiguredDamage(string attackerName, int damage) => Called(damage);
    public int CapDamage(int damage) => Called(damage);
    public int ApplyDamage(int damage, CustomMonster attacker, int attackNumber) { Called(); Hp -= damage; return damage; }
    public int GetDamageRebound(int damage) => Called(0);
    public void ApplyReboundDamage(int damage, CustomMonster? attacker, int attackNumber) => Called();
    public void ApplyStatus(MonsterStatus status, int durationMilliseconds, int value = 0) => Called();
    public void HealthSpellChanged(int delayMilliseconds) => Called();
    public void SendDelayedDamage(CustomMonster attacker, int damage, int hp, int maxHp, int attackNumber, string effect, int delayMilliseconds) => Called();
}
