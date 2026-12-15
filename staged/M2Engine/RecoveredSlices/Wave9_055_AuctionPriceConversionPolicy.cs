using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models the ItemRules.pas assignment from StrToIntDef(..., 0) to a LongWord.
/// Delphi parses a signed 32-bit integer, falls back to zero on parse/overflow,
/// and then narrows/wraps that signed value into an unsigned 32-bit price.
/// SysUtils.Trim removes only UTF-16 code units through U+0020.
/// </summary>
public static class Wave9_055_AuctionPriceConversionPolicy
{
    public static uint Parse(string? text)
    {
        string value = TrimDelphi(text ?? string.Empty);
        if (!TryParseDelphiInt32(value, out int parsed))
            return 0;

        return unchecked((uint)parsed);
    }

    private static bool TryParseDelphiInt32(string value, out int parsed)
    {
        parsed = 0;
        ReadOnlySpan<char> text = value.AsSpan();
        if (text.IsEmpty) return false;

        bool negative = false;
        if (text[0] is '+' or '-')
        {
            negative = text[0] == '-';
            text = text[1..];
            if (text.IsEmpty || text[0] is '+' or '-') return false;
        }

        bool hexadecimal = false;
        if (text[0] == '$')
        {
            hexadecimal = true;
            text = text[1..];
        }
        else if (text.Length >= 2 && text[0] == '0' && text[1] is 'x' or 'X')
        {
            hexadecimal = true;
            text = text[2..];
        }
        else if (text[0] is 'x' or 'X')
        {
            hexadecimal = true;
            text = text[1..];
        }

        if (text.IsEmpty) return false;
        if (hexadecimal)
        {
            if (!uint.TryParse(text, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                return false;
            int signed = unchecked((int)raw);
            parsed = negative ? unchecked(-signed) : signed;
            return true;
        }

        if (!uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out uint magnitude))
            return false;
        if (negative)
        {
            if (magnitude > 0x80000000u) return false;
            parsed = unchecked((int)-(long)magnitude);
        }
        else
        {
            if (magnitude > int.MaxValue) return false;
            parsed = (int)magnitude;
        }
        return true;
    }

    private static string TrimDelphi(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }
}
