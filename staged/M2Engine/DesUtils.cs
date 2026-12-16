using System;
using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Port of M2Engine.DesUtils' 20-byte chained DES transform.
/// </summary>
/// <remarks>
/// The source derives its DES material from a CRC-32 and a custom 12-byte
/// mixer. Its Delphi implementation constructs an eight-byte Key64 but then
/// passes the address of the four-byte KeyB local to a routine that reads eight
/// bytes. That is an out-of-bounds stack read and has no portable, deterministic
/// equivalent. This port uses the apparent intended buffer, KeyA (little-endian)
/// followed by KeyB (little-endian). Verify existing ciphertext fixtures before
/// replacing the original implementation. M2Engine/DesUtils.pas also uses the
/// custom <c>$33333331</c> permutation mask for every 20-byte data block and
/// tail block, while chain initialization uses the standard <c>$33333333</c>
/// mask. Both details are preserved below.
/// </remarks>
public static class DesUtils
{
    private const int ChainBlockSize = 20;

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

    private static readonly int[] OptimizedToClassicPermutation = BuildOptimizedToClassicPermutation();
    private static readonly int[] ClassicToOptimizedPermutation = InvertPermutation(OptimizedToClassicPermutation);
    private static readonly int[] DelphiInitialPermutation = BuildInitialPermutation(0x33333331u);
    private static readonly int[] DelphiFinalPermutation = BuildFinalPermutation(0x33333331u);

    private static readonly int[] Expansion =
    [
        32, 1, 2, 3, 4, 5, 4, 5, 6, 7, 8, 9, 8, 9, 10, 11, 12, 13,
        12, 13, 14, 15, 16, 17, 16, 17, 18, 19, 20, 21, 20, 21, 22, 23,
        24, 25, 24, 25, 26, 27, 28, 29, 28, 29, 30, 31, 32, 1
    ];

    private static readonly int[] Permutation =
    [
        16, 7, 20, 21, 29, 12, 28, 17, 1, 15, 23, 26, 5, 18, 31, 10,
        2, 8, 24, 14, 32, 27, 3, 9, 19, 13, 30, 6, 22, 11, 4, 25
    ];

    private static readonly int[] Pc1 =
    [
        57, 49, 41, 33, 25, 17, 9, 1, 58, 50, 42, 34, 26, 18,
        10, 2, 59, 51, 43, 35, 27, 19, 11, 3, 60, 52, 44, 36,
        63, 55, 47, 39, 31, 23, 15, 7, 62, 54, 46, 38, 30, 22,
        14, 6, 61, 53, 45, 37, 29, 21, 13, 5, 28, 20, 12, 4
    ];

    private static readonly int[] Pc2 =
    [
        14, 17, 11, 24, 1, 5, 3, 28, 15, 6, 21, 10,
        23, 19, 12, 4, 26, 8, 16, 7, 27, 20, 13, 2,
        41, 52, 31, 37, 47, 55, 30, 40, 51, 45, 33, 48,
        44, 49, 39, 56, 34, 53, 46, 42, 50, 36, 29, 32
    ];

    private static readonly int[] KeyRotations = [1, 1, 2, 2, 2, 2, 2, 2, 1, 2, 2, 2, 2, 2, 2, 1];

