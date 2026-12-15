using System;
using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Port of RunGate-NewIOCP2/DesNew2.pas. This decryption-only variant uses a 20-byte
/// chaining block, with DES applied to its first eight bytes and the remaining
/// twelve bytes carried through as XOR data. It uses this unit's distinct legacy key-mixer seeds.
/// </summary>
public static class DesNew2
{
    public const int BlockSize = 20;

    /// <summary>
    /// Decrypts the legacy New2 byte stream. The output must be at least as
    /// large as the input; overlapping input/output spans are supported.
    /// </summary>
    /// <remarks>
    /// Keys supplied as strings are encoded as Latin-1. Delphi AnsiString used
    /// the active system code page, so callers with non-Latin-1 keys should use
    /// the byte-span overload to pass the original key bytes.
    /// </remarks>
    public static void DecryptDesNew2(ReadOnlySpan<byte> input, Span<byte> output, ReadOnlySpan<byte> key)
        => Transform(input, output, key, decrypt: true);

    public static void DecryptDesNew2(ReadOnlySpan<byte> input, Span<byte> output, string key)
        => DecryptDesNew2(input, output, Encoding.Latin1.GetBytes(key));

    private static void Transform(ReadOnlySpan<byte> input, Span<byte> output, ReadOnlySpan<byte> key, bool decrypt)
    {
        if (output.Length < input.Length)
            throw new ArgumentException("The output buffer must be at least as large as the input buffer.", nameof(output));

        var (keyA, keyB) = DeriveWords(key);

        // The Delphi source builds Key64 from KeyA/KeyB but calls DoInit(@KeyB).
        // On the original 32-bit Delphi stack, the adjacent DWORD is KeyA, so the
        // eight bytes consumed by DoInit are KeyB (little-endian), then KeyA.
        // Preserve that observed pointer layout explicitly rather than relying on
        // a C# local-variable layout.
        Span<byte> desKey = stackalloc byte[8];
        BinaryPrimitives.WriteUInt32LittleEndian(desKey, keyB);
        BinaryPrimitives.WriteUInt32LittleEndian(desKey[4..], keyA);
        uint[] keyData = CreateKeyData(desKey);

        Span<byte> chain = stackalloc byte[BlockSize];
        chain.Fill(0x8f);
        DesBlock(chain[..8], keyData, decrypt: false, permutationMask: 0x33333333u);

        var fullBlocks = input.Length / BlockSize;
        var remainder = input.Length % BlockSize;
        Span<byte> saved = stackalloc byte[BlockSize];

        for (var block = 0; block < fullBlocks; block++)
        {
            var offset = block * BlockSize;
            var src = input.Slice(offset, BlockSize);
            var dst = output.Slice(offset, BlockSize);

            if (decrypt)
            {
                src.CopyTo(saved);
                src.CopyTo(dst);
                DesBlock(dst[..8], keyData, decrypt: true, permutationMask: 0x33333331u);
                Xor(chain, dst);
                saved.CopyTo(chain);
            }
            else
            {
                XorCopy(src, chain, dst);
                DesBlock(dst[..8], keyData, decrypt: false, permutationMask: 0x33333331u);
                dst.CopyTo(chain);
            }
        }

        if (remainder != 0)
        {
            var offset = fullBlocks * BlockSize;
            DesBlock(chain[..8], keyData, decrypt: false, permutationMask: 0x33333331u);
            XorCopy(input.Slice(offset, remainder), chain[..remainder], output.Slice(offset, remainder));
        }
    }

