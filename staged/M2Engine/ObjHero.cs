using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Behavior slice ported from the very large Delphi THeroObject unit.
/// The full actor port is intentionally split at this seam: THeroObject depends on the
/// not-yet-integrated M2 actor hierarchy, packed protocol/save records, map, inventory,
/// magic, and global configuration services. These deterministic rules can be integrated
/// without duplicating those services or fabricating their behavior.
///
/// This slice covers quest flags, custom-magic predicates and probability, movement/attack
/// timing, group-magic ID mapping, range checks, and deterministic owner/lifecycle,
/// recall, death/ghost cleanup, rest-mode, map-transfer and movement/attack gate policies.
/// Networking, inventory persistence, spell execution, full combat, equipment drops and
/// pathfinding remain supplied by the runtime through the host/map interfaces below.
/// </summary>
public static class HeroBehavior
{
    public const int QuestFlagCount = 1024;
    public const int MasterScreenRange = 20;

    /// <summary>Reads Delphi's one-based, MSB-first 1024-bit hero quest-flag array.</summary>
    public static int GetQuestFlagStatus(ReadOnlySpan<byte> flags, int flag)
    {
        flag--;
        if (flag < 0 || flag >= QuestFlagCount || flag / 8 >= flags.Length)
            return 0;

        int byteIndex = flag / 8;
        int bitIndex = flag % 8;
        return (flags[byteIndex] & (0x80 >> bitIndex)) != 0 ? 1 : 0;
    }

    /// <summary>Sets or clears Delphi's one-based, MSB-first quest flag.</summary>
    public static void SetQuestFlagStatus(Span<byte> flags, int flag, int value)
    {
        flag--;
        if (flag < 0 || flag >= QuestFlagCount || flag / 8 >= flags.Length)
            return;

        int byteIndex = flag / 8;
        byte mask = (byte)(0x80 >> (flag % 8));
        if (value == 0)
            flags[byteIndex] = (byte)(flags[byteIndex] & ~mask);
        else
            flags[byteIndex] |= mask;
    }

    /// <summary>
    /// Implements the hero custom-magic checks from THeroObject.CheckHeroMagicUseCondition.
    /// World queries and target/friend rules are supplied by the host actor/map adapter.
    /// Source quirks are retained, including the self-MP percentage denominator and the
    /// "not poisoned" combined check's OR semantics.
    /// </summary>
    public static bool CheckHeroMagicUseCondition(
        HeroMagicUseCondition condition,
        HeroVitals hero,
        HeroTarget target,
        IHeroConditionWorld world)
    {
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(world);

        if (condition.HeroLevelCheck.Checked)
        {
            uint right = condition.HeroLevelCheck.CompareType == HeroLevelCompareType.TargetLevel
                ? target.Level
                : condition.HeroLevelCheck.CompareValue;
            if (!Compare(hero.Level, right, condition.HeroLevelCheck.CompareSymbol))
                return false;
        }

        if (!CheckVital(condition.HeroHpCheck, hero.Hp, hero.MaxHp)) return false;
        // Delphi uses MaxMP as the guard but MaxHP as the percentage denominator.
        if (!CheckVital(condition.HeroMpCheck, hero.Mp, hero.MaxHp, hero.MaxMp)) return false;
        if (!CheckVital(condition.TargetHpCheck, target.Hp, target.MaxHp)) return false;
        if (!CheckVital(condition.TargetMpCheck, target.Mp, target.MaxMp)) return false;

        HeroTargetStatusCheck status = condition.TargetStatusCheck;
        HeroTargetStatuses actual = target.Statuses;
        if (status.PoisonDamageArmor && !actual.PoisonDamageArmor) return false;
        if (status.PoisonDecHealth && !actual.PoisonDecHealth) return false;
        if (status.Poisoning && !(actual.PoisonDamageArmor || actual.PoisonDecHealth)) return false;
        if (status.PoisonStone && !actual.PoisonStone) return false;
        if (status.Frozen && !actual.Frozen) return false;
        if (status.ForeverFrozen && !actual.ForeverFrozen) return false;
        if (status.CobwebWinding && !actual.CobwebWinding) return false;

        if (status.UnPoisonDamageArmor && actual.PoisonDamageArmor) return false;
        if (status.UnPoisonDecHealth && actual.PoisonDecHealth) return false;
        // The original tests (red poison time == 0) OR (green poison time == 0).
        if (status.UnPoisoning && actual.PoisonDamageArmor && actual.PoisonDecHealth) return false;
        if (status.UnPoisonStone && actual.PoisonStone) return false;
        if (status.UnFrozen && actual.Frozen) return false;
        if (status.UnForeverFrozen && actual.ForeverFrozen) return false;
        if (status.UnCobwebWinding && actual.CobwebWinding) return false;

        HeroActorCountCheck friendCheck = condition.FriendCountCheck;
        if (friendCheck.Checked && friendCheck.Range > 0 &&
            world.CountFriends(target, friendCheck.Range) <= friendCheck.Value)
            return false;

        HeroActorCountCheck enemyCheck = condition.EnemyCountCheck;
        if (enemyCheck.Checked && enemyCheck.Range > 0 &&
            world.CountEnemies(hero, target, enemyCheck.Range) <= enemyCheck.Value)
            return false;

        if (condition.RequireStraightLine)
        {
            int dx = DelphiAbs(unchecked(target.X - hero.X));
            int dy = DelphiAbs(unchecked(target.Y - hero.Y));
            if (dx != 0 && dy != 0 && dx != dy)
                return false;
        }

        return true;
    }

    /// <summary>Implements THeroObject.AllowHeroMagicRate's checked/rate lookup.</summary>
    public static bool AllowHeroMagicRate(
        IEnumerable<HeroMagicRate> configuredMagics,
        HeroMagicType magicType,
        ushort magicId,
        Random random)
    {
        ArgumentNullException.ThrowIfNull(configuredMagics);
        ArgumentNullException.ThrowIfNull(random);
        foreach (HeroMagicRate magic in configuredMagics)
        {
            if (magic.MagicType != magicType || magic.MagicId != magicId)
                continue;
            if (!magic.Checked)
                return false;
            if (magic.UseRate < 0)
                throw new ArgumentOutOfRangeException(nameof(configuredMagics),
                    "A negative Delphi Random range is outside the supported configuration domain.");
            return magic.UseRate == 0 || random.Next(magic.UseRate) == 0;
        }
        return false;
    }

