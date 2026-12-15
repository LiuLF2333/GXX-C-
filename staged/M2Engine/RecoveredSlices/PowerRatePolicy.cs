namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Only the attacker facts read by ObjBase.GetPowerRateAdd.</summary>
public readonly record struct PowerRateAttacker(
    int Race,
    bool HasMaster,
    int AttackHumanPowerRate,
    int AttackMonsterPowerRate,
    int SlaveAttackHumanPowerRate);

/// <summary>The target facts consulted by ObjBase.GetPowerRateAdd.</summary>
public readonly record struct PowerRateTarget(int Race, int? MasterRace);

/// <summary>Global damage percentages read by the original helper.</summary>
public readonly record struct PowerRateConfig(
    int HumanAttackHeroPowerRate,
    int MonsterAttackHeroPowerRate);

/// <summary>
/// Deterministic damage-rate arithmetic extracted from
/// <c>M2Engine/ObjBase.pas:TBaseObject.GetPowerRateAdd</c>.
/// Race ordinals match Common/Grobal2.pas: player 0, hero 1, player-monster 150.
/// Inputs are explicit host facts; this policy does not read mutable game globals.
/// </summary>
public static class PowerRatePolicy
{
    public const int PlayerRace = 0;
    public const int HeroRace = 1;
    public const int PlayerMonsterRace = 150;

    /// <summary>
    /// Applies the source's ordered human/monster, slave, and hero-target multipliers.
    /// Delphi Round uses nearest-even; only the upper result is capped at High(Integer).
    /// The source has no lower clamp, so conversion back to Integer is unchecked.
    /// </summary>
    public static int Apply(
        PowerRateAttacker attacker,
        PowerRateTarget target,
        int power,
        PowerRateConfig config)
    {
        long value = power;
        bool attackerIsPlayerFamily = IsPlayerFamily(attacker.Race);

        if (attackerIsPlayerFamily)
        {
            bool targetIsHuman = IsHumanTarget(target);
            if (targetIsHuman)
            {
                if (attacker.AttackHumanPowerRate > 0)
                    value = RoundDelphi(value * (attacker.AttackHumanPowerRate / 100.0));

                if (attacker.Race == PlayerMonsterRace && attacker.HasMaster)
                    value = RoundDelphi(value / 100.0 * attacker.SlaveAttackHumanPowerRate);
            }
            else if (attacker.AttackMonsterPowerRate > 0)
            {
                value = RoundDelphi(value * (attacker.AttackMonsterPowerRate / 100.0));
            }

            if ((attacker.Race == PlayerRace || attacker.Race == PlayerMonsterRace) && target.Race == HeroRace)
                value = RoundDelphi(value / 100.0 * config.HumanAttackHeroPowerRate);
        }
        else if (attacker.HasMaster)
        {
            if (IsHumanTarget(target))
                value = RoundDelphi(value / 100.0 * attacker.SlaveAttackHumanPowerRate);
        }
        else if (target.Race == HeroRace)
        {
            value = RoundDelphi(value / 100.0 * config.MonsterAttackHeroPowerRate);
        }

        value = Math.Min(value, int.MaxValue);
        return unchecked((int)value);
    }

    private static bool IsPlayerFamily(int race) =>
        race is PlayerRace or HeroRace or PlayerMonsterRace;

    private static bool IsHumanTarget(PowerRateTarget target) =>
        IsHumanRace(target.Race) || (target.MasterRace is int masterRace && IsHumanRace(masterRace));

    private static bool IsHumanRace(int race) => race is PlayerRace or HeroRace;

    /// <summary>Delphi System.Round-compatible nearest-even conversion to Int64.</summary>
    private static long RoundDelphi(double value) =>
        checked((long)Math.Round(value, MidpointRounding.ToEven));
}
