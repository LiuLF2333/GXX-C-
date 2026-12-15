using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Encoding-aware assignment to Delphi's <c>string[40]</c> combat-power variable name.
/// ShortString capacity is measured in ANSI bytes, rather than UTF-16 characters.
/// </summary>
public static class CombatPowerShortStringPolicy
{
    public const int CapacityBytes = 40;

    /// <summary>Returns the active Windows ANSI code page used by the legacy Delphi process.</summary>
    public static Encoding GetCurrentAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    /// <summary>
    /// Encodes with the caller's Delphi ANSI code page, keeps at most the first 40 bytes,
    /// then decodes using the supplied decoder fallback. A multibyte code unit can be cut
    /// at the byte boundary just as it can be in the packed ShortString storage.
    /// </summary>
    public static string Assign(string? value, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        byte[] bytes = ansiEncoding.GetBytes(value ?? string.Empty);
        int length = Math.Min(bytes.Length, CapacityBytes);
        return ansiEncoding.GetString(bytes, 0, length);
    }
}