    private static readonly byte[,] SBoxes =
    {
        {
            14,4,13,1,2,15,11,8,3,10,6,12,5,9,0,7,
            0,15,7,4,14,2,13,1,10,6,12,11,9,5,3,8,
            4,1,14,8,13,6,2,11,15,12,9,7,3,10,5,0,
            15,12,8,2,4,9,1,7,5,11,3,14,10,0,6,13
        },
        {
            15,1,8,14,6,11,3,4,9,7,2,13,12,0,5,10,
            3,13,4,7,15,2,8,14,12,0,1,10,6,9,11,5,
            0,14,7,11,10,4,13,1,5,8,12,6,9,3,2,15,
            13,8,10,1,3,15,4,2,11,6,7,12,0,5,14,9
        },
        {
            10,0,9,14,6,3,15,5,1,13,12,7,11,4,2,8,
            13,7,0,9,3,4,6,10,2,8,5,14,12,11,15,1,
            13,6,4,9,8,15,3,0,11,1,2,12,5,10,14,7,
            1,10,13,0,6,9,8,7,4,15,14,3,11,5,2,12
        },
        {
            7,13,14,3,0,6,9,10,1,2,8,5,11,12,4,15,
            13,8,11,5,6,15,0,3,4,7,2,12,1,10,14,9,
            10,6,9,0,12,11,7,13,15,1,3,14,5,2,8,4,
            3,15,0,6,10,1,13,8,9,4,5,11,12,7,2,14
        },
        {
            2,12,4,1,7,10,11,6,8,5,3,15,13,0,14,9,
            14,11,2,12,4,7,13,1,5,0,15,10,3,9,8,6,
            4,2,1,11,10,13,7,8,15,9,12,5,6,3,0,14,
            11,8,12,7,1,14,2,13,6,15,0,9,10,4,5,3
        },
        {
            12,1,10,15,9,2,6,8,0,13,3,4,14,7,5,11,
            10,15,4,2,7,12,9,5,6,1,13,14,0,11,3,8,
            9,14,15,5,2,8,12,3,7,0,4,10,1,13,11,6,
            4,3,2,12,9,5,15,10,11,14,1,7,6,0,8,13
        },
        {
            4,11,2,14,15,0,8,13,3,12,9,7,5,10,6,1,
            13,0,11,7,4,9,1,10,14,3,5,12,2,15,8,6,
            1,4,11,13,12,3,7,14,10,15,6,8,0,5,9,2,
            6,11,13,8,1,4,10,7,9,5,0,15,14,2,3,12
        },
        {
            13,2,8,4,6,15,11,1,10,9,3,14,5,0,12,7,
            1,15,13,8,10,3,7,4,12,5,6,11,0,14,9,2,
            7,11,4,1,9,12,14,2,0,6,10,13,15,3,5,8,
            2,1,14,7,4,10,8,13,15,12,9,0,3,5,6,11
        }
    };

