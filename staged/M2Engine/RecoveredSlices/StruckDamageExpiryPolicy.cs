namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Per-entry expiration sweep semantics from StruckDamageAbsorbUtils.Run.</summary>
public static class StruckDamageExpiryPolicy
{
    /// <summary>
    /// Walks the captured original upper bound in reverse. Delphi obtains a fresh tick
    /// for each non-permanent entry, disposes the record before deleting its list slot,
    /// and leaves earlier mutations in place if disposal or deletion throws.
    /// </summary>
    public static void Run(
        IList<TMonterStruckDamageAbsorb> entries,
        Func<uint> getTickCount,
        Action<TMonterStruckDamageAbsorb> disposeRecord)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(getTickCount);
        ArgumentNullException.ThrowIfNull(disposeRecord);

        int upperBound = entries.Count - 1;
        for (int index = upperBound; index >= 0; index--)
        {
            TMonterStruckDamageAbsorb entry = entries[index];
            if (entry.EffectiveTime == 0)
                continue;

            uint elapsed = TStruckDamageAbsorbMgr.TickDiff(entry.StartTime, getTickCount());
            uint durationMilliseconds = unchecked(entry.EffectiveTime * 1000u);
            if (elapsed < durationMilliseconds)
                continue;

            disposeRecord(entry);
            entries.RemoveAt(index);
        }
    }
}
