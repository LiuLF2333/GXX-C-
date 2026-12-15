namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Encodes the separate Delphi reads of g_MultiThreadRun surrounding the try/finally
/// around the monster-generation list scan. The flag can change after acquisition.
/// </summary>
public static class ConfigMonGenLockPolicy
{
    public static void RunScan(bool lockBeforeScan, Func<bool> multiThreadRunAtFinally,
        Action lockRead, Action scan, Action unlockRead)
    {
        ArgumentNullException.ThrowIfNull(multiThreadRunAtFinally);
        ArgumentNullException.ThrowIfNull(lockRead);
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(unlockRead);

        if (lockBeforeScan) lockRead();
        try
        {
            scan();
        }
        finally
        {
            if (multiThreadRunAtFinally()) unlockRead();
        }
    }
}
