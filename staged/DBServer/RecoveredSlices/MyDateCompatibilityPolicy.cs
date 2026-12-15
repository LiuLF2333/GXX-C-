using System;

namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>
/// Source-compatible implementation of DBShare.MyDate2Date's packed YYYYMMDD
/// decoding. Delphi stores the decoded year, month, and day in Word variables
/// with range checking disabled, so assignments narrow modulo 65536.
/// </summary>
public static class MyDateCompatibilityPolicy
{
    private static readonly DateOnly DelphiEpoch = new(1899, 12, 30);

    /// <summary>
    /// Returns the Delphi TDateTime day serial (midnight) or 0 when TryEncodeDate
    /// would reject the narrowed components. Values at or below 10000000 are
    /// rejected before component extraction, matching the source guard.
    /// </summary>
    public static double ToDateTimeSerial(int packedDate)
    {
        if (packedDate <= 10_000_000)
            return 0d;

        ushort year = unchecked((ushort)(packedDate / 10_000));
        int monthValue = (packedDate - year * 10_000) / 100;
        ushort month = unchecked((ushort)monthValue);
        ushort day = unchecked((ushort)(packedDate % 100));

        try
        {
            var date = new DateOnly(year, month, day);
            return date.DayNumber - DelphiEpoch.DayNumber;
        }
        catch (ArgumentOutOfRangeException)
        {
            return 0d;
        }
    }
}