    private static (uint A, uint B) DeriveWords(ReadOnlySpan<byte> key)
    {
        if (key.IsEmpty)
            return (0, 0);

        uint keyA = 0xDBC66688u ^ uint.MaxValue;
        foreach (byte value in key)
            keyA = CrcTable[(keyA ^ value) & 0xff] ^ (keyA >> 8);
        keyA ^= uint.MaxValue;

        uint a = 0xad2832e3u;
        uint b = 0x50ff46deu;
        uint c = 0xf07bb613u;
        int offset = 0;
        int remaining = key.Length;

        unchecked
        {
            while (remaining >= 12)
            {
                a += ReadOddWordA(key.Slice(offset, 4));
                b += ReadOddWordB(key.Slice(offset + 4, 4));
                c += BinaryPrimitives.ReadUInt32LittleEndian(key.Slice(offset + 8, 4));
                MixFullBlock(ref a, ref b, ref c);
                offset += 12;
                remaining -= 12;
            }

            c += (uint)key.Length;
            if (remaining >= 11) c += (uint)key[offset + 10] << 24;
            if (remaining >= 10) c += (uint)key[offset + 9] << 16;
            if (remaining >= 9) c += (uint)key[offset + 8] << 8;

            // These two bytes are intentionally swapped in the Delphi source.
            if (remaining >= 8) b += (uint)key[offset + 7] << 24;
            if (remaining >= 7) b += (uint)key[offset + 6] << 16;
            if (remaining >= 6) b += (uint)key[offset + 4] << 8;
            if (remaining >= 5) b += key[offset + 5];

            if (remaining >= 4) a += (uint)key[offset + 3] << 24;
            if (remaining >= 3) a += (uint)key[offset + 2] << 16;
            if (remaining >= 2) a += (uint)key[offset + 1] << 8;
            if (remaining >= 1) a += key[offset];

            Mix(ref a, ref b, ref c);
        }

        return (keyA ^ c, c);
    }

    private static uint ReadOddWordA(ReadOnlySpan<byte> bytes)
        => (uint)bytes[0] | ((uint)bytes[1] << 8) | ((uint)bytes[2] << 16) | ((uint)bytes[3] << 24);

    private static uint ReadOddWordB(ReadOnlySpan<byte> bytes)
        => (uint)bytes[1] | ((uint)bytes[0] << 8) | ((uint)bytes[2] << 16) | ((uint)bytes[3] << 24);