    /// <summary>Implements THeroObject.AllowHeroMagicRate2's inclusive threshold.</summary>
    public static bool AllowHeroMagicRate2(
        IEnumerable<HeroMagicRate> configuredMagics,
        HeroMagicType magicType,
        ushort magicId,
        int checkValue,
        Random random)
    {
        ArgumentNullException.ThrowIfNull(configuredMagics);
        ArgumentNullException.ThrowIfNull(random);
        foreach (HeroMagicRate magic in configuredMagics)
        {
            if (magic.MagicType != magicType || magic.MagicId != magicId)
                continue;
            if (!magic.Checked)
                return false;
            if (magic.UseRate < 0)
                throw new ArgumentOutOfRangeException(nameof(configuredMagics),
                    "A negative Delphi Random range is outside the supported configuration domain.");
            return (magic.UseRate == 0 ? 0 : random.Next(magic.UseRate)) <= checkValue;
        }
        return false;
    }

    /// <summary>Calculates hero movement time as in THeroObject.GetMoveTime.</summary>
    public static int GetMoveTime(int job, int moveSpeed, HeroMovementConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        long value = job switch
        {
            0 => config.WarriorWalkTime,
            1 => config.WizardWalkTime,
            2 => config.TaoistWalkTime,
            _ => 500
        };
        return moveSpeed == 0
            ? unchecked((int)value)
            : unchecked((int)Math.Max(
                value - (long)config.MoveSpeedReductionPerPoint * moveSpeed,
                50));
    }

    /// <summary>Calculates class-specific attack interval, including configured speed reductions.</summary>
    public static uint GetAttackIntervalTime(
        int job,
        int npcAttackSpeed,
        int spellSpeed,
        int hitSpeed,
        bool recalculateHitSpeed,
        HeroAttackTimingConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        uint result = job switch
        {
            0 => config.WarriorAttackTime,
            1 => config.WizardAttackTime,
            2 => config.TaoistAttackTime,
            _ => 0
        };

        if (job == 0 && npcAttackSpeed != 0)
        {
            result = unchecked((uint)Math.Max(
                (long)result - (long)config.ServerSpeedReductionPerPoint * npcAttackSpeed,
                50));
        }
        else if ((job == 1 || job == 2) && spellSpeed != 0)
        {
            result = unchecked((uint)Math.Max(
                (long)result - (long)config.ClientSpeedReductionPerPoint * spellSpeed,
                50));
        }

        if (recalculateHitSpeed && result != 0 && hitSpeed > 0 && config.CalculateWeaponSpeed)
        {
            result = unchecked((uint)Math.Max(
                (long)result - (long)config.ServerSpeedReductionPerPoint * hitSpeed,
                50));
        }

        // Each Max(...) assignment truncates back to LongWord before later branches inspect it.
        return result;
    }

    /// <summary>Maps the owner's and hero's jobs to the original group-magic ID table.</summary>
    public static int GetGroupMagicId(int masterJob, int heroJob) => (masterJob, heroJob) switch
    {
        (0, 0) => 60,
        (0, 1) => 62,
        (0, 2) => 61,
        (1, 0) => 62,
        (1, 1) => 65,
        (1, 2) => 64,
        (2, 0) => 61,
        (2, 1) => 64,
        (2, 2) => 63,
        _ => 0
    };

    /// <summary>Checks whether the last hitter is within 10 tiles on the same map instance.</summary>
    public static bool CheckLastHitterRange(
        HeroPosition? lastHitter,
        HeroPosition hero,
        HeroPosition? master,
        bool checkMaster)
    {
        if (lastHitter is not { } hitter)
            return false;

        if (checkMaster)
            return master is { } owner && Within(hitter, owner, 10);
        return Within(hitter, hero, 10);
    }

    /// <summary>Applies the optional 20-tile-per-axis owner following bound.</summary>
    public static bool CheckInMasterRange(
        int x,
        int y,
        HeroPosition master,
        bool limitToMasterScreen) =>
        !limitToMasterScreen ||
        (DelphiAbs(unchecked(x - master.X)) < MasterScreenRange &&
         DelphiAbs(unchecked(y - master.Y)) < MasterScreenRange);

    /// <summary>Implements THeroObject.CanSend's owner association gate.</summary>
    public static bool CanSend(HeroOwnerState? master) =>
        master is not null && !master.Offline && !master.Dummy;

    /// <summary>
    /// Mirrors the locked-target invalidation chain in THeroObject.Run. The source compares
    /// map pointers and uses signed 32-bit abs on unchecked coordinate subtraction.
    /// </summary>
    public static bool ShouldDiscardLockedTarget(
        HeroActorState hero,
        HeroTargetObservation target)
    {
        ArgumentNullException.ThrowIfNull(hero);

        if (target.Ghost || target.Dead)
            return true;

        if (target.InSafeZone && target.RaceServer is 0 or 1)
            return true;

        if (target.HasMaster && target.InSafeZone &&
            target.MasterRaceServer is 0 or 1)
            return true;

        if (!ReferenceEquals(target.MapIdentity, hero.MapIdentity))
            return true;

        return DelphiAbs(unchecked(target.X - hero.Position.X)) > MasterScreenRange ||
               DelphiAbs(unchecked(target.Y - hero.Position.Y)) > MasterScreenRange;
    }

    private static bool CheckVital(
        HeroVitalCheck check,
        int current,
        int percentageDenominator,
        int? percentageGuard = null)
    {
        if (!check.Checked)
            return true;

        long actual = check.CompareType == HeroHpCompareType.Number
            ? current
            : (percentageGuard ?? percentageDenominator) > 0
                ? (long)Math.Round((double)current / percentageDenominator * 100, MidpointRounding.ToEven)
                : 0;
        return Compare(actual, check.CompareValue, check.CompareSymbol);
    }

    private static bool Compare(long left, long right, HeroCompareSymbol symbol) => symbol switch
    {
        HeroCompareSymbol.Less => left < right,
        HeroCompareSymbol.LessOrEqual => left <= right,
        HeroCompareSymbol.Equal => left == right,
        HeroCompareSymbol.Greater => left > right,
        HeroCompareSymbol.GreaterOrEqual => left >= right,
        _ => false
    };

    private static bool Within(HeroPosition left, HeroPosition right, int range) =>
        ReferenceEquals(left.MapIdentity, right.MapIdentity) &&
        DelphiAbs(unchecked(left.X - right.X)) <= range &&
        DelphiAbs(unchecked(left.Y - right.Y)) <= range;

    internal static int DelphiAbs(int value) =>
        value < 0 ? unchecked(-value) : value;
}

public enum HeroMagicType { WarriorAttack, WizardAttack, TaoistAttack }
public enum HeroCompareSymbol { Less, LessOrEqual, Equal, Greater, GreaterOrEqual }
public enum HeroLevelCompareType { TargetLevel, FixedLevel }
public enum HeroHpCompareType { Number, Percentage }

public sealed record HeroLevelCheck(
    bool Checked,
    HeroCompareSymbol CompareSymbol,
    HeroLevelCompareType CompareType,
    uint CompareValue);

public sealed record HeroVitalCheck(
    bool Checked,
    HeroCompareSymbol CompareSymbol,
    HeroHpCompareType CompareType,
    uint CompareValue);

