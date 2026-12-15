using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Ownership and failure ordering of TStruckDamageAbsorbMgr.Clear.</summary>
public static class StruckDamageClearPolicy
{
    /// <summary>
    /// Frees records in ascending captured-list order and clears the list only after
    /// every free succeeds, matching the Delphi loop followed by TList.Clear.
    /// </summary>
    public static void Clear(
        IList<TMonterStruckDamageAbsorb?> entries,
        Action<TMonterStruckDamageAbsorb?> disposeRecord)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(disposeRecord);

        int upperBound = entries.Count - 1;
        for (int index = 0; index <= upperBound; index++)
            disposeRecord(entries[index]);

        entries.Clear();
    }
}