    /// <summary>Encrypts exactly <paramref name="size"/> bytes in the source format.</summary>
    public static void EncryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, ReadOnlySpan<byte> key)
    {
        ValidateBuffers(input, output, size);
        Span<byte> chain = stackalloc byte[ChainBlockSize];
        chain.Fill(0x8F);
        var roundKeys = CreateRoundKeys(DeriveDesKey(key));
        TransformDesBlockCore(chain[..8], roundKeys, decrypt: false, 0x33333333u);

        Span<byte> block = stackalloc byte[ChainBlockSize];
        var offset = 0;
        while (size - offset >= ChainBlockSize)
        {
            input.Slice(offset, ChainBlockSize).CopyTo(block);
            for (var i = 0; i < ChainBlockSize; i++)
                block[i] ^= chain[i];
            TransformDesBlock(block[..8], roundKeys, decrypt: false);
            block.CopyTo(output.Slice(offset, ChainBlockSize));
            block.CopyTo(chain);
            offset += ChainBlockSize;
        }

        var remaining = size - offset;
        if (remaining != 0)
        {
            TransformDesBlock(chain[..8], roundKeys, decrypt: false);
            for (var i = 0; i < remaining; i++)
                output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
        }
    }

    /// <summary>Decrypts exactly <paramref name="size"/> bytes in the source format.</summary>
    public static void DecryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, ReadOnlySpan<byte> key)
    {
        ValidateBuffers(input, output, size);
        Span<byte> chain = stackalloc byte[ChainBlockSize];
        chain.Fill(0x8F);
        var roundKeys = CreateRoundKeys(DeriveDesKey(key));
        TransformDesBlockCore(chain[..8], roundKeys, decrypt: false, 0x33333333u);

        Span<byte> cipherBlock = stackalloc byte[ChainBlockSize];
        Span<byte> block = stackalloc byte[ChainBlockSize];
        var offset = 0;
        while (size - offset >= ChainBlockSize)
        {
            input.Slice(offset, ChainBlockSize).CopyTo(cipherBlock);
            cipherBlock.CopyTo(block);
            TransformDesBlock(block[..8], roundKeys, decrypt: true);
            for (var i = 0; i < ChainBlockSize; i++)
                block[i] ^= chain[i];
            block.CopyTo(output.Slice(offset, ChainBlockSize));
            cipherBlock.CopyTo(chain);
            offset += ChainBlockSize;
        }

        var remaining = size - offset;
        if (remaining != 0)
        {
            TransformDesBlock(chain[..8], roundKeys, decrypt: false);
            for (var i = 0; i < remaining; i++)
                output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
        }
    }

    /// <summary>
    /// Convenience overload for Delphi AnsiString keys. Latin-1 provides a
    /// deterministic one-byte mapping; callers with a different Delphi ANSI
    /// code page should encode the key explicitly and use the byte overload.
    /// </summary>
    public static void EncryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        EncryptDesNew(input, output, size, Encoding.Latin1.GetBytes(key));
    }

    /// <summary>String-key overload; see the corresponding EncryptDesNew overload.</summary>
    public static void DecryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, int size, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        DecryptDesNew(input, output, size, Encoding.Latin1.GetBytes(key));
    }

    private static void ValidateBuffers(ReadOnlySpan<byte> input, Span<byte> output, int size)
    {
        if (size < 0)
            throw new ArgumentOutOfRangeException(nameof(size));
        if (input.Length < size)
            throw new ArgumentException("Input is shorter than size.", nameof(input));
        if (output.Length < size)
            throw new ArgumentException("Output is shorter than size.", nameof(output));
    }

    private static byte[] DeriveDesKey(ReadOnlySpan<byte> key)
    {
        uint keyA = 0;
        uint keyB = 0;
        if (!key.IsEmpty)
        {
            keyA = 0xDBC66688u ^ uint.MaxValue;
            foreach (var value in key)
                keyA = Crc32Step(keyA, value);
            keyA ^= uint.MaxValue;

            var a = 0x8F36793Fu;
            var b = 0x2D175FC2u;
            var c = 0xFE2D624Au;
            var offset = 0;
            var remaining = key.Length;

            while (remaining >= 12)
            {
                a = unchecked(a + ReadWord(key, offset, offset + 1, offset + 2, offset + 3));
                // The legacy key mixer intentionally swaps bytes 4 and 5 here.
                b = unchecked(b + ReadWord(key, offset + 5, offset + 4, offset + 6, offset + 7));
                c = unchecked(c + ReadWord(key, offset + 8, offset + 9, offset + 10, offset + 11));
                Mix(ref a, ref b, ref c);
                offset += 12;
                remaining -= 12;
            }

            c = unchecked(c + (uint)key.Length);
            if (remaining >= 11) c = unchecked(c + ((uint)key[offset + 10] << 24));
            if (remaining >= 10) c = unchecked(c + ((uint)key[offset + 9] << 16));
            if (remaining >= 9) c = unchecked(c + ((uint)key[offset + 8] << 8));
            if (remaining >= 8) b = unchecked(b + ((uint)key[offset + 7] << 24));
            if (remaining >= 7) b = unchecked(b + ((uint)key[offset + 6] << 16));
            if (remaining >= 6) b = unchecked(b + ((uint)key[offset + 4] << 8));
            if (remaining >= 5) b = unchecked(b + key[offset + 5]);
            if (remaining >= 4) a = unchecked(a + ((uint)key[offset + 3] << 24));
            if (remaining >= 3) a = unchecked(a + ((uint)key[offset + 2] << 16));
            if (remaining >= 2) a = unchecked(a + ((uint)key[offset + 1] << 8));
            if (remaining >= 1) a = unchecked(a + key[offset]);
            Mix(ref a, ref b, ref c);
            keyB = c;
            keyA ^= keyB;
        }

        var desKey = new byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(desKey.AsSpan(0, 4), keyA);
        BinaryPrimitives.WriteUInt32LittleEndian(desKey.AsSpan(4, 4), keyB);
        return desKey;
    }

    private static uint ReadWord(ReadOnlySpan<byte> key, int b0, int b1, int b2, int b3) =>
        (uint)key[b0] | ((uint)key[b1] << 8) | ((uint)key[b2] << 16) | ((uint)key[b3] << 24);

    private static uint Crc32Step(uint crc, byte value)
    {
        crc ^= value;
        for (var bit = 0; bit < 8; bit++)
            crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xEDB88320u);
        return crc;
    }

    private static void Mix(ref uint a, ref uint b, ref uint c)
    {
        a = unchecked(a - b); a = unchecked(a - c); a ^= c >> 13;
        b = unchecked(b - c); b = unchecked(b - a); b ^= a << 8;
        c = unchecked(c - a); c = unchecked(c - b); c ^= b >> 11;
        a = unchecked(a - b); a = unchecked(a - c); a ^= c >> 12;
        b = unchecked(b - c); b = unchecked(b - a); b ^= a << 17;
        c = unchecked(c - a); c = unchecked(c - b); c ^= b >> 5;
        a = unchecked(a - b); a = unchecked(a - c); a ^= c >> 3;
        b = unchecked(b - c); b = unchecked(b - a); b ^= a << 10;
        c = unchecked(c - a); c = unchecked(c - b); c ^= b >> 15;
    }

    private static ulong[] CreateRoundKeys(ReadOnlySpan<byte> key)
    {
        ulong raw = 0;
        foreach (var value in key)
            raw = (raw << 8) | value;
        var selected = Permute(raw, 64, Pc1);
        var c = (uint)((selected >> 28) & 0x0FFFFFFF);
        var d = (uint)(selected & 0x0FFFFFFF);
        var roundKeys = new ulong[16];
        for (var i = 0; i < roundKeys.Length; i++)
        {
            var shift = KeyRotations[i];
            c = ((c << shift) | (c >> (28 - shift))) & 0x0FFFFFFF;
            d = ((d << shift) | (d >> (28 - shift))) & 0x0FFFFFFF;
            roundKeys[i] = Permute(((ulong)c << 28) | d, 56, Pc2);
        }
        return roundKeys;
    }

    private static void TransformDesBlock(Span<byte> block, ulong[] roundKeys, bool decrypt)
        => TransformDesBlockCore(block, roundKeys, decrypt, 0x33333331u);

    private static void TransformDesBlockCore(Span<byte> block, ulong[] roundKeys, bool decrypt, uint permutationMask)
    {
        if (permutationMask != 0x33333333u && permutationMask != 0x33333331u)
            throw new ArgumentOutOfRangeException(nameof(permutationMask));
        var initialPermutation = permutationMask == 0x33333333u ? InitialPermutation : DelphiInitialPermutation;
        var finalPermutation = permutationMask == 0x33333333u ? FinalPermutation : DelphiFinalPermutation;

        ulong input = BinaryPrimitives.ReadUInt64BigEndian(block);
        ulong permuted = Permute(input, 64, initialPermutation);
        var left = (uint)(permuted >> 32);
        var right = (uint)permuted;
        for (var round = 0; round < 16; round++)
        {
            var keyIndex = decrypt ? 15 - round : round;
            var next = left ^ Feistel(right, roundKeys[keyIndex]);
            left = right;
            right = next;
        }
        ulong result = Permute(((ulong)right << 32) | left, 64, finalPermutation);
        BinaryPrimitives.WriteUInt64BigEndian(block, result);
    }

    private static int[] BuildInitialPermutation(uint mask)
    {
        var table = new int[64];
        Span<byte> bytes = stackalloc byte[8];
        for (var inputPosition = 1; inputPosition <= 64; inputPosition++)
        {
            BinaryPrimitives.WriteUInt64BigEndian(bytes, 1UL << (64 - inputPosition));
            uint right = BinaryPrimitives.ReadUInt32LittleEndian(bytes[..4]);
            uint left = BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]);
            InitialPermute(ref right, ref left, mask);
            ulong internalOutput = ((ulong)right << 32) | left;
            var internalPosition = 64 - System.Numerics.BitOperations.TrailingZeroCount(internalOutput);
            var classicPosition = OptimizedToClassicPermutation[internalPosition - 1];
            table[classicPosition - 1] = inputPosition;
        }
        return table;
    }

    private static int[] BuildFinalPermutation(uint mask)
    {
        var table = new int[64];
        for (var inputPosition = 1; inputPosition <= 64; inputPosition++)
        {
            // The classic table consumes R16 || L16, while the optimized
            // network state after an even round maps to L16 || R16.
            var evenRoundPosition = inputPosition <= 32 ? inputPosition + 32 : inputPosition - 32;
            var internalPosition = ClassicToOptimizedPermutation[evenRoundPosition - 1];
            ulong internalInput = 1UL << (64 - internalPosition);
            uint right = (uint)(internalInput >> 32);
            uint left = (uint)internalInput;
            FinalPermute(ref right, ref left, mask);
            ulong output = ((ulong)BinaryPrimitives.ReverseEndianness(left) << 32)
                | BinaryPrimitives.ReverseEndianness(right);
            var outputPosition = 64 - System.Numerics.BitOperations.TrailingZeroCount(output);
            table[outputPosition - 1] = inputPosition;
        }
        return table;
    }

    private static int[] BuildOptimizedToClassicPermutation()
    {
        var mapping = new int[64];
        Span<byte> bytes = stackalloc byte[8];
        for (var inputPosition = 1; inputPosition <= 64; inputPosition++)
        {
            BinaryPrimitives.WriteUInt64BigEndian(bytes, 1UL << (64 - inputPosition));
            uint right = BinaryPrimitives.ReadUInt32LittleEndian(bytes[..4]);
            uint left = BinaryPrimitives.ReadUInt32LittleEndian(bytes[4..]);
            InitialPermute(ref right, ref left, 0x33333333u);
            ulong internalOutput = ((ulong)right << 32) | left;
            var internalPosition = 64 - System.Numerics.BitOperations.TrailingZeroCount(internalOutput);
            var classicPosition = Array.IndexOf(InitialPermutation, inputPosition) + 1;
            mapping[internalPosition - 1] = classicPosition;
        }
        return mapping;
    }

    private static int[] InvertPermutation(int[] permutation)
    {
        var inverse = new int[permutation.Length];
        for (var index = 0; index < permutation.Length; index++)
            inverse[permutation[index] - 1] = index + 1;
        return inverse;
    }

    private static void InitialPermute(ref uint right, ref uint left, uint mask)
    {
        uint t = ((left >> 4) ^ right) & 0x0F0F0F0Fu;
        right ^= t;
        left ^= t << 4;
        t = ((right >> 16) ^ left) & 0x0000FFFFu;
        left ^= t;
        right ^= t << 16;
        t = ((left >> 2) ^ right) & mask;
        right ^= t;
        left ^= t << 2;
        t = ((right >> 8) ^ left) & 0x00FF00FFu;
        left ^= t;
        right ^= t << 8;
        t = ((left >> 1) ^ right) & 0x55555555u;
        right ^= t;
        left ^= t << 1;
        right = (right >> 29) | (right << 3);
        left = (left >> 29) | (left << 3);
    }

    private static void FinalPermute(ref uint right, ref uint left, uint mask)
    {
        right = (right >> 3) | (right << 29);
        left = (left >> 3) | (left << 29);
        uint t = ((right >> 1) ^ left) & 0x55555555u;
        left ^= t;
        right ^= t << 1;
        t = ((left >> 8) ^ right) & 0x00FF00FFu;
        right ^= t;
        left ^= t << 8;
        t = ((right >> 2) ^ left) & mask;
        left ^= t;
        right ^= t << 2;
        t = ((left >> 16) ^ right) & 0x0000FFFFu;
        right ^= t;
        left ^= t << 16;
        t = ((right >> 4) ^ left) & 0x0F0F0F0Fu;
        left ^= t;
        right ^= t << 4;
    }

    private static uint Feistel(uint right, ulong roundKey)
    {
        var expanded = Permute(right, 32, Expansion) ^ roundKey;
        uint substituted = 0;
        for (var box = 0; box < 8; box++)
        {
            var sixBits = (int)((expanded >> (42 - box * 6)) & 0x3F);
            var row = ((sixBits & 0x20) >> 4) | (sixBits & 1);
            var column = (sixBits >> 1) & 0x0F;
            substituted = (substituted << 4) | SBoxes[box, row * 16 + column];
        }
        return (uint)Permute(substituted, 32, Permutation);
    }

    private static ulong Permute(ulong input, int inputBits, int[] table)
    {
        ulong result = 0;
        foreach (var position in table)
            result = (result << 1) | ((input >> (inputBits - position)) & 1UL);
        return result;
    }
}
