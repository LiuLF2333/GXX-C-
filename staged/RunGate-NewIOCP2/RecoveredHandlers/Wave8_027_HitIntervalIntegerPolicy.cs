using System.Globalization;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredHandlers;

/// <summary>
/// Delphi SysUtils.StrToIntDef conversion used by TFrmHitInterval.btn1Click.
/// In particular, VCL accepts a dollar-prefixed hexadecimal integer; int.TryParse
/// with NumberStyles.Integer alone does not.
/// </summary>
public static class Wave8_027_HitIntervalIntegerPolicy
{
    /// <summary>Parses decimal or Delphi $-prefixed hexadecimal text, returning zero on failure.</summary>
    public static int StrToIntDefZero(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return 0;

        ReadOnlySpan<char> value = text.AsSpan().Trim();
        bool negative = false;
        if (!value.IsEmpty && value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.IsEmpty) return 0;
        }

        if (value[0] == '$')
        {
            value = value[1..];
            if (value.IsEmpty || !uint.TryParse(value, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint magnitude))
                return 0;

            long signedHex = negative ? -(long)magnitude : magnitude;
            return signedHex is >= int.MinValue and <= int.MaxValue ? (int)signedHex : 0;
        }

        string decimalText = (negative ? "-" : string.Empty) + value.ToString();
        return int.TryParse(decimalText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result)
            ? result
            : 0;
    }
}
