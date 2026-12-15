namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Delphi TUpdateThread's disconnected reconnect gate.</summary>
public static class UpdateReconnectSchedulePolicy
{
    public const uint RetryIntervalMilliseconds = 10_000;

    /// <summary>
    /// Reconnect only while auto-update is enabled, the socket is disconnected,
    /// and at least ten seconds have elapsed since the previous attempt. The
    /// subtraction is deliberately unchecked to match DWORD tick wraparound.
    /// </summary>
    public static bool ShouldAttempt(bool autoUpdateEnabled, bool connected,
        uint lastAttemptTick, uint now)
        => autoUpdateEnabled && !connected &&
           unchecked(now - lastAttemptTick) >= RetryIntervalMilliseconds;
}
