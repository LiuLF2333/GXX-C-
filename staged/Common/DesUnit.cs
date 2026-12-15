using System;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/DesUnit.pas. This is its distinct 8-round DES variant,
/// not the 20-byte chaining cipher exposed by UnitDes. It derives 16 six-byte
/// round keys from the legacy SHA-1 string hash, runs the source's eight rounds,
/// and uses its 0xFF marker plus random block padding.
///
/// Delphi 10.3 `string` is UTF-16. The original untyped `var Data` and HashUnit
/// routines treat the string address as bytes while using Length(string) as the
/// byte count. String wrappers below preserve that pointer/length behavior.
/// Byte APIs are preferred for callers that already own protocol buffers.
/// </summary>
public static class DesUnit
{
    private const int BlockSize = 8;
    private const int RoundCount = 8;

    private static readonly int[] Ip = new int[]
    {
        58, 50, 42, 34, 26, 18, 10, 2, 60, 52, 44, 36, 28, 20, 12, 4,
        62, 54, 46, 38, 30, 22, 14, 6, 64, 56, 48, 40, 32, 24, 16, 8,
        57, 49, 41, 33, 25, 17, 9, 1, 59, 51, 43, 35, 27, 19, 11, 3,
        61, 53, 45, 37, 29, 21, 13, 5, 63, 55, 47, 39, 31, 23, 15, 7
    };
    private static readonly int[] UnIp = new int[]
    {
        40, 8, 48, 16, 56, 24, 64, 32, 39, 7, 47, 15, 55, 23, 63, 31,
        38, 6, 46, 14, 54, 22, 62, 30, 37, 5, 45, 13, 53, 21, 61, 29,
        36, 4, 44, 12, 52, 20, 60, 28, 35, 3, 43, 11, 51, 19, 59, 27,
        34, 2, 42, 10, 50, 18, 58, 26, 33, 1, 41, 9, 49, 17, 57, 25
    };
    private static readonly int[] Expansion = new int[]
    {
        32, 1, 2, 3, 4, 5, 4, 5, 6, 7, 8, 9, 8, 9, 10, 11,
        12, 13, 12, 13, 14, 15, 16, 17, 16, 17, 18, 19, 20, 21, 20, 21,
        22, 23, 24, 25, 24, 25, 26, 27, 28, 29, 28, 29, 30, 31, 32, 1
    };
    private static readonly int[] SBoxes = new int[]
    {
        14, 4, 13, 1, 2, 15, 11, 8, 3, 10, 6, 12, 5, 9, 0, 7,
        0, 15, 7, 4, 14, 2, 13, 1, 10, 6, 12, 11, 9, 5, 3, 8,
        4, 1, 14, 8, 13, 6, 2, 11, 15, 12, 9, 7, 3, 10, 5, 0,
        15, 12, 8, 2, 4, 9, 1, 7, 5, 11, 3, 14, 10, 0, 6, 13,
        15, 1, 8, 14, 6, 11, 3, 4, 9, 7, 2, 13, 12, 0, 5, 10,
        3, 13, 4, 7, 15, 2, 8, 15, 12, 0, 1, 10, 6, 9, 11, 5,
        0, 14, 7, 11, 10, 4, 13, 1, 5, 8, 12, 6, 9, 3, 2, 15,
        13, 8, 10, 1, 3, 15, 4, 2, 11, 6, 7, 12, 0, 5, 14, 9,
        10, 0, 9, 14, 6, 3, 15, 5, 1, 13, 12, 7, 11, 4, 2, 8,
        13, 7, 0, 9, 3, 4, 6, 10, 2, 8, 5, 14, 12, 11, 15, 1,
        13, 6, 4, 9, 8, 15, 3, 0, 11, 1, 2, 12, 5, 10, 14, 7,
        1, 10, 13, 0, 6, 9, 8, 7, 4, 15, 14, 3, 11, 5, 2, 12,
        7, 13, 14, 3, 0, 6, 9, 10, 1, 2, 8, 5, 11, 12, 4, 15,
        13, 8, 11, 5, 6, 15, 0, 3, 4, 7, 2, 12, 1, 10, 14, 9,
        10, 6, 9, 0, 12, 11, 7, 13, 15, 1, 3, 14, 5, 2, 8, 4,
        3, 15, 0, 6, 10, 10, 13, 8, 9, 4, 5, 11, 12, 7, 2, 14,
        2, 12, 4, 1, 7, 10, 11, 6, 8, 5, 3, 15, 13, 0, 14, 9,
        14, 11, 2, 12, 4, 7, 13, 1, 5, 0, 15, 10, 3, 9, 8, 6,
        4, 2, 1, 11, 10, 13, 7, 8, 15, 9, 12, 5, 6, 3, 0, 14,
        11, 8, 12, 7, 1, 14, 2, 13, 6, 15, 0, 9, 10, 4, 5, 3,
        12, 1, 10, 15, 9, 2, 6, 8, 0, 13, 3, 4, 14, 7, 5, 11,
        10, 15, 4, 2, 7, 12, 9, 5, 6, 1, 13, 14, 0, 11, 3, 8,
        9, 14, 15, 5, 2, 8, 12, 3, 7, 0, 4, 10, 1, 13, 11, 6,
        4, 3, 2, 12, 9, 5, 15, 10, 11, 14, 1, 7, 6, 0, 8, 13,
        4, 11, 2, 14, 15, 0, 8, 13, 3, 12, 9, 7, 5, 10, 6, 1,
        13, 0, 11, 7, 4, 9, 1, 10, 14, 3, 5, 12, 2, 15, 8, 6,
        1, 4, 11, 13, 12, 3, 7, 14, 10, 15, 6, 8, 0, 5, 9, 2,
        6, 11, 13, 8, 1, 4, 10, 7, 9, 5, 0, 15, 14, 2, 3, 12,
        13, 2, 8, 4, 6, 15, 11, 1, 10, 9, 3, 14, 5, 0, 12, 7,
        1, 15, 13, 8, 10, 3, 7, 4, 12, 5, 6, 11, 0, 14, 9, 2,
        7, 11, 4, 1, 9, 12, 14, 2, 0, 6, 10, 13, 15, 3, 5, 8,
        2, 1, 14, 7, 4, 10, 8, 13, 15, 12, 9, 0, 3, 5, 6, 11
    };
    private static readonly int[] Permutation = new int[]
    {
        16, 7, 20, 21, 29, 12, 28, 17, 1, 15, 23, 26, 5, 18, 31, 10,
        2, 8, 24, 14, 32, 27, 3, 9, 19, 13, 30, 6, 22, 11, 4, 25
    };
    private static readonly int[] Pc1 = new int[]
    {
        57, 49, 41, 33, 25, 17, 9, 1, 58, 50, 42, 34, 26, 18, 10, 2,
        59, 51, 43, 35, 27, 19, 11, 3, 60, 52, 44, 36, 63, 55, 47, 39,
        31, 23, 15, 7, 62, 54, 46, 38, 30, 22, 14, 6, 61, 53, 45, 37,
        29, 21, 13, 5, 28, 20, 12, 4
    };
    private static readonly int[] Pc2 = new int[]
    {
        14, 17, 11, 24, 1, 5, 3, 28, 15, 6, 21, 10, 23, 19, 12, 4,
        26, 8, 16, 7, 27, 20, 13, 2, 41, 52, 31, 37, 47, 55, 30, 40,
        51, 45, 33, 48, 44, 49, 39, 56, 34, 53, 46, 42, 50, 36, 29, 32
    };
    private static readonly int[] KeyShifts = new int[]
    {
        1, 1, 2, 2, 2, 2, 2, 2, 1, 2, 2, 2, 2, 2, 2, 1
    };

