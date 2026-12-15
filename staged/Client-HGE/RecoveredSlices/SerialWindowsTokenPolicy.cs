using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

public sealed record SerialWindowsFormatToken(string VariableName, string Text, int FixedLength);

/// <summary>Values used by the group-member caption formatter in SerialWindowsDlg.pas.</summary>
public sealed record SerialWindowsGroupMember(
    string CharacterName,
    string MapName,
    string MapDescription,
    byte Job,
    byte Gender,
    uint Level,
    uint Hp,
    uint MaxHp,
    uint Mp,
    uint MaxMp);

/// <summary>
/// Port of TFmtTokenMgr.Init/Add and GetMemberCaption. Delphi 10.3's WideString and C# string
/// both index UTF-16 code units, so the string API needs no ambient ANSI code page. Callers that
/// start from bytes must choose an encoding explicitly through ParseBytes. This source format
/// has no date/time placeholders; date formatting is intentionally not inferred here.
/// </summary>
public static class SerialWindowsTokenPolicy
{
    public static IReadOnlyList<SerialWindowsFormatToken> Parse(string? format)
    {
        format ??= string.Empty;
        var tokens = new List<SerialWindowsFormatToken>();
        var remainder = new StringBuilder();
        var index = 0;

        while (index < format.Length)
        {
            if (format[index] != '{')
            {
                remainder.Append(format[index]);
                index++;
                continue;
            }

            // Mirror the Delphi scanner: consume through the next '}', or the remainder of the
            // text if none exists. Nested opening braces do not start a nested token.
            var end = index + 1;
            while (end < format.Length && format[end] != '}') end++;
            var candidate = format.Substring(index, Math.Min(end - index + 1, format.Length - index));

            if (candidate.Length > 3 && candidate[1] == '$' && candidate[^1] == '}' &&
                TryCheckToken(candidate, out var variable, out var fixedLength))
            {
                FlushLiteral(tokens, remainder);
                tokens.Add(new SerialWindowsFormatToken(variable, candidate, fixedLength));
            }
            else
            {
                remainder.Append(candidate);
            }

            // Delphi uses 1-based Index2 and then assigns Index := Index2 + 1. When the opening
            // brace is final, its Index2 is one past the string, which this zero-based expression
            // reproduces as well.
            index = end + 1;
        }

        FlushLiteral(tokens, remainder);
        return tokens;
    }

    /// <summary>Byte-oriented callers must provide the source encoding explicitly.</summary>
    public static IReadOnlyList<SerialWindowsFormatToken> ParseBytes(ReadOnlySpan<byte> bytes, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        return Parse(encoding.GetString(bytes));
    }

    /// <summary>Equivalent of TFmtTokenMgr.Add; duplicates are retained in insertion order.</summary>
    public static IReadOnlyList<SerialWindowsFormatToken> Add(
        IReadOnlyList<SerialWindowsFormatToken> existing, string variableName, string text, int fixedLength)
    {
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(variableName);
        ArgumentNullException.ThrowIfNull(text);
        var result = new List<SerialWindowsFormatToken>(existing.Count + 1);
        result.AddRange(existing);
        result.Add(new SerialWindowsFormatToken(variableName, text, fixedLength));
        return result;
    }

    public static string FormatMemberCaption(
        IReadOnlyList<SerialWindowsFormatToken> tokens, SerialWindowsGroupMember member)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(member);
        var result = new StringBuilder();
        foreach (var token in tokens)
        {
            if (token.VariableName.Length == 0)
            {
                result.Append(token.Text);
                continue;
            }

            string? value = token.VariableName.ToUpperInvariant() switch
            {
                "$NAME" => member.CharacterName,
                "$SEX" => member.Gender == 0 ? "男" : "女",
                "$JOB" => JobText(member.Job),
                "$MAPID" => member.MapName,
                "$MAP" => member.MapDescription,
                "$LEVEL" => member.Level.ToString(CultureInfo.InvariantCulture),
                "$HP" => member.Hp.ToString(CultureInfo.InvariantCulture),
                "$MAXHP" => member.MaxHp.ToString(CultureInfo.InvariantCulture),
                "$MP" => member.Mp.ToString(CultureInfo.InvariantCulture),
                "$MAXMP" => member.MaxMp.ToString(CultureInfo.InvariantCulture),
                _ => null
            };

            // Unknown but syntactically valid variables are retained by Init and contribute no
            // output in GetMemberCaption, matching the source's lack of a final else branch.
            if (value is not null) AppendFixed(value, token.FixedLength, result);
        }
        return result.ToString();
    }

    private static bool TryCheckToken(string token, out string variableName, out int fixedLength)
    {
        var inner = token.Substring(1, token.Length - 2);
        var colon = inner.IndexOf(':');
        if (colon < 0)
        {
            variableName = inner;
            fixedLength = 0;
            return true;
        }

        variableName = string.Empty;
        var widthText = inner[(colon + 1)..];
        if (!TryStrToInt(widthText, out fixedLength)) return false;
        variableName = inner[..colon];
        return true;
    }

    private static bool TryStrToInt(string text, out int value)
    {
        if (text.StartsWith('$'))
        {
            var hex = text[1..];
            var sign = 1;
            if (hex.StartsWith('+')) hex = hex[1..];
            else if (hex.StartsWith('-')) { sign = -1; hex = hex[1..]; }
            if (int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var parsed))
            {
                value = unchecked(sign * parsed);
                return true;
            }
            value = 0;
            return false;
        }
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static string JobText(byte job) => job switch
    {
        0 => "战",
        1 => "法",
        2 => "道",
        _ => "?"
    };

    private static void AppendFixed(string value, int fixedLength, StringBuilder output)
    {
        output.Append(value);
        if (fixedLength > value.Length) output.Append(' ', fixedLength - value.Length);
    }

    private static void FlushLiteral(List<SerialWindowsFormatToken> tokens, StringBuilder remainder)
    {
        if (remainder.Length == 0) return;
        tokens.Add(new SerialWindowsFormatToken(string.Empty, remainder.ToString(), 0));
        remainder.Clear();
    }
}
