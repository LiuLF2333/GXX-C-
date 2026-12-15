using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Models TDropItemRule.MapName's Delphi string[MAP_NAME_LEN] assignment.
/// The declared capacity is a byte count in the active ANSI encoding, not a
/// UTF-16 character count.
/// </summary>
public static class Wave9_073_DropLimitMapShortStringPolicy
{
    public const int CapacityBytes = GameOfGeeM2.CSharp.Common.Grobal2.MAP_NAME_LEN;

    public static string Store(string? value, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        if (string.IsNullOrEmpty(value)) return string.Empty;

        byte[] bytes = ansiEncoding.GetBytes(value);
        int byteCount = Math.Min(bytes.Length, CapacityBytes);
        if (byteCount == bytes.Length) return value;
        return ansiEncoding.GetString(bytes.AsSpan(0, byteCount));
    }
}
