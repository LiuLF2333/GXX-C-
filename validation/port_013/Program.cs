using System.Numerics;
using System.Security.Cryptography;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

static void Equal(string expected, ReadOnlySpan<byte> actual, string label)
{
    string hex = Convert.ToHexString(actual);
    if (!StringComparer.OrdinalIgnoreCase.Equals(expected, hex))
        throw new InvalidOperationException($"{label}: expected {expected}, got {hex}");
}

Equal("DA39A3EE5E6B4B0D3255BFEF95601890AFD80709", UnitHash.Hash([]), "SHA-1 empty");
Equal("A9993E364706816ABA3E25717850C26C9CD0D89D", UnitHash.Hash("abc"u8), "SHA-1 abc");
Equal("2FD4E1C67A2D28FCED849EE1BB76E7391B93EB12", UnitHash.Hash("The quick brown fox jumps over the lazy dog"u8), "SHA-1 long input");

Span<byte> digest = stackalloc byte[24];
digest.Fill(0xCC);
UnitHash.Hash("abc"u8, digest);
Equal("A9993E364706816ABA3E25717850C26C9CD0D89D", digest[..20], "SHA-1 span output");
if (digest[20..].IndexOfAnyExcept((byte)0xCC) >= 0)
    throw new InvalidOperationException("Hash wrote beyond the 20-byte digest.");

if (UnitHash.SwapDWord(0x12345678u) != 0x78563412u) throw new InvalidOperationException("SwapDWord");
if (UnitHash.LRot16(0x8123, 5) != unchecked((ushort)((0x8123 << 5) | (0x8123 >> 11)))) throw new InvalidOperationException("LRot16");
if (UnitHash.RRot16(0x8123, 5) != unchecked((ushort)((0x8123 >> 5) | (0x8123 << 11)))) throw new InvalidOperationException("RRot16");
if (UnitHash.LRot32(0x81234567, 11) != BitOperations.RotateLeft(0x81234567u, 11)) throw new InvalidOperationException("LRot32");
if (UnitHash.RRot32(0x81234567, 11) != BitOperations.RotateRight(0x81234567u, 11)) throw new InvalidOperationException("RRot32");
if (UnitHash.CompareMemory([1, 2, 3], [1, 9, 3], 1) != true) throw new InvalidOperationException("CompareMemory prefix");
if (UnitHash.CompareMemory([1, 2, 3], [1, 9, 3], 2) != false) throw new InvalidOperationException("CompareMemory mismatch");
if (!UnitHash.CompareMemory([], [], 0)) throw new InvalidOperationException("CompareMemory zero length");

byte[] left = [0x00, 0xFF, 0x55];
UnitHash.XorBlock(left, [0xFF, 0x0F, 0x55], left.Length);
byte[] expectedXor = [0xFF, 0xF0, 0x00];
if (!left.AsSpan().SequenceEqual(expectedXor)) throw new InvalidOperationException("XorBlock");
UnitHash.XorBlock([], [], 0);

// The Launcher DES helper takes the first eight digest bytes exactly as emitted
// by Delphi's Hash routine; this pins that byte-level contract.
Equal("A9993E364706816A", UnitHash.Hash("abc"u8)[..8], "DES key seed bytes");

Console.WriteLine("UnitHash checks passed.");

