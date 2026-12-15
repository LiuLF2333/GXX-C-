namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public sealed class CopyMonsterTargetState
{
    public byte RaceServer { get; init; }
    public bool InSafeZone { get; init; }
}

/// <summary>Ports TCopyMon.ActThink's safe-zone guard before inherited THumMon behavior.</summary>
public static class CopyMonsterActThinkPolicy
{
    public const byte PlayerRace = 0;
    public const byte HeroRace = 1;

    public static bool ActThink(byte? masterRaceServer, CopyMonsterTargetState? target,
        Func<bool> inheritedActThink)
    {
        ArgumentNullException.ThrowIfNull(inheritedActThink);

        // Keep Delphi's left-to-right short-circuit order. When the master is a
        // player/hero, the source dereferences m_TargetCret without a nil guard.
        if (masterRaceServer is PlayerRace or HeroRace &&
            target!.RaceServer is PlayerRace or HeroRace && target.InSafeZone)
            return true;

        return inheritedActThink();
    }
}
