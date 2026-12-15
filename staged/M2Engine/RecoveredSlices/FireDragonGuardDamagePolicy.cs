namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Exact damage-roll expression used by TFireDragonGuard.AttackTarget in
/// ObjFireDragon.pas. It differs from the generic monster roll when DC2 == DC1.
/// </summary>
public static class FireDragonGuardDamagePolicy
{
    /// <summary>
    /// Computes Random(DC2 - DC1) + 1 + DC1. The random source is required because
    /// the game uses Delphi's process random stream and that runtime dependency
    /// must remain supplied by the host.
    /// </summary>
    public static int Roll(int dc1, int dc2, Func<int, int> random)
    {
        ArgumentNullException.ThrowIfNull(random);
        int randomBound = unchecked(dc2 - dc1);
        int randomValue = random(randomBound);
        return unchecked(randomValue + 1 + dc1);
    }
}
