namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Exact input boundary for TActor.GetNextHitTime.</summary>
public readonly record struct NextHitTimeInputs(
    uint ConfiguredHitFrameTime,
    bool AttackSlow,
    bool IsMySelf,
    int AttackSpeed,
    uint IncrementSpeedDecreaseInterval);

/// <summary>
/// Ports TActor.GetNextHitTime. The source first clamps the configured frame time,
/// adds the self-only slow penalty, applies the signed attack-speed correction using
/// Int64 arithmetic, and finally enforces the 100 ms floor.
/// </summary>
public static class NextHitTimePolicy
{
    public static int Compute(in NextHitTimeInputs input)
    {
        // Delphi's source field is LongWord while the local is Integer. The
        // assignment narrows first (with range checking disabled in this project).
        int nextInteger = unchecked((int)input.ConfiguredHitFrameTime);
        if (nextInteger < 0) nextInteger = 0;
        if (input.AttackSlow && input.IsMySelf)
            nextInteger = unchecked(nextInteger + 1500);

        if (input.AttackSpeed != 0)
        {
            long corrected = (long)nextInteger - (long)input.AttackSpeed * input.IncrementSpeedDecreaseInterval;
            nextInteger = unchecked((int)Math.Max(corrected, 0L));
        }

        if (nextInteger < 0) nextInteger = 0;
        if (nextInteger < 100) nextInteger = 100;
        return nextInteger;
    }
}
