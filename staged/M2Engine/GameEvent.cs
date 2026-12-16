using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Integration contract for the M2Engine types used by GameEvent.pas.
/// Implementations are supplied by the migrated map/game-object layer.
/// </summary>
public interface IGameEventEnvironment
{
    void AddToMap(int x, int y, TGameEvent gameEvent);
    void DeleteFromMap(int x, int y, TGameEvent gameEvent);
    IReadOnlyList<IGameEventActor> GetBaseObjects(int x, int y, bool excludeDead);
    IGameEventActor? GetMovingObject(int x, int y, bool excludeDead);
    IReadOnlyList<IGameEventActor> GetRangeBaseObjects(int x, int y, int range, bool excludeDead);
}

public sealed class GameEventAbilities
{
    public long HP { get; set; }
    public long MaxHP { get; set; }
    public long MP { get; set; }
    public long MaxMP { get; set; }
}

/// <summary>Adapter for TBaseObject/TSmartObject methods and fields used by this unit.</summary>
public interface IGameEventActor
{
    IGameEventEnvironment? Environment { get; }
    int X { get; }
    int Y { get; }
    int Direction { get; }
    int RaceServer { get; }
    bool IsGhost { get; }
    bool IsDead { get; }
    bool UnFireCross { get; }
    bool UnPoison { get; }
    bool UnParalysis { get; }
    bool UnFrozen { get; }
    bool UnCobwebWinding { get; }
    bool UnForeverFrozen { get; }
    uint UnForeverFrozenRate { get; }
    bool CobwebWindingStatus { get; }
    GameEventAbilities Abilities { get; }

    bool IsProperTarget(IGameEventActor target);
    object? UserMagicAt(int index);
    int GetMagStruckDamage(IGameEventActor attacker, int damage);
    int NewAbilPower(int abilityIndex, int damage);
    void SendMsg(IGameEventActor? source, int messageId, int p1, int p2, int p3, int p4, string text);
    void SendRefMsg(int messageId, long p1, object? p2, long p3, long p4, string text, int delay = 0);
    void OpenCobwebWinding(int seconds);
    void OpenForeverFrozen(int seconds);
    void OpenZeroAC(int seconds);
    void OpenZeroMAC(int seconds);
    void MakePosion(int poisonType, int seconds, int power);
    void MakeFrozen(int seconds);
    void DamageHealth(int damage);
    void HealthSpellChanged(int value);
    int StatusTime(int statusType);
}

/// <summary>
/// Runtime services corresponding to M2Share/ObjBase globals. Combat formulas
/// remain in the engine adapter so this unit does not silently change them.
/// </summary>
public interface IGameEventRuntime
{
    uint TickCount { get; }
    int Random(int exclusiveUpperBound);
    bool DisableChangeMapFireCross { get; }
    int GetFireWallDamage(int damage, IGameEventActor source, IGameEventActor target, int magicIndex);
    void LogException(string message);
}

public static class GameEventRuntime
{
    private static IGameEventRuntime _current = new DefaultGameEventRuntime();

    public static IGameEventRuntime Current
    {
        get => _current;
        set => _current = value ?? throw new ArgumentNullException(nameof(value));
    }

    private sealed class DefaultGameEventRuntime : IGameEventRuntime
    {
        private readonly object _randomLock = new();
        private readonly Random _random = new();

        public uint TickCount => unchecked((uint)Environment.TickCount64);
        public bool DisableChangeMapFireCross => true;

        public int Random(int exclusiveUpperBound)
        {
            lock (_randomLock)
                return _random.Next(exclusiveUpperBound);
        }

        public int GetFireWallDamage(int damage, IGameEventActor source, IGameEventActor target, int magicIndex) =>
            throw new NotSupportedException("Connect the migrated ObjBase inner-power formulas through IGameEventRuntime.");

        public void LogException(string message) => Trace.WriteLine(message);
    }
}

public readonly record struct AdditionalDamage(bool Checked, byte Rate, ushort Time);

public enum TAdditionalFeatures
{
    afNone,
    afPalsy,
    afGreenPoison,
    afRedPoison,
    afFreeze,
    afCobweb
}

