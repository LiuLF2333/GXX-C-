using System;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed compatibility port of Common/DES.pas. This is the standard 16-round
/// DES block cipher with the source unit's zero padding, byte-string wrappers,
/// key truncation/padding, and tolerant hexadecimal decoder. It is distinct
/// from UnitDes (20-byte chained blocks) and DesUnit (the eight-round format).
/// </summary>
public static class DES
{
    private static readonly int[] InitialPermutation =
    [
        58, 50, 42, 34, 26, 18, 10, 2, 60, 52, 44, 36, 28, 20, 12, 4,
        62, 54, 46, 38, 30, 22, 14, 6, 64, 56, 48, 40, 32, 24, 16, 8,
        57, 49, 41, 33, 25, 17, 9, 1, 59, 51, 43, 35, 27, 19, 11, 3,
        61, 53, 45, 37, 29, 21, 13, 5, 63, 55, 47, 39, 31, 23, 15, 7
    ];

    private static readonly int[] FinalPermutation =
    [
        40, 8, 48, 16, 56, 24, 64, 32, 39, 7, 47, 15, 55, 23, 63, 31,
        38, 6, 46, 14, 54, 22, 62, 30, 37, 5, 45, 13, 53, 21, 61, 29,
        36, 4, 44, 12, 52, 20, 60, 28, 35, 3, 43, 11, 51, 19, 59, 27,
        34, 2, 42, 10, 50, 18, 58, 26, 33, 1, 41, 9, 49, 17, 57, 25
    ];

    private static readonly int[] Expansion =
    [
        32, 1, 2, 3, 4, 5, 4, 5, 6, 7, 8, 9, 8, 9, 10, 11,
        12, 13, 12, 13, 14, 15, 16, 17, 16, 17, 18, 19, 20, 21, 20, 21,
        22, 23, 24, 25, 24, 25, 26, 27, 28, 29, 28, 29, 30, 31, 32, 1
    ];

    private static readonly int[] PermutationP =
    [
        16, 7, 20, 21, 29, 12, 28, 17, 1, 15, 23, 26, 5, 18, 31, 10,
        2, 8, 24, 14, 32, 27, 3, 9, 19, 13, 30, 6, 22, 11, 4, 25
    ];

    private static readonly int[] PermutedChoice1 =
    [
        57, 49, 41, 33, 25, 17, 9, 1, 58, 50, 42, 34, 26, 18, 10, 2,
        59, 51, 43, 35, 27, 19, 11, 3, 60, 52, 44, 36, 63, 55, 47, 39,
        31, 23, 15, 7, 62, 54, 46, 38, 30, 22, 14, 6, 61, 53, 45, 37,
        29, 21, 13, 5, 28, 20, 12, 4
    ];

    private static readonly int[] PermutedChoice2 =
    [
        14, 17, 11, 24, 1, 5, 3, 28, 15, 6, 21, 10, 23, 19, 12, 4,
        26, 8, 16, 7, 27, 20, 13, 2, 41, 52, 31, 37, 47, 55, 30, 40,
        51, 45, 33, 48, 44, 49, 39, 56, 34, 53, 46, 42, 50, 36, 29, 32
    ];

    private static readonly int[] RoundShifts = [1, 1, 2, 2, 2, 2, 2, 2, 1, 2, 2, 2, 2, 2, 2, 1];

