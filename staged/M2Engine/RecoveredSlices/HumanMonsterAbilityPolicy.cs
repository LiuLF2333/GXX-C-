namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Inputs copied from ObjBase.TChangeAbility. LongWord-backed HP/MP values remain uint so the
/// policy can preserve the source's signed Integer casts on additive/percentage paths.
/// </summary>
public readonly record struct HumanMonsterAbilityChange(
    uint HP, uint MaxHP, uint MP, uint MaxMP,
    int AC1, int AC2, int MAC1, int MAC2,
    int DC1, int DC2, int MC1, int MC2, int SC1, int SC2,
    int NextHitTime, int WalkSpeed,
    bool HpPercentage, bool MaxHpPercentage, bool MpPercentage, bool MaxMpPercentage,
    bool Ac1Percentage, bool Ac2Percentage, bool Mac1Percentage, bool Mac2Percentage,
    bool Dc1Percentage, bool Dc2Percentage, bool Mc1Percentage, bool Mc2Percentage,
    bool Sc1Percentage, bool Sc2Percentage,
    bool NextHitTimePercentage, bool WalkSpeedPercentage);

/// <summary>Mutable ability and movement fields read/written by TCopyMon.RecalcAbilitys_Add.</summary>
public record struct HumanMonsterAbilityState(
    uint HP, uint MaxHP, uint MP, uint MaxMP,
    int AC1, int AC2, int MAC1, int MAC2,
    int DC1, int DC2, int MC1, int MC2, int SC1, int SC2,
    int InitialWalkSpeed, int WalkSpeed,
    int InitialNextHitTime, int NextHitTime,
    short NpcAttackSpeed, short HitSpeed, short AttackSpeed);

/// <summary>Runtime side effects which remain owned by the M2 host.</summary>
public interface IHumanMonsterAbilityRuntime
{
    void RefreshGameSpeed();
}

/// <summary>
/// Ports the live TCopyMon.RecalcAbilitys_Add change-ability formula from ObjSmartMon.pas.
/// TCopyMon inherits this helper and THumMon's level-stat override is already represented by
/// TSmartMonsterRules.ApplyLevelInfo. Values/configuration and runtime callbacks are explicit.
/// </summary>
public static class HumanMonsterAbilityPolicy
{
    public static HumanMonsterAbilityState ApplyChangeAbility(
        HumanMonsterAbilityState state,
        HumanMonsterAbilityChange change,
        bool changeAbilityEnabled,
        bool setHpMpEnabled,
        IHumanMonsterAbilityRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(runtime);

        if (changeAbilityEnabled)
        {
            state.MaxHP = ApplyUnsignedMax(state.MaxHP, change.MaxHP, change.MaxHpPercentage, unsignedAbsolute: true);
            state.MaxMP = ApplyUnsignedMax(state.MaxMP, change.MaxMP, change.MaxMpPercentage, unsignedAbsolute: true);

            state.AC1 = ApplySigned(state.AC1, change.AC1, change.Ac1Percentage);
            state.AC2 = ApplySigned(state.AC2, change.AC2, change.Ac2Percentage);
            state.MAC1 = ApplySigned(state.MAC1, change.MAC1, change.Mac1Percentage);
            state.MAC2 = ApplySigned(state.MAC2, change.MAC2, change.Mac2Percentage);
            state.DC1 = ApplySigned(state.DC1, change.DC1, change.Dc1Percentage);
            state.DC2 = ApplySigned(state.DC2, change.DC2, change.Dc2Percentage);
            state.MC1 = ApplySigned(state.MC1, change.MC1, change.Mc1Percentage);
            state.MC2 = ApplySigned(state.MC2, change.MC2, change.Mc2Percentage);
            state.SC1 = ApplySigned(state.SC1, change.SC1, change.Sc1Percentage);
            state.SC2 = ApplySigned(state.SC2, change.SC2, change.Sc2Percentage);

            if (change.WalkSpeed != 0)
            {
                // Delphi source uses current m_nWalkSpeed for the percentage term, but the
                // initial speed as the base value; this is observable on repeated recalculation.
                long value = change.WalkSpeedPercentage
                    ? RoundToInt64(state.InitialWalkSpeed + state.WalkSpeed / 100.0 * change.WalkSpeed)
                    : (long)state.InitialWalkSpeed + change.WalkSpeed;
                state.WalkSpeed = ClampNonNegativeInt32(value);
            }
            else
            {
                state.WalkSpeed = state.InitialWalkSpeed;
            }

            if (change.NextHitTime != 0)
            {
                long value = change.NextHitTimePercentage
                    ? RoundToInt64(state.InitialNextHitTime + state.NextHitTime / 100.0 * change.NextHitTime)
                    : (long)state.InitialNextHitTime + change.NextHitTime;
                state.NextHitTime = ClampNonNegativeInt32(value);
            }
            else
            {
                state.NextHitTime = state.InitialNextHitTime;
            }

            if (setHpMpEnabled)
            {
                state.HP = ApplyCurrentHealth(state.HP, state.MaxHP, change.HP, change.HpPercentage);
                // Source quirk: the MP result is compared against MaxHP before assigning MaxMP.
                state.MP = ApplyCurrentHealth(state.MP, state.MaxHP, change.MP, change.MpPercentage,
                    clampToMaximum: state.MaxMP);
            }
        }

        int speed = state.NpcAttackSpeed + state.HitSpeed;
        if (speed >= short.MaxValue) speed = short.MaxValue;
        else if (speed <= short.MinValue) speed = short.MinValue;
        state.AttackSpeed = (short)speed;
        runtime.RefreshGameSpeed();
        return state;
    }

