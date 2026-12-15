using System.Globalization;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

/// <summary>
/// Captures the integer conversion used by uFrmInterval.btnOKClick. Delphi
/// SysUtils.StrToIntDef accepts signed decimal and hexadecimal input; malformed
/// and out-of-range input falls back to zero.
/// </summary>
public static class Wave9_043_IntervalCellParsingPolicy
{
    public static int ParseStrToIntDefZero(string? text)
    {
        if (string.IsNullOrEmpty(text)) return 0;

        // Delphi's StrToInt/Val permits leading ordinary spaces, but rejects
        // trailing whitespace and tabs. Trim() would therefore accept inputs
        // that the original handler maps to its default.
        ReadOnlySpan<char> value = text.AsSpan();
        while (!value.IsEmpty && value[0] == ' ') value = value[1..];
        if (value.IsEmpty) return 0;

        bool negative = false;
        if (!value.IsEmpty && value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.IsEmpty || value[0] is '+' or '-') return 0;
        }

        if (value[0] == '$')
        {
            value = value[1..];
        }
        else if (value.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            value = value[2..];
        }
        else if (value[0] is 'x' or 'X')
        {
            value = value[1..];
        }
        else
        {
            string decimalText = (negative ? "-" : string.Empty) + value.ToString();
            return int.TryParse(decimalText, NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out int result)
                ? result
                : 0;
        }

        if (value.IsEmpty || !uint.TryParse(value, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint magnitude))
            return 0;

        // Delphi accepts the full 32-bit hexadecimal bit pattern as an
        // Integer, then applies a leading minus using unchecked Integer math.
        int signedValue = unchecked((int)magnitude);
        return negative ? unchecked(-signedValue) : signedValue;
    }

    /// <summary>The form rejects a row when StrToIntDef returns zero or a negative value.</summary>
    public static bool IsAcceptedRow(string? text) => ParseStrToIntDefZero(text) > 0;
}
