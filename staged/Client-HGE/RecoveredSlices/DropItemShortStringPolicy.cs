using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

/// <summary>
/// Assignment semantics for the fixed-width ANSI short strings in TDropItem.
/// Delphi stores at most the declared number of encoded bytes, not UTF-16 chars.
/// </summary>
public static class DropItemShortStringPolicy
{
    public const int NameCapacityBytes = 60;

    public static string Store(string? value, Encoding ansiEncoding, int capacityBytes = NameCapacityBytes)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        ArgumentOutOfRangeException.ThrowIfNegative(capacityBytes);
        if (string.IsNullOrEmpty(value) || capacityBytes == 0)
            return string.Empty;

        byte[] encoded = ansiEncoding.GetBytes(value);
        if (encoded.Length <= capacityBytes)
            return value;

        return ansiEncoding.GetString(encoded.AsSpan(0, capacityBytes));
    }
}
