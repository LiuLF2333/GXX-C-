namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>
/// Entry in LoginGate's new-account-attempt counter list. The IP and counter
/// fields correspond to LoginGate.IPAddrFilter.pas TNewIDAddr.
/// </summary>
public sealed class Wave9_048_NewIdAttemptEntry(int ipAddress, int count, uint tick)
{
    public int IpAddress = ipAddress;
    public int Count = count;
    public uint Tick = tick;
}

/// <summary>
/// Exact TNewIDOfIP state transition for LoginGate. Delphi samples GetTickCount
/// separately for the four-second comparison and for refreshing the entry tick;
/// it also obtains a tick only after allocating a new entry.
/// </summary>
public static class Wave9_048_NewIdAttemptPolicy
{
    private const uint WindowMilliseconds = 4_000;

    public static bool Check(
        bool enabled,
        int threshold,
        IList<Wave9_048_NewIdAttemptEntry> entries,
        int ipAddress,
        Func<uint> getTickCount,
        Action enterLock,
        Action exitLock)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(getTickCount);
        ArgumentNullException.ThrowIfNull(enterLock);
        ArgumentNullException.ThrowIfNull(exitLock);

        if (!enabled)
            return false;

        enterLock();
        try
        {
            for (int index = 0; index < entries.Count; index++)
            {
                Wave9_048_NewIdAttemptEntry entry = entries[index];
                if (entry.IpAddress != ipAddress)
                    continue;

                if (unchecked(getTickCount() - entry.Tick) < WindowMilliseconds)
                {
                    entry.Count = unchecked(entry.Count + 1);
                    return entry.Count > threshold;
                }

                // Delphi calls GetTickCount again here, after deciding the old
                // window expired. If this raises, the old counter stays intact.
                entry.Tick = getTickCount();
                if (entry.Count > 0)
                    entry.Count = unchecked(entry.Count - 1);
                if (entry.Count <= 0)
                    entries.RemoveAt(index);
                return false;
            }

            entries.Add(new Wave9_048_NewIdAttemptEntry(ipAddress, 1, getTickCount()));
            return false;
        }
        finally
        {
            exitLock();
        }
    }
}
