namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum BlastHitType
{
    None = 0,
    BlastHit = 1,
    FatalBlow1 = 2,
    FatalBlow2 = 3,
    FatalBlow3 = 4,
    FatalBlow4 = 5
}

/// <summary>Only the attacker fields read by TBaseObject.BlastHit.</summary>
public readonly record struct BlastHitAttacker(
    byte Race,
    int BlastHitRate,
    int FatalBlowRate,
    int FatalBlowPower,
    bool HasTimedBlastHitRate,
    int TimedBlastHitRateValue);

/// <summary>Target identity passed to explicit defense callbacks and hit notice.</summary>
public readonly record struct BlastHitTarget(object Identity, byte Direction, int X, int Y);

/// <summary>Global constants consulted by TBaseObject.BlastHit.</summary>
public readonly record struct BlastHitConfig(
    uint CritAttackHurtRate,
    uint FatalBlowBasePower,
    uint FatalBlowNeedPower1,
    uint FatalBlowNeedPower2,
    uint FatalBlowNeedPower3);

/// <summary>Equivalent payload of RM_SENDBLASTHIT for the target object.</summary>
public readonly record struct BlastHitNotification(
    BlastHitTarget Target,
    int Damage,
    int DelayTime);

/// <summary>Pure damage result and the same critical/fatal classification as Delphi.</summary>
public readonly record struct BlastHitResult(int Damage, BlastHitType Type);

/// <summary>
/// Deterministic policy translation of TBaseObject.BlastHit in ObjBase.pas.
/// Random draws and target defense reads are required delegates, so callers can
/// bind engine services or deterministic fixtures without fake defaults.
/// </summary>
public static class BlastHitPolicy
{
    public const byte PlayerRace = 0;
    public const byte HeroRace = 1;
    public const byte PlayerMonsterRace = 150;

    /// <summary>
    /// Applies regular blast hit first and fatal blow second. Random uses Delphi's
    /// Random(100) contract and each chance comparison is inclusive (draw &lt;= rate).
    /// The regular-blast notification is sent before the later fatal-blow roll.
    /// </summary>
    public static BlastHitResult Apply(
        int power,
        BlastHitAttacker attacker,
        BlastHitTarget? target,
        BlastHitConfig config,
        Func<int, int> nextRandom,
        Func<BlastHitTarget, int> getBlastHitResistance,
        Func<BlastHitTarget, int> getFatalBlowDefense,
        Action<BlastHitNotification> sendBlastHitNotice,
        int delayTime = 0)
    {
        ArgumentNullException.ThrowIfNull(nextRandom);
        ArgumentNullException.ThrowIfNull(getBlastHitResistance);
        ArgumentNullException.ThrowIfNull(getFatalBlowDefense);
        ArgumentNullException.ThrowIfNull(sendBlastHitNotice);

        int result = power;
        BlastHitType type = BlastHitType.None;
        if (attacker.BlastHitRate > 0 && power > 0 && IsBlastHitEligibleRace(attacker.Race))
        {
            int blastHitRate = attacker.BlastHitRate;
            if (target is BlastHitTarget hitTarget)
                blastHitRate = unchecked(blastHitRate - getBlastHitResistance(hitTarget));

            if (blastHitRate > 0 && nextRandom(100) <= blastHitRate)
            {
                result = RoundToUInt32AndCap(power + power / 100.0 * config.CritAttackHurtRate);
                if (attacker.HasTimedBlastHitRate)
                    result = RoundToUInt32AndCap(result / 100.0 * attacker.TimedBlastHitRateValue);

                type = BlastHitType.BlastHit;
                if (target is BlastHitTarget noticeTarget)
                    sendBlastHitNotice(new BlastHitNotification(noticeTarget, result, delayTime));
            }
        }

        int fatalBasePower = result;
        if (attacker.FatalBlowRate > 0 && fatalBasePower > 0 && nextRandom(100) <= attacker.FatalBlowRate)
        {
            // The source evaluates LongWord + Integer - 100 as unsigned 32-bit
            // arithmetic before converting the rate to floating point.
            uint fatalPowerRate = unchecked(config.FatalBlowBasePower + (uint)attacker.FatalBlowPower - 100u);
            int addPower = RoundToUInt32AndCap(result / 100.0 * fatalPowerRate);
            int decreasePower = 0;
            if (target is BlastHitTarget defenseTarget)
            {
                int defense = getFatalBlowDefense(defenseTarget);
                if (defense > 0)
                {
                    if (defense >= 100)
                        decreasePower = addPower;
                    else
                        decreasePower = RoundToInt32(addPower / 100.0 * defense);
                }
            }

            // ObjBase performs Integer addition/subtraction, then casts to
            // LongWord and caps at High(Integer). Keep 32-bit wrap semantics.
            uint combined = unchecked((uint)(result + addPower - decreasePower));
            result = (int)Math.Min(combined, int.MaxValue);

            // The denominator is the power after regular blast-hit processing,
            // before this fatal blow. Division is safe because it was > 0 above.
            int powerRate = unchecked((int)RoundToInt64(result / (double)fatalBasePower * 100.0));
            type = powerRate < config.FatalBlowNeedPower1 ? BlastHitType.FatalBlow1
                : powerRate < config.FatalBlowNeedPower2 ? BlastHitType.FatalBlow2
                : powerRate < config.FatalBlowNeedPower3 ? BlastHitType.FatalBlow3
                : BlastHitType.FatalBlow4;
        }

        return new BlastHitResult(result, type);
    }

    private static bool IsBlastHitEligibleRace(byte race) =>
        race is PlayerRace or HeroRace or PlayerMonsterRace;

    /// <summary>Matches LongWord(Round(value)) followed by Min(..., High(Integer)).</summary>
    private static int RoundToUInt32AndCap(double value)
    {
        long rounded = RoundToInt64(value);
        uint narrowed = unchecked((uint)rounded);
        return (int)Math.Min(narrowed, int.MaxValue);
    }

    private static long RoundToInt64(double value) =>
        checked((long)Math.Round(value, MidpointRounding.ToEven));

    private static int RoundToInt32(double value) => unchecked((int)RoundToInt64(value));
}