public sealed record HeroTargetStatusCheck(
    bool PoisonDamageArmor = false,
    bool PoisonDecHealth = false,
    bool Poisoning = false,
    bool PoisonStone = false,
    bool Frozen = false,
    bool ForeverFrozen = false,
    bool CobwebWinding = false,
    bool UnPoisonDamageArmor = false,
    bool UnPoisonDecHealth = false,
    bool UnPoisoning = false,
    bool UnPoisonStone = false,
    bool UnFrozen = false,
    bool UnForeverFrozen = false,
    bool UnCobwebWinding = false);

public sealed record HeroActorCountCheck(bool Checked, int Range, int Value);

public sealed record HeroMagicUseCondition(
    HeroLevelCheck HeroLevelCheck,
    HeroVitalCheck HeroHpCheck,
    HeroVitalCheck HeroMpCheck,
    HeroVitalCheck TargetHpCheck,
    HeroVitalCheck TargetMpCheck,
    HeroTargetStatusCheck TargetStatusCheck,
    HeroActorCountCheck FriendCountCheck,
    HeroActorCountCheck EnemyCountCheck,
    bool RequireStraightLine);

public sealed record HeroMagicRate(HeroMagicType MagicType, ushort MagicId, bool Checked, int UseRate);

public sealed record HeroVitals(uint Level, int Hp, int MaxHp, int Mp, int MaxMp, int X, int Y);

public sealed record HeroPosition(int X, int Y, object? MapIdentity);

public sealed record HeroTarget(
    uint Level,
    int Hp,
    int MaxHp,
    int Mp,
    int MaxMp,
    int X,
    int Y,
    HeroTargetStatuses Statuses);

public sealed record HeroTargetStatuses(
    bool PoisonDamageArmor = false,
    bool PoisonDecHealth = false,
    bool PoisonStone = false,
    bool Frozen = false,
    bool ForeverFrozen = false,
    bool CobwebWinding = false);

public interface IHeroConditionWorld
{
    int CountFriends(HeroTarget center, int range);
    int CountEnemies(HeroVitals hero, HeroTarget center, int range);
}

public sealed record HeroMovementConfig(
    int WarriorWalkTime,
    int WizardWalkTime,
    int TaoistWalkTime,
    int MoveSpeedReductionPerPoint);

public sealed record HeroAttackTimingConfig(
    uint WarriorAttackTime,
    uint WizardAttackTime,
    uint TaoistAttackTime,
    uint ServerSpeedReductionPerPoint,
    uint ClientSpeedReductionPerPoint,
    bool CalculateWeaponSpeed);

/// <summary>Cardinal arithmetic used by M2 tick comparisons.</summary>
public static class HeroTickMath
{
    /// <summary>Unchecked LongWord subtraction, used by most ObjHero timers.</summary>
    public static uint DirectElapsed(uint earlier, uint later) =>
        unchecked(later - earlier);

    /// <summary>
    /// Exact M2Share.tick_diff. Across a wrap this is one less than ordinary
    /// unchecked unsigned subtraction because the formula ends at High(Cardinal).
    /// </summary>
    public static uint TickDiff(uint tickStart, uint tickEnd) =>
        tickEnd >= tickStart
            ? tickEnd - tickStart
            : unchecked(uint.MaxValue - tickStart + tickEnd);
}

/// <summary>Signed 32-bit helpers matching Delphi arithmetic with overflow checks off.</summary>
public static class HeroInt32Math
{
    public static int Subtract(int left, int right) => unchecked(left - right);

    public static int Abs(int value) =>
        value < 0 ? unchecked(-value) : value;
}

public readonly record struct HeroMapPoint(int X, int Y);

public interface IHeroMap
{
    bool CanWalk(int x, int y, bool ignoreOccupants);
    bool TryGetNextPosition(int x, int y, int direction, int distance, out HeroMapPoint point);
}

/// <summary>
/// Deterministic defaults and switches read by the recovered hero lifecycle paths.
/// Defaults come from M2Share.InitClientConfig / InitConfig.
/// </summary>
public sealed record HeroActorConfig
{
    public uint MasterDeathLogoutMilliseconds { get; init; } = 10_000;
    public uint LoyaltyCallbackDeductionHundredths { get; init; } = 1;
    public uint RecallHeroMilliseconds { get; init; } = 60_000;
    public uint RecallDeputyHeroMilliseconds { get; init; } = 300_000;
    public uint RecallClickThrottleMilliseconds { get; init; } = 500;
    public uint ClearDeadHeroMilliseconds { get; init; } = 3_000;
    public uint HeroFreeDelayMilliseconds { get; init; } = 300_000;
    public int HeroExtKey { get; init; }
    public bool HeroNoMoveOnSleep { get; init; }
    public bool LockSummonHero { get; init; }
    public bool HasHeroHpLessMessage { get; init; }
    public bool HasHeroMpLessMessage { get; init; }
}

public sealed class HeroOwnerState
{
    public HeroActorState? MyHero { get; set; }
    public bool Offline { get; set; }
    public bool Dummy { get; set; }
    public bool Dead { get; set; }
    public bool Ghost { get; set; }
    public uint DeathTick { get; set; }
    public byte AttackMode { get; set; }
    public object? MapIdentity { get; set; }
    public HeroMapPoint Position { get; set; }
    public int Direction { get; set; }
    public uint RecallHeroTick { get; set; }
    public uint RecallDeputyHeroTick { get; set; }
    public uint ClickHeroBotTick { get; set; }
    public uint ClickDeputyHeroBotTick { get; set; }
    public uint ChangeModeLockTick { get; set; }
    public string HeroName { get; set; } = string.Empty;
    public string DeputyHeroName { get; set; } = string.Empty;
    public bool FixedHero { get; set; }
    public bool StorageHero { get; set; }
    public bool StorageDeputyHero { get; set; }
    public bool NoRecallHeroMap { get; set; }
    public bool WaitHeroDate { get; set; }
    public bool LockLogon { get; set; }
    public bool PasswordLocked { get; set; }
}

public sealed class HeroSlaveState
{
    public object? TargetCreature { get; set; }
}

public sealed class HeroItemSlot
{
    public int ItemIndex { get; set; }
}

public enum HeroItemContainer
{
    UseItems,
    JewelryBoxItems,
    GodBlessItems,
    BagItems
}

public readonly record struct HeroGhostDrop(
    HeroItemContainer Container,
    int Slot,
    int ItemIndex);

public readonly record struct HeroTargetObservation(
    bool Ghost,
    bool Dead,
    int RaceServer,
    bool InSafeZone,
    bool HasMaster,
    int MasterRaceServer,
    object? MapIdentity,
    int X,
    int Y);

public enum HeroVitalHintKind
{
    Hp,
    Mp
}

