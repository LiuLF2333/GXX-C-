namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>The race categories relevant to TSmartObject.SetPKFlag's attacker checks.</summary>
public enum HeroCombatRace : byte
{
    Other = 0,
    Player = 1,
    Hero = 2,
    PlayMonster = 3,
    HumanMonster = 4
}

/// <summary>Only live facts read or written by the inherited TSmartObject.SetPKFlag body.</summary>
public sealed class HeroCombatFlagActor
{
    public HeroCombatRace Race { get; set; }
    public int PkPoints { get; set; }
    public bool PkFlag { get; set; }
    public uint PkTick { get; set; }
    public bool InFightZone { get; set; }
    public bool InFight3Zone { get; set; }
    public bool InFight4Zone { get; set; }

    /// <summary>Delphi TSmartObject.PKLevel: signed integer division by 100.</summary>
    public int PkLevel => PkPoints / 100;
}

/// <summary>Required runtime side effects used by the inherited Delphi policy.</summary>
public interface IHeroCombatFlagRuntime
{
    uint GetTickCount();
    void RefreshNameColor(HeroCombatFlagActor actor);
}

/// <summary>
/// Behavior slice for THeroObject.SetPKFlag. That override only calls inherited; the live policy
/// is TSmartObject.SetPKFlag: gates are evaluated against the hero (the receiver), then the
/// attacker tick is updated, and a previously unflagged attacker is flagged before name-color
/// refresh. The unrelated TBaseObject.SetPKFlag overload has different gates and is not used here.
/// </summary>
public static class HeroCombatFlags
{
    /// <summary>Applies the PK warning policy. Returns true when the inherited policy entered its mutation block.</summary>
    public static bool SetPkFlag(
        HeroCombatFlagActor hero,
        HeroCombatFlagActor attacker,
        IHeroCombatFlagRuntime runtime)
    {
        ArgumentNullException.ThrowIfNull(hero);
        ArgumentNullException.ThrowIfNull(attacker);
        ArgumentNullException.ThrowIfNull(runtime);

        // Human-form monsters must not turn a player gray when attacked.
        if (hero.Race == HeroCombatRace.HumanMonster)
            return false;

        int attackerPkLevel = attacker.Race is HeroCombatRace.Player or HeroCombatRace.Hero or HeroCombatRace.PlayMonster
            ? attacker.PkLevel
            : 0;

        if (hero.PkLevel >= 2 || attackerPkLevel >= 2 || hero.InFightZone || hero.InFight3Zone ||
            hero.InFight4Zone || hero.PkFlag)
            return false;

        // Preserve Delphi order: tick is refreshed even when attacker already has PkFlag.
        attacker.PkTick = runtime.GetTickCount();
        if (!attacker.PkFlag)
        {
            attacker.PkFlag = true;
            runtime.RefreshNameColor(attacker);
        }

        return true;
    }
}
