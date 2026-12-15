using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Reproduces the online-player level-bound assignment order in
/// M2Engine/HTTPService.pas. The Delphi handler parses GetValidStr3's remainder
/// into nParam1 and its first token into nParam2, then raises nParam2 to nParam1.
/// </summary>
public static class Wave9_065_HttpOnlineLevelRangePolicy
{
    public static (int FirstBound, int SecondBound) Parse(string? levelText)
    {
        var (token, remainder) = SplitFirstToken(levelText ?? string.Empty, '-');
        int first = ParseDelphiIntDef(remainder, 0);
        int second = ParseDelphiIntDef(token, 0);
        if (first > second)
            second = first;
        return (first, second);
    }

    public static bool IncludesLevel(string? levelText, int level)
    {
        var (first, second) = Parse(levelText);
        return first == 0 || second == 0 || (level >= first && level <= second);
    }

    private static (string Token, string Remainder) SplitFirstToken(string value, char delimiter)
    {
        int start = 0;
        while (start < value.Length && value[start] == delimiter) start++;
        if (start >= value.Length) return (string.Empty, value);

        int separator = value.IndexOf(delimiter, start);
        if (separator < 0) return (value[start..], string.Empty);
        return (value[start..separator], value[(separator + 1)..]);
    }

    private static int ParseDelphiIntDef(string value, int fallback)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= ' ') start++;
        while (end > start && value[end - 1] <= ' ') end--;
        if (start == end) return fallback;

        ReadOnlySpan<char> text = value.AsSpan(start, end - start);
        int sign = 1;
        if (text[0] is '+' or '-')
        {
            if (text[0] == '-') sign = -1;
            text = text[1..];
            if (text.IsEmpty) return fallback;
        }

        if (text[0] == '$')
        {
            text = text[1..];
            if (!uint.TryParse(text, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint hex))
                return fallback;
            return unchecked((int)(hex * (uint)sign));
        }

        if (!int.TryParse((sign < 0 ? "-" : string.Empty) + text.ToString(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int parsed))
            return fallback;
        return parsed;
    }
}
