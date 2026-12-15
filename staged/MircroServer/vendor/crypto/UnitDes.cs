using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto;

/// <summary>
/// C# port of the repository's UnitDes routines. The format uses 20-byte chaining records,
/// but applies DES only to the first 8 bytes of each record. This unusual layout is preserved.
/// </summary>
public static class UnitDes
{
    public const int ChainingRecordSize = 20;
    public static uint PakEncryKey { get; } = 0xDC6DAC1E;
    public static uint NewEncryKey { get; } = 0xC08BE531;
    public static uint PakEncryKey2 { get; } = 0x3D5323F3;

    /// <summary>Immutable DES round schedule plus its original 8-byte key.</summary>
    public sealed class KeyData
    {
        internal readonly byte[] Key;
        internal readonly ulong[] RoundKeys;
        internal KeyData(byte[] key) : this((ReadOnlySpan<byte>)key) { }
        internal KeyData(ReadOnlySpan<byte> key)
        {
            if (key.Length != 8) throw new ArgumentException("DES keys are exactly 8 bytes.", nameof(key));
            Key = key.ToArray();
            RoundKeys = BuildRoundKeys(Key);
        }
    }

    /// <summary>Three DES schedules for the EDE path.</summary>
    public sealed class KeyData3
    {
        internal readonly KeyData First;
        internal readonly KeyData Second;
        internal readonly KeyData Third;
        internal KeyData3(ReadOnlySpan<byte> key0, ReadOnlySpan<byte> key1, ReadOnlySpan<byte> key2)
        {
            First = new KeyData(key0);
            Second = new KeyData(key1);
            Third = new KeyData(key2);
        }
    }

    private static readonly int[] InitialPermutation =
    {
        58,50,42,34,26,18,10,2, 60,52,44,36,28,20,12,4,
        62,54,46,38,30,22,14,6, 64,56,48,40,32,24,16,8,
        57,49,41,33,25,17,9,1, 59,51,43,35,27,19,11,3,
        61,53,45,37,29,21,13,5, 63,55,47,39,31,23,15,7
    };
    private static readonly int[] FinalPermutation =
    {
        40,8,48,16,56,24,64,32, 39,7,47,15,55,23,63,31,
        38,6,46,14,54,22,62,30, 37,5,45,13,53,21,61,29,
        36,4,44,12,52,20,60,28, 35,3,43,11,51,19,59,27,
        34,2,42,10,50,18,58,26, 33,1,41,9,49,17,57,25
    };
    private static readonly int[] Expansion =
    {
        32,1,2,3,4,5, 4,5,6,7,8,9, 8,9,10,11,12,13,
        12,13,14,15,16,17, 16,17,18,19,20,21, 20,21,22,23,24,25,
        24,25,26,27,28,29, 28,29,30,31,32,1
    };
    private static readonly int[] Permutation =
    {
        16,7,20,21, 29,12,28,17, 1,15,23,26, 5,18,31,10,
        2,8,24,14, 32,27,3,9, 19,13,30,6, 22,11,4,25
    };
    private static readonly int[] PermutedChoice1 =
    {
        57,49,41,33,25,17,9, 1,58,50,42,34,26,18,
        10,2,59,51,43,35,27, 19,11,3,60,52,44,36,
        63,55,47,39,31,23,15, 7,62,54,46,38,30,22,
        14,6,61,53,45,37,29, 21,13,5,28,20,12,4
    };
    private static readonly int[] PermutedChoice2 =
    {
        14,17,11,24,1,5, 3,28,15,6,21,10, 23,19,12,4,26,8,
        16,7,27,20,13,2, 41,52,31,37,47,55, 30,40,51,45,33,48,
        44,49,39,56,34,53, 46,42,50,36,29,32
    };
    private static readonly int[] RotationSchedule = { 1,1,2,2,2,2,2,2,1,2,2,2,2,2,2,1 };
    private static readonly byte[,] SBoxes =
    {
        { 14,4,13,1,2,15,11,8,3,10,6,12,5,9,0,7,
          0,15,7,4,14,2,13,1,10,6,12,11,9,5,3,8,
          4,1,14,8,13,6,2,11,15,12,9,7,3,10,5,0,
          15,12,8,2,4,9,1,7,5,11,3,14,10,0,6,13 },
        { 15,1,8,14,6,11,3,4,9,7,2,13,12,0,5,10,
          3,13,4,7,15,2,8,14,12,0,1,10,6,9,11,5,
          0,14,7,11,10,4,13,1,5,8,12,6,9,3,2,15,
          13,8,10,1,3,15,4,2,11,6,7,12,0,5,14,9 },
        { 10,0,9,14,6,3,15,5,1,13,12,7,11,4,2,8,
          13,7,0,9,3,4,6,10,2,8,5,14,12,11,15,1,
          13,6,4,9,8,15,3,0,11,1,2,12,5,10,14,7,
          1,10,13,0,6,9,8,7,4,15,14,3,11,5,2,12 },
        { 7,13,14,3,0,6,9,10,1,2,8,5,11,12,4,15,
          13,8,11,5,6,15,0,3,4,7,2,12,1,10,14,9,
          10,6,9,0,12,11,7,13,15,1,3,14,5,2,8,4,
          3,15,0,6,10,1,13,8,9,4,5,11,12,7,2,14 },
        { 2,12,4,1,7,10,11,6,8,5,3,15,13,0,14,9,
          14,11,2,12,4,7,13,1,5,0,15,10,3,9,8,6,
          4,2,1,11,10,13,7,8,15,9,12,5,6,3,0,14,
          11,8,12,7,1,14,2,13,6,15,0,9,10,4,5,3 },
        { 12,1,10,15,9,2,6,8,0,13,3,4,14,7,5,11,
          10,15,4,2,7,12,9,5,6,1,13,14,0,11,3,8,
          9,14,15,5,2,8,12,3,7,0,4,10,1,13,11,6,
          4,3,2,12,9,5,15,10,11,14,1,7,6,0,8,13 },
        { 4,11,2,14,15,0,8,13,3,12,9,7,5,10,6,1,
          13,0,11,7,4,9,1,10,14,3,5,12,2,15,8,6,
          1,4,11,13,12,3,7,14,10,15,6,8,0,5,9,2,
          6,11,13,8,1,4,10,7,9,5,0,15,14,2,3,12 },
        { 13,2,8,4,6,15,11,1,10,9,3,14,5,0,12,7,
          1,15,13,8,10,3,7,4,12,5,6,11,0,14,9,2,
          7,11,4,1,9,12,14,2,0,6,10,13,15,3,5,8,
          2,1,14,7,4,10,8,13,15,12,9,0,3,5,6,11 }
    };