    private static int ApplySigned(int current, int configured, bool percentage)
    {
        if (configured == 0) return current;
        long value = percentage
            ? RoundToInt64(current + current / 100.0 * configured)
            : (long)current + configured;
        if (value < 0) return 0;
        return value > int.MaxValue ? int.MaxValue : (int)value;
    }

    private static uint ApplyUnsignedMax(uint current, uint configured, bool percentage, bool unsignedAbsolute)
    {
        if (configured == 0) return current;
        long value;
        if (percentage)
        {
            // `Integer(LongWord)` is a signed 32-bit reinterpretation in Delphi.
            int signedDelta = unchecked((int)configured);
            value = RoundToInt64(current + current / 100.0 * signedDelta);
        }
        else
        {
            // The absolute MaxHP/MaxMP branch assigns the LongWord directly to Int64 (zero extended).
            value = unsignedAbsolute ? configured : unchecked((int)configured);
        }
        if (value < 0) return 0;
        return value > uint.MaxValue ? uint.MaxValue : (uint)value;
    }

    private static uint ApplyCurrentHealth(uint current, uint maximumHp, uint configured, bool percentage,
        uint? clampToMaximum = null)
    {
        if (configured == 0) return current;
        int signedDelta = unchecked((int)configured);
        long value = percentage
            ? RoundToInt64(current + current / 100.0 * signedDelta)
            : (long)current + signedDelta;
        if (value < 0) value = 0;
        if (value > uint.MaxValue) value = uint.MaxValue;
        uint result = (uint)value;
        uint compareMaximum = maximumHp;
        if (result >= compareMaximum)
            result = clampToMaximum ?? maximumHp;
        return result;
    }

    private static int ClampNonNegativeInt32(long value)
    {
        if (value < 0) return 0;
        return value > int.MaxValue ? int.MaxValue : (int)value;
    }

    private static long RoundToInt64(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < long.MinValue || value > long.MaxValue)
            throw new OverflowException("Ability value is outside Delphi Int64 Round range.");
        return checked((long)Math.Round(value, MidpointRounding.ToEven));
    }
}
