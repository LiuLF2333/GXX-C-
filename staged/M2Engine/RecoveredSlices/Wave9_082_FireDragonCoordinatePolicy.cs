using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves the coordinate projection in TFireDragonGuard.AttackTarget.
/// GetValidStr3 returns the text after the first delimiter and assigns the
/// first token to its Dest argument. The Delphi caller passes s2C as Dest,
/// then uses s2C for X and the returned remainder for Y.
/// </summary>
public static class Wave9_082_FireDragonCoordinatePolicy
{
    public static (int X, int Y) Parse(string? coordinate)
    {
        coordinate ??= string.Empty;
        var (token, remainder) = GetValidStr3(coordinate, ',', '\t');
        return (ParseDelphiInteger(token), ParseDelphiInteger(remainder));
    }

    private static (string Token, string Remainder) GetValidStr3(string source, params char[] delimiters)
    {
        int start = -1;
        for (int i = 0; i < source.Length; i++)
        {
            if (Array.IndexOf(delimiters, source[i]) >= 0)
            {
                if (start >= 0)
                    return (source[start..i], source[(i + 1)..]);
            }
            else if (start < 0)
            {
                start = i;
            }
        }

        // The Delphi helper initializes Dest to the source and leaves its
        // function result empty when no delimiter follows a token. If only
        // leading delimiters occur, they are discarded from Dest.
        return (start > 0 ? source[start..] : source, string.Empty);
    }

    private static int ParseDelphiInteger(string value)
    {
        if (value.Length == 0 || !(char.IsAsciiDigit(value[0]) || value[0] is '+' or '-'))
            return 0;

        return long.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long parsed)
            ? unchecked((int)parsed)
            : 0;
    }
}
