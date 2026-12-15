using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Isolated protocol helper extracted from RunGateUtils.pas. The source unit
/// also owns the RunGate IOCP server/runtime; that lifecycle is not represented
/// by this behavior slice.
/// </summary>
public static class RunGateRegistrationCheck
{
    /// <summary>
    /// Computes the SM_CHECK_RUNGATE2 response from two 32-bit challenge words.
    /// The 16-byte input is little endian: (x xor y), x, (x or y), y.
    /// This intentionally mirrors the Delphi operations, including shifts that
    /// differ from their adjacent comments.
    /// </summary>
    public static uint ComputeResponse(uint data1, uint data2)
    {
        Span<byte> input = stackalloc byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(input, data1 ^ data2);
        BinaryPrimitives.WriteUInt32LittleEndian(input[4..], data1);
        BinaryPrimitives.WriteUInt32LittleEndian(input[8..], data1 | data2);
        BinaryPrimitives.WriteUInt32LittleEndian(input[12..], data2);

        unchecked
        {
            uint a = 0x68F4CE4E;
            uint b = 0x31A0C38B;
            uint c = 0x071C5DEF;
            int offset = 0;
            int remaining = input.Length;

            while (remaining >= 12)
            {
                a += BinaryPrimitives.ReadUInt32LittleEndian(input[offset..]);
                b += BinaryPrimitives.ReadUInt32LittleEndian(input[(offset + 4)..]);
                c += BinaryPrimitives.ReadUInt32LittleEndian(input[(offset + 8)..]);

                a -= b; a -= c; a ^= c >> 13;
                b -= c; b -= a; b ^= a << 8;
                c -= a; c -= b; c ^= b >> 15;
                a -= b; a -= c; a ^= c >> 9;
                b -= c; b -= a; b ^= a << 7;
                c -= a; c -= b; c ^= b >> 5;
                a -= b; a -= c; a ^= c >> 3;
                b -= c; b -= a; b ^= a << 10;
                c -= a; c -= b; c ^= b >> 12;

                offset += 12;
                remaining -= 12;
            }

            c += (uint)input.Length;

            if (remaining >= 11) c += (uint)input[offset + 10] << 24;
            if (remaining >= 10) c += (uint)input[offset + 9] << 16;
            if (remaining >= 9) c += (uint)input[offset + 8] << 8;

            if (remaining >= 8) b += (uint)input[offset + 7] << 24;
            if (remaining >= 7) b += (uint)input[offset + 6] << 16;
            if (remaining >= 6) b += (uint)input[offset + 5] << 8;
            if (remaining >= 5) b += input[offset + 4];

            if (remaining >= 4) a += (uint)input[offset + 3] << 24;
            if (remaining >= 3) a += (uint)input[offset + 2] << 16;
            if (remaining >= 2) a += (uint)input[offset + 1] << 8;
            if (remaining >= 1) a += input[offset];

            a -= b; a -= c; a ^= c >> 13;
            b -= c; b -= a; b ^= a << 8;
            c -= a; c -= b; c ^= b >> 15;
            a -= b; a -= c; a ^= c >> 11;
            b -= c; b -= a; b ^= a << 16;
            c -= a; c -= b; c ^= b << 12;
            a -= b; a -= c; a ^= c >> 7;
            b -= c; b -= a; b ^= a << 9;
            c -= a; c -= b; c ^= b >> 7;

            return c;
        }
    }
}
