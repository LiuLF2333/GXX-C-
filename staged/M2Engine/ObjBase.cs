using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// First-pass port of the shared object primitives from M2Engine/ObjBase.pas.
/// The Delphi class is 1.67 MB and owns hundreds of attack, inventory, status,
/// message, map, drop, guild and scripting methods. This port covers the
/// deterministic movement/status/experience/attack helpers commonly consumed
/// by other classes. Integration-dependent operations are explicit host
/// contracts; they are not replaced with fake game behavior.
/// </summary>
public partial class TBaseObject
{
    public const byte DirectionUp = 0;
    public const byte DirectionUpRight = 1;
    public const byte DirectionRight = 2;
    public const byte DirectionDownRight = 3;
    public const byte DirectionDown = 4;
    public const byte DirectionDownLeft = 5;
    public const byte DirectionLeft = 6;
    public const byte DirectionUpLeft = 7;

    public const byte RacePlayer = 0;
    public const byte RaceHero = 1;
    public const byte RaceAnimal = 50;
    public const byte RaceMonster = 80;
    public const byte RacePlayerMonster = 150;
    public const int MaximumStatusAttributes = 18;
    public const int PoisonStone = 5;
    public const int StateTransparent = 8;
    public const int StateFrozen = 12;
    public const int StateContinuousMagicLock = 15;

    private static readonly (int X, int Y)[] DirectionOffsets =
    [
        (0, -1), (1, -1), (1, 0), (1, 1),
        (0, 1), (-1, 1), (-1, 0), (-1, -1)
    ];

    public string MapName { get; set; } = string.Empty;
    public string CharacterName { get; set; } = string.Empty;
    public int X { get; set; }
    public int Y { get; set; }
    public byte Direction { get; set; } = DirectionDown;
    public byte Race { get; set; }
    public int Permission { get; set; }
    public int Luck { get; set; }
    public int Dc1 { get; set; }
    public int Dc2 { get; set; }
    public int NextDamageRate { get; set; } = 100;
    public int CharacterStatus { get; set; }
    public bool IsForeverFrozen { get; set; }
    public bool IsThunderPalsy { get; set; }
    public bool IsDingShen { get; set; }
    public bool IsTanHuan { get; set; }
    public bool IsHolySeize { get; set; }
    public bool IsImprisoned { get; set; }
    public int ImprisonX { get; set; }
    public int ImprisonY { get; set; }
    public int ImprisonRange { get; set; }
    public bool IsTransparent { get; set; }
    public bool IsHidden { get; set; }
    /// <summary>
    /// Mirrors TSmartObject.m_nHideModeEx being nonzero. The legacy value is a
    /// timestamp maintained by the owning actor/runtime; movement must not cancel
    /// transparent hiding while that extended-hide state is active.
    /// </summary>
    public bool IsExtendedHidden { get; set; }
    public bool AddToMapFailed { get; protected set; }
    public bool InSafeZone { get; set; }

    // Delphi keeps the direct summon owner in m_Master, while the public
    // Master property resolves that chain to its root owner (GetMaster).  The
    // distinction matters to target filtering: ObjDummy checks both fields
    // so a nested summon cannot attack its own owner or the owner's actor.
    private TBaseObject? _master;
    public TBaseObject? Master
    {
        get
        {
            TBaseObject? root = _master;
            while (root?._master is not null)
                root = root._master;
            return root;
        }
        set => _master = value;
    }

    /// <summary>Direct m_Master storage, kept separate from the resolved Master property.</summary>
    internal TBaseObject? DirectMaster
    {
        get => _master;
        set => _master = value;
    }
    public int AttackMode { get; set; }
    public int SlaveAttackHumanPowerRate { get; set; } = 100;
    public int HitSpeed { get; set; }
    public uint MoveTimeTick { get; set; }
    public int StatusCount => _statusSeconds.Length;
    private readonly int[] _statusSeconds;
    private readonly uint[] _statusTicks;
    private readonly IObjectRuntime _runtime;
    protected IObjectRuntime Runtime => _runtime;

