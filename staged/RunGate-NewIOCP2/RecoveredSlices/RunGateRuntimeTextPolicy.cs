namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>Text formatting used by TFrmMain.tmrRefreshInfoTimer.</summary>
public static class RunGateRuntimeTextPolicy
{
    public static string FormatRuntime(uint elapsedMilliseconds)
    {
        int days = unchecked((int)(elapsedMilliseconds / 86_400_000U));
        uint remain = elapsedMilliseconds % 86_400_000U;
        int hours = unchecked((int)(remain / 3_600_000U));
        remain %= 3_600_000U;
        int minutes = unchecked((int)(remain / 60_000U));
        remain %= 60_000U;
        int seconds = unchecked((int)(remain / 1_000U));

        if (days > 0) return $"{days}天{hours}时{minutes}分{seconds}秒";
        if (hours > 0) return $"{hours}时{minutes}分{seconds}秒";
        if (minutes > 0) return $"{minutes}分{seconds}秒";
        return $"{seconds}秒";
    }

    public static string FormatByteCounter(long bytes, Func<long, string> formatSize)
    {
        ArgumentNullException.ThrowIfNull(formatSize);
        // Delphi Format('%-10s(%d Bytes)') pads the human-readable value to
        // ten characters on the right before appending the exact byte count.
        string display = formatSize(bytes) ?? string.Empty;
        return $"{display.PadRight(10)}({bytes} Bytes)";
    }
}
