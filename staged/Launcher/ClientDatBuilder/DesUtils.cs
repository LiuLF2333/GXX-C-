using System;
using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

/// <summary>
/// Port of the launcher ClientDatBuilder DES helper, including its custom
/// key schedule and 20-byte chaining format. The source DES transform handles
/// the first 8 bytes; remaining bytes are XOR-chained. Partial final records
/// are XORed with the encrypted chain and are not padded.
/// </summary>
public static class DesUtils
{
    private const int RecordSize = 20;
    private const byte InitialChainByte = 0x8F;

    /// <summary>In-place-capable port of EncryptDes_New.</summary>
    public static void EncryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, string key)
        => Transform(input, output, key, decrypt: false);

    /// <summary>In-place-capable port of DecryptDes_New.</summary>
    public static void DecryptDesNew(ReadOnlySpan<byte> input, Span<byte> output, string key)
        => Transform(input, output, key, decrypt: true);

    public static byte[] EncryptDesNew(ReadOnlySpan<byte> input, string key)
    {
        var output = new byte[input.Length];
        EncryptDesNew(input, output, key);
        return output;
    }

    public static byte[] DecryptDesNew(ReadOnlySpan<byte> input, string key)
    {
        var output = new byte[input.Length];
        DecryptDesNew(input, output, key);
        return output;
    }

    private static void Transform(ReadOnlySpan<byte> input, Span<byte> output, string key, bool decrypt)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (output.Length < input.Length)
            throw new ArgumentException("Output must be at least as long as input.", nameof(output));

        // The Delphi routine permits overlapping buffers. Keep a snapshot only
        // when they overlap in a way that could overwrite unread input.
        byte[]? copy = null;
        if (input.Overlaps(output, out int offset) && offset != 0)
        {
            copy = input.ToArray();
            input = copy;
        }

        Span<byte> chain = stackalloc byte[RecordSize];
        chain.Fill(InitialChainByte);
        Span<byte> desKey = stackalloc byte[8];
        DeriveKey(key, desKey);
        DesBlock(chain[..8], chain[..8], desKey, decrypt: false, dataPath: false);

        int fullRecords = input.Length / RecordSize;
        int remainder = input.Length % RecordSize;
        Span<byte> savedCiphertext = stackalloc byte[RecordSize];
        for (int record = 0; record < fullRecords; record++)
        {
            int start = record * RecordSize;
            ReadOnlySpan<byte> source = input.Slice(start, RecordSize);
            Span<byte> destination = output.Slice(start, RecordSize);
            if (decrypt)
            {
                source.CopyTo(savedCiphertext);
                source.CopyTo(destination);
                DesBlock(destination[..8], destination[..8], desKey, decrypt: true);
                for (int i = 0; i < RecordSize; i++)
                    destination[i] ^= chain[i];
                savedCiphertext.CopyTo(chain);
            }
            else
            {
                for (int i = 0; i < RecordSize; i++)
                    destination[i] = (byte)(source[i] ^ chain[i]);
                DesBlock(destination[..8], destination[..8], desKey, decrypt: false);
                destination.CopyTo(chain);
            }
        }

        if (remainder != 0)
        {
            // Both source routines encrypt the chaining block for a final
            // partial record, regardless of the direction of the operation.
            DesBlock(chain[..8], chain[..8], desKey, decrypt: false);
            int start = fullRecords * RecordSize;
            for (int i = 0; i < remainder; i++)
                output[start + i] = (byte)(input[start + i] ^ chain[i]);
        }
        GC.KeepAlive(copy);
    }

    private static void DeriveKey(string key, Span<byte> keyBytes)
    {
        // Delphi's AnsiString is byte-oriented. Latin-1 preserves every byte
        // for the ASCII keys used by the application and maps 0..255 directly.
        byte[] keyData = new byte[key.Length];
        for (int i = 0; i < key.Length; i++)
        {
            if (key[i] > byte.MaxValue)
                throw new ArgumentException("The Delphi AnsiString key must contain only byte-valued characters.", nameof(key));
            keyData[i] = (byte)key[i];
        }

        if (keyData.Length == 0)
        {
            keyBytes.Clear();
            return;
        }

        uint crc = 0xDBC66688u ^ 0xFFFFFFFFu;
        foreach (byte value in keyData)
            crc = CrcTable[(byte)(crc ^ value)] ^ (crc >> 8);
        crc ^= 0xFFFFFFFFu;

        uint a = 0xAD2832E3u;
        uint b = 0x50FF46DEu;
        uint c = 0xF07BB613u;
        int offset = 0;
        int remaining = keyData.Length;
        unchecked
        {
            while (remaining >= 12)
            {
                a += (uint)(keyData[offset] | keyData[offset + 1] << 8 | keyData[offset + 2] << 16 | keyData[offset + 3] << 24);
                b += (uint)(keyData[offset + 5] | keyData[offset + 4] << 8 | keyData[offset + 6] << 16 | keyData[offset + 7] << 24);
                c += (uint)(keyData[offset + 8] | keyData[offset + 9] << 8 | keyData[offset + 10] << 16 | keyData[offset + 11] << 24);
                Mix(ref a, ref b, ref c);
                offset += 12;
                remaining -= 12;
            }

            c += (uint)keyData.Length;
            if (remaining >= 11) c += (uint)keyData[offset + 10] << 24;
            if (remaining >= 10) c += (uint)keyData[offset + 9] << 16;
            if (remaining >= 9) c += (uint)keyData[offset + 8] << 8;
            if (remaining >= 8) b += (uint)keyData[offset + 7] << 24;
            if (remaining >= 7) b += (uint)keyData[offset + 6] << 16;
            if (remaining >= 6) b += (uint)keyData[offset + 4] << 8;
            if (remaining >= 5) b += keyData[offset + 5];
            if (remaining >= 4) a += (uint)keyData[offset + 3] << 24;
            if (remaining >= 3) a += (uint)keyData[offset + 2] << 16;
            if (remaining >= 2) a += (uint)keyData[offset + 1] << 8;
            if (remaining >= 1) a += keyData[offset];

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

        uint keyA = crc ^ c;
        // DoInit receives the address of KeyB rather than Key64[0]. Delphi
        // lays the next local (KeyA) directly after this four-byte local.
        BinaryPrimitives.WriteUInt32LittleEndian(keyBytes, c);
        BinaryPrimitives.WriteUInt32LittleEndian(keyBytes[4..], keyA);
    }

    private static void Mix(ref uint a, ref uint b, ref uint c)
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

    private static void DesBlock(ReadOnlySpan<byte> input, Span<byte> output, ReadOnlySpan<byte> key, bool decrypt, bool dataPath = true)
    {
        Span<uint> keyData = stackalloc uint[32];
        BuildSubkeys(key, keyData);
        uint r = BinaryPrimitives.ReadUInt32LittleEndian(input);
        uint l = BinaryPrimitives.ReadUInt32LittleEndian(input[4..]);
        uint t;
        unchecked
        {
            // These are the source unit's optimized DES initial permutation.
            t = ((l >> 4) ^ r) & 0x0F0F0F0Fu; r ^= t; l ^= t << 4;
            t = ((r >> 16) ^ l) & 0x0000FFFFu; l ^= t; r ^= t << 16;
            t = ((l >> 2) ^ r) & (dataPath ? 0x33333331u : 0x33333333u); r ^= t; l ^= t << 2;
            t = ((r >> 8) ^ l) & 0x00FF00FFu; l ^= t; r ^= t << 8;
            t = ((l >> 1) ^ r) & 0x55555555u; r ^= t; l ^= t << 1;
            r = (r >> 29) | (r << 3); l = (l >> 29) | (l << 3);

            if (!decrypt)
            {
                for (int j = 0; j < 32; j += 8)
                {
                    l ^= RoundContribution(r, keyData, j);
                    r ^= RoundContribution(l, keyData, j + 2);
                    l ^= RoundContribution(r, keyData, j + 4);
                    r ^= RoundContribution(l, keyData, j + 6);
                }
            }
            else
            {
                for (int j = 30; j > 0; j -= 8)
                {
                    l ^= RoundContribution(r, keyData, j);
                    r ^= RoundContribution(l, keyData, j - 2);
                    l ^= RoundContribution(r, keyData, j - 4);
                    r ^= RoundContribution(l, keyData, j - 6);
                }
            }

            r = (r >> 3) | (r << 29); l = (l >> 3) | (l << 29);
            t = ((r >> 1) ^ l) & 0x55555555u; l ^= t; r ^= t << 1;
            t = ((l >> 8) ^ r) & 0x00FF00FFu; r ^= t; l ^= t << 8;
            t = ((r >> 2) ^ l) & (dataPath ? 0x33333331u : 0x33333333u); l ^= t; r ^= t << 2;
            t = ((l >> 16) ^ r) & 0x0000FFFFu; r ^= t; l ^= t << 16;
            t = ((r >> 4) ^ l) & 0x0F0F0F0Fu; l ^= t; r ^= t << 4;
        }
        BinaryPrimitives.WriteUInt32LittleEndian(output, l);
        BinaryPrimitives.WriteUInt32LittleEndian(output[4..], r);
    }

    private static uint RoundContribution(uint value, ReadOnlySpan<uint> keyData, int index)
    {
        uint u = value ^ keyData[index];
        uint t = value ^ keyData[index + 1];
        t = (t >> 4) | (t << 28);
        return DesSpTrans[((0 * 64) + (int)((u >> 2) & 0x3Fu))]
            ^ DesSpTrans[(2 * 64) + (int)((u >> 10) & 0x3Fu)]
            ^ DesSpTrans[(4 * 64) + (int)((u >> 18) & 0x3Fu)]
            ^ DesSpTrans[(6 * 64) + (int)((u >> 26) & 0x3Fu)]
            ^ DesSpTrans[(1 * 64) + (int)((t >> 2) & 0x3Fu)]
            ^ DesSpTrans[(3 * 64) + (int)((t >> 10) & 0x3Fu)]
            ^ DesSpTrans[(5 * 64) + (int)((t >> 18) & 0x3Fu)]
            ^ DesSpTrans[(7 * 64) + (int)((t >> 26) & 0x3Fu)];
    }

    private static void BuildSubkeys(ReadOnlySpan<byte> key, Span<uint> keyData)
    {
        uint c = BinaryPrimitives.ReadUInt32LittleEndian(key);
        uint d = BinaryPrimitives.ReadUInt32LittleEndian(key[4..]);
        uint t;
        unchecked
        {
            PermuteOp(ref d, ref c, 4, 0x0F0F0F0Fu);
            HalfPermuteOp(ref c, 18, 0xCCCC0000u);
            HalfPermuteOp(ref d, 18, 0xCCCC0000u);
            PermuteOp(ref d, ref c, 1, 0x55555555u);
            PermuteOp(ref c, ref d, 8, 0x00FF00FFu);
            PermuteOp(ref d, ref c, 1, 0x55555555u);
            d = ((d & 0xFFu) << 16) | (d & 0xFF00u) | ((d & 0xFF0000u) >> 16) | ((c & 0xF0000000u) >> 4);
            c &= 0x0FFFFFFFu;
            for (int i = 0; i < 16; i++)
            {
                int shift = ((i == 0 || i == 1 || i == 8 || i == 15) ? 1 : 2);
                c = (c >> shift) | (c << (28 - shift));
                d = (d >> shift) | (d << (28 - shift));
                c &= 0x0FFFFFFFu;
                d &= 0x0FFFFFFFu;
                uint s = DesSkb[c & 0x3Fu]
                    | DesSkb[64 + (((c >> 6) & 0x03u) | ((c >> 7) & 0x3Cu))]
                    | DesSkb[128 + (((c >> 13) & 0x0Fu) | ((c >> 14) & 0x30u))]
                    | DesSkb[192 + (((c >> 20) & 0x01u) | ((c >> 21) & 0x06u) | ((c >> 22) & 0x38u))];
                t = DesSkb[256 + (d & 0x3Fu)]
                    | DesSkb[320 + (((d >> 7) & 0x03u) | ((d >> 8) & 0x3Cu))]
                    | DesSkb[384 + ((d >> 15) & 0x3Fu)]
                    | DesSkb[448 + (((d >> 21) & 0x0Fu) | ((d >> 22) & 0x30u))];
                uint t2 = (t << 16) | (s & 0xFFFFu);
                keyData[i * 2] = (t2 << 2) | (t2 >> 30);
                t2 = (s >> 16) | (t & 0xFFFF0000u);
                keyData[i * 2 + 1] = (t2 << 6) | (t2 >> 26);
            }
        }
    }

    private static void HalfPermuteOp(ref uint a, int n, uint mask)
    {
        // Source passes DWord(-2), so its unsigned (16 - n) is 18.
        uint t = ((a << n) ^ a) & mask;
        a ^= t ^ (t >> n);
    }

    private static void PermuteOp(ref uint a, ref uint b, int n, uint mask)
    {
        uint t = ((a >> n) ^ b) & mask;
        b ^= t;
        a ^= t << n;
    }

    private static readonly uint[] DesSkb =
    [
        0x00000000u, 0x00000010u, 0x20000000u, 0x20000010u, 0x00010000u, 0x00010010u, 0x20010000u, 0x20010010u,
        0x00000800u, 0x00000810u, 0x20000800u, 0x20000810u, 0x00010800u, 0x00010810u, 0x20010800u, 0x20010810u,
        0x00000020u, 0x00000030u, 0x20000020u, 0x20000030u, 0x00010020u, 0x00010030u, 0x20010020u, 0x20010030u,
        0x00000820u, 0x00000830u, 0x20000820u, 0x20000830u, 0x00010820u, 0x00010830u, 0x20010820u, 0x20010830u,
        0x00080000u, 0x00080010u, 0x20080000u, 0x20080010u, 0x00090000u, 0x00090010u, 0x20090000u, 0x20090010u,
        0x00080800u, 0x00080810u, 0x20080800u, 0x20080810u, 0x00090800u, 0x00090810u, 0x20090800u, 0x20090810u,
        0x00080020u, 0x00080030u, 0x20080020u, 0x20080030u, 0x00090020u, 0x00090030u, 0x20090020u, 0x20090030u,
        0x00080820u, 0x00080830u, 0x20080820u, 0x20080830u, 0x00090820u, 0x00090830u, 0x20090820u, 0x20090830u,
        0x00000000u, 0x02000000u, 0x00002000u, 0x02002000u, 0x00200000u, 0x02200000u, 0x00202000u, 0x02202000u,
        0x00000004u, 0x02000004u, 0x00002004u, 0x02002004u, 0x00200004u, 0x02200004u, 0x00202004u, 0x02202004u,
        0x00000400u, 0x02000400u, 0x00002400u, 0x02002400u, 0x00200400u, 0x02200400u, 0x00202400u, 0x02202400u,
        0x00000404u, 0x02000404u, 0x00002404u, 0x02002404u, 0x00200404u, 0x02200404u, 0x00202404u, 0x02202404u,
        0x10000000u, 0x12000000u, 0x10002000u, 0x12002000u, 0x10200000u, 0x12200000u, 0x10202000u, 0x12202000u,
        0x10000004u, 0x12000004u, 0x10002004u, 0x12002004u, 0x10200004u, 0x12200004u, 0x10202004u, 0x12202004u,
        0x10000400u, 0x12000400u, 0x10002400u, 0x12002400u, 0x10200400u, 0x12200400u, 0x10202400u, 0x12202400u,
        0x10000404u, 0x12000404u, 0x10002404u, 0x12002404u, 0x10200404u, 0x12200404u, 0x10202404u, 0x12202404u,
        0x00000000u, 0x00000001u, 0x00040000u, 0x00040001u, 0x01000000u, 0x01000001u, 0x01040000u, 0x01040001u,
        0x00000002u, 0x00000003u, 0x00040002u, 0x00040003u, 0x01000002u, 0x01000003u, 0x01040002u, 0x01040003u,
        0x00000200u, 0x00000201u, 0x00040200u, 0x00040201u, 0x01000200u, 0x01000201u, 0x01040200u, 0x01040201u,
        0x00000202u, 0x00000203u, 0x00040202u, 0x00040203u, 0x01000202u, 0x01000203u, 0x01040202u, 0x01040203u,
        0x08000000u, 0x08000001u, 0x08040000u, 0x08040001u, 0x09000000u, 0x09000001u, 0x09040000u, 0x09040001u,
        0x08000002u, 0x08000003u, 0x08040002u, 0x08040003u, 0x09000002u, 0x09000003u, 0x09040002u, 0x09040003u,
        0x08000200u, 0x08000201u, 0x08040200u, 0x08040201u, 0x09000200u, 0x09000201u, 0x09040200u, 0x09040201u,
        0x08000202u, 0x08000203u, 0x08040202u, 0x08040203u, 0x09000202u, 0x09000203u, 0x09040202u, 0x09040203u,
        0x00000000u, 0x00100000u, 0x00000100u, 0x00100100u, 0x00000008u, 0x00100008u, 0x00000108u, 0x00100108u,
        0x00001000u, 0x00101000u, 0x00001100u, 0x00101100u, 0x00001008u, 0x00101008u, 0x00001108u, 0x00101108u,
        0x04000000u, 0x04100000u, 0x04000100u, 0x04100100u, 0x04000008u, 0x04100008u, 0x04000108u, 0x04100108u,
        0x04001000u, 0x04101000u, 0x04001100u, 0x04101100u, 0x04001008u, 0x04101008u, 0x04001108u, 0x04101108u,
        0x00020000u, 0x00120000u, 0x00020100u, 0x00120100u, 0x00020008u, 0x00120008u, 0x00020108u, 0x00120108u,
        0x00021000u, 0x00121000u, 0x00021100u, 0x00121100u, 0x00021008u, 0x00121008u, 0x00021108u, 0x00121108u,
        0x04020000u, 0x04120000u, 0x04020100u, 0x04120100u, 0x04020008u, 0x04120008u, 0x04020108u, 0x04120108u,
        0x04021000u, 0x04121000u, 0x04021100u, 0x04121100u, 0x04021008u, 0x04121008u, 0x04021108u, 0x04121108u,
        0x00000000u, 0x10000000u, 0x00010000u, 0x10010000u, 0x00000004u, 0x10000004u, 0x00010004u, 0x10010004u,
        0x20000000u, 0x30000000u, 0x20010000u, 0x30010000u, 0x20000004u, 0x30000004u, 0x20010004u, 0x30010004u,
        0x00100000u, 0x10100000u, 0x00110000u, 0x10110000u, 0x00100004u, 0x10100004u, 0x00110004u, 0x10110004u,
        0x20100000u, 0x30100000u, 0x20110000u, 0x30110000u, 0x20100004u, 0x30100004u, 0x20110004u, 0x30110004u,
        0x00001000u, 0x10001000u, 0x00011000u, 0x10011000u, 0x00001004u, 0x10001004u, 0x00011004u, 0x10011004u,
        0x20001000u, 0x30001000u, 0x20011000u, 0x30011000u, 0x20001004u, 0x30001004u, 0x20011004u, 0x30011004u,
        0x00101000u, 0x10101000u, 0x00111000u, 0x10111000u, 0x00101004u, 0x10101004u, 0x00111004u, 0x10111004u,
        0x20101000u, 0x30101000u, 0x20111000u, 0x30111000u, 0x20101004u, 0x30101004u, 0x20111004u, 0x30111004u,
        0x00000000u, 0x08000000u, 0x00000008u, 0x08000008u, 0x00000400u, 0x08000400u, 0x00000408u, 0x08000408u,
        0x00020000u, 0x08020000u, 0x00020008u, 0x08020008u, 0x00020400u, 0x08020400u, 0x00020408u, 0x08020408u,
        0x00000001u, 0x08000001u, 0x00000009u, 0x08000009u, 0x00000401u, 0x08000401u, 0x00000409u, 0x08000409u,
        0x00020001u, 0x08020001u, 0x00020009u, 0x08020009u, 0x00020401u, 0x08020401u, 0x00020409u, 0x08020409u,
        0x02000000u, 0x0A000000u, 0x02000008u, 0x0A000008u, 0x02000400u, 0x0A000400u, 0x02000408u, 0x0A000408u,
        0x02020000u, 0x0A020000u, 0x02020008u, 0x0A020008u, 0x02020400u, 0x0A020400u, 0x02020408u, 0x0A020408u,
        0x02000001u, 0x0A000001u, 0x02000009u, 0x0A000009u, 0x02000401u, 0x0A000401u, 0x02000409u, 0x0A000409u,
        0x02020001u, 0x0A020001u, 0x02020009u, 0x0A020009u, 0x02020401u, 0x0A020401u, 0x02020409u, 0x0A020409u,
        0x00000000u, 0x00000100u, 0x00080000u, 0x00080100u, 0x01000000u, 0x01000100u, 0x01080000u, 0x01080100u,
        0x00000010u, 0x00000110u, 0x00080010u, 0x00080110u, 0x01000010u, 0x01000110u, 0x01080010u, 0x01080110u,
        0x00200000u, 0x00200100u, 0x00280000u, 0x00280100u, 0x01200000u, 0x01200100u, 0x01280000u, 0x01280100u,
        0x00200010u, 0x00200110u, 0x00280010u, 0x00280110u, 0x01200010u, 0x01200110u, 0x01280010u, 0x01280110u,
        0x00000200u, 0x00000300u, 0x00080200u, 0x00080300u, 0x01000200u, 0x01000300u, 0x01080200u, 0x01080300u,
        0x00000210u, 0x00000310u, 0x00080210u, 0x00080310u, 0x01000210u, 0x01000310u, 0x01080210u, 0x01080310u,
        0x00200200u, 0x00200300u, 0x00280200u, 0x00280300u, 0x01200200u, 0x01200300u, 0x01280200u, 0x01280300u,
        0x00200210u, 0x00200310u, 0x00280210u, 0x00280310u, 0x01200210u, 0x01200310u, 0x01280210u, 0x01280310u,
        0x00000000u, 0x04000000u, 0x00040000u, 0x04040000u, 0x00000002u, 0x04000002u, 0x00040002u, 0x04040002u,
        0x00002000u, 0x04002000u, 0x00042000u, 0x04042000u, 0x00002002u, 0x04002002u, 0x00042002u, 0x04042002u,
        0x00000020u, 0x04000020u, 0x00040020u, 0x04040020u, 0x00000022u, 0x04000022u, 0x00040022u, 0x04040022u,
        0x00002020u, 0x04002020u, 0x00042020u, 0x04042020u, 0x00002022u, 0x04002022u, 0x00042022u, 0x04042022u,
        0x00000800u, 0x04000800u, 0x00040800u, 0x04040800u, 0x00000802u, 0x04000802u, 0x00040802u, 0x04040802u,
        0x00002800u, 0x04002800u, 0x00042800u, 0x04042800u, 0x00002802u, 0x04002802u, 0x00042802u, 0x04042802u,
        0x00000820u, 0x04000820u, 0x00040820u, 0x04040820u, 0x00000822u, 0x04000822u, 0x00040822u, 0x04040822u,
        0x00002820u, 0x04002820u, 0x00042820u, 0x04042820u, 0x00002822u, 0x04002822u, 0x00042822u, 0x04042822u
    ];

    private static readonly uint[] DesSpTrans =
    [
        0x02080800u, 0x00080000u, 0x02000002u, 0x02080802u, 0x02000000u, 0x00080802u, 0x00080002u, 0x02000002u,
        0x00080802u, 0x02080800u, 0x02080000u, 0x00000802u, 0x02000802u, 0x02000000u, 0x00000000u, 0x00080002u,
        0x00080000u, 0x00000002u, 0x02000800u, 0x00080800u, 0x02080802u, 0x02080000u, 0x00000802u, 0x02000800u,
        0x00000002u, 0x00000800u, 0x00080800u, 0x02080002u, 0x00000800u, 0x02000802u, 0x02080002u, 0x00000000u,
        0x00000000u, 0x02080802u, 0x02000800u, 0x00080002u, 0x02080800u, 0x00080000u, 0x00000802u, 0x02000800u,
        0x02080002u, 0x00000800u, 0x00080800u, 0x02000002u, 0x00080802u, 0x00000002u, 0x02000002u, 0x02080000u,
        0x02080802u, 0x00080800u, 0x02080000u, 0x02000802u, 0x02000000u, 0x00000802u, 0x00080002u, 0x00000000u,
        0x00080000u, 0x02000000u, 0x02000802u, 0x02080800u, 0x00000002u, 0x02080002u, 0x00000800u, 0x00080802u,
        0x40108010u, 0x00000000u, 0x00108000u, 0x40100000u, 0x40000010u, 0x00008010u, 0x40008000u, 0x00108000u,
        0x00008000u, 0x40100010u, 0x00000010u, 0x40008000u, 0x00100010u, 0x40108000u, 0x40100000u, 0x00000010u,
        0x00100000u, 0x40008010u, 0x40100010u, 0x00008000u, 0x00108010u, 0x40000000u, 0x00000000u, 0x00100010u,
        0x40008010u, 0x00108010u, 0x40108000u, 0x40000010u, 0x40000000u, 0x00100000u, 0x00008010u, 0x40108010u,
        0x00100010u, 0x40108000u, 0x40008000u, 0x00108010u, 0x40108010u, 0x00100010u, 0x40000010u, 0x00000000u,
        0x40000000u, 0x00008010u, 0x00100000u, 0x40100010u, 0x00008000u, 0x40000000u, 0x00108010u, 0x40008010u,
        0x40108000u, 0x00008000u, 0x00000000u, 0x40000010u, 0x00000010u, 0x40108010u, 0x00108000u, 0x40100000u,
        0x40100010u, 0x00100000u, 0x00008010u, 0x40008000u, 0x40008010u, 0x00000010u, 0x40100000u, 0x00108000u,
        0x04000001u, 0x04040100u, 0x00000100u, 0x04000101u, 0x00040001u, 0x04000000u, 0x04000101u, 0x00040100u,
        0x04000100u, 0x00040000u, 0x04040000u, 0x00000001u, 0x04040101u, 0x00000101u, 0x00000001u, 0x04040001u,
        0x00000000u, 0x00040001u, 0x04040100u, 0x00000100u, 0x00000101u, 0x04040101u, 0x00040000u, 0x04000001u,
        0x04040001u, 0x04000100u, 0x00040101u, 0x04040000u, 0x00040100u, 0x00000000u, 0x04000000u, 0x00040101u,
        0x04040100u, 0x00000100u, 0x00000001u, 0x00040000u, 0x00000101u, 0x00040001u, 0x04040000u, 0x04000101u,
        0x00000000u, 0x04040100u, 0x00040100u, 0x04040001u, 0x00040001u, 0x04000000u, 0x04040101u, 0x00000001u,
        0x00040101u, 0x04000001u, 0x04000000u, 0x04040101u, 0x00040000u, 0x04000100u, 0x04000101u, 0x00040100u,
        0x04000100u, 0x00000000u, 0x04040001u, 0x00000101u, 0x04000001u, 0x00040101u, 0x00000100u, 0x04040000u,
        0x00401008u, 0x10001000u, 0x00000008u, 0x10401008u, 0x00000000u, 0x10400000u, 0x10001008u, 0x00400008u,
        0x10401000u, 0x10000008u, 0x10000000u, 0x00001008u, 0x10000008u, 0x00401008u, 0x00400000u, 0x10000000u,
        0x10400008u, 0x00401000u, 0x00001000u, 0x00000008u, 0x00401000u, 0x10001008u, 0x10400000u, 0x00001000u,
        0x00001008u, 0x00000000u, 0x00400008u, 0x10401000u, 0x10001000u, 0x10400008u, 0x10401008u, 0x00400000u,
        0x10400008u, 0x00001008u, 0x00400000u, 0x10000008u, 0x00401000u, 0x10001000u, 0x00000008u, 0x10400000u,
        0x10001008u, 0x00000000u, 0x00001000u, 0x00400008u, 0x00000000u, 0x10400008u, 0x10401000u, 0x00001000u,
        0x10000000u, 0x10401008u, 0x00401008u, 0x00400000u, 0x10401008u, 0x00000008u, 0x10001000u, 0x00401008u,
        0x00400008u, 0x00401000u, 0x10400000u, 0x10001008u, 0x00001008u, 0x10000000u, 0x10000008u, 0x10401000u,
        0x08000000u, 0x00010000u, 0x00000400u, 0x08010420u, 0x08010020u, 0x08000400u, 0x00010420u, 0x08010000u,
        0x00010000u, 0x00000020u, 0x08000020u, 0x00010400u, 0x08000420u, 0x08010020u, 0x08010400u, 0x00000000u,
        0x00010400u, 0x08000000u, 0x00010020u, 0x00000420u, 0x08000400u, 0x00010420u, 0x00000000u, 0x08000020u,
        0x00000020u, 0x08000420u, 0x08010420u, 0x00010020u, 0x08010000u, 0x00000400u, 0x00000420u, 0x08010400u,
        0x08010400u, 0x08000420u, 0x00010020u, 0x08010000u, 0x00010000u, 0x00000020u, 0x08000020u, 0x08000400u,
        0x08000000u, 0x00010400u, 0x08010420u, 0x00000000u, 0x00010420u, 0x08000000u, 0x00000400u, 0x00010020u,
        0x08000420u, 0x00000400u, 0x00000000u, 0x08010420u, 0x08010020u, 0x08010400u, 0x00000420u, 0x00010000u,
        0x00010400u, 0x08010020u, 0x08000400u, 0x00000420u, 0x00000020u, 0x00010420u, 0x08010000u, 0x08000020u,
        0x80000040u, 0x00200040u, 0x00000000u, 0x80202000u, 0x00200040u, 0x00002000u, 0x80002040u, 0x00200000u,
        0x00002040u, 0x80202040u, 0x00202000u, 0x80000000u, 0x80002000u, 0x80000040u, 0x80200000u, 0x00202040u,
        0x00200000u, 0x80002040u, 0x80200040u, 0x00000000u, 0x00002000u, 0x00000040u, 0x80202000u, 0x80200040u,
        0x80202040u, 0x80200000u, 0x80000000u, 0x00002040u, 0x00000040u, 0x00202000u, 0x00202040u, 0x80002000u,
        0x00002040u, 0x80000000u, 0x80002000u, 0x00202040u, 0x80202000u, 0x00200040u, 0x00000000u, 0x80002000u,
        0x80000000u, 0x00002000u, 0x80200040u, 0x00200000u, 0x00200040u, 0x80202040u, 0x00202000u, 0x00000040u,
        0x80202040u, 0x00202000u, 0x00200000u, 0x80002040u, 0x80000040u, 0x80200000u, 0x00202040u, 0x00000000u,
        0x00002000u, 0x80000040u, 0x80002040u, 0x80202000u, 0x80200000u, 0x00002040u, 0x00000040u, 0x80200040u,
        0x00004000u, 0x00000200u, 0x01000200u, 0x01000004u, 0x01004204u, 0x00004004u, 0x00004200u, 0x00000000u,
        0x01000000u, 0x01000204u, 0x00000204u, 0x01004000u, 0x00000004u, 0x01004200u, 0x01004000u, 0x00000204u,
        0x01000204u, 0x00004000u, 0x00004004u, 0x01004204u, 0x00000000u, 0x01000200u, 0x01000004u, 0x00004200u,
        0x01004004u, 0x00004204u, 0x01004200u, 0x00000004u, 0x00004204u, 0x01004004u, 0x00000200u, 0x01000000u,
        0x00004204u, 0x01004000u, 0x01004004u, 0x00000204u, 0x00004000u, 0x00000200u, 0x01000000u, 0x01004004u,
        0x01000204u, 0x00004204u, 0x00004200u, 0x00000000u, 0x00000200u, 0x01000004u, 0x00000004u, 0x01000200u,
        0x00000000u, 0x01000204u, 0x01000200u, 0x00004200u, 0x00000204u, 0x00004000u, 0x01004204u, 0x01000000u,
        0x01004200u, 0x00000004u, 0x00004004u, 0x01004204u, 0x01000004u, 0x01004200u, 0x01004000u, 0x00004004u,
        0x20800080u, 0x20820000u, 0x00020080u, 0x00000000u, 0x20020000u, 0x00800080u, 0x20800000u, 0x20820080u,
        0x00000080u, 0x20000000u, 0x00820000u, 0x00020080u, 0x00820080u, 0x20020080u, 0x20000080u, 0x20800000u,
        0x00020000u, 0x00820080u, 0x00800080u, 0x20020000u, 0x20820080u, 0x20000080u, 0x00000000u, 0x00820000u,
        0x20000000u, 0x00800000u, 0x20020080u, 0x20800080u, 0x00800000u, 0x00020000u, 0x20820000u, 0x00000080u,
        0x00800000u, 0x00020000u, 0x20000080u, 0x20820080u, 0x00020080u, 0x20000000u, 0x00000000u, 0x00820000u,
        0x20800080u, 0x20020080u, 0x20020000u, 0x00800080u, 0x20820000u, 0x00000080u, 0x00800080u, 0x20020000u,
        0x20820080u, 0x00800000u, 0x20800000u, 0x20000080u, 0x00820000u, 0x00020080u, 0x20020080u, 0x20800000u,
        0x00000080u, 0x20820000u, 0x00820080u, 0x00000000u, 0x20000000u, 0x20800080u, 0x00020000u, 0x00820080u
    ];

    private static readonly uint[] CrcTable =
    [
        // Standard reflected CRC-32 lookup values used by the Delphi unit.
        0x00000000, 0x77073096, 0xEE0E612C, 0x990951BA, 0x076DC419, 0x706AF48F, 0xE963A535, 0x9E6495A3,
        0x0EDB8832, 0x79DCB8A4, 0xE0D5E91E, 0x97D2D988, 0x09B64C2B, 0x7EB17CBD, 0xE7B82D07, 0x90BF1D91,
        0x1DB71064, 0x6AB020F2, 0xF3B97148, 0x84BE41DE, 0x1ADAD47D, 0x6DDDE4EB, 0xF4D4B551, 0x83D385C7,
        0x136C9856, 0x646BA8C0, 0xFD62F97A, 0x8A65C9EC, 0x14015C4F, 0x63066CD9, 0xFA0F3D63, 0x8D080DF5,
        0x3B6E20C8, 0x4C69105E, 0xD56041E4, 0xA2677172, 0x3C03E4D1, 0x4B04D447, 0xD20D85FD, 0xA50AB56B,
        0x35B5A8FA, 0x42B2986C, 0xDBBBC9D6, 0xACBCF940, 0x32D86CE3, 0x45DF5C75, 0xDCD60DCF, 0xABD13D59,
        0x26D930AC, 0x51DE003A, 0xC8D75180, 0xBFD06116, 0x21B4F4B5, 0x56B3C423, 0xCFBA9599, 0xB8BDA50F,
        0x2802B89E, 0x5F058808, 0xC60CD9B2, 0xB10BE924, 0x2F6F7C87, 0x58684C11, 0xC1611DAB, 0xB6662D3D,
        0x76DC4190, 0x01DB7106, 0x98D220BC, 0xEFD5102A, 0x71B18589, 0x06B6B51F, 0x9FBFE4A5, 0xE8B8D433,
        0x7807C9A2, 0x0F00F934, 0x9609A88E, 0xE10E9818, 0x7F6A0DBB, 0x086D3D2D, 0x91646C97, 0xE6635C01,
        0x6B6B51F4, 0x1C6C6162, 0x856530D8, 0xF262004E, 0x6C0695ED, 0x1B01A57B, 0x8208F4C1, 0xF50FC457,
        0x65B0D9C6, 0x12B7E950, 0x8BBEB8EA, 0xFCB9887C, 0x62DD1DDF, 0x15DA2D49, 0x8CD37CF3, 0xFBD44C65,
        0x4DB26158, 0x3AB551CE, 0xA3BC0074, 0xD4BB30E2, 0x4ADFA541, 0x3DD895D7, 0xA4D1C46D, 0xD3D6F4FB,
        0x4369E96A, 0x346ED9FC, 0xAD678846, 0xDA60B8D0, 0x44042D73, 0x33031DE5, 0xAA0A4C5F, 0xDD0D7CC9,
        0x5005713C, 0x270241AA, 0xBE0B1010, 0xC90C2086, 0x5768B525, 0x206F85B3, 0xB966D409, 0xCE61E49F,
        0x5EDEF90E, 0x29D9C998, 0xB0D09822, 0xC7D7A8B4, 0x59B33D17, 0x2EB40D81, 0xB7BD5C3B, 0xC0BA6CAD,
        0xEDB88320, 0x9ABFB3B6, 0x03B6E20C, 0x74B1D29A, 0xEAD54739, 0x9DD277AF, 0x04DB2615, 0x73DC1683,
        0xE3630B12, 0x94643B84, 0x0D6D6A3E, 0x7A6A5AA8, 0xE40ECF0B, 0x9309FF9D, 0x0A00AE27, 0x7D079EB1,
        0xF00F9344, 0x8708A3D2, 0x1E01F268, 0x6906C2FE, 0xF762575D, 0x806567CB, 0x196C3671, 0x6E6B06E7,
        0xFED41B76, 0x89D32BE0, 0x10DA7A5A, 0x67DD4ACC, 0xF9B9DF6F, 0x8EBEEFF9, 0x17B7BE43, 0x60B08ED5,
        0xD6D6A3E8, 0xA1D1937E, 0x38D8C2C4, 0x4FDFF252, 0xD1BB67F1, 0xA6BC5767, 0x3FB506DD, 0x48B2364B,
        0xD80D2BDA, 0xAF0A1B4C, 0x36034AF6, 0x41047A60, 0xDF60EFC3, 0xA867DF55, 0x316E8EEF, 0x4669BE79,
        0xCB61B38C, 0xBC66831A, 0x256FD2A0, 0x5268E236, 0xCC0C7795, 0xBB0B4703, 0x220216B9, 0x5505262F,
        0xC5BA3BBE, 0xB2BD0B28, 0x2BB45A92, 0x5CB36A04, 0xC2D7FFA7, 0xB5D0CF31, 0x2CD99E8B, 0x5BDEAE1D,
        0x9B64C2B0, 0xEC63F226, 0x756AA39C, 0x026D930A, 0x9C0906A9, 0xEB0E363F, 0x72076785, 0x05005713,
        0x95BF4A82, 0xE2B87A14, 0x7BB12BAE, 0x0CB61B38, 0x92D28E9B, 0xE5D5BE0D, 0x7CDCEFB7, 0x0BDBDF21,
        0x86D3D2D4, 0xF1D4E242, 0x68DDB3F8, 0x1FDA836E, 0x81BE16CD, 0xF6B9265B, 0x6FB077E1, 0x18B74777,
        0x88085AE6, 0xFF0F6A70, 0x66063BCA, 0x11010B5C, 0x8F659EFF, 0xF862AE69, 0x616BFFD3, 0x166CCF45,
        0xA00AE278, 0xD70DD2EE, 0x4E048354, 0x3903B3C2, 0xA7672661, 0xD06016F7, 0x4969474D, 0x3E6E77DB,
        0xAED16A4A, 0xD9D65ADC, 0x40DF0B66, 0x37D83BF0, 0xA9BCAE53, 0xDEBB9EC5, 0x47B2CF7F, 0x30B5FFE9,
        0xBDBDF21C, 0xCABAC28A, 0x53B39330, 0x24B4A3A6, 0xBAD03605, 0xCDD70693, 0x54DE5729, 0x23D967BF,
        0xB3667A2E, 0xC4614AB8, 0x5D681B02, 0x2A6F2B94, 0xB40BBE37, 0xC30C8EA1, 0x5A05DF1B, 0x2D02EF8D
    ];


}