    private static ulong[] BuildRoundKeys(ReadOnlySpan<byte> key)
    {
        ulong raw = ReadUInt64BigEndian(key);
        ulong selected = Permute(raw, 64, PermutedChoice1);
        uint c = (uint)((selected >> 28) & 0x0FFFFFFF);
        uint d = (uint)(selected & 0x0FFFFFFF);
        var result = new ulong[16];
        for (int round = 0; round < 16; round++)
        {
            int shift = RotationSchedule[round];
            c = ((c << shift) | (c >> (28 - shift))) & 0x0FFFFFFF;
            d = ((d << shift) | (d >> (28 - shift))) & 0x0FFFFFFF;
            result[round] = Permute(((ulong)c << 28) | d, 56, PermutedChoice2);
        }
        return result;
    }

    private static ulong EncryptBlock(ulong block, KeyData key, bool decrypt)
    {
        ulong permuted = Permute(block, 64, InitialPermutation);
        uint left = (uint)(permuted >> 32);
        uint right = (uint)permuted;
        for (int round = 0; round < 16; round++)
        {
            ulong roundKey = key.RoundKeys[decrypt ? 15 - round : round];
            uint next = left ^ Feistel(right, roundKey);
            left = right;
            right = next;
        }
        return Permute(((ulong)right << 32) | left, 64, FinalPermutation);
    }

    private static uint Feistel(uint value, ulong roundKey)
    {
        ulong expanded = Permute(value, 32, Expansion) ^ roundKey;
        uint sboxOutput = 0;
        for (int box = 0; box < 8; box++)
        {
            int sixBits = (int)((expanded >> (42 - box * 6)) & 0x3F);
            int row = ((sixBits & 0x20) >> 4) | (sixBits & 1);
            int column = (sixBits >> 1) & 0xF;
            sboxOutput = (sboxOutput << 4) | SBoxes[box, row * 16 + column];
        }
        return (uint)Permute(sboxOutput, 32, Permutation);
    }

    private static ulong Permute(ulong value, int inputBits, int[] table)
    {
        ulong result = 0;
        foreach (int position in table)
            result = (result << 1) | ((value >> (inputBits - position)) & 1UL);
        return result;
    }

    private static ulong ReadUInt64BigEndian(ReadOnlySpan<byte> bytes)
    {
        ulong value = 0;
        for (int i = 0; i < 8; i++) value = (value << 8) | bytes[i];
        return value;
    }

    private static void TransformBlock(byte[] buffer, int offset, KeyData key, bool decrypt)
    {
        ulong block = ReadUInt64BigEndian(buffer.AsSpan(offset, 8));
        ulong transformed = EncryptBlock(block, key, decrypt);
        for (int i = 7; i >= 0; i--)
        {
            buffer[offset + i] = (byte)transformed;
            transformed >>= 8;
        }
    }