public enum HeroRestModeMessage
{
    Attack,
    Follow,
    Rest,
    FollowAttack
}

public enum HeroRunPreambleOutcome
{
    Proceed,
    LoggedOutMasterMissing,
    LoggedOutMasterDeathTimeout,
    StoppedTerminalState,
    BlockedCannotMove,
    BlockedStoneOrFrozen
}

public readonly record struct HeroRunPreambleResult(
    HeroRunPreambleOutcome Outcome,
    bool MapReset,
    bool ReturnedToMaster,
    bool ForcePeaceActive,
    bool ForcePeaceExpired,
    bool AngerExpired)
{
    public bool CanContinue =>
        Outcome == HeroRunPreambleOutcome.Proceed;
}

public readonly record struct HeroExtensionTimerResult(
    bool ForcePeaceActive,
    bool ForcePeaceExpired,
    bool AngerExpired);

/// <summary>
/// A hero actor's mutable fields touched by the recovered lifecycle, owner,
/// cleanup, rest-mode and timing slices. Runtime-only behavior stays behind hosts.
/// </summary>
public sealed class HeroActorState
{
    public HeroOwnerState? Master { get; set; }
    public bool IsDeputy { get; set; }
    public bool LoggedOut { get; set; }
    public bool Ghost { get; set; }
    public bool Dead { get; set; }
    public uint DeathTick { get; set; }
    public uint GhostTick { get; set; }
    public double Loyalty { get; set; }
    public byte AttackMode { get; set; }
    public bool SlaveRelax { get; set; }
    public bool ProtectStatus { get; set; }

    public bool CancelHeroForcePeaceMode { get; set; }
    public uint CancelHeroForcePeaceModeTick { get; set; }
    public uint CancelHeroForcePeaceModeTime { get; set; }
    public bool DecAddAngryValueTime { get; set; }
    public int DecAddAngryValueTimeValue { get; set; }
    public uint DecAddAngryValueTimeTick { get; set; }
    public uint DecAddAngryValueTimeTime { get; set; }

    public int IncSpell { get; set; }
    public int IncHealth { get; set; }
    public int IncHealing { get; set; }

    public int Job { get; set; }
    public int MoveSpeed { get; set; }
    public int NpcAttackSpeed { get; set; }
    public int SpellSpeed { get; set; }
    public int HitSpeed { get; set; }
    public bool CanWalk { get; set; } = true;
    public bool CanRun { get; set; } = true;
    public bool CanMove { get; set; } = true;
    public bool FixedHideMode { get; set; }
    public bool StoneMode { get; set; }
    public bool ForeverFrozen { get; set; }
    public bool DuanJin { get; set; }
    public bool CobwebWinding { get; set; }
    public bool Transparent { get; set; }
    public bool HideMode { get; set; }
    public int TransparentStatusTime { get; set; }
    public uint TransparentStatusTick { get; set; }
    public bool LastAvoidTarget { get; set; }

    public object? MapIdentity { get; set; }
    public object? PreviousMapIdentity { get; set; }
    public HeroMapPoint Position { get; set; }
    public int TargetX { get; set; } = -1;
    public int TargetY { get; set; } = -1;
    public int MoveIndex { get; set; } = -1;
    public int MoveSameCount { get; set; }
    public int OldLastDirection { get; set; } = -1;
    public int LastDirection { get; set; } = -1;
    public List<HeroMapPoint> MovePath { get; } = new();
    public int RunPositionAttackCount { get; set; }

    public uint MoveTimeTick { get; set; }
    public uint HeroMoveTick { get; set; }
    public uint PushedTick { get; set; }
    public uint LastAttackTick { get; set; }
    public uint MoveToAttackTick { get; set; }
    public uint AttackToMoveTick { get; set; }

    public uint Hp { get; set; }
    public uint MaxHp { get; set; }
    public uint Mp { get; set; }
    public uint MaxMp { get; set; }
    public uint HpLowHintTick { get; set; }
    public uint MpLowHintTick { get; set; }

    public object? CurrentTarget { get; set; }
    public object? CurrentTargetEx { get; set; }
    public object? TargetCreature { get; set; }
    public bool TempMoveSet { get; set; }
    public bool StopTempMove { get; set; }

    public List<HeroSlaveState> Slaves { get; } = new();
    public List<HeroItemSlot> UseItems { get; } = new();
    public List<HeroItemSlot> JewelryBoxItems { get; } = new();
    public List<HeroItemSlot> GodBlessItems { get; } = new();
    public List<HeroItemSlot> BagItems { get; } = new();
}

/// <summary>Runtime callbacks owned by the engine actor/map/NPC adapters.</summary>
public interface IHeroLifecycleHost
{
    IHeroMap Map { get; }
    bool IsRule22Item(int itemIndex);
    bool DropItem(HeroGhostDrop drop);
    void SendLoyaltyPoint(double loyalty);
    void SendLogoutHint();
    void SendHeroLogoutRef();
    void SendHeroLogoutOk();
    void SendDisappearMyHero();
    void DeleteTarget(HeroActorState hero);
    void DeleteSlaveTarget(HeroSlaveState slave);
    void SendRestMode(byte attackMode, HeroRestModeMessage message);
    void SendVitalHint(HeroVitalHintKind kind);
    void ClearGhostTargets(HeroActorState hero);
    void DisappearActor(HeroActorState hero);
    void OnHeroGhosted(HeroActorState hero);
    void NotifyNpcHeroLogout(HeroOwnerState owner);
    HeroMapPoint GetMasterBackPosition(HeroOwnerState master);
    void SpaceMove(HeroActorState hero, HeroOwnerState master, HeroMapPoint destination, int range);
    void LoadHero(HeroOwnerState owner, string heroName, bool isDeputy);
}

public interface IHeroMovementHost
{
    bool TryRun(HeroActorState hero, byte direction, bool flag);
    bool TryWalk(HeroActorState hero, byte direction, bool flag);
    void GoToTargetXY(HeroActorState hero);
    void RunToTargetXY(HeroActorState hero);
    bool WalkToNext(HeroActorState hero, int x, int y);
    bool RunToNext(HeroActorState hero, int x, int y);
    bool TryFallbackGotoNextOne(HeroActorState hero, int x, int y, bool run);
    bool GotoNext(HeroActorState hero);
}

public static class HeroLifecyclePolicy
{
    public static void DeleteTarget(HeroActorState hero, IHeroLifecycleHost host)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(host);

