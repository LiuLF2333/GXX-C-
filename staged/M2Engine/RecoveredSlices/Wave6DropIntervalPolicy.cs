namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Exact whole-minute interval semantics used by Delphi DateUtils.MinutesBetween
/// in ItemDropLimit.pas. The returned difference is absolute and truncated to
/// full minutes; seconds do not round up.
/// </summary>
public static class Wave6DropIntervalPolicy
{
    public static long MinutesBetween(DateTime left, DateTime right)
    {
        long ticks = left.Ticks >= right.Ticks
            ? left.Ticks - right.Ticks
            : right.Ticks - left.Ticks;
        return ticks / TimeSpan.TicksPerMinute;
    }

    /// <summary>
    /// TDropLimitManager.DropItem blocks a matching rule only when its positive
    /// interval is strictly greater than the whole-minute elapsed difference.
    /// </summary>
    public static bool IsBlocked(int dropIntervalMinutes, DateTime now, DateTime lastDropTime) =>
        dropIntervalMinutes > 0 && MinutesBetween(now, lastDropTime) < dropIntervalMinutes;
}