public static class GameEventConstants
{
    public const int RC_PLAYOBJECT = 0;
    public const int RC_HEROOBJECT = 1;
    public const int RC_PLAYMOSTER = 150;
    public const int OBJ_EVENT = 3;
    public const int OBJ_MAP_EFFECT = 9;
    public const int RM_MAGSTRUCK_MINE = 30001;
    public const int RM_STRUCK = 20048;
    public const int RM_SHOWEVENT = 20108;
    public const int ET_ICEPEAK = 10;
    public const int ET_MAPEFFECT = 100;
    public const int ET_SPRINGS1 = 122;
    public const int ET_SPRINGS2 = 123;
    public const int ET_SPRINGS3 = 124;
    public const int ET_SPRINGS_LIGHT = 125;
    public const int POISON_DECHEALTH = 0;
    public const int POISON_DAMAGEARMOR = 1;
    public const int POISON_STONE = 5;
    public const int STATE_FROZEN = 12;
}

/// <summary>Base counterpart of Delphi TGameEvent.</summary>
public class TGameEvent : IDisposable
{
    public byte nVisibleFlag;
    public IGameEventEnvironment? m_Envir;
    public int m_nX;
    public int m_nY;
    public int m_nEventType;
    public int m_nEventParam;
    public uint m_dwOpenStartTick;
    public uint m_dwAddTime;
    public uint m_dwContinueTime;
    public uint m_dwCloseTick;
    public bool m_boClosed;
    public int m_nDamage;
    public IGameEventActor? m_OwnBaseObject;
    public uint m_dwRunStart;
    public uint m_dwRunTick;
    public bool m_boVisible;
    public bool m_boActive;
    public bool m_boClose;
    public bool m_boAllowClose;

    public int ObjectGameType { get; protected set; }

    public TGameEvent(IGameEventEnvironment? environment, int x, int y, int type, int duration, bool visible)
    {
        var runtime = GameEventRuntime.Current;
        ObjectGameType = GameEventConstants.OBJ_EVENT;
        m_dwAddTime = runtime.TickCount; // inherited TGameObject.Create
        m_dwOpenStartTick = runtime.TickCount;
        m_nEventType = type;
        m_nEventParam = 0;
        m_dwContinueTime = unchecked((uint)duration);
        m_boVisible = visible;
        m_boClosed = false;
        m_Envir = environment;
        m_nX = x;
        m_nY = y;
        m_boActive = true;
        m_nDamage = 0;
        m_OwnBaseObject = null;
        m_dwRunStart = runtime.TickCount;
        m_dwRunTick = 500;
        m_boAllowClose = true;

        if (m_Envir is not null && m_boVisible)
            m_Envir.AddToMap(m_nX, m_nY, this);
        else
            m_boVisible = false;
    }

    public virtual void Run()
    {
        var now = GameEventRuntime.Current.TickCount;
        if (m_boAllowClose && Elapsed(m_dwOpenStartTick, now) > m_dwContinueTime)
        {
            m_boClosed = true;
            Close();
        }

        if (m_OwnBaseObject is { } owner && (owner.IsGhost || owner.IsDead))
            m_OwnBaseObject = null;
    }

    public virtual void Close()
    {
        m_dwCloseTick = GameEventRuntime.Current.TickCount;
        if (!m_boVisible)
            return;

        m_boVisible = false;
        if (m_Envir is not null)
            m_Envir.DeleteFromMap(m_nX, m_nY, this);
        m_Envir = null;
    }

    public virtual void Dispose()
    {
        if (m_Envir is not null)
            m_Envir.DeleteFromMap(m_nX, m_nY, this);
        GC.SuppressFinalize(this);
    }

    internal static uint TickDiff(uint start, uint end) =>
        end >= start ? end - start : unchecked(uint.MaxValue - start + end);

    internal static uint Elapsed(uint start, uint end) => unchecked(end - start);

    internal static bool ElapsedAtLeast(uint start, uint end, int seconds) =>
        unchecked((long)Elapsed(start, end)) >= unchecked(seconds * 1000);

    internal static bool ElapsedGreater(uint start, uint end, int seconds) =>
        unchecked((long)Elapsed(start, end)) > unchecked(seconds * 1000);
}

public sealed class TStoneMineEvent : TGameEvent
{
    public int m_nMineCount;
    public int m_nAddStoneCount;
    public uint m_dwAddStoneMineTick;

    public TStoneMineEvent(IGameEventEnvironment? environment, int x, int y, int type)
        : base(environment, x, y, type, 0, false)
    {
        var runtime = GameEventRuntime.Current;
        m_boVisible = false;
        m_nMineCount = runtime.Random(200);
        m_dwAddStoneMineTick = runtime.TickCount;
        m_boActive = false;
        m_nAddStoneCount = runtime.Random(80);
        m_boAllowClose = false;
    }

    public void AddStoneMine()
    {
        m_nMineCount = m_nAddStoneCount;
        m_dwAddStoneMineTick = GameEventRuntime.Current.TickCount;
    }
}