    /// <summary>Encrypts a buffer with the exact eight-round key derivation and marker padding.</summary>
    public static byte[] EncryptDes(ReadOnlySpan<byte> data, ReadOnlySpan<byte> key, Random? random = null)
    {
        int paddedLength = checked((data.Length / BlockSize + 1) * BlockSize);
        byte[] output = new byte[paddedLength];
        EncryptDes(data, output, key, random);
        return output;
    }

    public static byte[] EncryptDes(ReadOnlySpan<byte> data, string key, Random? random = null) =>
        EncryptDes(data, DelphiStringKeyBytes(key), random);

    /// <summary>In-place-compatible overload. Destination must hold the padded result.</summary>
    public static int EncryptDes(ReadOnlySpan<byte> data, Span<byte> destination,
        ReadOnlySpan<byte> key, Random? random = null)
    {
        int paddedLength = checked((data.Length / BlockSize + 1) * BlockSize);
        if (destination.Length < paddedLength)
            throw new ArgumentException("Destination must hold one marker byte and block padding.", nameof(destination));

        destination[..paddedLength].Clear();
        data.CopyTo(destination);
        destination[data.Length] = 0xFF;
        random ??= Random.Shared;
        for (int i = data.Length + 1; i < paddedLength; i++)
            destination[i] = (byte)random.Next(255); // Delphi Random(255): 0..254.

        byte[][] roundKeys = DeriveRoundKeys(key);
        for (int offset = 0; offset < paddedLength; offset += BlockSize)
            TransformBlock(destination.Slice(offset, BlockSize), roundKeys, decrypt: false);
        ClearRoundKeys(roundKeys);
        return paddedLength;
    }

