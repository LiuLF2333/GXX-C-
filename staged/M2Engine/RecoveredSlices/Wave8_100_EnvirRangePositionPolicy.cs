namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Isolated port of TEnvirnoment.GetRangeXY. Random-number generation,
/// walkability, and exception logging remain host-owned callbacks.
/// </summary>
public static class EnvirRangePositionPolicy
{
    private const string ExceptionMessage = "[Exception] TEnvirnoment:GetRangeXY";

    /// <summary>
    /// Samples at most eleven candidate positions from the half-open square
    /// [center-range, center+range), returning the last walkability result.
    /// The ref coordinates intentionally retain partial assignments on failure.
    /// </summary>
    public static bool TryGetRangeXY(
        int centerX,
        int centerY,
        int range,
        ref int x,
        ref int y,
        Func<int, int> random,
        Func<int, int, bool, bool> canWalk,
        Action<string> logException)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(canWalk);
        ArgumentNullException.ThrowIfNull(logException);

        bool result = false;
        try
        {
            int startX = unchecked(centerX - range);
            int startY = unchecked(centerY - range);
            int endX = unchecked(centerX + range);
            int endY = unchecked(centerY + range);
            int attempt = 0;

            while (true)
            {
                attempt = unchecked(attempt + 1);
                int spanX = unchecked(endX - startX);
                int spanY = unchecked(endY - startY);
                x = unchecked(random(spanX) + startX);
                y = unchecked(random(spanY) + startY);
                result = canWalk(x, y, true);
                if (result || attempt > 10)
                    break;
            }
        }
        catch
        {
            logException(ExceptionMessage);
            return false;
        }

        return result;
    }
}