public sealed class TPileStones : TGameEvent
{
    public TPileStones(IGameEventEnvironment? environment, int x, int y, int type, int time)
        : base(environment, x, y, type, time, true) => m_nEventParam = 1;

    public void AddEventParam()
    {
        if (m_nEventParam < 5)
            m_nEventParam++;
    }
}

public sealed class THolyCurtainEvent : TGameEvent
{
    public THolyCurtainEvent(IGameEventEnvironment? environment, int x, int y, int type, int time)
        : base(environment, x, y, type, time, true) { }
}

public sealed class TImprisonCurtainEvent : TGameEvent
{
    public TImprisonCurtainEvent(IGameEventEnvironment? environment, int x, int y, int type, int time)
        : base(environment, x, y, type, time, true) { }
}

public class TSafeEvent : TGameEvent
{
    public int Dir { get; }

    public TSafeEvent(IGameEventEnvironment? environment, int x, int y, int type, int direction)
        : base(environment, x, y, type, unchecked((int)GameEventRuntime.Current.TickCount), true)
    {
        Dir = direction;
        m_boAllowClose = false;
    }
}

public sealed class TSafeEventEx : TSafeEvent
{
    private readonly int _showTime;
    private readonly uint _createTick;

    public TSafeEventEx(IGameEventEnvironment? environment, int x, int y, int type, int direction, int showTime)
        : base(environment, x, y, type, direction)
    {
        m_boAllowClose = true;
        _showTime = showTime;
        _createTick = GameEventRuntime.Current.TickCount;
    }

    public override void Run()
    {
        if (!m_boClosed && m_boAllowClose && ElapsedAtLeast(_createTick, GameEventRuntime.Current.TickCount, _showTime))
        {
            m_boClosed = true;
            Close();
        }
    }
}

public sealed class TIcePeakEvent : TGameEvent
{
    public TIcePeakEvent(IGameEventActor creator)
        : base(creator.Environment, creator.X, creator.Y, GameEventConstants.ET_ICEPEAK, 0, true)
    {
        m_nEventParam = creator.Direction;
        m_OwnBaseObject = creator;
    }

    public override void Run()
    {
        if (m_OwnBaseObject is { IsGhost: true })
        {
            m_dwOpenStartTick = GameEventRuntime.Current.TickCount;
            m_dwContinueTime = 60_000;
            m_OwnBaseObject = null;
        }
        if (m_OwnBaseObject is null)
            base.Run();
    }
}

public sealed class TFireBurnEvent : TGameEvent
{
    private readonly bool _cobwebAttack;
    private new uint m_dwRunTick;

    public TFireBurnEvent(IGameEventActor creator, int x, int y, int type, int time, int damage, bool cobwebAttack = false)
        : base(creator.Environment, x, y, type, time, true)
    {
        m_nDamage = damage;
        _cobwebAttack = cobwebAttack;
        m_OwnBaseObject = creator;
    }

    public override void Run()
    {
        var runtime = GameEventRuntime.Current;
        if (Elapsed(m_dwRunTick, runtime.TickCount) > 3000)
        {
            m_dwRunTick = runtime.TickCount;
            if (m_Envir is not null)
            {
                foreach (var target in m_Envir.GetBaseObjects(m_nX, m_nY, true))
                {
                    if (target is null || m_OwnBaseObject is not { } owner || !owner.IsProperTarget(target))
                        continue;

                    var power = owner.RaceServer is GameEventConstants.RC_PLAYOBJECT or GameEventConstants.RC_HEROOBJECT or GameEventConstants.RC_PLAYMOSTER
                        ? runtime.GetFireWallDamage(m_nDamage, owner, target, 22)
                        : m_nDamage;

                    if (!target.UnFireCross)
                        target.SendMsg(owner, GameEventConstants.RM_MAGSTRUCK_MINE, 0, power, 0, 22, string.Empty);
                    if (_cobwebAttack)
                        target.OpenCobwebWinding(5);
                }
            }
        }

        base.Run();
        if (runtime.DisableChangeMapFireCross && !m_boClosed &&
            (m_OwnBaseObject is null || m_OwnBaseObject.Environment != m_Envir))
        {
            m_boClosed = true;
            Close();
        }
    }
}

public sealed class TFlowerEvent : TGameEvent
{
    public TFlowerEvent(IGameEventEnvironment? environment, int x, int y, int type, int time)
        : base(environment, x, y, type, time, true) { }
}

public sealed class TMapEffectExEvent : TGameEvent
{
    public TMapEffectExEvent(IGameEventEnvironment? environment, int x, int y, int type)
        : base(environment, x, y, type, 10_000, true) { }
}