        hero.TargetCreature = null;
        hero.TempMoveSet = false;
        hero.StopTempMove = false;
        host.DeleteTarget(hero);
    }

    public static bool LogOut(
        HeroActorState hero,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (hero.LoggedOut)
            return false;

        hero.LoggedOut = true;
        double deduction = config.LoyaltyCallbackDeductionHundredths / 100.0;
        hero.Loyalty = Math.Max(0.0, hero.Loyalty - deduction);
        host.SendLoyaltyPoint(hero.Loyalty);

        // Delphi SysMsg delegates through CanSend; the direct messages do not.
        if (HeroBehavior.CanSend(hero.Master))
            host.SendLogoutHint();
        host.SendHeroLogoutRef();
        host.SendHeroLogoutOk();

        MakeGhost(hero, host, now);

        // MakeGhost sets m_Master := nil, so this source branch is normally unreachable.
        if (hero.Master is not null)
            host.NotifyNpcHeroLogout(hero.Master);
        return true;
    }

    public static void MakeGhost(
        HeroActorState hero,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(host);

        HeroOwnerState? master = hero.Master;
        if (master is not null)
        {
            DropRule22Slots(hero.UseItems, HeroItemContainer.UseItems, host, remove: false);
            DropRule22Slots(hero.JewelryBoxItems, HeroItemContainer.JewelryBoxItems, host, remove: false);
            DropRule22Slots(hero.GodBlessItems, HeroItemContainer.GodBlessItems, host, remove: false);
            DropRule22BagItems(hero.BagItems, host);

            master.MyHero = null;
            if (hero.IsDeputy)
                master.RecallDeputyHeroTick = now;
            else
                master.RecallHeroTick = now;
            host.SendDisappearMyHero();
        }

        hero.Master = null;
        hero.Ghost = true;
        hero.GhostTick = now;
        hero.CurrentTarget = null;
        hero.CurrentTargetEx = null;
        host.ClearGhostTargets(hero);
        host.DisappearActor(hero);
        host.OnHeroGhosted(hero);
    }

    public static void Die(HeroActorState hero, uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);

        hero.Dead = true;
        hero.DeathTick = now;
        hero.IncSpell = 0;
        hero.IncHealth = 0;
        hero.IncHealing = 0;
    }

    public static bool TryCleanupDeadHero(
        HeroActorState hero,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (!hero.Dead || hero.Ghost)
            return false;

        uint elapsed = HeroTickMath.DirectElapsed(hero.DeathTick, now);
        if (elapsed <= config.ClearDeadHeroMilliseconds)
            return false;

        MakeGhost(hero, host, now);
        return true;
    }

    public static void AddToGhostFreeList(HeroActorState hero, uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        hero.GhostTick = now;
    }

    public static bool IsReadyForGhostFree(
        HeroActorState hero,
        HeroActorConfig config,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);

        return HeroTickMath.DirectElapsed(hero.GhostTick, now) >
               config.HeroFreeDelayMilliseconds;
    }

    public static HeroExtensionTimerResult ProcessExtensionTimers(
        HeroActorState hero,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        bool forcePeaceActive = false;
        bool forcePeaceExpired = false;
        bool angerExpired = false;
        if (config.HeroExtKey == 0)
            return new HeroExtensionTimerResult(false, false, false);

        if (hero.Master is not null && hero.CancelHeroForcePeaceMode)
        {
            uint elapsed = HeroTickMath.DirectElapsed(
                hero.CancelHeroForcePeaceModeTick,
                now);
            forcePeaceActive =
                elapsed <= hero.CancelHeroForcePeaceModeTime ||
                hero.CancelHeroForcePeaceModeTime == 0;
            if (forcePeaceActive)
            {
                if (hero.AttackMode != hero.Master.AttackMode)
                    hero.AttackMode = hero.Master.AttackMode;
            }
            else
            {
                hero.AttackMode = 0;
                hero.CancelHeroForcePeaceMode = false;
                hero.CancelHeroForcePeaceModeTime = 0;
                DeleteTarget(hero, host);
                forcePeaceExpired = true;
            }
        }

        if (hero.DecAddAngryValueTime)
        {
            uint elapsed = HeroTickMath.DirectElapsed(
                hero.DecAddAngryValueTimeTick,
                now);
            if (elapsed > hero.DecAddAngryValueTimeTime &&
                hero.DecAddAngryValueTimeTime > 0)
            {
                hero.DecAddAngryValueTime = false;
                hero.DecAddAngryValueTimeValue = 0;
                angerExpired = true;
            }
        }

        return new HeroExtensionTimerResult(
            forcePeaceActive,
            forcePeaceExpired,
            angerExpired);
    }

    public static void ProcessLowVitalHints(
        HeroActorState hero,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (config.HasHeroHpLessMessage &&
            HeroTickMath.DirectElapsed(hero.HpLowHintTick, now) > 3000u)
        {
            if (hero.Hp <= hero.MaxHp / 10u)
                host.SendVitalHint(HeroVitalHintKind.Hp);
            hero.HpLowHintTick = now;
        }

        if (config.HasHeroMpLessMessage && hero.Job is 1 or 2 &&
            HeroTickMath.DirectElapsed(hero.MpLowHintTick, now) > 3000u)
        {
            if (hero.Mp <= hero.MaxMp / 20u)
                host.SendVitalHint(HeroVitalHintKind.Mp);
            hero.MpLowHintTick = now;
        }
    }

    public static HeroRunPreambleResult AdvanceRunPreamble(
        HeroActorState hero,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        bool mapReset = false;
        if (!ReferenceEquals(hero.PreviousMapIdentity, hero.MapIdentity))
        {
            hero.PreviousMapIdentity = hero.MapIdentity;
            hero.MoveIndex = -1;
            hero.MovePath.Clear();
            hero.MoveSameCount = 0;
            hero.OldLastDirection = -1;
            hero.LastDirection = -1;
            mapReset = true;
        }

        HeroOwnerState? master = hero.Master;
        if (master is null)
        {
            LogOut(hero, config, host, now);
            return new HeroRunPreambleResult(
                HeroRunPreambleOutcome.LoggedOutMasterMissing,
                mapReset,
                false,
                false,
                false,
                false);
        }

        if ((master.Dead || master.Ghost) &&
            HeroTickMath.DirectElapsed(master.DeathTick, now) >=
            config.MasterDeathLogoutMilliseconds)
        {
            LogOut(hero, config, host, now);
            return new HeroRunPreambleResult(
                HeroRunPreambleOutcome.LoggedOutMasterDeathTimeout,
                mapReset,
                false,
                false,
                false,
                false);
        }

        if (hero.LoggedOut || hero.Ghost || hero.Dead)
        {
            return new HeroRunPreambleResult(
                HeroRunPreambleOutcome.StoppedTerminalState,
                mapReset,
                false,
                false,
                false,
                false);
        }

        HeroExtensionTimerResult timers =
            ProcessExtensionTimers(hero, config, host, now);
        ProcessLowVitalHints(hero, config, host, now);

        bool returnedToMaster = false;
        if (!ReferenceEquals(hero.MapIdentity, master.MapIdentity) &&
            (hero.AttackMode != 2 || !config.HeroNoMoveOnSleep))
        {
            hero.ProtectStatus = false;
            HeroMapPoint destination = host.GetMasterBackPosition(master);
            if (!host.Map.CanWalk(destination.X, destination.Y, true))
            {
                for (int direction = 0; direction < 8; direction++)
                {
                    if (host.Map.TryGetNextPosition(
                            master.Position.X,
                            master.Position.Y,
                            direction,
                            1,
                            out HeroMapPoint candidate))
                    {
                        destination = candidate;
                        if (host.Map.CanWalk(candidate.X, candidate.Y, true))
                            break;
                    }
                }
            }

            DeleteTarget(hero, host);
            hero.TargetX = destination.X;
            hero.TargetY = destination.Y;
            host.SpaceMove(hero, master, destination, 1);
            hero.MapIdentity = master.MapIdentity;
            hero.Position = destination;
            returnedToMaster = true;
        }

        HeroRunPreambleOutcome outcome;
        if (hero.FixedHideMode || hero.StoneMode || !hero.CanMove)
            outcome = HeroRunPreambleOutcome.BlockedCannotMove;
        else if (hero.StoneMode || hero.ForeverFrozen)
            outcome = HeroRunPreambleOutcome.BlockedStoneOrFrozen;
        else
            outcome = HeroRunPreambleOutcome.Proceed;

        return new HeroRunPreambleResult(
            outcome,
            mapReset,
            returnedToMaster,
            timers.ForcePeaceActive,
            timers.ForcePeaceExpired,
            timers.AngerExpired);
    }

    public static void RestHero(
        HeroActorState hero,
        int heroExtKey,
        IReadOnlyList<bool> allowedModes,
        IHeroLifecycleHost host)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(allowedModes);
        ArgumentNullException.ThrowIfNull(host);

        if (heroExtKey == 1)
        {
            hero.AttackMode = hero.AttackMode >= 3
                ? (byte)0
                : (byte)(hero.AttackMode + 1);

            // SlaveRelax is assigned before the allowed-mode scan in ObjHero.pas.
            hero.SlaveRelax = hero.AttackMode == 2;
            hero.ProtectStatus = false;

            bool found = false;
            for (int i = 0; i <= 3; i++)
            {
                if (hero.AttackMode < allowedModes.Count && allowedModes[hero.AttackMode])
                {
                    found = true;
                    break;
                }

                hero.AttackMode = hero.AttackMode >= 3
                    ? (byte)0
                    : (byte)(hero.AttackMode + 1);
            }

            if (!found)
                hero.AttackMode = 0;
        }
        else
        {
            hero.AttackMode = hero.AttackMode >= 2
                ? (byte)0
                : (byte)(hero.AttackMode + 1);
            hero.SlaveRelax = hero.AttackMode == 2;
            hero.ProtectStatus = false;
        }

        if (hero.AttackMode is 1 or 2)
        {
            foreach (HeroSlaveState slave in hero.Slaves)
            {
                if (slave.TargetCreature is null)
                    continue;

                slave.TargetCreature = null;
                host.DeleteSlaveTarget(slave);
            }
        }

        if (hero.AttackMode <= 3)
        {
            HeroRestModeMessage message = hero.AttackMode switch
            {
                0 => HeroRestModeMessage.Attack,
                1 => HeroRestModeMessage.Follow,
                2 => HeroRestModeMessage.Rest,
                _ => HeroRestModeMessage.FollowAttack
            };
            host.SendRestMode(hero.AttackMode, message);
        }
    }

    private static void DropRule22Slots(
        List<HeroItemSlot> slots,
        HeroItemContainer container,
        IHeroLifecycleHost host,
        bool remove)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            HeroItemSlot item = slots[i];
            if (item.ItemIndex <= 0 || !host.IsRule22Item(item.ItemIndex))
                continue;

            var drop = new HeroGhostDrop(container, i, item.ItemIndex);
            if (host.DropItem(drop) && !remove)
                item.ItemIndex = 0;
        }
    }

    private static void DropRule22BagItems(
        List<HeroItemSlot> items,
        IHeroLifecycleHost host)
    {
        for (int i = items.Count - 1; i >= 0; i--)
        {
            HeroItemSlot item = items[i];
            if (item.ItemIndex <= 0 || !host.IsRule22Item(item.ItemIndex))
                continue;

            var drop = new HeroGhostDrop(HeroItemContainer.BagItems, i, item.ItemIndex);
            if (host.DropItem(drop))
                items.RemoveAt(i);
        }
    }
}