    /// <summary>Decrypts full blocks in place and returns the 0-based last 0xFF marker position.</summary>
    public static int DecryptDes(Span<byte> data, ReadOnlySpan<byte> key)
    {
        int wholeLength = data.Length - data.Length % BlockSize;
        byte[][] roundKeys = DeriveRoundKeys(key);
        for (int offset = 0; offset < wholeLength; offset += BlockSize)
            TransformBlock(data.Slice(offset, BlockSize), roundKeys, decrypt: true);
        ClearRoundKeys(roundKeys);
        for (int i = wholeLength - 1; i >= 0; i--)
            if (data[i] == 0xFF) return i;
        return -1;
    }

    /// <summary>
    /// Delphi string wrapper. The original untyped-pointer routine uses character Length as a
    /// byte count. For a Unicode Delphi build this means it encrypts the first Length bytes of
    /// the UTF-16 storage. The managed wrapper models this byte container explicitly.
    /// </summary>
    public static string EncryptStrDes(string source, string key, Random? random = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return string.Empty;
        byte[] sourceMemory = Encoding.Unicode.GetBytes(source);
        byte[] ciphertext = EncryptDes(sourceMemory.AsSpan(0, source.Length), DelphiStringKeyBytes(key), random);
        return ByteString(ciphertext);
    }