public sealed class TMapEffectEvent : TGameEvent
{
    public IGameEventActor? m_ViewPlayer;
    public int m_nID;
    public int m_nLoopCount;
    public int m_nFileIndex;
    public int m_nImageIndex;
    public int m_nImageCount;
    public uint m_dwSpeedTick;
    public uint m_dwSpeedTime;
    public byte m_btBlend;
    public byte m_btLight;

    public TMapEffectEvent(IGameEventActor? viewPlayer, IGameEventEnvironment? environment, int x, int y,
        int fileIndex, int imageIndex, int imageCount, int loopCount, int speedTime, bool blend, byte light, int id)
        : base(environment, x, y, GameEventConstants.ET_MAPEFFECT, 0, true)
    {
        m_ViewPlayer = viewPlayer;
        m_nID = id;
        m_btLight = light;
        m_boAllowClose = loopCount >= 0;
        ObjectGameType = GameEventConstants.OBJ_MAP_EFFECT;
        m_nFileIndex = fileIndex;
        m_nImageIndex = imageIndex;
        m_nImageCount = imageCount;
        m_nLoopCount = loopCount;
        m_dwSpeedTime = unchecked((uint)speedTime);
        m_dwSpeedTick = unchecked(GameEventRuntime.Current.TickCount + m_dwSpeedTime * (uint)imageCount * (uint)loopCount);
        m_btBlend = blend ? (byte)1 : (byte)0;
        m_nEventParam = m_btBlend;
    }

    public override void Run()
    {
        if (!m_boClosed && m_boAllowClose && GameEventRuntime.Current.TickCount > m_dwSpeedTick)
        {
            m_boClosed = true;
            Close();
        }
    }
}

public sealed class TCustomEffectEvent : TGameEvent
{
    private readonly bool _attackIgnoreDefence;
    private readonly int _additionalHP0;
    private readonly int _attackRange;
    private readonly int _attackInterval;
    private readonly AdditionalDamage[] _additionalDamages;

    public ushort OwnerAppr { get; }
    public byte AttackIndex { get; }

    public TCustomEffectEvent(IGameEventActor creator, int x, int y, int type, int time, int damage,
        bool attackIgnoreDefence, int additionalHP0, ushort ownerAppr, byte attackIndex,
        int attackRange, int attackInterval, IReadOnlyList<AdditionalDamage> additionalDamages)
        : base(creator.Environment, x, y, type, time, true)
    {
        m_nDamage = damage;
        m_OwnBaseObject = creator;
        _attackIgnoreDefence = attackIgnoreDefence;
        _additionalHP0 = additionalHP0;
        OwnerAppr = ownerAppr;
        AttackIndex = attackIndex;
        _attackRange = attackRange;
        _attackInterval = attackInterval <= 0 ? 1 : attackInterval;
        _additionalDamages = CopyDamageArray(additionalDamages);
    }

    public override void Run()
    {
        var runtime = GameEventRuntime.Current;
        if (ElapsedGreater(m_dwRunTick, runtime.TickCount, _attackInterval))
        {
            m_dwRunTick = runtime.TickCount;
            if (m_Envir is not null)
            {
                var targets = _attackRange == 0
                    ? SingleTarget(m_Envir.GetMovingObject(m_nX, m_nY, true))
                    : m_Envir.GetRangeBaseObjects(m_nX, m_nY, _attackRange, true);

                if ((m_OwnBaseObject is { IsDead: true }) || (m_OwnBaseObject is { IsGhost: true }))
                    m_OwnBaseObject = null;

                foreach (var target in targets)
                {
                    if (target is null || m_OwnBaseObject is not { } owner || !owner.IsProperTarget(target))
                        continue;

                    var damage = _attackIgnoreDefence ? target.GetMagStruckDamage(owner, m_nDamage) : m_nDamage;
                    damage = target.NewAbilPower(3, damage);

                    if (damage > 0)
                    {
                        if (RollZero(_additionalDamages[5], runtime))
                        {
                            int heal = RoundExtendedSteal(damage, _additionalDamages[5].Time);
                            if (heal > 0)
                                owner.Abilities.HP = Math.Min((long)owner.Abilities.HP + heal, owner.Abilities.MaxHP);
                        }

                        if (RollZero(_additionalDamages[6], runtime))
                        {
                            int mana = RoundExtendedSteal(damage, _additionalDamages[6].Time);
                            if (mana > 0 && target.Abilities.MP > 0)
                            {
                                if (target.Abilities.MP < mana)
                                    mana = (int)target.Abilities.MP;
                                if (mana > 0)
                                {
                                    owner.Abilities.MP = Math.Min(owner.Abilities.MP + mana, owner.Abilities.MaxMP);
                                    target.Abilities.MP = Math.Max(target.Abilities.MP - mana, 0);
                                    target.HealthSpellChanged(50);
                                }
                            }
                        }
                    }

                    target.SendMsg(owner, GameEventConstants.RM_MAGSTRUCK_MINE, 0, damage, 0, 22, string.Empty);
                    ApplyCustomAdditionalEffects(target, runtime);
                }
            }
        }

        base.Run();
        if (runtime.DisableChangeMapFireCross && !m_boClosed)
        {
            if (m_OwnBaseObject is null || m_OwnBaseObject.Environment != m_Envir || m_OwnBaseObject.IsDead || m_OwnBaseObject.IsGhost)
            {
                m_boClosed = true;
                Close();
            }
        }
    }

