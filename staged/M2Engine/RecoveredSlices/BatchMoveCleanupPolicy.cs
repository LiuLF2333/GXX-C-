namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Applies Delphi HandleNpcCmds.ClearBatchList release order to a host-owned list.</summary>
public static class BatchMoveCleanupPolicy
{
    /// <summary>
    /// Reads the initial list size once, disposes records in increasing index order,
    /// and clears only after every disposal succeeds. A disposal exception therefore
    /// propagates with earlier records already released and the original list intact.
    /// </summary>
    public static void Clear<T>(IList<T> entries, Action<T> dispose)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(dispose);

        int count = entries.Count;
        for (int i = 0; i < count; i++)
            dispose(entries[i]);

        entries.Clear();
    }
}
