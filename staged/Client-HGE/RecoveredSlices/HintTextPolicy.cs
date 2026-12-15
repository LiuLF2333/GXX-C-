namespace GameOfGeeM2.CSharp.ClientHGE.RecoveredSlices;

/// <summary>Explicit clock boundary for TCountdownText's paint-time one-second step.</summary>
public interface IHintTickClock
{
    uint GetTickCount();
}

/// <summary>
/// Countdown text policy recovered from Client-HGE/DrawScrn.pas TCountdownText.
/// Returned strings are managed UTF-16 strings, matching the Delphi UnicodeString /
/// WideString text path without an ANSI conversion.
/// </summary>
public static class HintCountdownTextPolicy
{
    public const uint CountdownStepMilliseconds = 1000;
    public const int TrailingMeasureSpaces = 6;

    /// <summary>Exact GetShowText unit selection, including explicit zero-valued lower units.</summary>
    public static string GetShowText(int countdownValue)
    {
        if (countdownValue <= 0) return "0秒";

        int remaining = countdownValue;
        int days = 0;
        int hours = 0;
        int minutes = 0;

        if (remaining >= 86400)
        {
            days = countdownValue / 86400;
            remaining = countdownValue % 86400;
        }

        if (remaining >= 3600)
        {
            hours = remaining / 3600;
            remaining %= 3600;
        }

        if (remaining >= 60)
        {
            minutes = remaining / 60;
            remaining %= 60;
        }

        int seconds = remaining;
        if (days > 0) return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{days}天{hours}时{minutes}分{seconds}秒");
        if (hours > 0) return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{hours}时{minutes}分{seconds}秒");
        if (minutes > 0) return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{minutes}分{seconds}秒");
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{seconds}秒");
    }

    /// <summary>
    /// Text passed to Initialize's width measurement: GetShowText + exactly six spaces.
    /// </summary>
    public static string GetMeasureText(int countdownValue) =>
        GetShowText(countdownValue) + new string(' ', TrailingMeasureSpaces);
}

/// <summary>
/// Mutable countdown state corresponding to TCountdownText's value and LongWord start tick.
/// Call <see cref="AdvanceForPaint"/> once per Paint invocation, then format the updated value.
/// </summary>
public sealed class HintCountdownState
{
    public HintCountdownState(int countdownValue, uint startTick)
    {
        CountdownValue = countdownValue;
        StartTick = startTick;
    }

    public int CountdownValue { get; private set; }
    public uint StartTick { get; private set; }
    public string ShowText => HintCountdownTextPolicy.GetShowText(CountdownValue);

    /// <summary>
    /// Matches the source's unsigned DWORD subtraction and single decrement per Paint.
    /// If elapsed, Delphi reads the tick again when resetting FStartTick; the explicit clock
    /// retains that second read rather than reusing the comparison sample.
    /// </summary>
    public bool AdvanceForPaint(IHintTickClock clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        if (CountdownValue <= 0) return false;

        uint comparisonTick = clock.GetTickCount();
        if (unchecked(comparisonTick - StartTick) < HintCountdownTextPolicy.CountdownStepMilliseconds)
            return false;

        StartTick = clock.GetTickCount();
        CountdownValue--;
        return true;
    }
}
