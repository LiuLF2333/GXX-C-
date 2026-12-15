namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Captures the clock-read boundary in TFireDragon.AttackTarget. Delphi first
/// confirms a visible target, samples time for the 10-second comparison, and
/// takes a fresh second sample when it updates the light tick.
/// </summary>
public static class Wave9_100_FireDragonLightTickPolicy
{
    public static bool TryBeginLightSequence(
        Func<bool> hasVisibleTarget,
        Func<uint> getTickCount,
        uint previousLightTick,
        Action<uint> assignLightTick)
    {
        ArgumentNullException.ThrowIfNull(hasVisibleTarget);
        ArgumentNullException.ThrowIfNull(getTickCount);
        ArgumentNullException.ThrowIfNull(assignLightTick);

        if (!hasVisibleTarget())
            return false;

        uint comparisonTick = getTickCount();
        if (unchecked(comparisonTick - previousLightTick) <= 10_000)
            return false;

        assignLightTick(getTickCount());
        return true;
    }
}
