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
/// Coverage in this first slice: quest flags, custom-magic predicates and probability,
/// movement/attack timing, group-magic ID mapping, and hitter/master range checks. The
/// remaining THeroObject lifecycle, networking, equipment, persistence, movement paths,
/// drops, combat and group-attack methods are still awaiting the shared runtime and are
/// not represented as fake implementations here.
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
            int dx = Math.Abs(target.X - hero.X);
            int dy = Math.Abs(target.Y - hero.Y);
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
        int value = job switch
        {
            0 => config.WarriorWalkTime,
            1 => config.WizardWalkTime,
            2 => config.TaoistWalkTime,
            _ => 500
        };
        return moveSpeed == 0
            ? value
            : Math.Max(value - (config.MoveSpeedReductionPerPoint * moveSpeed), 50);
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
        long result = job switch
        {
            0 => config.WarriorAttackTime - (long)config.ServerSpeedReductionPerPoint * npcAttackSpeed,
            1 => config.WizardAttackTime - (long)config.ClientSpeedReductionPerPoint * spellSpeed,
            2 => config.TaoistAttackTime - (long)config.ClientSpeedReductionPerPoint * spellSpeed,
            _ => 0
        };

        if (job == 0 && npcAttackSpeed == 0) result = config.WarriorAttackTime;
        if (job == 1 && spellSpeed == 0) result = config.WizardAttackTime;
        if (job == 2 && spellSpeed == 0) result = config.TaoistAttackTime;
        if ((job == 0 && npcAttackSpeed != 0) ||
            ((job == 1 || job == 2) && spellSpeed != 0))
            result = Math.Max(result, 50);

        if (recalculateHitSpeed && result != 0 && hitSpeed > 0 && config.CalculateWeaponSpeed)
            result = Math.Max(result - (long)config.ServerSpeedReductionPerPoint * hitSpeed, 50);

        return result <= 0 ? 0u : (uint)Math.Min(result, uint.MaxValue);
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
        (Math.Abs(x - master.X) < MasterScreenRange && Math.Abs(y - master.Y) < MasterScreenRange);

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
        Math.Abs(left.X - right.X) <= range &&
        Math.Abs(left.Y - right.Y) <= range;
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
