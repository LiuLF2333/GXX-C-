namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Ports M2Share.GetNoFluteCount and GetItemStoneCount. The Delphi loops use
/// btFluteCount as the upper bound but guard each access with MAX_FLUTE_COUNT,
/// so values above eight inspect only the fixed eight-slot record array.
/// </summary>
public static class ItemFluteCountPolicy
{
    public const int MaxFluteCount = 8;

    /// <summary>Counts empty gem slots among the bounded active flute slots.</summary>
    public static int GetNoFluteCount(byte fluteCount, ReadOnlySpan<ushort> gemIndices)
    {
        int result = 0;
        for (int i = 0; i < fluteCount; i++)
        {
            if (i is >= 0 and < MaxFluteCount && gemIndices[i] == 0)
                result++;
        }
        return result;
    }

    /// <summary>Counts occupied gem slots (strictly positive GemIndex values).</summary>
    public static int GetItemStoneCount(byte fluteCount, ReadOnlySpan<ushort> gemIndices)
    {
        int result = 0;
        for (int i = 0; i < fluteCount; i++)
        {
            if (i is >= 0 and < MaxFluteCount && gemIndices[i] > 0)
                result++;
        }
        return result;
    }
}