    public static string DecryptStrDes(string source, string key)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return string.Empty;
        byte[] memory = ByteStringBytes(source);
        int resultLength = DecryptDes(memory, DelphiStringKeyBytes(key));
        return resultLength > 0 ? ByteString(memory.AsSpan(0, resultLength)) : string.Empty;
    }

    public static string EncryStringHex(string source, string key, Random? random = null)
    {
        try
        {
            string encrypted = EncryptStrDes(source, key, random);
            var builder = new StringBuilder(encrypted.Length * 2);
            foreach (char value in encrypted)
                builder.Append(((int)value).ToString("x2", CultureInfo.InvariantCulture));
            return builder.ToString();
        }
        catch
        {
            return string.Empty;
        }
    }

    public static string DecryStringHex(string strHex, string key)
    {
        ArgumentNullException.ThrowIfNull(strHex);
        var decoded = new StringBuilder(strHex.Length / 2);
        for (int i = 0; i + 1 < strHex.Length; i += 2)
            decoded.Append((char)((HexNibble(strHex[i]) << 4) | HexNibble(strHex[i + 1])));
        try { return DecryptStrDes(decoded.ToString(), key); }
        catch { return string.Empty; }
    }

    private static int HexNibble(char value) => value switch
    {
        >= '0' and <= '9' => value - '0',
        >= 'A' and <= 'F' => value - 'A' + 10,
        >= 'a' and <= 'f' => value - 'a' + 10,
        _ => 0 // The Delphi parser leaves invalid nibbles at zero.
    };

    private static byte[] DelphiStringKeyBytes(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        byte[] utf16 = Encoding.Unicode.GetBytes(key);
        return utf16.AsSpan(0, Math.Min(key.Length, utf16.Length)).ToArray();
    }

    // Binary strings represent one byte in each U+0000..U+00FF code unit. This is the useful
    // managed equivalent for the Delphi string-as-buffer API; use the byte-span API for all
    // protocols that already have explicit data lengths.
    private static string ByteString(ReadOnlySpan<byte> bytes) => string.Create(bytes.Length, bytes.ToArray(),
        static (chars, state) => { for (int i = 0; i < state.Length; i++) chars[i] = (char)state[i]; });

    private static byte[] ByteStringBytes(string value)
    {
        var bytes = new byte[value.Length];
        for (int i = 0; i < value.Length; i++) bytes[i] = unchecked((byte)value[i]);
        return bytes;
    }

    private static byte[][] DeriveRoundKeys(ReadOnlySpan<byte> key)
    {
        // HashUnit.Hash hashes Length(Key) bytes at the PChar address. In this active
        // Delphi 10.3 Unicode build, that is the first N bytes of UTF-16LE string storage.
        byte[] digest = SHA1.HashData(key);
        byte[] packed = new byte[96];
        for (int offset = 0; offset < 96; offset += 20)
            digest.AsSpan(0, Math.Min(20, 96 - offset)).CopyTo(packed.AsSpan(offset));
        var roundKeys = new byte[16][];
        byte[] key64 = BytesToBits(packed.AsSpan(0, 8));
        byte[] key56 = new byte[56];
        for (int i = 0; i < key56.Length; i++) key56[i] = key64[Pc1[i] - 1];
        int left = 0, right = 28;
        for (int round = 0; round < 16; round++)
        {
            RotateLeft(key56, left, 28, KeyShifts[round]);
            RotateLeft(key56, right, 28, KeyShifts[round]);
            var schedule = new byte[48];
            for (int bit = 0; bit < schedule.Length; bit++) schedule[bit] = key56[Pc2[bit] - 1];
            roundKeys[round] = schedule;
        }
        CryptographicOperations.ZeroMemory(key64);
        CryptographicOperations.ZeroMemory(key56);
        CryptographicOperations.ZeroMemory(digest);
        CryptographicOperations.ZeroMemory(packed);
        return roundKeys;
    }

    private static void RotateLeft(byte[] bits, int start, int count, int amount)
    {
        if (amount == 0) return;
        byte[] saved = bits.AsSpan(start, amount).ToArray();
        bits.AsSpan(start + amount, count - amount).CopyTo(bits.AsSpan(start));
        saved.CopyTo(bits.AsSpan(start + count - amount, amount));
        CryptographicOperations.ZeroMemory(saved);
    }

    private static byte[] BytesToBits(ReadOnlySpan<byte> source)
    {
        var bits = new byte[source.Length * 8];
        for (int i = 0; i < bits.Length; i++) bits[i] = (byte)((source[i >> 3] >> (7 - (i & 7))) & 1);
        return bits;
    }

    private static byte[] BitsToBytes(ReadOnlySpan<byte> bits)
    {
        var bytes = new byte[(bits.Length + 7) / 8];
        for (int i = 0; i < bits.Length; i++) bytes[i >> 3] |= (byte)((bits[i] & 1) << (7 - (i & 7)));
        return bytes;
    }

    private static byte[] Permute(ReadOnlySpan<byte> bits, int[] table)
    {
        var output = new byte[table.Length];
        for (int i = 0; i < output.Length; i++) output[i] = bits[table[i] - 1];
        return output;
    }

    private static byte[] Feistel(ReadOnlySpan<byte> right, ReadOnlySpan<byte> key)
    {
        byte[] expanded = Permute(right, Expansion);
        for (int i = 0; i < expanded.Length; i++) expanded[i] ^= key[i];
        var substituted = new byte[32];
        for (int box = 0; box < 8; box++)
        {
            int start = box * 6;
            int row = expanded[start] * 2 + expanded[start + 5];
            int column = expanded[start + 1] * 8 + expanded[start + 2] * 4 + expanded[start + 3] * 2 + expanded[start + 4];
            int value = SBoxes[box * 64 + row * 16 + column];
            for (int bit = 0; bit < 4; bit++) substituted[box * 4 + bit] = (byte)((value >> (3 - bit)) & 1);
        }
        return Permute(substituted, Permutation);
    }

    private static void TransformBlock(Span<byte> block, byte[][] keys, bool decrypt)
    {
        byte[] state = Permute(BytesToBits(block), Ip);
        byte[] left = state[..32];
        byte[] right = state[32..64];
        for (int round = 0; round < RoundCount; round++)
        {
            ReadOnlySpan<byte> key = keys[decrypt ? RoundCount - 1 - round : round];
            byte[] f = Feistel(right, key);
            byte[] nextRight = new byte[32];
            for (int i = 0; i < 32; i++) nextRight[i] = (byte)(left[i] ^ f[i]);
            left = right;
            right = nextRight;
        }
        byte[] preOutput = new byte[64];
        right.CopyTo(preOutput, 0);
        left.CopyTo(preOutput, 32);
        BitsToBytes(Permute(preOutput, UnIp)).CopyTo(block);
        CryptographicOperations.ZeroMemory(state);
        CryptographicOperations.ZeroMemory(left);
        CryptographicOperations.ZeroMemory(right);
    }

    private static void ClearRoundKeys(byte[][] keys)
    {
        foreach (byte[] key in keys) CryptographicOperations.ZeroMemory(key);
    }
}
