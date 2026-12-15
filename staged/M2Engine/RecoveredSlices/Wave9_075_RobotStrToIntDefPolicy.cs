using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Delphi SysUtils.StrToIntDef subset used by TRobotObject.LoadScript. It accepts
/// signed decimal and Delphi hexadecimal forms; malformed and out-of-range input
/// uses the caller default.
/// </summary>
public static class Wave9_075_RobotStrToIntDefPolicy
{
    public static int Parse(string? text, int defaultValue)
    {
        ReadOnlySpan<char> value = (text ?? string.Empty).AsSpan();
        // Delphi's integer conversion accepts leading ASCII spaces, but rejects
        // trailing spaces and tabs. Keep the same rule rather than using Trim().
        while (!value.IsEmpty && value[0] == ' ') value = value[1..];
        if (value.IsEmpty) return defaultValue;

        bool negative = false;
        if (value[0] is '+' or '-')
        {
            negative = value[0] == '-';
            value = value[1..];
            if (value.IsEmpty || value[0] is '+' or '-') return defaultValue;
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
                    CultureInfo.InvariantCulture, out int parsed)
                ? parsed
                : defaultValue;
        }

        if (value.IsEmpty || !uint.TryParse(value, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint raw))
            return defaultValue;

        int signedValue = unchecked((int)raw);
        return negative ? unchecked(-signedValue) : signedValue;
    }
}
