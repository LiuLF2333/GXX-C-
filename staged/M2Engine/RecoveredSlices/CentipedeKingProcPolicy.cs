namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

public enum CentipedeKingProc
{
    None,
    DamagePoison,
    Paralysis
}

public readonly record struct CentipedeKingProcResult(CentipedeKingProc Proc, bool TargetRecorded);

/// <summary>
/// The post-delay proc branch in TCentipedeKingMonster.AttackTarget. Random and
/// target effects remain explicit host calls, preserving Delphi's call ordering.
/// </summary>
public static class CentipedeKingProcPolicy
{
    public static CentipedeKingProcResult Apply(
        int antiPoison,
        bool unPoison,
        Func<int, int> random,
        Func<bool> canStone,
        Action sendDelay,
        Action<int, int, int> makePoison,
        Action recordTarget)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(canStone);
        ArgumentNullException.ThrowIfNull(sendDelay);
        ArgumentNullException.ThrowIfNull(makePoison);
        ArgumentNullException.ThrowIfNull(recordTarget);

        // Delphi sends the delayed hit before any proc random rolls.
        sendDelay();
        CentipedeKingProc proc = CentipedeKingProc.None;
        if (random(4) == 0)
        {
            if (random(3) != 0)
            {
                if (random(unchecked(antiPoison + 20)) == 0 && !unPoison)
                {
                    makePoison(0, 60, 3); // POISON_DECHEALTH
                    proc = CentipedeKingProc.DamagePoison;
                }
            }
            else if (canStone())
            {
                makePoison(5, 5, 0); // POISON_STONE
                proc = CentipedeKingProc.Paralysis;
            }
        }

        // Target assignment occurs even when every proc roll fails.
        recordTarget();
        return new CentipedeKingProcResult(proc, true);
    }
}
