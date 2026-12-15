using System.Globalization;

namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

/// <summary>Source-faithful projection of TfrmMain.edtMaxSilenceTimeChange.</summary>
public static class MaxSilenceTimeChangePolicy
{
    public const int DefaultSeconds = 5;

    /// <summary>
    /// Reads the control text, applies Delphi Trim and StrToIntDef(text, 5), and writes
    /// the resulting 32-bit Integer once. Invalid or out-of-range text writes the default.
    /// </summary>
    public static void Apply(Func<string?> readText, Action<int> writeValue)
    {
        ArgumentNullException.ThrowIfNull(readText);
        ArgumentNullException.ThrowIfNull(writeValue);

        string text = TrimDelphi(readText() ?? string.Empty);
        writeValue(ParseIntegerDef(text, DefaultSeconds));
    }

    public static string TrimDelphi(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length;
        while (start < end && IsDelphiTrimCharacter(value[start])) start++;
        while (end > start && IsDelphiTrimCharacter(value[end - 1])) end--;
        return value[start..end];
    }

    private static bool IsDelphiTrimCharacter(char value) => value is ' ' or '\t' or '\r' or '\n' or '\v' or '\f';

    private static int ParseIntegerDef(string value, int fallback)
    {
        if (int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int parsed))
            return parsed;

        // SysUtils.StrToInt also accepts Delphi's $ and 0x hexadecimal forms.
        string digits = value;
        bool negative = false;
        if (digits.StartsWith("-$", StringComparison.Ordinal) || digits.StartsWith("-0x", StringComparison.OrdinalIgnoreCase))
        {
            negative = true;
            digits = digits[1..];
        }
        else if (digits.StartsWith("+$", StringComparison.Ordinal) || digits.StartsWith("+0x", StringComparison.OrdinalIgnoreCase))
        {
            digits = digits[1..];
        }

        if (digits.StartsWith('$')) digits = digits[1..];
        else if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) digits = digits[2..];
        else return fallback;

        if (digits.Length == 0 || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint bits))
            return fallback;
        if (negative) bits = unchecked(0u - bits);
        return unchecked((int)bits);
    }
}