public enum HeroRecallOutcome
{
    PasswordLocked,
    ChangeModeLocked,
    Unavailable,
    MasterDeathTimeout,
    Throttled,
    NoAction,
    RecallMainRequested,
    RecallDeputyRequested,
    ExistingHeroLoggedOut,
    Cooldown
}

public readonly record struct HeroRecallDecision(
    HeroRecallOutcome Outcome,
    string? HeroName,
    bool IsDeputy);

/// <summary>Ports TPlayObject.ClientHeroLogon's recall gates and branches.</summary>
public static class HeroRecallPolicy
{
    public static HeroRecallDecision TryRecall(
        HeroOwnerState owner,
        bool requestDeputy,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (owner.LockLogon && owner.PasswordLocked && config.LockSummonHero)
            return new HeroRecallDecision(HeroRecallOutcome.PasswordLocked, null, requestDeputy);

        if (owner.ChangeModeLockTick != 0 && now <= owner.ChangeModeLockTick)
            return new HeroRecallDecision(HeroRecallOutcome.ChangeModeLocked, null, requestDeputy);

        if (owner.Offline || owner.WaitHeroDate || owner.NoRecallHeroMap)
            return new HeroRecallDecision(HeroRecallOutcome.Unavailable, null, requestDeputy);

        if ((owner.Dead || owner.Ghost) &&
            HeroTickMath.DirectElapsed(owner.DeathTick, now) >=
            config.MasterDeathLogoutMilliseconds)
        {
            return new HeroRecallDecision(HeroRecallOutcome.MasterDeathTimeout, null, requestDeputy);
        }

        return requestDeputy
            ? TryRecallDeputy(owner, config, host, now)
            : TryRecallMain(owner, config, host, now);
    }