    // S-boxes in row-major order: row = outer bits, column = inner four bits.
    private static readonly byte[][] SBoxes =
    [
        [14,4,13,1,2,15,11,8,3,10,6,12,5,9,0,7, 0,15,7,4,14,2,13,1,10,6,12,11,9,5,3,8, 4,1,14,8,13,6,2,11,15,12,9,7,3,10,5,0, 15,12,8,2,4,9,1,7,5,11,3,14,10,0,6,13],
        [15,1,8,14,6,11,3,4,9,7,2,13,12,0,5,10, 3,13,4,7,15,2,8,14,12,0,1,10,6,9,11,5, 0,14,7,11,10,4,13,1,5,8,12,6,9,3,2,15, 13,8,10,1,3,15,4,2,11,6,7,12,0,5,14,9],
        [10,0,9,14,6,3,15,5,1,13,12,7,11,4,2,8, 13,7,0,9,3,4,6,10,2,8,5,14,12,11,15,1, 13,6,4,9,8,15,3,0,11,1,2,12,5,10,14,7, 1,10,13,0,6,9,8,7,4,15,14,3,11,5,2,12],
        [7,13,14,3,0,6,9,10,1,2,8,5,11,12,4,15, 13,8,11,5,6,15,0,3,4,7,2,12,1,10,14,9, 10,6,9,0,12,11,7,13,15,1,3,14,5,2,8,4, 3,15,0,6,10,1,13,8,9,4,5,11,12,7,2,14],
        [2,12,4,1,7,10,11,6,8,5,3,15,13,0,14,9, 14,11,2,12,4,7,13,1,5,0,15,10,3,9,8,6, 4,2,1,11,10,13,7,8,15,9,12,5,6,3,0,14, 11,8,12,7,1,14,2,13,6,15,0,9,10,4,5,3],
        [12,1,10,15,9,2,6,8,0,13,3,4,14,7,5,11, 10,15,4,2,7,12,9,5,6,1,13,14,0,11,3,8, 9,14,15,5,2,8,12,3,7,0,4,10,1,13,11,6, 4,3,2,12,9,5,15,10,11,14,1,7,6,0,8,13],
        [4,11,2,14,15,0,8,13,3,12,9,7,5,10,6,1, 13,0,11,7,4,9,1,10,14,3,5,12,2,15,8,6, 1,4,11,13,12,3,7,14,10,15,6,8,0,5,9,2, 6,11,13,8,1,4,10,7,9,5,0,15,14,2,3,12],
        [13,2,8,4,6,15,11,1,10,9,3,14,5,0,12,7, 1,15,13,8,10,3,7,4,12,5,6,11,0,14,9,2, 7,11,4,1,9,12,14,2,0,6,10,13,15,3,5,8, 2,1,14,7,4,10,8,13,15,12,9,0,3,5,6,11]
    ];

    /// <summary>Encrypts a byte-string and returns ciphertext as one character per byte.</summary>
    public static string EncryStr(string str, string key)
    {
        ArgumentNullException.ThrowIfNull(str);
        byte[] source = LowBytes(str);
        int paddedLength = checked((source.Length + 7) & ~7);
        if (paddedLength != source.Length) Array.Resize(ref source, paddedLength);
        byte[] keyBytes = KeyBytes(key);
        for (int offset = 0; offset < source.Length; offset += 8)
            TransformBlock(source.AsSpan(offset, 8), keyBytes, decrypt: false);
        return ByteString(source);
    }

    /// <summary>Decrypts complete blocks, ignores an incomplete suffix, and trims trailing zero bytes.</summary>
    public static string DecryStr(string str, string key)
    {
        ArgumentNullException.ThrowIfNull(str);
        byte[] source = LowBytes(str);
        int completeLength = source.Length & ~7;
        byte[] keyBytes = KeyBytes(key);
        for (int offset = 0; offset < completeLength; offset += 8)
            TransformBlock(source.AsSpan(offset, 8), keyBytes, decrypt: true);
        while (completeLength > 0 && source[completeLength - 1] == 0) completeLength--;
        return ByteString(source.AsSpan(0, completeLength));
    }

    public static string EncryStrHex(string str, string key) => Convert.ToHexString(Encoding.Latin1.GetBytes(EncryStr(str, key))).ToLowerInvariant();

    /// <summary>
    /// Parses pairs like the Delphi helper: only complete pairs are considered,
    /// and non-hex characters are ignored while each pair is accumulated.
    /// </summary>
    public static string DecryStrHex(string strHex, string key)
    {
        ArgumentNullException.ThrowIfNull(strHex);
        int byteCount = strHex.Length / 2;
        byte[] cipher = new byte[byteCount];
        for (int i = 0; i < byteCount; i++)
        {
            int value = 0;
            for (int j = 0; j < 2; j++)
            {
                char c = strHex[i * 2 + j];
                if (c is >= '0' and <= '9') value = value * 16 + c - '0';
                else if (c is >= 'A' and <= 'F') value = value * 16 + c - 'A' + 10;
                else if (c is >= 'a' and <= 'f') value = value * 16 + c - 'a' + 10;
            }
            cipher[i] = unchecked((byte)value);
        }
        return DecryStr(ByteString(cipher), key);
    }

