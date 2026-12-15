using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

/// <summary>
/// Compatibility helpers from Launcher/ClientDatBuilder/UnitHash.pas.
/// Hash is SHA-1 over the bytes of the Delphi AnsiString; the raw digest is
/// returned in standard SHA-1 network byte order.
/// </summary>
public static class UnitHash
{
    private static readonly Encoding WindowsAnsiEncoding = CreateWindowsAnsiEncoding();

    /// <summary>Computes SHA-1 over an already encoded key.</summary>
    public static byte[] Hash(ReadOnlySpan<byte> key) => SHA1.HashData(key);

    /// <summary>Computes SHA-1 into a 20-byte digest buffer.</summary>
    public static void Hash(ReadOnlySpan<byte> key, Span<byte> digest)
    {
        if (digest.Length < 20)
            throw new ArgumentException("The digest buffer must contain at least 20 bytes.", nameof(digest));
        SHA1.HashData(key, digest[..20]);
    }

    /// <summary>
    /// Computes SHA-1 using the active Windows ANSI code page, matching Delphi's
    /// AnsiString conversion for callers that start with a .NET string.
    /// </summary>
    public static byte[] Hash(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Hash(WindowsAnsiEncoding.GetBytes(key));
    }

    public static void XorBlock(Span<byte> inData1, ReadOnlySpan<byte> inData2, int size)
    {
        // Delphi's for i := 1 to Size loop does not execute when Size <= 0.
        if (size <= 0) return;
        ValidateSize(size, inData1.Length, nameof(inData1));
        ValidateSize(size, inData2.Length, nameof(inData2));
        for (int i = 0; i < size; i++)
            inData1[i] ^= inData2[i];
    }

    /// <summary>Compares exactly <paramref name="size"/> bytes, as the Delphi helper does.</summary>
    public static bool CompareMemory(ReadOnlySpan<byte> x1, ReadOnlySpan<byte> x2, int size)
    {
        // The source initializes Result := true and likewise performs no loop
        // iterations when Size <= 0.
        if (size <= 0) return true;
        ValidateSize(size, x1.Length, nameof(x1));
        ValidateSize(size, x2.Length, nameof(x2));
        bool equal = true;
        for (int i = 0; i < size; i++)
            if (x1[i] != x2[i]) equal = false;
        return equal;
    }

    public static uint SwapDWord(uint value) =>
        (value >> 24) | ((value >> 8) & 0x0000_FF00u) | ((value << 8) & 0x00FF_0000u) | (value << 24);

    public static ushort LRot16(ushort value, int count)
    {
        int shift = count & 15;
        return shift == 0 ? value : (ushort)((value << shift) | (value >> (16 - shift)));
    }

    public static ushort RRot16(ushort value, int count)
    {
        int shift = count & 15;
        return shift == 0 ? value : (ushort)((value >> shift) | (value << (16 - shift)));
    }

    public static uint LRot32(uint value, int count) => BitOperations.RotateLeft(value, count);

    public static uint RRot32(uint value, int count) => BitOperations.RotateRight(value, count);

    private static Encoding CreateWindowsAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Delphi's default AnsiString uses the system ANSI code page. The
        // current .NET culture can differ from that code page (for example,
        // en-US running on a machine configured with ACP 936).
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private static void ValidateSize(int size, int bufferLength, string parameterName)
    {
        if ((uint)size > (uint)bufferLength)
            throw new ArgumentOutOfRangeException(nameof(size), "Size must be non-negative and fit both buffers.");
    }
}
