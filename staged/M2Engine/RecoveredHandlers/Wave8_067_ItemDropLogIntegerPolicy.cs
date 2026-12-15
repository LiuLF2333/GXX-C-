using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

/// <summary>
/// Narrow StrToIntDef compatibility policy for item-drop coordinates. Delphi's
/// SysUtils numeric conversion only treats code units through U+0020 as trim
/// whitespace; .NET string.Trim() also removes Unicode whitespace such as NBSP.
/// </summary>
public static class Wave8_067_ItemDropLogIntegerPolicy
{
    public static int Parse(string? value, int defaultValue = 0)
    {
        if (value is null) return defaultValue;

        string text = TrimDelphiWhitespace(value);
        if (text.Length == 0) return defaultValue;

        bool negative = text[0] == '-';
        bool positive = text[0] == '+';
        int digitStart = negative || positive ? 1 : 0;
        if (digitStart >= text.Length) return defaultValue;

        if (text[digitStart] == '$')
        {
            ReadOnlySpan<char> digits = text.AsSpan(digitStart + 1);
            if (digits.IsEmpty || !uint.TryParse(digits, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint hex)) return defaultValue;
            long signedHex = negative ? -(long)hex : hex;
            return signedHex is >= int.MinValue and <= int.MaxValue ? (int)signedHex : defaultValue;
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
            ? number
            : defaultValue;
    }

    private static string TrimDelphiWhitespace(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }
}