    /// <summary>Exposes one standard DES block operation for compatibility checks.</summary>
    public static byte[] TransformBlock(ReadOnlySpan<byte> block, ReadOnlySpan<byte> key, bool decrypt = false)
    {
        if (block.Length != 8) throw new ArgumentException("DES operates on exactly eight bytes.", nameof(block));
        byte[] result = block.ToArray();
        TransformBlock(result.AsSpan(), KeyBytes(key), decrypt);
        return result;
    }

    private static void TransformBlock(Span<byte> block, byte[] key, bool decrypt)
    {
        ulong input = ReadBigEndian(block);
        ulong permuted = Permute(input, InitialPermutation, 64);
        uint left = (uint)(permuted >> 32);
        uint right = (uint)permuted;
        ulong[] subkeys = CreateSubkeys(key);
        for (int round = 0; round < 16; round++)
        {
            uint next = left ^ Feistel(right, subkeys[decrypt ? 15 - round : round]);
            left = right;
            right = next;
        }
        ulong preOutput = ((ulong)right << 32) | left;
        WriteBigEndian(block, Permute(preOutput, FinalPermutation, 64));
        Array.Clear(subkeys);
    }

    private static ulong[] CreateSubkeys(byte[] key)
    {
        ulong keyBits = ReadBigEndian(key);
        ulong selected = Permute(keyBits, PermutedChoice1, 64);
        int left = (int)((selected >> 28) & 0x0FFFFFFF);
        int right = (int)(selected & 0x0FFFFFFF);
        ulong[] subkeys = new ulong[16];
        for (int round = 0; round < subkeys.Length; round++)
        {
            int shift = RoundShifts[round];
            left = ((left << shift) | (left >> (28 - shift))) & 0x0FFFFFFF;
            right = ((right << shift) | (right >> (28 - shift))) & 0x0FFFFFFF;
            ulong combined = ((ulong)(uint)left << 28) | (uint)right;
            subkeys[round] = Permute(combined, PermutedChoice2, 56);
        }
        return subkeys;
    }

    private static uint Feistel(uint right, ulong subkey)
    {
        ulong expanded = Permute(right, Expansion, 32) ^ subkey;
        uint substituted = 0;
        for (int box = 0; box < 8; box++)
        {
            int six = (int)((expanded >> (42 - box * 6)) & 0x3F);
            int row = ((six & 0x20) >> 4) | (six & 1);
            int column = (six >> 1) & 0x0F;
            substituted = (substituted << 4) | SBoxes[box][row * 16 + column];
        }
        return (uint)Permute(substituted, PermutationP, 32);
    }

    private static ulong Permute(ulong input, int[] table, int inputBits)
    {
        ulong result = 0;
        foreach (int position in table)
            result = (result << 1) | ((input >> (inputBits - position)) & 1UL);
        return result;
    }

    private static byte[] KeyBytes(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        return KeyBytes(LowBytes(key));
    }

    private static byte[] KeyBytes(ReadOnlySpan<byte> key)
    {
        byte[] result = new byte[8];
        key[..Math.Min(key.Length, result.Length)].CopyTo(result);
        return result;
    }

    private static byte[] LowBytes(string value)
    {
        byte[] bytes = new byte[value.Length];
        for (int i = 0; i < bytes.Length; i++) bytes[i] = unchecked((byte)value[i]);
        return bytes;
    }

    private static string ByteString(ReadOnlySpan<byte> bytes) => Encoding.Latin1.GetString(bytes);

    private static ulong ReadBigEndian(ReadOnlySpan<byte> bytes)
    {
        ulong result = 0;
        foreach (byte value in bytes) result = (result << 8) | value;
        return result;
    }

    private static void WriteBigEndian(Span<byte> bytes, ulong value)
    {
        for (int i = bytes.Length - 1; i >= 0; i--)
        {
            bytes[i] = (byte)value;
            value >>= 8;
        }
    }
}
