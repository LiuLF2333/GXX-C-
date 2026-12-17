using System.Runtime.InteropServices;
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

        // Delphi _UStrToString clamps SourceLen to MaxLen before converting to
        // the active ANSI code page, including when the input is much longer.
        string source = value.Length <= CapacityBytes ? value : value[..CapacityBytes];
        byte[] bytes = EncodeLegacyAnsi(source, ansiEncoding);
        int byteCount = Math.Min(bytes.Length, CapacityBytes);

        // Always decode the retained ANSI bytes so best-fit and replacement
        // mappings are canonicalized even without byte truncation. A multibyte
        // sequence cut at the 30-byte boundary is decoded through the encoding's
        // configured fallback.
        return ansiEncoding.GetString(bytes, 0, byteCount);
    }

    private static byte[] EncodeLegacyAnsi(string text, Encoding encoding)
    {
        if (!OperatingSystem.IsWindows() || encoding.CodePage <= 0)
            return encoding.GetBytes(text);

        uint codePage = checked((uint)encoding.CodePage);
        int required = WideCharToMultiByte(
            codePage, 0, text, text.Length, null, 0, IntPtr.Zero, IntPtr.Zero);
        if (required <= 0)
            return encoding.GetBytes(text);

        byte[] buffer = new byte[required];
        int written = WideCharToMultiByte(
            codePage, 0, text, text.Length, buffer, buffer.Length, IntPtr.Zero, IntPtr.Zero);
        return written == required ? buffer : encoding.GetBytes(text);
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int WideCharToMultiByte(
        uint codePage,
        uint flags,
        string wideChars,
        int wideCharCount,
        [Out] byte[]? multiBytes,
        int multiByteCount,
        IntPtr defaultChar,
        IntPtr usedDefaultChar);
}