    private void ApplyCustomAdditionalEffects(IGameEventActor target, IGameEventRuntime runtime)
    {
        if (!target.UnPoison)
        {
            if (RollZero(_additionalDamages[0], runtime)) target.MakePosion(GameEventConstants.POISON_DECHEALTH, _additionalDamages[0].Time, _additionalHP0);
            if (RollZero(_additionalDamages[1], runtime)) target.MakePosion(GameEventConstants.POISON_DAMAGEARMOR, _additionalDamages[1].Time, 0);
        }
        if (!target.UnParalysis && RollZero(_additionalDamages[2], runtime)) target.MakePosion(GameEventConstants.POISON_STONE, _additionalDamages[2].Time, 0);
        if (!target.UnFrozen && RollZero(_additionalDamages[3], runtime)) target.MakeFrozen(_additionalDamages[3].Time);
        if ((!target.UnForeverFrozen || runtime.Random(100) >= target.UnForeverFrozenRate) && RollZero(_additionalDamages[10], runtime)) target.OpenForeverFrozen(_additionalDamages[10].Time);
        if (!target.UnCobwebWinding && RollZero(_additionalDamages[7], runtime)) target.OpenCobwebWinding(_additionalDamages[7].Time);
        if (RollZero(_additionalDamages[8], runtime)) target.OpenZeroAC(_additionalDamages[8].Time);
        if (RollZero(_additionalDamages[9], runtime)) target.OpenZeroMAC(_additionalDamages[9].Time);
    }

    private static bool RollZero(AdditionalDamage damage, IGameEventRuntime runtime) =>
        damage.Checked && runtime.Random(damage.Rate) == 0 && damage.Time > 0;

    internal static int RoundExtendedSteal(int damage, ushort time)
    {
        // Delphi evaluates damage / 100 and the following * time as separate
        // Win32 Extended operations. Round each to a 64-bit significand before
        // Delphi's nearest-even Round, then preserve the unchecked Integer cast.
        Binary80Value divided = Binary80Value.FromRational(damage, 100);
        Binary80Value scaled = divided.Multiply(time);
        return unchecked((int)scaled.RoundToInt64());
    }

    private readonly record struct Binary80Value(bool Negative, ulong Significand, int Exponent)
    {
        public static Binary80Value FromRational(BigInteger numerator, BigInteger denominator)
        {
            if (denominator <= BigInteger.Zero)
                throw new ArgumentOutOfRangeException(nameof(denominator));
            if (numerator.IsZero)
                return new Binary80Value(false, 0, 0);

            bool negative = numerator.Sign < 0;
            BigInteger magnitude = BigInteger.Abs(numerator);
            int binaryExponent = checked((int)(magnitude.GetBitLength() - denominator.GetBitLength()));
            if (CompareRatioToPowerOfTwo(magnitude, denominator, binaryExponent) < 0)
                binaryExponent--;

            int unitExponent = binaryExponent - 63;
            BigInteger scaledNumerator = magnitude;
            BigInteger scaledDenominator = denominator;
            if (unitExponent >= 0)
                scaledDenominator <<= unitExponent;
            else
                scaledNumerator <<= -unitExponent;

            BigInteger significand = RoundPositiveRatioToEven(scaledNumerator, scaledDenominator);
            if (significand == (BigInteger.One << 64))
            {
                significand >>= 1;
                unitExponent++;
            }

            return new Binary80Value(negative, checked((ulong)significand), unitExponent);
        }

        public Binary80Value Multiply(int integer)
        {
            if (Significand == 0 || integer == 0)
                return new Binary80Value(false, 0, 0);

            BigInteger numerator = (BigInteger)Significand * BigInteger.Abs((long)integer);
            BigInteger denominator = BigInteger.One;
            if (Exponent >= 0)
                numerator <<= Exponent;
            else
                denominator <<= -Exponent;

            Binary80Value product = FromRational(numerator, denominator);
            return product with { Negative = Negative ^ (integer < 0) };
        }

        public long RoundToInt64()
        {
            if (Significand == 0)
                return 0;

            BigInteger magnitude = Significand;
            if (Exponent >= 0)
                magnitude <<= Exponent;
            else
                magnitude = RoundPositiveRatioToEven(magnitude, BigInteger.One << -Exponent);

            BigInteger rounded = Negative ? -magnitude : magnitude;
            if (rounded < long.MinValue || rounded > long.MaxValue)
                throw new OverflowException("Rounded steal is outside Delphi Int64 range.");
            return (long)rounded;
        }
    }