    private static void TransformBlock3(byte[] buffer, int offset, KeyData3 key, bool decrypt)
    {
        if (!decrypt)
        {
            TransformBlock(buffer, offset, key.First, false);
            TransformBlock(buffer, offset, key.Second, true);
            TransformBlock(buffer, offset, key.Third, false);
        }
        else
        {
            TransformBlock(buffer, offset, key.Third, true);
            TransformBlock(buffer, offset, key.Second, false);
            TransformBlock(buffer, offset, key.First, true);
        }
    }

    private static byte[] DigestKey(ReadOnlySpan<byte> key)
    {
        // Delphi AnsiString is byte-oriented; callers supplying bytes get byte-for-byte hashing.
        return SHA1.HashData(key);
    }

    public static KeyData GetKeyData(ReadOnlySpan<byte> key, byte[] chain)
        => GetKeyData(key, chain, 0x8F);

    public static KeyData GetKeyDataPak(ReadOnlySpan<byte> key, byte[] chain)
        => GetKeyData(key, chain, 0x60);

    public static KeyData GetKeyDataPak2(ReadOnlySpan<byte> key, byte[] chain)
    {
        byte[] digest = DigestKey(key);
        for (int i = 1; i < digest.Length; i += 2) digest[i] ^= digest[i - 1];
        return InitializeFromDigest(digest, chain, 0x4F);
    }

    private static KeyData GetKeyData(ReadOnlySpan<byte> key, byte[] chain, byte initialValue)
        => InitializeFromDigest(DigestKey(key), chain, initialValue);

    private static KeyData InitializeFromDigest(byte[] digest, byte[] chain, byte initialValue)
    {
        ValidateChain(chain);
        var desKey = new byte[8];
        Array.Copy(digest, desKey, desKey.Length);
        var keyData = new KeyData(desKey);
        Array.Fill(chain, initialValue, 0, ChainingRecordSize);
        TransformBlock(chain, 0, keyData, false);
        return keyData;
    }

    /// <summary>
    /// Derives an EDE context from SHA-1(key). The source's private GetKeyData3 copies 24
    /// bytes from a 20-byte digest and omits the third schedule, so that routine has undefined
    /// stack-memory behavior. This port defines the intended deterministic extension by zero
    /// padding the final key bytes; the single-DES/Pak entry points retain exact defined behavior.
    /// </summary>
    public static KeyData3 GetKeyData3(ReadOnlySpan<byte> key, byte[] chain)
    {
        ValidateChain(chain);
        byte[] digest = DigestKey(key);
        var expanded = new byte[24];
        Array.Copy(digest, expanded, digest.Length);
        var first = new KeyData(expanded.AsSpan(0, 8));
        var second = new KeyData(expanded.AsSpan(8, 8));
        var third = new KeyData(expanded.AsSpan(16, 8));
        Array.Fill(chain, (byte)0x8F, 0, ChainingRecordSize);
        var key3 = new KeyData3(first.Key, second.Key, third.Key);
        TransformBlock3(chain, 0, key3, false);
        return key3;
    }

    private static void ValidateChain(byte[] chain)
    {
        ArgumentNullException.ThrowIfNull(chain);
        if (chain.Length < ChainingRecordSize)
            throw new ArgumentException($"The legacy chaining record is {ChainingRecordSize} bytes.", nameof(chain));
    }

