using System.Numerics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException(label);
}

static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes);

Check(Hex(UnitHash.Hash([])) == "DA39A3EE5E6B4B0D3255BFEF95601890AFD80709", "SHA-1 empty bytes");
Check(Hex(UnitHash.Hash("abc"u8)) == "A9993E364706816ABA3E25717850C26C9CD0D89D", "SHA-1 abc bytes");
byte[] longInput = Encoding.ASCII.GetBytes("The quick brown fox jumps over the lazy dog");
Check(Hex(UnitHash.Hash(longInput)) == "2FD4E1C67A2D28FCED849EE1BB76E7391B93EB12", "SHA-1 multi-block bytes");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
Encoding ansi = Encoding.GetEncoding(codePage);
Check(UnitHash.Hash("café").AsSpan().SequenceEqual(SHA1.HashData(ansi.GetBytes("café"))), "AnsiString conversion");

Span<byte> digest = stackalloc byte[24];
digest.Fill(0xCC);
UnitHash.Hash("abc"u8, digest);
Check(Hex(digest[..20]) == "A9993E364706816ABA3E25717850C26C9CD0D89D", "digest buffer overload");
Check(digest[20..].IndexOfAnyExcept((byte)0xCC) < 0, "digest tail preserved");
bool shortDigestRejected = false;
try { UnitHash.Hash("x"u8, new byte[19]); }
catch (ArgumentException) { shortDigestRejected = true; }
Check(shortDigestRejected, "short digest rejected");

byte[] left = [0x00, 0xFF, 0x55];
UnitHash.XorBlock(left, [0xFF, 0x0F, 0x55], 3);
Check(left.AsSpan().SequenceEqual(new byte[] { 0xFF, 0xF0, 0x00 }), "XorBlock");
UnitHash.XorBlock([], [], 0);
Check(UnitHash.CompareMemory([1, 2, 3], [1, 9, 3], 1), "CompareMemory prefix");
Check(!UnitHash.CompareMemory([1, 2, 3], [1, 9, 3], 2), "CompareMemory mismatch");
Check(UnitHash.CompareMemory([], [], 0), "CompareMemory zero length");

Check(UnitHash.SwapDWord(0x12345678u) == 0x78563412u, "SwapDWord");
Check(UnitHash.LRot16(0x8123, 5) == unchecked((ushort)((0x8123 << 5) | (0x8123 >> 11))), "LRot16");
Check(UnitHash.RRot16(0x8123, 5) == unchecked((ushort)((0x8123 >> 5) | (0x8123 << 11))), "RRot16");
Check(UnitHash.LRot32(0x81234567, 11) == BitOperations.RotateLeft(0x81234567u, 11), "LRot32");
Check(UnitHash.RRot32(0x81234567, 11) == BitOperations.RotateRight(0x81234567u, 11), "RRot32");

Console.WriteLine("Common UnitHash checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
