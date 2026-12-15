using System.Globalization;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>Ports ClMain20230516.ProcessElementNewPropertyText.</summary>
public static class ClMain2023PropertyTextPolicy
{
    private static readonly string[] RenderOnlyPrefixes =
    [
        "img:", "looks:", "dnitems:", "stateitem:", "newopui:", "playimg:",
        "ItemProgress:", "ImgNum:", "Countdown:"
    ];

    /// <summary>
    /// Removes at most three angle-bracket render tags and at most three valid
    /// brace metadata suffixes, following the Delphi routine's repeated-pass order.
    /// </summary>
    public static string Process(string? value)
    {
        string source = value ?? string.Empty;
        string result = source;

        for (int pass = 0; pass < 3; pass++)
        {
            int open = source.IndexOf('<');
            int close = open >= 0 ? source.IndexOf('>') : -1;
            if (open >= 0 && close > open)
            {
                string tag = source.Substring(open + 1, close - open - 1);
                if (tag.Length > 0 && IsRenderOnlyTag(tag))
                    result = source[..open] + source[(close + 1)..];
            }

            open = source.IndexOf('{');
            close = open >= 0 ? source.IndexOf('}') : -1;
            if (open >= 0 && close > open)
            {
                string body = source.Substring(open + 1, close - open - 1);
                if (body.Length > 0)
                {
                    int separator = body.IndexOf('|');
                    if (separator >= 0 && TryParseDelphiInteger(body[(separator + 1)..], out int index) &&
                        index is >= 0 and < 256)
                    {
                        string visible = body[..separator];
                        result = source[..open] + visible + source[(close + 1)..];
                    }
                }
            }

            source = result;
        }

        return result;
    }

    private static bool IsRenderOnlyTag(string tag)
    {
        foreach (string prefix in RenderOnlyPrefixes)
        {
            if (tag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    private static bool TryParseDelphiInteger(string text, out int value)
    {
        // SysUtils.TryStrToInt accepts surrounding whitespace and signs. It also
        // accepts Delphi's $ hexadecimal notation, which int.TryParse does not.
        string trimmed = text.Trim();
        if (trimmed.StartsWith('$'))
        {
            string digits = trimmed[1..];
            if (int.TryParse(digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
                return true;
            value = 0;
            return false;
        }

        return int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
