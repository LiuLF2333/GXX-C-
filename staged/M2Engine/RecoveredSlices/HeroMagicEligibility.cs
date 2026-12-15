using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// A narrow, source-faithful slice of THeroObject.AllowUseMagic for skills 116 and 117.
/// The original method only decides eligibility: it does not debit MP/NG/HP, execute a
/// spell, or update a skill tick. Those operations must remain in the caller/engine.
/// </summary>
public static class HeroMagicEligibility
{
    public const ushort Skill116 = 116;
    public const ushort Skill117 = 117;

    public static HeroMagicEligibilityResult Evaluate(
        ushort magicIndex,
        int userMagicCount,
        bool showLowMpHint,
        HeroMagicResources resources,
        HeroSkill115NgConfig config,
        IHeroMagicEligibilityHost host)
    {
        ArgumentNullException.ThrowIfNull(resources);
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(host);

        // Delphi's if condition is ordered as ID set, array bound, then map permission.
        // Anything outside that condition delegates to inherited TSmartObject logic.
        if (magicIndex is not (Skill116 or Skill117) || magicIndex >= userMagicCount)
            return Inherited(magicIndex, showLowMpHint, host);

        if (!host.IsMagicAllowedInEnvironment(magicIndex))
            return Inherited(magicIndex, showLowMpHint, host);

        HeroUserMagic? magic = host.FindUserMagic(magicIndex);
        if (magic is null)
            return Blocked(HeroMagicEligibilityGate.MissingMagic);

        if (host.IsWarriorSkill(magic.MagicIndex))
            return Blocked(HeroMagicEligibilityGate.WarriorSkill);

        if (magic.Key == 0)
            return Blocked(HeroMagicEligibilityGate.MagicNotLearned);

        int spellCost = GetSpellPoint(magic);
        if (!config.UseNgForSkill115)
        {
            if (resources.Mp <= 0)
                return Blocked(HeroMagicEligibilityGate.NoMp, spellCost);
            return spellCost > resources.Mp
                ? Blocked(HeroMagicEligibilityGate.InsufficientMp, spellCost)
                : Allowed(spellCost, HeroMagicEligibilityGate.MpAvailable);
        }

        if (resources.IsTrainingNg)
        {
            if (resources.NgHealth >= spellCost)
                return Allowed(spellCost, HeroMagicEligibilityGate.NgAvailable);

            return CanFallbackToHp(resources, config)
                ? Allowed(spellCost, HeroMagicEligibilityGate.HpFallbackAvailable)
                : Blocked(config.AllowHpFallback
                    ? HeroMagicEligibilityGate.InsufficientNgAndHp
                    : HeroMagicEligibilityGate.InsufficientNg, spellCost);
        }

        return CanFallbackToHp(resources, config)
            ? Allowed(spellCost, HeroMagicEligibilityGate.HpFallbackAvailable)
            : Blocked(config.AllowHpFallback
                ? HeroMagicEligibilityGate.InsufficientHpForFallback
                : HeroMagicEligibilityGate.NgTrainingRequired, spellCost);
    }

    /// <summary>
    /// Composes AllowUseMagic with the common caller-side cooldown predicate.
    /// Pascal call sites differ on >= versus >; callers select the exact relation.
    /// No spell effects or resource deductions are performed here.
    /// </summary>
    public static HeroMagicCastDecision EvaluateWithCooldown(
        ushort magicIndex,
        int userMagicCount,
        bool showLowMpHint,
        HeroMagicResources resources,
        HeroSkill115NgConfig config,
        IHeroMagicEligibilityHost host,
        IHeroMagicCooldownHost cooldownHost,
        IHeroMagicAttackRateHost attackRateHost)
    {
        ArgumentNullException.ThrowIfNull(cooldownHost);
        ArgumentNullException.ThrowIfNull(attackRateHost);
        HeroMagicEligibilityResult eligibility =
            Evaluate(magicIndex, userMagicCount, showLowMpHint, resources, config, host);
        if (!eligibility.Allowed)
            return new HeroMagicCastDecision(eligibility, HeroMagicCastGate.EligibilityRejected, 0, 0, 0);

        HeroMagicAttackType attackType = magicIndex switch
        {
            Skill116 => HeroMagicAttackType.Wizard,
            Skill117 => HeroMagicAttackType.Taoist,
            _ => throw new ArgumentOutOfRangeException(nameof(magicIndex),
                "The recovered caller-side sequence is defined only for skills 116 and 117.")
        };

        // ObjHero.Run calls AllowHeroMagicRate before checking the timer.
        if (!attackRateHost.AllowHeroMagicRate(attackType, magicIndex))
            return new HeroMagicCastDecision(eligibility, HeroMagicCastGate.AttackRateRejectedBeforeCooldown, 0, 0, 0);

        // Preserve the source expression's observation order: now, last-use tick,
        // then GetMagicCD. The source uses strict greater-than for both skills.
        uint now = cooldownHost.GetTickCount();
        uint lastUse = cooldownHost.GetLastUseTick(magicIndex);
        uint interval = cooldownHost.GetMagicCooldown(magicIndex);
        uint elapsed = unchecked(now - lastUse);
        if (elapsed <= interval)
            return new HeroMagicCastDecision(eligibility, HeroMagicCastGate.CooldownNotReady, now, lastUse, interval);

        // The original expression calls AllowHeroMagicRate a second time after
        // the timer check; this can consume a second random roll.
        return attackRateHost.AllowHeroMagicRate(attackType, magicIndex)
            ? new HeroMagicCastDecision(eligibility, HeroMagicCastGate.Ready, now, lastUse, interval)
            : new HeroMagicCastDecision(eligibility, HeroMagicCastGate.AttackRateRejectedAfterCooldown, now, lastUse, interval);
    }