    private static int CompareRatioToPowerOfTwo(BigInteger numerator, BigInteger denominator, int exponent)
        => exponent >= 0
            ? numerator.CompareTo(denominator << exponent)
            : (numerator << -exponent).CompareTo(denominator);

    private static BigInteger RoundPositiveRatioToEven(BigInteger numerator, BigInteger denominator)
    {
        BigInteger quotient = BigInteger.DivRem(numerator, denominator, out BigInteger remainder);
        int midpointComparison = (remainder * 2).CompareTo(denominator);
        if (midpointComparison > 0 || (midpointComparison == 0 && !quotient.IsEven))
            quotient++;
        return quotient;
    }

    internal static IReadOnlyList<IGameEventActor> SingleTarget(IGameEventActor? target) =>
        target is null ? Array.Empty<IGameEventActor>() : new[] { target };

    internal static AdditionalDamage[] CopyDamageArray(IReadOnlyList<AdditionalDamage> values)
    {
        if (values.Count != 12)
            throw new ArgumentException("GameEvent requires the Delphi fixed array [0..11] of additional-damage settings.", nameof(values));
        var copy = new AdditionalDamage[12];
        for (var i = 0; i < copy.Length; i++) copy[i] = values[i];
        return copy;
    }
}

public sealed class TCustomMagicEffectEvent : TGameEvent
{
    private readonly bool _attackIgnoreDefence;
    private readonly int _additionalHP0;
    private readonly int _attackRange;
    private readonly int _attackInterval;
    private readonly AdditionalDamage[] _additionalDamages;

    public ushort MagicID { get; }
    public ushort NewLevel { get; }

    public TCustomMagicEffectEvent(IGameEventActor creator, int x, int y, int type, int time, int damage,
        bool attackIgnoreDefence, int additionalHP0, ushort magicId, ushort newLevel,
        int attackRange, int attackInterval, IReadOnlyList<AdditionalDamage> additionalDamages)
        : base(creator.Environment, x, y, type, time, true)
    {
        m_nDamage = damage;
        m_OwnBaseObject = creator;
        _attackIgnoreDefence = attackIgnoreDefence;
        _additionalHP0 = additionalHP0;
        MagicID = magicId;
        NewLevel = newLevel;
        _attackRange = attackRange;
        _attackInterval = attackInterval <= 0 ? 1 : attackInterval;
        _additionalDamages = TCustomEffectEvent.CopyDamageArray(additionalDamages);
        m_dwRunTick = GameEventRuntime.Current.TickCount;
    }

