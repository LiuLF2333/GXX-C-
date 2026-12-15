namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>Mutable state used by Delphi's per-address new-ID counter.</summary>
public sealed class Wave9_049_NewIdCounter(int address, int count, uint tick)
{
    public int Address { get; } = address;
    public int Count { get; set; } = count;
    public uint Tick { get; set; } = tick;
}

/// <summary>
/// Preserves the source handler's branch-local GetTickCount calls. A matching
/// entry samples once for the window check and again when an expired window
/// resets its baseline; a new entry samples once for initialization.
/// </summary>
public static class Wave9_049_NewIdTickSamplingPolicy
{
    private const uint WindowMilliseconds = 4_000;

    public static bool Check(
        IList<Wave9_049_NewIdCounter> entries,
        int address,
        bool enabled,
        int threshold,
        Func<uint> getTickCount,
        Action<Wave9_049_NewIdCounter>? disposeEntry = null)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(getTickCount);
        if (!enabled)
            return false;

        for (int index = 0; index < entries.Count; index++)
        {
            Wave9_049_NewIdCounter entry = entries[index];
            if (entry.Address != address)
                continue;

            if (unchecked(getTickCount() - entry.Tick) < WindowMilliseconds)
            {
                entry.Count = unchecked(entry.Count + 1);
                return entry.Count > threshold;
            }

            // Delphi takes a fresh sample here instead of reusing the value
            // that selected the expired-window branch.
            entry.Tick = getTickCount();
            if (entry.Count > 0)
                entry.Count--;
            if (entry.Count <= 0)
            {
                disposeEntry?.Invoke(entry);
                entries.RemoveAt(index);
            }
            return false;
        }

        entries.Add(new Wave9_049_NewIdCounter(address, 1, getTickCount()));
        return false;
    }
}
