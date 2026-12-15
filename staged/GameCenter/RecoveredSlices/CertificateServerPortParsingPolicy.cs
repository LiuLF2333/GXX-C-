using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// Numeric parsing behavior of HUtil32.Str_ToInt as used by GCertServerSet.ButtonOKClick.
/// That helper gates on the first character, parses an Int64, and then narrows to Delphi
/// LongInt with the project's default unchecked range behavior.
/// </summary>
public static class CertificateServerPortParsingPolicy
{
    public static int ParseDelphiLongInt(string? text, int defaultValue)
    {
        if (string.IsNullOrEmpty(text)) return defaultValue;
        char first = text[0];
        if (!(first is >= '0' and <= '9' or '+' or '-')) return defaultValue;
        if (!long.TryParse(text, NumberStyles.Integer, CultureInfo.CurrentCulture, out long parsed))
            return defaultValue;
        return unchecked((int)parsed);
    }
}
