using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed helpers for Common/UnitHash.pas. This source unit is distinct from
/// Common/HashUnit.pas and the Launcher/ClientDatBuilder UnitHash unit, although
/// all three use SHA-1. The Delphi key parameter is AnsiString, so string input
/// is encoded with the active Windows ANSI code page; byte-span input is already
/// encoded and hashes exactly those bytes.
/// </summary>
public static class UnitHash
{
    private static readonly Encoding WindowsAnsiEncoding = CreateWindowsAnsiEncoding();

    public static byte[] Hash(ReadOnlySpan<byte> key) => SHA1.HashData(key);

    public static void Hash(ReadOnlySpan<byte> key, Span<byte> digest)
    {
        if (digest.Length < 20)
            throw new ArgumentException("The digest buffer must contain at least 20 bytes.", nameof(digest));
        SHA1.HashData(key, digest[..20]);
    }

    public static byte[] Hash(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return Hash(WindowsAnsiEncoding.GetBytes(key));
    }

    public static void XorBlock(Span<byte> inData1, ReadOnlySpan<byte> inData2, int size)
    {
        if (size <= 0) return;
        ValidateSize(size, inData1.Length);
        ValidateSize(size, inData2.Length);
        for (int i = 0; i < size; i++) inData1[i] ^= inData2[i];
    }

    public static bool CompareMemory(ReadOnlySpan<byte> x1, ReadOnlySpan<byte> x2, int size)
    {
        if (size <= 0) return true;
        ValidateSize(size, x1.Length);
        ValidateSize(size, x2.Length);
        for (int i = 0; i < size; i++)
            if (x1[i] != x2[i]) return false;
        return true;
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
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private static void ValidateSize(int size, int length)
    {
        if ((uint)size > (uint)length)
            throw new ArgumentOutOfRangeException(nameof(size), "Size must be non-negative and fit the buffer.");
    }
}