    public TBaseObject(IObjectRuntime runtime, int statusCount = 64)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        // Delphi TStatusTime has exactly MAX_STATUS_ATTR (18) entries.  Keep the
        // optional capacity for compatibility, but never allow an under-sized array.
        if (statusCount < MaximumStatusAttributes) throw new ArgumentOutOfRangeException(nameof(statusCount));
        _statusSeconds = new int[statusCount];
        _statusTicks = new uint[statusCount];
    }

    public int GetAttackPower() => GetAttackPower(Dc1, Math.Max(Dc2 - Dc1, 1));

    /// <summary>Preserves the legacy and newer luck/curse selection algorithms.</summary>
    public virtual int GetAttackPower(int basePower, int power)
    {
        long value;
        int maxLuck = _runtime.MaxLuckMaxPower;
        if (!_runtime.UseNewLuckAlgorithm)
        {
            power = Math.Max(power, 0);
            if (Luck > 0)
            {
                value = _runtime.NextRandom(Math.Max(maxLuck - Math.Min(maxLuck, Luck) + 1, 1)) == 0
                    ? (long)basePower + power
                    : (long)basePower + _runtime.NextRandom(power + 1);
            }
            else
            {
                value = (long)basePower + _runtime.NextRandom(power + 1);
                if (Luck < 0 && _runtime.NextRandom(Math.Max(maxLuck - Math.Min(maxLuck, Math.Max(0, unchecked(-Luck))) + 1, 1)) == 0)
                    value = basePower;
            }
        }
        else
        {
            long low = basePower;
            long high = Math.Clamp((long)basePower + power, 0, int.MaxValue);
            if (Luck > 0)
            {
                if (maxLuck <= 0) value = high;
                else
                {
                    int luck = Math.Min(Luck, maxLuck);
                    low = RoundDelphi(low + (double)power / maxLuck * luck);
                    value = PickInclusive(low, high);
                }
            }
            else if (Luck == 0)
                value = PickInclusive(low, high);
            else if (maxLuck <= 0)
                value = low;
            else
            {
                int curse = Math.Min(AbsUnchecked(Luck), maxLuck);
                high = RoundDelphi(high - (double)power / maxLuck * curse);
                value = PickInclusive(low, high);
            }
        }

        if ((Race == RacePlayer || Race == RaceHero || Race == RacePlayerMonster) && _runtime.TryGetSmartCombat(this, out var combat))
        {
            if (value > 0 && combat.PowerItemEnabled) value = RoundDelphi(value * combat.PowerItemRate);
            if (combat.TrainingEnabled && combat.NgHealth > 0) value += combat.GetNgAttackBonus();
        }
        return (int)Math.Clamp(value, 0, int.MaxValue);
    }

    private long PickInclusive(long first, long second)
    {
        long low = Math.Min(first, second), high = Math.Max(first, second);
        if (low == high) return low;
        long span = high - low + 1;
        if (span > int.MaxValue) return low + _runtime.NextRandom(int.MaxValue);
        return low + _runtime.NextRandom((int)span);
    }

    private static long RoundDelphi(double value) => checked((long)Math.Round(value, MidpointRounding.ToEven));
    private static int AbsUnchecked(int value) => value < 0 ? unchecked(-value) : value;
    private static bool IsWithinOneStep(int fromX, int fromY, int toX, int toY) =>
        AbsUnchecked(unchecked(fromX - toX)) <= 1 &&
        AbsUnchecked(unchecked(fromY - toY)) <= 1;

    public (int X, int Y) GetFrontPosition() => GetFrontPosition(X, Y, Direction);

    public (int X, int Y) GetFrontPosition(int x, int y, byte direction)
    {
        var size = _runtime.GetMapSize(MapName);
        // Keep the source's directional edge checks. Delphi only checks the
        // edge being approached; it can therefore move an already out-of-map
        // origin one tile farther along the axis, and diagonal movement stays
        // atomic when either checked edge blocks it.
        switch (direction)
        {
            case DirectionUp:
                if (y > 0) y = unchecked(y - 1);
                break;
            case DirectionUpRight:
                if (x < unchecked(size.Width - 1) && y > 0)
                {
                    x = unchecked(x + 1);
                    y = unchecked(y - 1);
                }
                break;
            case DirectionRight:
                if (x < unchecked(size.Width - 1)) x = unchecked(x + 1);
                break;
            case DirectionDownRight:
                if (x < unchecked(size.Width - 1) && y < unchecked(size.Height - 1))
                {
                    x = unchecked(x + 1);
                    y = unchecked(y + 1);
                }
                break;
            case DirectionDown:
                if (y < unchecked(size.Height - 1)) y = unchecked(y + 1);
                break;
            case DirectionDownLeft:
                if (x > 0 && y < unchecked(size.Height - 1))
                {
                    x = unchecked(x - 1);
                    y = unchecked(y + 1);
                }
                break;
            case DirectionLeft:
                if (x > 0) x = unchecked(x - 1);
                break;
            case DirectionUpLeft:
                if (x > 0 && y > 0)
                {
                    x = unchecked(x - 1);
                    y = unchecked(y - 1);
                }
                break;
            // As with Delphi's case statement, an unknown direction is unchanged.
        }

        return (x, y);
    }

    public bool TryGetBackPosition(out int x, out int y) => TryGetBackPosition(Direction, X, Y, 1, out x, out y);

    public bool TryGetBackPosition(byte direction, int sourceX, int sourceY, int step, out int x, out int y)
    {
        x = sourceX; y = sourceY;
        var size = _runtime.GetMapSize(MapName);
        if (step <= 0 || direction > DirectionUpLeft || size.Width <= 0 || size.Height <= 0) return false;
        // Match the source's per-direction boundary checks. DR_DOWN subtracts
        // one cell; DR_RIGHT subtracts the requested step.
        switch (direction)
        {
            case DirectionUp when y < size.Height - step: y += step; break;
            case DirectionDown when y >= step: y -= 1; break;
            case DirectionLeft when x < size.Width - step: x += step; break;
            case DirectionRight when x >= step: x -= step; break;
            case DirectionUpLeft when x < size.Width - step && y < size.Height - step:
                x += step; y += step; break;
            case DirectionUpRight when x >= step && y < size.Height - step:
                x -= step; y += step; break;
            case DirectionDownLeft when x < size.Width - step && y >= step:
                x += step; y -= step; break;
            case DirectionDownRight when x >= step && y >= step:
                x -= step; y -= step; break;
        }
        return true;
    }

    public bool CanMove() => _statusSeconds[PoisonStone] == 0 && _statusSeconds[StateFrozen] == 0 &&
        _statusSeconds[StateContinuousMagicLock] == 0 && !IsForeverFrozen && !IsTanHuan;

    public bool CanMove(int x, int y, bool allowOccupied) =>
        IsWithinOneStep(X, Y, x, y)
            ? _runtime.CanWalk(this, x, y, allowOccupied)
            : _runtime.CanRun(this, X, Y, x, y);

    public bool CanMove(int currentX, int currentY, int x, int y, bool allowOccupied) =>
        IsWithinOneStep(currentX, currentY, x, y)
            ? _runtime.CanWalk(this, x, y, allowOccupied)
            : _runtime.CanRun(this, currentX, currentY, x, y);

    public bool CanRun(int currentX, int currentY, int x, int y) =>
        _runtime.CanRun(this, currentX, currentY, x, y);

    public bool CanRun(int x, int y, bool allowOccupied) =>
        _runtime.CanRun(this, X, Y, x, y);

    public bool CanRun(int direction) => _runtime.CanRunDirection(this, direction);

    public bool CanParalyze(byte actionType)
    {
        bool result = _statusSeconds[PoisonStone] == 0;
        if (!result || (_runtime.Skill43LocksParalyze && IsThunderPalsy))
            result = _runtime.CanUseParalysisAid(actionType);
        if (result && _statusSeconds[StateContinuousMagicLock] != 0 && actionType is 0 or 1 or 3)
            result = false;
        if (IsForeverFrozen) return false;
        if (result && IsDingShen && actionType is 0 or 1) result = false;
        if (result && IsTanHuan && actionType <= 3) result = false;
        return result;
    }

    public int GetStatusSeconds(int status) => status >= 0 && status < _statusSeconds.Length ? _statusSeconds[status] : 0;
    public uint GetStatusTick(int status) => status >= 0 && status < _statusTicks.Length ? _statusTicks[status] : 0;

    public bool MakePoison(int type, int timeSeconds, int point, bool keepLonger = true)
    {
        if (type < 0 || type >= MaximumStatusAttributes) return false;
        if (Race is RacePlayer or RaceHero && type == PoisonStone && _runtime.ShouldResistParalysis(this)) return false;
        timeSeconds = Math.Max(timeSeconds, 0);
        int oldStatus = CharacterStatus;
        // Delphi compares Integer nTime first, then narrows into Word with range checks off.
        ushort storedTime = unchecked((ushort)timeSeconds);
        if (!keepLonger || _statusSeconds[type] <= 0 || _statusSeconds[type] < timeSeconds)
            _statusSeconds[type] = storedTime;
        _statusTicks[type] = _runtime.TickCount;
        CharacterStatus = _runtime.CalculateCharacterStatus(this);
        if (type == 0) _runtime.OnGreenPoisonApplied(this, Math.Max(0, _runtime.GetAttackPowerMax(this, point) - 1));
        if (oldStatus != CharacterStatus) _runtime.OnStatusChanged(this);
        _runtime.OnPoisonApplied(this, type, timeSeconds, point);
        return true;
    }

    public bool MakeFrozen(int timeSeconds, bool keepLonger = true)
    {
        if (StateFrozen >= _statusSeconds.Length) return false;
        int oldStatus = CharacterStatus;
        timeSeconds = Math.Max(timeSeconds, 0);
        ushort storedTime = unchecked((ushort)timeSeconds);
        if (!keepLonger || _statusSeconds[StateFrozen] <= 0 || _statusSeconds[StateFrozen] < timeSeconds)
            _statusSeconds[StateFrozen] = storedTime;
        _statusTicks[StateFrozen] = _runtime.TickCount;
        CharacterStatus = _runtime.CalculateCharacterStatus(this);
        if (oldStatus != CharacterStatus) _runtime.OnStatusChanged(this);
        return true;
    }

    public int GetMedicineExp(int level) => level >= 0 && level <= _runtime.MaxChangeLevel
        ? _runtime.MedicineLevelNeedExps(level)
        : level <= _runtime.MaxLevel ? ushort.MaxValue : 0;

    public uint GetLevelExp(uint level)
    {
        ulong result;
        if (Race == RaceHero)
        {
            if (level <= _runtime.MaxChangeLevel) return _runtime.HeroNeedExp(level);
            result = (ulong)_runtime.HeroNeedExp(_runtime.HeroMaxExpLevel) + (ulong)(level - _runtime.MaxChangeLevel) * _runtime.HeroLevel1000FixedExp;
        }
        else if (level <= _runtime.MaxChangeLevel)
        {
            if (_runtime.IsGamePet(this)) return _runtime.PetNeedExp(Math.Max(level, 1));
            return _runtime.NeedExp(level);
        }
        else if (_runtime.IsGamePet(this))
        {
            result = _runtime.PetUsesFixedExp
                ? (ulong)_runtime.PetNeedExp(_runtime.PetMaxExpLevel) + (ulong)(level - _runtime.MaxChangeLevel) * 10_000_000UL
                : (ulong)Math.Max(0L, (long)(level - _runtime.MaxChangeLevel) * _runtime.PetAddExp + _runtime.PetBaseExp);
        }
        else
        {
            if (_runtime.UseFixedExp)
            {
                uint baseExp = Race == RacePlayer ? _runtime.NeedExp(_runtime.PlayerMaxExpLevel) : _runtime.HeroNeedExp(_runtime.HeroMaxExpLevel);
                result = (ulong)baseExp + (ulong)(level - _runtime.MaxChangeLevel) * 10_000_000UL;
            }
            else
            {
                result = (ulong)_runtime.BaseExp + (ulong)(level - _runtime.MaxChangeLevel) * _runtime.AddExp;
            }
        }
        return (uint)Math.Min(uint.MaxValue, result);
    }

    public int GetNextDamage(int power)
    {
        long result = RoundDelphi((double)power / 100 * NextDamageRate);
        NextDamageRate = 100;
        // Delphi caps only the upper bound; smaller Int64 values narrow to the low 32 bits.
        return result >= int.MaxValue ? int.MaxValue : unchecked((int)result);
    }

    public bool IsEnoughBag(int currentItemCount, int maxBagCount) => currentItemCount < maxBagCount;
    public bool IsEnoughBag(int currentItemCount, int count, int maxBagCount) => currentItemCount + count <= maxBagCount;

    public virtual bool Walk(int messageId) => _runtime.SendWalkMessage(this, messageId);

    // The Delphi base Ask implementation has an empty body, which returns an empty string.
    public virtual string Ask() => string.Empty;

    public virtual void OnSpaceMove()
    {
        if (this is TSmartObject smartObject) smartObject.ClearMovePath();
    }

    public virtual void Run() => _runtime.RunObject(this);

    public virtual void Initialize()
    {
        AddToMapFailed = true;
        if (_runtime.CanWalk(this, X, Y, true) && _runtime.TryAddToMap(this))
            AddToMapFailed = false;
        CharacterStatus = _runtime.CalculateCharacterStatus(this);
        _runtime.AddBodyLuck(this, 0);
    }

    public virtual bool IsProperTarget(TBaseObject? target)
    {
        if (target is null || ReferenceEquals(target, this)) return false;
        TBaseObject? master = Master;
        if (master is not null && ReferenceEquals(master, target)) return false;
        if (SlaveAttackHumanPowerRate == 0 && master is not null && target.Race == RacePlayer) return false;
        return _runtime.IsProperTarget(this, target);
    }

    /// <summary>
    /// Animal pickup traverses map items, ownership, and bag rules. Delegate that source
    /// operation to the owning M2 runtime instead of returning a fabricated result.
    /// </summary>
    public virtual bool StartPickUpItem(bool isPickPlayerDrop, bool isPickPlayerScatter,
        uint scatterToPickTime, bool moveToItem = true) =>
        _runtime.StartPickUpItem(this, isPickPlayerDrop, isPickPlayerScatter, scatterToPickTime, moveToItem);

    public virtual bool WalkTo(byte direction, bool allowOccupied)
    {
        if (IsDingShen || IsHolySeize || direction > DirectionUpLeft) return false;
        int oldX = X, oldY = Y;
        Direction = direction;
        var (dx, dy) = DirectionOffsets[direction];
        int nx = oldX + dx, ny = oldY + dy;
        var size = _runtime.GetMapSize(MapName);
        if (nx < 0 || nx >= size.Width || ny < 0 || ny >= size.Height) return false;
        if (IsImprisoned && (nx < ImprisonX - ImprisonRange || nx > ImprisonX + ImprisonRange ||
                             ny < ImprisonY - ImprisonRange || ny > ImprisonY + ImprisonRange)) return false;
        if (_runtime.CanMoveOnSafeTile(this, nx, ny) && _runtime.MoveTo(this, oldX, oldY, nx, ny, allowOccupied))
        {
            X = nx; Y = ny;
        }
        if (X == oldX && Y == oldY) return false;
        if (!Walk(_runtime.WalkMessageId))
        {
            _runtime.RemoveFromMap(this, X, Y);
            X = oldX; Y = oldY;
            _runtime.AddToMap(this, oldX, oldY);
            return false;
        }
        // Only players and heroes consult m_nHideModeEx; other races always cancel transparency.
        bool mayCancelTransparent = Race is not (RacePlayer or RaceHero) || !IsExtendedHidden;
        if (IsTransparent && IsHidden && mayCancelTransparent && _statusSeconds[StateTransparent] > 0)
        {
            _statusSeconds[StateTransparent] = 0;
            IsHidden = false;
            CharacterStatus = _runtime.CalculateCharacterStatus(this);
            _runtime.OnStatusChanged(this);
        }
        _runtime.OnSuccessfulWalk(this);
        return true;
    }

    /// <summary>Map coordinates and map/collision operations stay in the owning environment.</summary>
    public interface IObjectRuntime
    {
        int MaxLuckMaxPower { get; }
        bool UseNewLuckAlgorithm { get; }
        bool Skill43LocksParalyze { get; }
        uint TickCount { get; }
        int MaxChangeLevel { get; }
        int MaxLevel { get; }
        uint HeroMaxExpLevel { get; }
        uint PlayerMaxExpLevel { get; }
        uint PetMaxExpLevel { get; }
        bool PetUsesFixedExp { get; }
        bool UseFixedExp { get; }
        uint HeroLevel1000FixedExp { get; }
        uint BaseExp { get; }
        uint AddExp { get; }
        int PetAddExp { get; }
        int PetBaseExp { get; }
        int WalkMessageId { get; }
        int NextRandom(int exclusiveUpperBound);
        (int Width, int Height) GetMapSize(string mapName);
        uint NeedExp(uint level);
        uint HeroNeedExp(uint level);
        uint PetNeedExp(uint level);
        ushort MedicineLevelNeedExps(int level);
        bool IsGamePet(TBaseObject obj);
        bool TryGetSmartCombat(TBaseObject obj, out SmartCombatState state);
        bool CanWalk(TBaseObject obj, int x, int y, bool allowOccupied);
        bool CanRun(TBaseObject obj, int fromX, int fromY, int toX, int toY);
        bool CanRunDirection(TBaseObject obj, int direction);
        bool CanUseParalysisAid(byte actionType);
        bool ShouldResistParalysis(TBaseObject obj);
        int CalculateCharacterStatus(TBaseObject obj);
        int GetAttackPowerMax(TBaseObject obj, int power);
        void OnGreenPoisonApplied(TBaseObject obj, int damagePoint);
        void OnStatusChanged(TBaseObject obj);
        void OnPoisonApplied(TBaseObject obj, int poisonType, int timeSeconds, int point);
        bool SendWalkMessage(TBaseObject obj, int messageId);
        bool CanMoveOnSafeTile(TBaseObject obj, int x, int y);
        bool MoveTo(TBaseObject obj, int fromX, int fromY, int toX, int toY, bool allowOccupied);
        void RemoveFromMap(TBaseObject obj, int x, int y);
        void AddToMap(TBaseObject obj, int x, int y);
        void OnSuccessfulWalk(TBaseObject obj);
        bool TryAddToMap(TBaseObject obj);
        void AddBodyLuck(TBaseObject obj, double amount);
        bool IsProperTarget(TBaseObject source, TBaseObject target);
        bool RunTo(TBaseObject obj, int direction, bool allowOccupied);
        void RunObject(TBaseObject obj);
        bool StartPickUpItem(TBaseObject obj, bool isPickPlayerDrop, bool isPickPlayerScatter,
            uint scatterToPickTime, bool moveToItem);
        bool CanMove(TBaseObject obj);
        void TurnTo(TBaseObject obj, int direction);
    }

    public interface SmartCombatState
    {
        bool PowerItemEnabled { get; }
        double PowerItemRate { get; }
        bool TrainingEnabled { get; }
        int NgHealth { get; }
        int GetNgAttackBonus();
    }
}
