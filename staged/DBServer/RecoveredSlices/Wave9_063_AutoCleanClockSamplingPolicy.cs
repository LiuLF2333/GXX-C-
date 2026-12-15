namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>
/// Preserves FDBexpl.Timer1Timer's three independent Now samples. The supplied
/// thresholds are the values selected by the three checkbox branches, so a
/// disabled checkbox still samples the clock with its zero month/day values.
/// </summary>
public static class Wave9_063_AutoCleanClockSamplingPolicy
{
    public static (DateTime OneMonth, DateTime SevenMonth, DateTime FourteenMonth) CaptureThresholdDates(
        Func<DateTime> readNow,
        IReadOnlyList<(ushort Months, ushort Days, ushort Level)> thresholds)
    {
        ArgumentNullException.ThrowIfNull(readNow);
        ArgumentNullException.ThrowIfNull(thresholds);
        if (thresholds.Count != 3)
            throw new ArgumentException("FDBexpl requires exactly three auto-clean thresholds.", nameof(thresholds));

        var first = thresholds[0];
        DateTime oneMonth = TFrmFDBExplore.GetDateTime(readNow(), first.Months, first.Days);
        var second = thresholds[1];
        DateTime sevenMonth = TFrmFDBExplore.GetDateTime(readNow(), second.Months, second.Days);
        var third = thresholds[2];
        DateTime fourteenMonth = TFrmFDBExplore.GetDateTime(readNow(), third.Months, third.Days);
        return (oneMonth, sevenMonth, fourteenMonth);
    }
}