    private static void Mix(ref uint a, ref uint b, ref uint c)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> 13;
            b -= c; b -= a; b ^= a << 8;
            c -= a; c -= b; c ^= b >> 11;
            a -= b; a -= c; a ^= c >> 12;
            b -= c; b -= a; b ^= a << 17;
            c -= a; c -= b; c ^= b >> 5;
            a -= b; a -= c; a ^= c >> 3;
            b -= c; b -= a; b ^= a << 10;
            c -= a; c -= b; c ^= b >> 15;
        }
    }

    // The New2 Delphi unit has two legacy shifts that differ from the
    // corresponding DesUtils full-block mixer (c shr 19 and a shl 11).
    private static void MixFullBlock(ref uint a, ref uint b, ref uint c)
    {
        unchecked
        {
            a -= b; a -= c; a ^= c >> 13;
            b -= c; b -= a; b ^= a << 8;
            c -= a; c -= b; c ^= b >> 19;
            a -= b; a -= c; a ^= c >> 12;
            b -= c; b -= a; b ^= a << 11;
            c -= a; c -= b; c ^= b >> 5;
            a -= b; a -= c; a ^= c >> 3;
            b -= c; b -= a; b ^= a << 10;
            c -= a; c -= b; c ^= b >> 15;
        }
    }

    private static void Xor(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        for (int i = 0; i < source.Length; i++)
            destination[i] ^= source[i];
    }

    private static void XorCopy(ReadOnlySpan<byte> source, ReadOnlySpan<byte> mask, Span<byte> destination)
    {
        for (int i = 0; i < source.Length; i++)
            destination[i] = (byte)(source[i] ^ mask[i]);
    }

    private static uint[] CreateKeyData(ReadOnlySpan<byte> key)
    {
        uint c = BinaryPrimitives.ReadUInt32LittleEndian(key);
        uint d = BinaryPrimitives.ReadUInt32LittleEndian(key[4..]);
        PermuteOp(ref d, ref c, 4, 0x0f0f0f0fu);
        HalfPermuteOp(ref c, -2, 0xcccc0000u);
        HalfPermuteOp(ref d, -2, 0xcccc0000u);
        PermuteOp(ref d, ref c, 1, 0x55555555u);
        PermuteOp(ref c, ref d, 8, 0x00ff00ffu);
        PermuteOp(ref d, ref c, 1, 0x55555555u);

        d = ((d & 0xffu) << 16) | (d & 0xff00u) | ((d & 0xff0000u) >> 16) | ((c & 0xf0000000u) >> 4);
        c &= 0x0fffffffu;
        uint[] keyData = new uint[32];
        ReadOnlySpan<byte> shifts = new byte[] { 0,0,1,1,1,1,1,1,0,1,1,1,1,1,1,0 };
        for (uint i = 0; i < 16; i++)
        {
            if (shifts[(int)i] != 0)
            {
                c = (c >> 2) | (c << 26);
                d = (d >> 2) | (d << 26);
            }
            else
            {
                c = (c >> 1) | (c << 27);
                d = (d >> 1) | (d << 27);
            }
            c &= 0x0fffffffu;
            d &= 0x0fffffffu;

            uint s = DesSkb[0, c & 0x3f] |
                DesSkb[1, ((c >> 6) & 0x03) | ((c >> 7) & 0x3c)] |
                DesSkb[2, ((c >> 13) & 0x0f) | ((c >> 14) & 0x30)] |
                DesSkb[3, ((c >> 20) & 0x01) | ((c >> 21) & 0x06) | ((c >> 22) & 0x38)];
            uint t = DesSkb[4, d & 0x3f] |
                DesSkb[5, ((d >> 7) & 0x03) | ((d >> 8) & 0x3c)] |
                DesSkb[6, (d >> 15) & 0x3f] |
                DesSkb[7, ((d >> 21) & 0x0f) | ((d >> 22) & 0x30)];
            uint t2 = (t << 16) | (s & 0xffff);
            keyData[i * 2] = (t2 << 2) | (t2 >> 30);
            t2 = (s >> 16) | (t & 0xffff0000u);
            keyData[i * 2 + 1] = (t2 << 6) | (t2 >> 26);
        }
        return keyData;
    }

    private static void PermuteOp(ref uint a, ref uint b, int n, uint mask)
    {
        uint t = ((a >> n) ^ b) & mask;
        b ^= t;
        a ^= t << n;
    }

    private static void HalfPermuteOp(ref uint a, int n, uint mask)
    {
        int shift = 16 - n;
        uint t = ((a << shift) ^ a) & mask;
        a ^= t ^ (t >> shift);
    }

    private static void DesBlock(Span<byte> block, ReadOnlySpan<uint> keyData, bool decrypt, uint permutationMask)
    {
        uint right = BinaryPrimitives.ReadUInt32LittleEndian(block);
        uint left = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
        uint t = ((left >> 4) ^ right) & 0x0f0f0f0fu;
        right ^= t;
        left ^= t << 4;
        t = ((right >> 16) ^ left) & 0x0000ffffu;
        left ^= t;
        right ^= t << 16;
        t = ((left >> 2) ^ right) & permutationMask;
        right ^= t;
        left ^= t << 2;
        t = ((right >> 8) ^ left) & 0x00ff00ffu;
        left ^= t;
        right ^= t << 8;
        t = ((left >> 1) ^ right) & 0x55555555u;
        right ^= t;
        left ^= t << 1;
        right = (right >> 29) | (right << 3);
        left = (left >> 29) | (left << 3);

        if (!decrypt)
        {
            for (int i = 0; i < 32; i += 8)
            {
                DesRound(ref left, ref right, keyData[i], keyData[i + 1]);
                DesRound(ref right, ref left, keyData[i + 2], keyData[i + 3]);
                DesRound(ref left, ref right, keyData[i + 4], keyData[i + 5]);
                DesRound(ref right, ref left, keyData[i + 6], keyData[i + 7]);
            }
        }
        else
        {
            for (int j = 30; j > 0; j -= 8)
            {
                DesRound(ref left, ref right, keyData[j], keyData[j + 1]);
                DesRound(ref right, ref left, keyData[j - 2], keyData[j - 1]);
                DesRound(ref left, ref right, keyData[j - 4], keyData[j - 3]);
                DesRound(ref right, ref left, keyData[j - 6], keyData[j - 5]);
            }
        }

        right = (right >> 3) | (right << 29);
        left = (left >> 3) | (left << 29);
        t = ((right >> 1) ^ left) & 0x55555555u;
        left ^= t;
        right ^= t << 1;
        t = ((left >> 8) ^ right) & 0x00ff00ffu;
        right ^= t;
        left ^= t << 8;
        t = ((right >> 2) ^ left) & permutationMask;
        left ^= t;
        right ^= t << 2;
        t = ((left >> 16) ^ right) & 0x0000ffffu;
        right ^= t;
        left ^= t << 16;
        t = ((right >> 4) ^ left) & 0x0f0f0f0fu;
        left ^= t;
        right ^= t << 4;
        BinaryPrimitives.WriteUInt32LittleEndian(block, left);
        BinaryPrimitives.WriteUInt32LittleEndian(block[4..], right);
    }

    private static void DesRound(ref uint target, ref uint source, uint key0, uint key1)
    {
        uint u = source ^ key0;
        uint t = source ^ key1;
        t = (t >> 4) | (t << 28);
        target ^= DesSpTrans[0, (u >> 2) & 0x3f] ^ DesSpTrans[2, (u >> 10) & 0x3f] ^
                  DesSpTrans[4, (u >> 18) & 0x3f] ^ DesSpTrans[6, (u >> 26) & 0x3f] ^
                  DesSpTrans[1, (t >> 2) & 0x3f] ^ DesSpTrans[3, (t >> 10) & 0x3f] ^
                  DesSpTrans[5, (t >> 18) & 0x3f] ^ DesSpTrans[7, (t >> 26) & 0x3f];
    }

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            uint value = i;
            for (int bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? (value >> 1) ^ 0xedb88320u : value >> 1;
            table[i] = value;
        }
        return table;
    }

    private static readonly uint[,] DesSkb = {
        { 0x00000000u, 0x00000010u, 0x20000000u, 0x20000010u, 0x00010000u, 0x00010010u, 0x20010000u, 0x20010010u, 0x00000800u, 0x00000810u, 0x20000800u, 0x20000810u, 0x00010800u, 0x00010810u, 0x20010800u, 0x20010810u, 0x00000020u, 0x00000030u, 0x20000020u, 0x20000030u, 0x00010020u, 0x00010030u, 0x20010020u, 0x20010030u, 0x00000820u, 0x00000830u, 0x20000820u, 0x20000830u, 0x00010820u, 0x00010830u, 0x20010820u, 0x20010830u, 0x00080000u, 0x00080010u, 0x20080000u, 0x20080010u, 0x00090000u, 0x00090010u, 0x20090000u, 0x20090010u, 0x00080800u, 0x00080810u, 0x20080800u, 0x20080810u, 0x00090800u, 0x00090810u, 0x20090800u, 0x20090810u, 0x00080020u, 0x00080030u, 0x20080020u, 0x20080030u, 0x00090020u, 0x00090030u, 0x20090020u, 0x20090030u, 0x00080820u, 0x00080830u, 0x20080820u, 0x20080830u, 0x00090820u, 0x00090830u, 0x20090820u, 0x20090830u },
        { 0x00000000u, 0x02000000u, 0x00002000u, 0x02002000u, 0x00200000u, 0x02200000u, 0x00202000u, 0x02202000u, 0x00000004u, 0x02000004u, 0x00002004u, 0x02002004u, 0x00200004u, 0x02200004u, 0x00202004u, 0x02202004u, 0x00000400u, 0x02000400u, 0x00002400u, 0x02002400u, 0x00200400u, 0x02200400u, 0x00202400u, 0x02202400u, 0x00000404u, 0x02000404u, 0x00002404u, 0x02002404u, 0x00200404u, 0x02200404u, 0x00202404u, 0x02202404u, 0x10000000u, 0x12000000u, 0x10002000u, 0x12002000u, 0x10200000u, 0x12200000u, 0x10202000u, 0x12202000u, 0x10000004u, 0x12000004u, 0x10002004u, 0x12002004u, 0x10200004u, 0x12200004u, 0x10202004u, 0x12202004u, 0x10000400u, 0x12000400u, 0x10002400u, 0x12002400u, 0x10200400u, 0x12200400u, 0x10202400u, 0x12202400u, 0x10000404u, 0x12000404u, 0x10002404u, 0x12002404u, 0x10200404u, 0x12200404u, 0x10202404u, 0x12202404u },
        { 0x00000000u, 0x00000001u, 0x00040000u, 0x00040001u, 0x01000000u, 0x01000001u, 0x01040000u, 0x01040001u, 0x00000002u, 0x00000003u, 0x00040002u, 0x00040003u, 0x01000002u, 0x01000003u, 0x01040002u, 0x01040003u, 0x00000200u, 0x00000201u, 0x00040200u, 0x00040201u, 0x01000200u, 0x01000201u, 0x01040200u, 0x01040201u, 0x00000202u, 0x00000203u, 0x00040202u, 0x00040203u, 0x01000202u, 0x01000203u, 0x01040202u, 0x01040203u, 0x08000000u, 0x08000001u, 0x08040000u, 0x08040001u, 0x09000000u, 0x09000001u, 0x09040000u, 0x09040001u, 0x08000002u, 0x08000003u, 0x08040002u, 0x08040003u, 0x09000002u, 0x09000003u, 0x09040002u, 0x09040003u, 0x08000200u, 0x08000201u, 0x08040200u, 0x08040201u, 0x09000200u, 0x09000201u, 0x09040200u, 0x09040201u, 0x08000202u, 0x08000203u, 0x08040202u, 0x08040203u, 0x09000202u, 0x09000203u, 0x09040202u, 0x09040203u },
        { 0x00000000u, 0x00100000u, 0x00000100u, 0x00100100u, 0x00000008u, 0x00100008u, 0x00000108u, 0x00100108u, 0x00001000u, 0x00101000u, 0x00001100u, 0x00101100u, 0x00001008u, 0x00101008u, 0x00001108u, 0x00101108u, 0x04000000u, 0x04100000u, 0x04000100u, 0x04100100u, 0x04000008u, 0x04100008u, 0x04000108u, 0x04100108u, 0x04001000u, 0x04101000u, 0x04001100u, 0x04101100u, 0x04001008u, 0x04101008u, 0x04001108u, 0x04101108u, 0x00020000u, 0x00120000u, 0x00020100u, 0x00120100u, 0x00020008u, 0x00120008u, 0x00020108u, 0x00120108u, 0x00021000u, 0x00121000u, 0x00021100u, 0x00121100u, 0x00021008u, 0x00121008u, 0x00021108u, 0x00121108u, 0x04020000u, 0x04120000u, 0x04020100u, 0x04120100u, 0x04020008u, 0x04120008u, 0x04020108u, 0x04120108u, 0x04021000u, 0x04121000u, 0x04021100u, 0x04121100u, 0x04021008u, 0x04121008u, 0x04021108u, 0x04121108u },
        { 0x00000000u, 0x10000000u, 0x00010000u, 0x10010000u, 0x00000004u, 0x10000004u, 0x00010004u, 0x10010004u, 0x20000000u, 0x30000000u, 0x20010000u, 0x30010000u, 0x20000004u, 0x30000004u, 0x20010004u, 0x30010004u, 0x00100000u, 0x10100000u, 0x00110000u, 0x10110000u, 0x00100004u, 0x10100004u, 0x00110004u, 0x10110004u, 0x20100000u, 0x30100000u, 0x20110000u, 0x30110000u, 0x20100004u, 0x30100004u, 0x20110004u, 0x30110004u, 0x00001000u, 0x10001000u, 0x00011000u, 0x10011000u, 0x00001004u, 0x10001004u, 0x00011004u, 0x10011004u, 0x20001000u, 0x30001000u, 0x20011000u, 0x30011000u, 0x20001004u, 0x30001004u, 0x20011004u, 0x30011004u, 0x00101000u, 0x10101000u, 0x00111000u, 0x10111000u, 0x00101004u, 0x10101004u, 0x00111004u, 0x10111004u, 0x20101000u, 0x30101000u, 0x20111000u, 0x30111000u, 0x20101004u, 0x30101004u, 0x20111004u, 0x30111004u },
        { 0x00000000u, 0x08000000u, 0x00000008u, 0x08000008u, 0x00000400u, 0x08000400u, 0x00000408u, 0x08000408u, 0x00020000u, 0x08020000u, 0x00020008u, 0x08020008u, 0x00020400u, 0x08020400u, 0x00020408u, 0x08020408u, 0x00000001u, 0x08000001u, 0x00000009u, 0x08000009u, 0x00000401u, 0x08000401u, 0x00000409u, 0x08000409u, 0x00020001u, 0x08020001u, 0x00020009u, 0x08020009u, 0x00020401u, 0x08020401u, 0x00020409u, 0x08020409u, 0x02000000u, 0x0A000000u, 0x02000008u, 0x0A000008u, 0x02000400u, 0x0A000400u, 0x02000408u, 0x0A000408u, 0x02020000u, 0x0A020000u, 0x02020008u, 0x0A020008u, 0x02020400u, 0x0A020400u, 0x02020408u, 0x0A020408u, 0x02000001u, 0x0A000001u, 0x02000009u, 0x0A000009u, 0x02000401u, 0x0A000401u, 0x02000409u, 0x0A000409u, 0x02020001u, 0x0A020001u, 0x02020009u, 0x0A020009u, 0x02020401u, 0x0A020401u, 0x02020409u, 0x0A020409u },
        { 0x00000000u, 0x00000100u, 0x00080000u, 0x00080100u, 0x01000000u, 0x01000100u, 0x01080000u, 0x01080100u, 0x00000010u, 0x00000110u, 0x00080010u, 0x00080110u, 0x01000010u, 0x01000110u, 0x01080010u, 0x01080110u, 0x00200000u, 0x00200100u, 0x00280000u, 0x00280100u, 0x01200000u, 0x01200100u, 0x01280000u, 0x01280100u, 0x00200010u, 0x00200110u, 0x00280010u, 0x00280110u, 0x01200010u, 0x01200110u, 0x01280010u, 0x01280110u, 0x00000200u, 0x00000300u, 0x00080200u, 0x00080300u, 0x01000200u, 0x01000300u, 0x01080200u, 0x01080300u, 0x00000210u, 0x00000310u, 0x00080210u, 0x00080310u, 0x01000210u, 0x01000310u, 0x01080210u, 0x01080310u, 0x00200200u, 0x00200300u, 0x00280200u, 0x00280300u, 0x01200200u, 0x01200300u, 0x01280200u, 0x01280300u, 0x00200210u, 0x00200310u, 0x00280210u, 0x00280310u, 0x01200210u, 0x01200310u, 0x01280210u, 0x01280310u },
        { 0x00000000u, 0x04000000u, 0x00040000u, 0x04040000u, 0x00000002u, 0x04000002u, 0x00040002u, 0x04040002u, 0x00002000u, 0x04002000u, 0x00042000u, 0x04042000u, 0x00002002u, 0x04002002u, 0x00042002u, 0x04042002u, 0x00000020u, 0x04000020u, 0x00040020u, 0x04040020u, 0x00000022u, 0x04000022u, 0x00040022u, 0x04040022u, 0x00002020u, 0x04002020u, 0x00042020u, 0x04042020u, 0x00002022u, 0x04002022u, 0x00042022u, 0x04042022u, 0x00000800u, 0x04000800u, 0x00040800u, 0x04040800u, 0x00000802u, 0x04000802u, 0x00040802u, 0x04040802u, 0x00002800u, 0x04002800u, 0x00042800u, 0x04042800u, 0x00002802u, 0x04002802u, 0x00042802u, 0x04042802u, 0x00000820u, 0x04000820u, 0x00040820u, 0x04040820u, 0x00000822u, 0x04000822u, 0x00040822u, 0x04040822u, 0x00002820u, 0x04002820u, 0x00042820u, 0x04042820u, 0x00002822u, 0x04002822u, 0x00042822u, 0x04042822u }
    };

    private static readonly uint[,] DesSpTrans = {
        { 0x02080800u, 0x00080000u, 0x02000002u, 0x02080802u, 0x02000000u, 0x00080802u, 0x00080002u, 0x02000002u, 0x00080802u, 0x02080800u, 0x02080000u, 0x00000802u, 0x02000802u, 0x02000000u, 0x00000000u, 0x00080002u, 0x00080000u, 0x00000002u, 0x02000800u, 0x00080800u, 0x02080802u, 0x02080000u, 0x00000802u, 0x02000800u, 0x00000002u, 0x00000800u, 0x00080800u, 0x02080002u, 0x00000800u, 0x02000802u, 0x02080002u, 0x00000000u, 0x00000000u, 0x02080802u, 0x02000800u, 0x00080002u, 0x02080800u, 0x00080000u, 0x00000802u, 0x02000800u, 0x02080002u, 0x00000800u, 0x00080800u, 0x02000002u, 0x00080802u, 0x00000002u, 0x02000002u, 0x02080000u, 0x02080802u, 0x00080800u, 0x02080000u, 0x02000802u, 0x02000000u, 0x00000802u, 0x00080002u, 0x00000000u, 0x00080000u, 0x02000000u, 0x02000802u, 0x02080800u, 0x00000002u, 0x02080002u, 0x00000800u, 0x00080802u },
        { 0x40108010u, 0x00000000u, 0x00108000u, 0x40100000u, 0x40000010u, 0x00008010u, 0x40008000u, 0x00108000u, 0x00008000u, 0x40100010u, 0x00000010u, 0x40008000u, 0x00100010u, 0x40108000u, 0x40100000u, 0x00000010u, 0x00100000u, 0x40008010u, 0x40100010u, 0x00008000u, 0x00108010u, 0x40000000u, 0x00000000u, 0x00100010u, 0x40008010u, 0x00108010u, 0x40108000u, 0x40000010u, 0x40000000u, 0x00100000u, 0x00008010u, 0x40108010u, 0x00100010u, 0x40108000u, 0x40008000u, 0x00108010u, 0x40108010u, 0x00100010u, 0x40000010u, 0x00000000u, 0x40000000u, 0x00008010u, 0x00100000u, 0x40100010u, 0x00008000u, 0x40000000u, 0x00108010u, 0x40008010u, 0x40108000u, 0x00008000u, 0x00000000u, 0x40000010u, 0x00000010u, 0x40108010u, 0x00108000u, 0x40100000u, 0x40100010u, 0x00100000u, 0x00008010u, 0x40008000u, 0x40008010u, 0x00000010u, 0x40100000u, 0x00108000u },
        { 0x04000001u, 0x04040100u, 0x00000100u, 0x04000101u, 0x00040001u, 0x04000000u, 0x04000101u, 0x00040100u, 0x04000100u, 0x00040000u, 0x04040000u, 0x00000001u, 0x04040101u, 0x00000101u, 0x00000001u, 0x04040001u, 0x00000000u, 0x00040001u, 0x04040100u, 0x00000100u, 0x00000101u, 0x04040101u, 0x00040000u, 0x04000001u, 0x04040001u, 0x04000100u, 0x00040101u, 0x04040000u, 0x00040100u, 0x00000000u, 0x04000000u, 0x00040101u, 0x04040100u, 0x00000100u, 0x00000001u, 0x00040000u, 0x00000101u, 0x00040001u, 0x04040000u, 0x04000101u, 0x00000000u, 0x04040100u, 0x00040100u, 0x04040001u, 0x00040001u, 0x04000000u, 0x04040101u, 0x00000001u, 0x00040101u, 0x04000001u, 0x04000000u, 0x04040101u, 0x00040000u, 0x04000100u, 0x04000101u, 0x00040100u, 0x04000100u, 0x00000000u, 0x04040001u, 0x00000101u, 0x04000001u, 0x00040101u, 0x00000100u, 0x04040000u },
        { 0x00401008u, 0x10001000u, 0x00000008u, 0x10401008u, 0x00000000u, 0x10400000u, 0x10001008u, 0x00400008u, 0x10401000u, 0x10000008u, 0x10000000u, 0x00001008u, 0x10000008u, 0x00401008u, 0x00400000u, 0x10000000u, 0x10400008u, 0x00401000u, 0x00001000u, 0x00000008u, 0x00401000u, 0x10001008u, 0x10400000u, 0x00001000u, 0x00001008u, 0x00000000u, 0x00400008u, 0x10401000u, 0x10001000u, 0x10400008u, 0x10401008u, 0x00400000u, 0x10400008u, 0x00001008u, 0x00400000u, 0x10000008u, 0x00401000u, 0x10001000u, 0x00000008u, 0x10400000u, 0x10001008u, 0x00000000u, 0x00001000u, 0x00400008u, 0x00000000u, 0x10400008u, 0x10401000u, 0x00001000u, 0x10000000u, 0x10401008u, 0x00401008u, 0x00400000u, 0x10401008u, 0x00000008u, 0x10001000u, 0x00401008u, 0x00400008u, 0x00401000u, 0x10400000u, 0x10001008u, 0x00001008u, 0x10000000u, 0x10000008u, 0x10401000u },
        { 0x08000000u, 0x00010000u, 0x00000400u, 0x08010420u, 0x08010020u, 0x08000400u, 0x00010420u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x00010400u, 0x08000420u, 0x08010020u, 0x08010400u, 0x00000000u, 0x00010400u, 0x08000000u, 0x00010020u, 0x00000420u, 0x08000400u, 0x00010420u, 0x00000000u, 0x08000020u, 0x00000020u, 0x08000420u, 0x08010420u, 0x00010020u, 0x08010000u, 0x00000400u, 0x00000420u, 0x08010400u, 0x08010400u, 0x08000420u, 0x00010020u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x08000400u, 0x08000000u, 0x00010400u, 0x08010420u, 0x00000000u, 0x00010420u, 0x08000000u, 0x00000400u, 0x00010020u, 0x08000420u, 0x00000400u, 0x00000000u, 0x08010420u, 0x08010020u, 0x08010400u, 0x00000420u, 0x00010000u, 0x00010400u, 0x08010020u, 0x08000400u, 0x00000420u, 0x00000020u, 0x00010420u, 0x08010000u, 0x08000020u },
        { 0x80000040u, 0x00200040u, 0x00000000u, 0x80202000u, 0x00200040u, 0x00002000u, 0x80002040u, 0x00200000u, 0x00002040u, 0x80202040u, 0x00202000u, 0x80000000u, 0x80002000u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00200000u, 0x80002040u, 0x80200040u, 0x00000000u, 0x00002000u, 0x00000040u, 0x80202000u, 0x80200040u, 0x80202040u, 0x80200000u, 0x80000000u, 0x00002040u, 0x00000040u, 0x00202000u, 0x00202040u, 0x80002000u, 0x00002040u, 0x80000000u, 0x80002000u, 0x00202040u, 0x80202000u, 0x00200040u, 0x00000000u, 0x80002000u, 0x80000000u, 0x00002000u, 0x80200040u, 0x00200000u, 0x00200040u, 0x80202040u, 0x00202000u, 0x00000040u, 0x80202040u, 0x00202000u, 0x00200000u, 0x80002040u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00000000u, 0x00002000u, 0x80000040u, 0x80002040u, 0x80202000u, 0x80200000u, 0x00002040u, 0x00000040u, 0x80200040u },
        { 0x00004000u, 0x00000200u, 0x01000200u, 0x01000004u, 0x01004204u, 0x00004004u, 0x00004200u, 0x00000000u, 0x01000000u, 0x01000204u, 0x00000204u, 0x01004000u, 0x00000004u, 0x01004200u, 0x01004000u, 0x00000204u, 0x01000204u, 0x00004000u, 0x00004004u, 0x01004204u, 0x00000000u, 0x01000200u, 0x01000004u, 0x00004200u, 0x01004004u, 0x00004204u, 0x01004200u, 0x00000004u, 0x00004204u, 0x01004004u, 0x00000200u, 0x01000000u, 0x00004204u, 0x01004000u, 0x01004004u, 0x00000204u, 0x00004000u, 0x00000200u, 0x01000000u, 0x01004004u, 0x01000204u, 0x00004204u, 0x00004200u, 0x00000000u, 0x00000200u, 0x01000004u, 0x00000004u, 0x01000200u, 0x00000000u, 0x01000204u, 0x01000200u, 0x00004200u, 0x00000204u, 0x00004000u, 0x01004204u, 0x01000000u, 0x01004200u, 0x00000004u, 0x00004004u, 0x01004204u, 0x01000004u, 0x01004200u, 0x01004000u, 0x00004004u },
        { 0x20800080u, 0x20820000u, 0x00020080u, 0x00000000u, 0x20020000u, 0x00800080u, 0x20800000u, 0x20820080u, 0x00000080u, 0x20000000u, 0x00820000u, 0x00020080u, 0x00820080u, 0x20020080u, 0x20000080u, 0x20800000u, 0x00020000u, 0x00820080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x20000080u, 0x00000000u, 0x00820000u, 0x20000000u, 0x00800000u, 0x20020080u, 0x20800080u, 0x00800000u, 0x00020000u, 0x20820000u, 0x00000080u, 0x00800000u, 0x00020000u, 0x20000080u, 0x20820080u, 0x00020080u, 0x20000000u, 0x00000000u, 0x00820000u, 0x20800080u, 0x20020080u, 0x20020000u, 0x00800080u, 0x20820000u, 0x00000080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x00800000u, 0x20800000u, 0x20000080u, 0x00820000u, 0x00020080u, 0x20020080u, 0x20800000u, 0x00000080u, 0x20820000u, 0x00820080u, 0x00000000u, 0x20000000u, 0x20800080u, 0x00020000u, 0x00820080u }
    };

}