    public override void Run()
    {
        var runtime = GameEventRuntime.Current;
        if (ElapsedGreater(m_dwRunTick, runtime.TickCount, _attackInterval))
        {
            m_dwRunTick = runtime.TickCount;
            if (m_Envir is not null)
            {
                var targets = _attackRange == 0
                    ? TCustomEffectEvent.SingleTarget(m_Envir.GetMovingObject(m_nX, m_nY, true))
                    : m_Envir.GetRangeBaseObjects(m_nX, m_nY, _attackRange, true);

                foreach (var target in targets)
                {
                    if (target is null || m_OwnBaseObject is not { } owner || !owner.IsProperTarget(target))
                        continue;

                    // Delphi's active implementation sends the unmodified damage; its
                    // earlier local damage calculation is commented out in the source.
                    var damage = m_nDamage;
                    target.SendMsg(owner, GameEventConstants.RM_MAGSTRUCK_MINE, 0, damage, 0, MagicID, string.Empty);
                    if (!target.UnPoison)
                    {
                        if (RollChance(_additionalDamages[0], runtime)) target.MakePosion(GameEventConstants.POISON_DECHEALTH, _additionalDamages[0].Time, _additionalHP0);
                        if (RollChance(_additionalDamages[1], runtime)) target.MakePosion(GameEventConstants.POISON_DAMAGEARMOR, _additionalDamages[1].Time, 0);
                    }
                    if (!target.UnParalysis && RollChance(_additionalDamages[2], runtime)) target.MakePosion(GameEventConstants.POISON_STONE, _additionalDamages[2].Time, 0);
                    if (!target.UnFrozen && RollChance(_additionalDamages[3], runtime)) target.MakeFrozen(_additionalDamages[3].Time);
                    if ((!target.UnForeverFrozen || runtime.Random(100) >= target.UnForeverFrozenRate) && RollChance(_additionalDamages[10], runtime)) target.OpenForeverFrozen(_additionalDamages[10].Time);
                    if (!target.UnCobwebWinding && RollChance(_additionalDamages[7], runtime)) target.OpenCobwebWinding(_additionalDamages[7].Time);
                    if (RollChance(_additionalDamages[8], runtime)) target.OpenZeroAC(_additionalDamages[8].Time);
                    if (RollChance(_additionalDamages[9], runtime)) target.OpenZeroMAC(_additionalDamages[9].Time);
                }
            }
        }

        base.Run();
        if (runtime.DisableChangeMapFireCross && !m_boClosed &&
            (m_OwnBaseObject is null || m_OwnBaseObject.Environment != m_Envir))
        {
            m_boClosed = true;
            Close();
        }
    }

    private static bool RollChance(AdditionalDamage damage, IGameEventRuntime runtime) =>
        damage.Checked && runtime.Random(100) < damage.Rate && damage.Time > 0;
}

public sealed class TMapMagicGameEvent : TGameEvent
{
    private uint _visibleTick;
    private bool _keepVisible;
    private int _attackTime;

    public TAdditionalFeatures FAdditional;
    public bool KeepVisible { get => _keepVisible; set => _keepVisible = value; }
    public uint VisibleTick { get => _visibleTick; set => _visibleTick = value; }
    public int AttackTime { get => _attackTime; set => _attackTime = value; }

    public TMapMagicGameEvent(IGameEventEnvironment? environment, int x, int y, int type)
        : base(environment, x, y, type, unchecked((int)GameEventRuntime.Current.TickCount), true) => m_boAllowClose = false;

    public override void Run()
    {
        var runtime = GameEventRuntime.Current;
        if (m_Envir is not null && ElapsedAtLeast(m_dwRunTick, runtime.TickCount, _attackTime))
        {
            m_dwRunTick = runtime.TickCount;
            var baseObjects = m_Envir.GetBaseObjects(m_nX, m_nY, true);
            var targets = new IGameEventActor[baseObjects.Count];
            for (var i = 0; i < targets.Length; i++)
                targets[i] = baseObjects[i];
            foreach (var target in targets)
            {
                if (target is null || target.RaceServer != GameEventConstants.RC_PLAYOBJECT)
                    continue;

                _visibleTick = runtime.TickCount;
                if (!_keepVisible)
                    target.SendRefMsg(GameEventConstants.RM_SHOWEVENT, MakeWord(m_nEventType, m_nEventParam), this, m_nX, m_nY, string.Empty);

                target.DamageHealth(m_nDamage);
                target.SendRefMsg(GameEventConstants.RM_STRUCK, m_nDamage, target.Abilities.HP, target.Abilities.MaxHP, 0, string.Empty, 200);

                if (m_nEventType is GameEventConstants.ET_SPRINGS1 or GameEventConstants.ET_SPRINGS2 or GameEventConstants.ET_SPRINGS3)
                    target.SendRefMsg(GameEventConstants.RM_SHOWEVENT, GameEventConstants.ET_SPRINGS_LIGHT, this, m_nX, m_nY, string.Empty);

                switch (FAdditional)
                {
                    case TAdditionalFeatures.afPalsy:
                        if (target.StatusTime(GameEventConstants.POISON_STONE) == 0 && runtime.Random(10) == 0) target.MakePosion(GameEventConstants.POISON_STONE, 3, 0);
                        break;
                    case TAdditionalFeatures.afGreenPoison:
                        if (target.StatusTime(GameEventConstants.POISON_DECHEALTH) == 0) target.MakePosion(GameEventConstants.POISON_DECHEALTH, m_nDamage, 0);
                        break;
                    case TAdditionalFeatures.afRedPoison:
                        if (target.StatusTime(GameEventConstants.POISON_DAMAGEARMOR) == 0) target.MakePosion(GameEventConstants.POISON_DAMAGEARMOR, m_nDamage, 0);
                        break;
                    case TAdditionalFeatures.afFreeze:
                        if (target.StatusTime(GameEventConstants.STATE_FROZEN) == 0 && runtime.Random(10) == 0) target.MakeFrozen(3);
                        break;
                    case TAdditionalFeatures.afCobweb:
                        if (!target.CobwebWindingStatus && runtime.Random(10) == 0) target.OpenCobwebWinding(3);
                        break;
                }
            }
        }
        base.Run();
    }

