namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Executable model of TM2RunThread.ThreadCPUUsage's Delphi sampling order.
/// The Delphi method reads CPU time once for the delta and again to advance
/// the baseline, and may read the tick counter twice on a sampling boundary.
/// </summary>
public sealed class DelphiThreadCpuUsageState
{
    public long StartTick { get; set; }
    public long PreviousCpuTime { get; set; }
}

public static class DelphiThreadCpuUsagePolicy
{
    public const int WaitMilliseconds = 700;

    public static int Sample(
        DelphiThreadCpuUsageState state,
        Func<uint> readTickCount,
        Func<long> readThreadCpuTime)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(readTickCount);
        ArgumentNullException.ThrowIfNull(readThreadCpuTime);

        try
        {
            int result = 0;
            long timeSpan = 0;
            if (state.StartTick > 0 && state.PreviousCpuTime > 0)
            {
                timeSpan = unchecked((long)readTickCount() - state.StartTick);
                long threadDelta = unchecked(readThreadCpuTime() - state.PreviousCpuTime);
                if (timeSpan >= WaitMilliseconds && threadDelta > 0)
                    result = unchecked((int)Math.Round(((threadDelta / (double)timeSpan) / 100d) / 2d));
            }

            if (timeSpan <= 0 || timeSpan >= WaitMilliseconds)
                state.StartTick = readTickCount();

            state.PreviousCpuTime = readThreadCpuTime();
            return result;
        }
        catch
        {
            return 0;
        }
    }
}