    private static void ValidateBuffers(byte[] input, byte[] output, int size, byte[] chain)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(output);
        ValidateChain(chain);
        if (size < 0 || size > input.Length || size > output.Length)
            throw new ArgumentOutOfRangeException(nameof(size));
    }

    public static void EncryptCBC(byte[] input, byte[] output, int size, byte[] chain, KeyData key)
        => TransformCbc(input, output, size, chain, key, null, false);

    public static void DecryptCBC(byte[] input, byte[] output, int size, byte[] chain, KeyData key)
        => TransformCbc(input, output, size, chain, key, null, true);

    public static void EncryptCBC3(byte[] input, byte[] output, int size, byte[] chain, KeyData3 key)
        => TransformCbc(input, output, size, chain, null, key, false);

    public static void DecryptCBC3(byte[] input, byte[] output, int size, byte[] chain, KeyData3 key)
        => TransformCbc(input, output, size, chain, null, key, true);

    private static void TransformCbc(byte[] input, byte[] output, int size, byte[] chain,
        KeyData? key, KeyData3? key3, bool decrypt)
    {
        ValidateBuffers(input, output, size, chain);
        if (key is null && key3 is null) throw new ArgumentNullException(nameof(key));
        int offset = 0;
        while (size - offset >= ChainingRecordSize)
        {
            if (decrypt)
            {
                var cipherRecord = new byte[ChainingRecordSize];
                Buffer.BlockCopy(input, offset, cipherRecord, 0, ChainingRecordSize);
                Buffer.BlockCopy(cipherRecord, 0, output, offset, ChainingRecordSize);
                if (key3 is null) TransformBlock(output, offset, key!, true);
                else TransformBlock3(output, offset, key3, true);
                for (int i = 0; i < ChainingRecordSize; i++) output[offset + i] ^= chain[i];
                Buffer.BlockCopy(cipherRecord, 0, chain, 0, ChainingRecordSize);
            }
            else
            {
                Buffer.BlockCopy(input, offset, output, offset, ChainingRecordSize);
                for (int i = 0; i < ChainingRecordSize; i++) output[offset + i] ^= chain[i];
                if (key3 is null) TransformBlock(output, offset, key!, false);
                else TransformBlock3(output, offset, key3, false);
                Buffer.BlockCopy(output, offset, chain, 0, ChainingRecordSize);
            }
            offset += ChainingRecordSize;
        }

        int remainder = size - offset;
        if (remainder != 0)
        {
            if (key3 is null) TransformBlock(chain, 0, key!, false);
            else TransformBlock3(chain, 0, key3, false);
            for (int i = 0; i < remainder; i++) output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
        }
    }

    public static byte[] EncryptDes(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
        => EncryptSingle(input, key, false);
    public static byte[] DecryptDes(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
        => EncryptSingle(input, key, true);

    private static byte[] EncryptSingle(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key, bool decrypt)
    {
        byte[] source = input.ToArray();
        byte[] result = new byte[source.Length];
        var chain = new byte[ChainingRecordSize];
        KeyData keyData = GetKeyData(key, chain);
        if (decrypt) DecryptCBC(source, result, source.Length, chain, keyData);
        else EncryptCBC(source, result, source.Length, chain, keyData);
        return result;
    }

    public static byte[] EncryptDes3(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
        => EncryptTriple(input, key, false);
    public static byte[] DecryptDes3(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key)
        => EncryptTriple(input, key, true);

    private static byte[] EncryptTriple(ReadOnlySpan<byte> input, ReadOnlySpan<byte> key, bool decrypt)
    {
        byte[] source = input.ToArray();
        byte[] result = new byte[source.Length];
        var chain = new byte[ChainingRecordSize];
        KeyData3 keyData = GetKeyData3(key, chain);
        if (decrypt) DecryptCBC3(source, result, source.Length, chain, keyData);
        else EncryptCBC3(source, result, source.Length, chain, keyData);
        return result;
    }

    // String wrappers use the active .NET default encoding. Byte[] overloads above are the
    // compatibility surface for Delphi AnsiString callers and avoid implicit text conversion.
    public static byte[] EncryptStrDes(byte[] source, byte[] key) => EncryptDes(source, key);
    public static byte[] DecryptStrDes(byte[] source, byte[] key) => DecryptDes(source, key);
    public static string EncryptStrDes(string source, string key)
        => Encoding.Default.GetString(EncryptDes(Encoding.Default.GetBytes(source), Encoding.Default.GetBytes(key)));
    public static string DecryptStrDes(string source, string key)
        => Encoding.Default.GetString(DecryptDes(Encoding.Default.GetBytes(source), Encoding.Default.GetBytes(key)));

    public static string DecryStringHex(string strHex, string key)
    {
        try
        {
            int count = strHex.Length / 2;
            var source = new byte[count];
            for (int i = 0; i < count; i++)
            {
                int value = 0;
                foreach (char ch in strHex.AsSpan(i * 2, 2))
                {
                    if (ch is >= '0' and <= '9') value = unchecked(value * 16 + ch - '0');
                    else if (ch is >= 'A' and <= 'F') value = unchecked(value * 16 + ch - 'A' + 10);
                    else if (ch is >= 'a' and <= 'f') value = unchecked(value * 16 + ch - 'a' + 10);
                }
                source[i] = unchecked((byte)value);
            }
            return Encoding.Default.GetString(DecryptDes(source, Encoding.Default.GetBytes(key)));
        }
        catch { return string.Empty; }
    }

    public static string EncryStringHex(string source, string key)
    {
        byte[] encrypted;
        try { encrypted = EncryptDes(Encoding.Default.GetBytes(source), Encoding.Default.GetBytes(key)); }
        catch { return string.Empty; }
        var builder = new StringBuilder(encrypted.Length * 2);
        foreach (byte value in encrypted) builder.Append(value.ToString("x2", CultureInfo.InvariantCulture));
        return builder.ToString();
    }
}