    private static ushort MakeWord(int low, int high) => unchecked((ushort)((low & 0xff) | ((high & 0xff) << 8)));
}

public sealed class TEventManager : IDisposable
{
    public List<TGameEvent> m_EventList { get; } = new();
    public List<TGameEvent> m_ClosedEventList { get; } = new();
    public List<TGameEvent> m_StoneMineEventList { get; } = new();
    public int m_nProcEventIDx;
    public int m_nProcStoneMineEventIDx;

    public TGameEvent? GetGameEvent(IGameEventEnvironment? environment, int x, int y, int type)
    {
        foreach (var gameEvent in m_EventList)
        {
            if (gameEvent is not null && gameEvent.m_Envir == environment && gameEvent.m_nX == x && gameEvent.m_nY == y && gameEvent.m_nEventType == type)
                return gameEvent;
        }
        return null;
    }

    public void AddEvent(TGameEvent gameEvent, bool notMine = true) =>
        (notMine ? m_EventList : m_StoneMineEventList).Add(gameEvent);

    public void Run()
    {
        var runtime = GameEventRuntime.Current;
        var timeLimited = false;
        var checkTime = runtime.TickCount;
        var index = m_nProcEventIDx;
        try
        {
            while (index < m_EventList.Count)
            {
                var gameEvent = m_EventList[index];
                if (gameEvent.m_boActive && TGameEvent.TickDiff(gameEvent.m_dwRunStart, runtime.TickCount) > 250)
                {
                    gameEvent.m_dwRunStart = runtime.TickCount;
                    gameEvent.Run();
                }
                if (gameEvent.m_boClosed)
                {
                    m_ClosedEventList.Add(gameEvent);
                    m_EventList.RemoveAt(index);
                    continue;
                }
                index++;
                if (TGameEvent.TickDiff(checkTime, runtime.TickCount) > 10)
                {
                    timeLimited = true;
                    m_nProcEventIDx = index;
                    break;
                }
            }
            if (!timeLimited) m_nProcEventIDx = 0;
        }
        catch
        {
            runtime.LogException("[Exception] TEventManager.Run 1");
        }

        timeLimited = false;
        checkTime = runtime.TickCount;
        index = m_nProcStoneMineEventIDx;
        try
        {
            while (index < m_StoneMineEventList.Count)
            {
                var gameEvent = m_StoneMineEventList[index];
                if (TGameEvent.TickDiff(checkTime, runtime.TickCount) > 10)
                {
                    timeLimited = true;
                    m_nProcStoneMineEventIDx = index;
                    break;
                }
                if (TGameEvent.TickDiff(gameEvent.m_dwAddTime, runtime.TickCount) >= 60u * 1000u * 60u)
                {
                    gameEvent.m_Envir?.DeleteFromMap(gameEvent.m_nX, gameEvent.m_nY, gameEvent);
                    gameEvent.Close();
                    m_ClosedEventList.Add(gameEvent);
                    m_StoneMineEventList.RemoveAt(index);
                    continue;
                }
                index++;
                if (TGameEvent.TickDiff(checkTime, runtime.TickCount) > 10)
                {
                    timeLimited = true;
                    m_nProcStoneMineEventIDx = index;
                    break;
                }
            }
            if (!timeLimited) m_nProcStoneMineEventIDx = 0;
        }
        catch
        {
            runtime.LogException("[Exception] TEventManager.Run 2");
        }

        for (var i = m_ClosedEventList.Count - 1; i >= 0; i--)
        {
            var gameEvent = m_ClosedEventList[i];
            if (TGameEvent.Elapsed(gameEvent.m_dwCloseTick, runtime.TickCount) > 5u * 60u * 1000u)
            {
                m_ClosedEventList.RemoveAt(i);
                gameEvent.Dispose();
            }
        }
    }

    public void Dispose()
    {
        foreach (var gameEvent in m_EventList) gameEvent.Dispose();
        foreach (var gameEvent in m_StoneMineEventList) gameEvent.Dispose();
        foreach (var gameEvent in m_ClosedEventList) gameEvent.Dispose();
        m_EventList.Clear();
        m_StoneMineEventList.Clear();
        m_ClosedEventList.Clear();
        GC.SuppressFinalize(this);
    }
}