    /// <summary>Delphi GetSpellPoint: Round(wSpell/(btTrainLv+1)*(btLevel+1))+wDefSpell.</summary>
    public static int GetSpellPoint(HeroUserMagic magic)
    {
        ArgumentNullException.ThrowIfNull(magic);
        if (magic.MagicInfo is not HeroMagicInfo info)
            return 0;

        double scaled = (double)info.SpellPower / (info.TrainLevel + 1) * (magic.Level + 1);
        return checked((int)Math.Round(scaled, MidpointRounding.ToEven) + info.DefenseSpellPower);
    }

    private static bool CanFallbackToHp(
        HeroMagicResources resources,
        HeroSkill115NgConfig config)
    {
        if (!config.AllowHpFallback)
            return false;

        long hpCost = config.HpFallbackType == 0
            ? checked((long)Math.Round(resources.Hp / 100.0 * config.HpFallbackValue, MidpointRounding.ToEven))
            : config.HpFallbackValue;

        // Retain the source guard (HP <= HP cost + 1 means deny).
        return resources.Hp > hpCost + 1;
    }

    private static HeroMagicEligibilityResult Inherited(
        ushort magicIndex,
        bool showLowMpHint,
        IHeroMagicEligibilityHost host) =>
        host.AllowInheritedMagic(magicIndex, showLowMpHint)
            ? Allowed(0, HeroMagicEligibilityGate.InheritedAllowed)
            : Blocked(HeroMagicEligibilityGate.InheritedDenied);

    private static HeroMagicEligibilityResult Allowed(int cost, HeroMagicEligibilityGate gate) =>
        new(true, gate, cost);

    private static HeroMagicEligibilityResult Blocked(HeroMagicEligibilityGate gate, int cost = 0) =>
        new(false, gate, cost);
}

public sealed record HeroMagicInfo(ushort SpellPower, byte TrainLevel, ushort DefenseSpellPower);
public sealed record HeroUserMagic(ushort MagicIndex, byte Key, byte Level, HeroMagicInfo? MagicInfo);
public sealed record HeroMagicResources(int Hp, int Mp, int NgHealth, bool IsTrainingNg);
public sealed record HeroSkill115NgConfig(
    bool UseNgForSkill115,
    bool AllowHpFallback,
    int HpFallbackType,
    int HpFallbackValue);

public enum HeroMagicEligibilityGate
{
    InheritedAllowed,
    InheritedDenied,
    MissingMagic,
    WarriorSkill,
    MagicNotLearned,
    NoMp,
    InsufficientMp,
    MpAvailable,
    NgTrainingRequired,
    InsufficientNg,
    InsufficientNgAndHp,
    InsufficientHpForFallback,
    NgAvailable,
    HpFallbackAvailable
}

public sealed record HeroMagicEligibilityResult(
    bool Allowed,
    HeroMagicEligibilityGate Gate,
    int SpellCost);

public enum HeroMagicAttackType
{
    Wizard,
    Taoist
}

public enum HeroMagicCastGate
{
    EligibilityRejected,
    AttackRateRejectedBeforeCooldown,
    CooldownNotReady,
    AttackRateRejectedAfterCooldown,
    Ready
}

public sealed record HeroMagicCastDecision(
    HeroMagicEligibilityResult Eligibility,
    HeroMagicCastGate Gate,
    uint Now,
    uint LastUseTick,
    uint CooldownMilliseconds)
{
    public bool Ready => Gate == HeroMagicCastGate.Ready;
}

/// <summary>
/// Required runtime boundary for map policy, known skills, skill categories, and the
/// inherited TSmartObject decision. Implementations must bind actual engine behavior.
/// </summary>
public interface IHeroMagicEligibilityHost
{
    bool IsMagicAllowedInEnvironment(ushort magicIndex);
    HeroUserMagic? FindUserMagic(ushort magicIndex);
    bool IsWarriorSkill(ushort magicIndex);
    bool AllowInheritedMagic(ushort magicIndex, bool showLowMpHint);
}

/// <summary>Read-only skill timing adapter; tick writes remain in the real spell caller.</summary>
public interface IHeroMagicCooldownHost
{
    uint GetTickCount();
    uint GetLastUseTick(ushort magicIndex);
    uint GetMagicCooldown(ushort magicIndex);
}

/// <summary>Required host callback for the configured/random hero attack-rate gate.</summary>
public interface IHeroMagicAttackRateHost
{
    bool AllowHeroMagicRate(HeroMagicAttackType attackType, ushort magicIndex);
}