    private static HeroRecallDecision TryRecallDeputy(
        HeroOwnerState owner,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        if (!owner.FixedHero)
            return new HeroRecallDecision(HeroRecallOutcome.NoAction, null, true);

        if (HeroTickMath.DirectElapsed(owner.ClickDeputyHeroBotTick, now) <=
            config.RecallClickThrottleMilliseconds)
        {
            return new HeroRecallDecision(HeroRecallOutcome.Throttled, null, true);
        }

        owner.ClickDeputyHeroBotTick = now;
        if (owner.StorageDeputyHero)
            return new HeroRecallDecision(HeroRecallOutcome.NoAction, null, true);

        if (owner.MyHero is null)
        {
            if (owner.DeputyHeroName.Length == 0)
                return new HeroRecallDecision(HeroRecallOutcome.NoAction, null, true);

            if (HeroTickMath.DirectElapsed(owner.RecallDeputyHeroTick, now) >
                config.RecallDeputyHeroMilliseconds)
            {
                host.LoadHero(owner, owner.DeputyHeroName, isDeputy: true);
                return new HeroRecallDecision(
                    HeroRecallOutcome.RecallDeputyRequested,
                    owner.DeputyHeroName,
                    true);
            }

            return new HeroRecallDecision(HeroRecallOutcome.Cooldown, owner.DeputyHeroName, true);
        }

        if (owner.MyHero.IsDeputy)
        {
            HeroLifecyclePolicy.LogOut(owner.MyHero, config, host, now);
            return new HeroRecallDecision(HeroRecallOutcome.ExistingHeroLoggedOut, null, true);
        }

        return new HeroRecallDecision(HeroRecallOutcome.NoAction, null, true);
    }

    private static HeroRecallDecision TryRecallMain(
        HeroOwnerState owner,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        if (HeroTickMath.DirectElapsed(owner.ClickHeroBotTick, now) <=
            config.RecallClickThrottleMilliseconds)
        {
            return new HeroRecallDecision(HeroRecallOutcome.Throttled, null, false);
        }

        owner.ClickHeroBotTick = now;
        if (owner.MyHero is not null)
        {
            HeroLifecyclePolicy.LogOut(owner.MyHero, config, host, now);
            return new HeroRecallDecision(HeroRecallOutcome.ExistingHeroLoggedOut, null, false);
        }

        if (owner.FixedHero)
        {
            if (owner.HeroName.Length == 0 || owner.StorageHero)
                return new HeroRecallDecision(HeroRecallOutcome.NoAction, null, false);
            return RecallMainWithCooldown(owner, config, host, now);
        }

        if (owner.HeroName.Length > 0 && !owner.StorageHero)
            return RecallMainWithCooldown(owner, config, host, now);

        if (owner.DeputyHeroName.Length > 0 && !owner.StorageDeputyHero)
        {
            // This non-fixed deputy fallback reuses m_dwRecallHeroTick in ObjPlayer.pas.
            if (HeroTickMath.DirectElapsed(owner.RecallHeroTick, now) >
                config.RecallHeroMilliseconds)
            {
                host.LoadHero(owner, owner.DeputyHeroName, isDeputy: true);
                return new HeroRecallDecision(
                    HeroRecallOutcome.RecallDeputyRequested,
                    owner.DeputyHeroName,
                    true);
            }

            return new HeroRecallDecision(HeroRecallOutcome.Cooldown, owner.DeputyHeroName, true);
        }

        return new HeroRecallDecision(HeroRecallOutcome.NoAction, null, false);
    }

    private static HeroRecallDecision RecallMainWithCooldown(
        HeroOwnerState owner,
        HeroActorConfig config,
        IHeroLifecycleHost host,
        uint now)
    {
        if (HeroTickMath.DirectElapsed(owner.RecallHeroTick, now) >
            config.RecallHeroMilliseconds)
        {
            host.LoadHero(owner, owner.HeroName, isDeputy: false);
            return new HeroRecallDecision(
                HeroRecallOutcome.RecallMainRequested,
                owner.HeroName,
                false);
        }

        return new HeroRecallDecision(HeroRecallOutcome.Cooldown, owner.HeroName, false);
    }
}

public enum HeroAutoMoveAction
{
    None,
    Run,
    Goto,
    RunFallbackToWalk
}

/// <summary>
/// Exact hero movement timing and branch semantics from RunTo, WalkTo, GotoTargetXY,
/// RunToTargetXY, HeroGotoTargetXY, HeroRuntoTargetXY, HeroAutoMove, GotoNextOne
/// and HeroGotoNext.
/// </summary>
public static class HeroMovementPolicy
{
    public static int ScaleMoveDelay(int moveTime) =>
        unchecked((int)Math.Round(
            moveTime / 100.0 * 90.0,
            MidpointRounding.ToEven));

    private static uint ScaleUnsignedMoveDelay(int moveTime) =>
        unchecked((uint)Math.Round(
            unchecked((uint)moveTime) / 100.0 * 90.0,
            MidpointRounding.ToEven));

    public static int GetScaledMoveDelay(
        int job,
        int moveSpeed,
        HeroMovementConfig config) =>
        ScaleMoveDelay(HeroBehavior.GetMoveTime(job, moveSpeed, config));

    private static uint GetUnsignedScaledMoveDelay(
        int job,
        int moveSpeed,
        HeroMovementConfig config) =>
        ScaleUnsignedMoveDelay(HeroBehavior.GetMoveTime(job, moveSpeed, config));

    public static bool RunTo(
        HeroActorState hero,
        byte direction,
        bool flag,
        HeroMovementConfig config,
        IHeroMovementHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (IsPushedLocked(hero, now))
            return false;
        if (!hero.CanRun)
            return false;

        uint runTime = GetUnsignedScaledMoveDelay(hero.Job, hero.MoveSpeed, config);
        uint moveTick = HeroTickMath.DirectElapsed(hero.HeroMoveTick, now);
        if (moveTick < runTime)
            return false;
        if (!host.TryRun(hero, direction, flag))
            return false;

        CompleteMove(hero, now);
        if (hero.Transparent && hero.HideMode)
        {
            hero.TransparentStatusTime = 1;
            hero.TransparentStatusTick = 0;
        }

        return true;
    }

    public static bool WalkTo(
        HeroActorState hero,
        byte direction,
        bool flag,
        HeroMovementConfig config,
        IHeroMovementHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (IsPushedLocked(hero, now))
            return false;
        if (!hero.CanWalk)
            return false;

        uint walkTime = GetUnsignedScaledMoveDelay(hero.Job, hero.MoveSpeed, config);
        uint moveTick = HeroTickMath.DirectElapsed(hero.HeroMoveTick, now);
        if (moveTick < walkTime)
            return false;
        if (!host.TryWalk(hero, direction, flag))
            return false;

        CompleteMove(hero, now);
        return true;
    }

    public static bool GoToTargetXY(
        HeroActorState hero,
        HeroMovementConfig config,
        IHeroMovementHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (hero.TargetX == -1 || hero.TargetY == -1 || !hero.CanWalk)
            return false;

        int walkTime = HeroBehavior.GetMoveTime(hero.Job, hero.MoveSpeed, config);
        if ((long)HeroTickMath.DirectElapsed(hero.MoveTimeTick, now) <= walkTime)
            return false;

        host.GoToTargetXY(hero);
        hero.MoveTimeTick = now;
        return true;
    }

