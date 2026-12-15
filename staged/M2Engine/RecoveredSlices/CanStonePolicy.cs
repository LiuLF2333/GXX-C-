namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Source-faithful policy for TBaseObject.CanStone. The Delphi RTL random generator is
/// supplied by the caller so this slice can preserve its range semantics and avoid
/// pretending that the engine's shared random stream is interchangeable with System.Random.
/// </summary>
public static class CanStonePolicy
{
    /// <summary>
    /// Evaluates <c>not UnParalysis and (Random(AntiPoison + value) = 0)</c>.
    /// The random callback is skipped when paralysis immunity is active.
    /// </summary>
    public static bool CanStone(bool unParalysis, byte antiPoison, int value, Func<int, int> delphiRandom)
    {
        ArgumentNullException.ThrowIfNull(delphiRandom);
        if (unParalysis)
            return false;

        int range = unchecked((int)antiPoison + value);
        return delphiRandom(range) == 0;
    }
}
