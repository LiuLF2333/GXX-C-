namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

/// <summary>Exact event-body projection for Delphi TfrmMain.chkAutoReadClick.</summary>
public static class AutoReadTimerPolicy
{
    /// <summary>
    /// Stores the checkbox value, writes seconds*1000 as a 32-bit Delphi Cardinal,
    /// then rereads the stored byte to set timer-enabled. This preserves the source's
    /// separate flag read after SetInterval and its setter-visible mutation behavior.
    /// </summary>
    public static void Apply(
        ref byte storedAutoReadFlag,
        Func<bool> readCheckboxChecked,
        Func<int> readIntervalSeconds,
        Action<uint> setTimerInterval,
        Action<bool> setTimerEnabled)
    {
        ArgumentNullException.ThrowIfNull(readCheckboxChecked);
        ArgumentNullException.ThrowIfNull(readIntervalSeconds);
        ArgumentNullException.ThrowIfNull(setTimerInterval);
        ArgumentNullException.ThrowIfNull(setTimerEnabled);

        storedAutoReadFlag = readCheckboxChecked() ? (byte)1 : (byte)0;
        int intervalMilliseconds = unchecked(readIntervalSeconds() * 1000);
        setTimerInterval(unchecked((uint)intervalMilliseconds));
        setTimerEnabled(storedAutoReadFlag != 0);
    }
}