    public static bool RunToTargetXY(
        HeroActorState hero,
        HeroMovementConfig config,
        IHeroMovementHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (hero.TargetX == -1 || hero.TargetY == -1 || !hero.CanRun)
            return false;

        if (hero.DuanJin || hero.CobwebWinding)
        {
            if (!hero.CanWalk)
                return false;
            GoToTargetXY(hero, config, host, now);
            return false;
        }

        int runTime = HeroBehavior.GetMoveTime(hero.Job, hero.MoveSpeed, config);
        if ((long)HeroTickMath.DirectElapsed(hero.MoveTimeTick, now) < runTime)
            return false;

        host.RunToTargetXY(hero);
        hero.MoveTimeTick = now;
        return true;
    }

    public static HeroAutoMoveAction HeroAutoMove(
        HeroActorState hero,
        HeroMovementConfig config,
        IHeroMovementHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        int walkTime = HeroBehavior.GetMoveTime(hero.Job, hero.MoveSpeed, config);
        if ((long)HeroTickMath.DirectElapsed(hero.MoveTimeTick, now) <= walkTime ||
            hero.TargetX == -1)
        {
            return HeroAutoMoveAction.None;
        }

        int dx = HeroInt32Math.Abs(
            HeroInt32Math.Subtract(hero.Position.X, hero.TargetX));
        int dy = HeroInt32Math.Abs(
            HeroInt32Math.Subtract(hero.Position.Y, hero.TargetY));
        if (dx > 1 || dy > 1)
        {
            if (!hero.CanRun)
                return HeroAutoMoveAction.None;

            if (hero.DuanJin || hero.CobwebWinding)
            {
                if (!hero.CanWalk)
                    return HeroAutoMoveAction.None;
                return GoToTargetXY(hero, config, host, now)
                    ? HeroAutoMoveAction.RunFallbackToWalk
                    : HeroAutoMoveAction.None;
            }

            return RunToTargetXY(hero, config, host, now)
                ? HeroAutoMoveAction.Run
                : HeroAutoMoveAction.None;
        }

        return GoToTargetXY(hero, config, host, now)
            ? HeroAutoMoveAction.Goto
            : HeroAutoMoveAction.None;
    }

    public static bool GotoNextOne(
        HeroActorState hero,
        int x,
        int y,
        bool run,
        HeroMovementConfig config,
        IHeroMovementHost host,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        if (x == hero.Position.X && y == hero.Position.Y)
            return true;

        int runTime = GetScaledMoveDelay(hero.Job, hero.MoveSpeed, config);
        uint moveTick = HeroTickMath.DirectElapsed(hero.HeroMoveTick, now);
        if ((long)moveTick < runTime)
            return true;

        bool result = false;
        int dx = HeroInt32Math.Abs(HeroInt32Math.Subtract(x, hero.Position.X));
        int dy = HeroInt32Math.Abs(HeroInt32Math.Subtract(y, hero.Position.Y));
        if (dx <= 2 && dy <= 2)
        {
            if (dx <= 1 && dy <= 1)
                result = host.WalkToNext(hero, x, y);
            else if (run)
                result = host.RunToNext(hero, x, y);
            else
                result = host.WalkToNext(hero, x, y);
        }

        if (!result)
            result = host.TryFallbackGotoNextOne(hero, x, y, run);

        hero.RunPositionAttackCount = 0;
        return result;
    }

    public static bool HeroGotoNext(HeroActorState hero, IHeroMovementHost host)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(host);

        if (hero.MoveIndex >= 0 &&
            hero.MoveIndex < hero.MovePath.Count &&
            hero.MoveIndex == hero.MovePath.Count - 1 &&
            HeroInt32Math.Abs(HeroInt32Math.Subtract(
                hero.MovePath[hero.MoveIndex].X,
                hero.Position.X)) <= 1 &&
            HeroInt32Math.Abs(HeroInt32Math.Subtract(
                hero.MovePath[hero.MoveIndex].Y,
                hero.Position.Y)) <= 1)
        {
            hero.MoveIndex = -1;
            hero.MovePath.Clear();
            return false;
        }

        return host.GotoNext(hero);
    }

    private static bool IsPushedLocked(HeroActorState hero, uint now)
    {
        if (hero.PushedTick == 0)
            return false;

        if (HeroTickMath.TickDiff(hero.PushedTick, now) >= 1000u)
            hero.PushedTick = 0;

        // Delphi exits on the same call that clears the lock.
        return true;
    }

    private static void CompleteMove(HeroActorState hero, uint now)
    {
        hero.AttackToMoveTick = HeroTickMath.DirectElapsed(hero.LastAttackTick, now);
        hero.HeroMoveTick = now;
        hero.LastAvoidTarget = false;
    }
}

public readonly record struct HeroAttackGateResult(
    bool EarlyCooldownBranch,
    bool IsCanAttack,
    bool CanBasicAttack,
    uint ElapsedSinceLastAttack,
    long CatchUpThreshold,
    uint ElapsedSinceMoveTime);

/// <summary>
/// Ports the cooldown and post-run catch-up gates in THeroObject.HeroWarrAttackTarget.
/// </summary>
public static class HeroAttackGatePolicy
{
    public static HeroAttackGateResult Evaluate(
        HeroActorState hero,
        HeroAttackTimingConfig attackConfig,
        HeroMovementConfig movementConfig,
        uint now)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(attackConfig);
        ArgumentNullException.ThrowIfNull(movementConfig);

        uint interval = HeroBehavior.GetAttackIntervalTime(
            hero.Job,
            hero.NpcAttackSpeed,
            hero.SpellSpeed,
            hero.HitSpeed,
            recalculateHitSpeed: true,
            attackConfig);
        uint lastAttackElapsed =
            HeroTickMath.DirectElapsed(hero.LastAttackTick, now);
        bool early = lastAttackElapsed < interval;
        int moveTime = HeroBehavior.GetMoveTime(
            hero.Job,
            hero.MoveSpeed,
            movementConfig);

        long catchUpThreshold = 0;
        bool isCanAttack = true;
        uint moveElapsed = HeroTickMath.DirectElapsed(hero.MoveTimeTick, now);
        if (hero.HeroMoveTick < hero.LastAttackTick)
        {
            // Delphi truncates interval * 2 to LongWord, then widens to Int64 when adding
            // signed GetMoveTime and subtracting the two LongWord movement measurements.
            uint doubledInterval = unchecked(interval * 2u);
            catchUpThreshold =
                (long)doubledInterval +
                moveTime +
                180L -
                hero.MoveToAttackTick -
                hero.AttackToMoveTick;
            isCanAttack = (long)moveElapsed >= catchUpThreshold;
        }

        bool canBasicAttack =
            lastAttackElapsed >= interval && isCanAttack;
        return new HeroAttackGateResult(
            early,
            isCanAttack,
            canBasicAttack,
            lastAttackElapsed,
            catchUpThreshold,
            moveElapsed);
    }
}
