using System.Buffers.Binary;
using System.IO.Compression;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Managed port of the LoginGate EDcode wire codec. Byte arrays represent Delphi AnsiString
/// values, so callers must keep using the legacy code page at the string boundary.
/// </summary>
public static class EDcode
{
    /// <summary>The packed 16-byte protocol record (Int64 followed by four little-endian words).</summary>
    public readonly record struct DefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series);

    public static int GetEncodeSize(int inputSize)
    {
        if (inputSize < 0) throw new ArgumentOutOfRangeException(nameof(inputSize));
        return checked((inputSize * 4 + 2) / 3);
    }

    public static int GetDecodeSize(int inputSize)
    {
        if (inputSize < 0) throw new ArgumentOutOfRangeException(nameof(inputSize));
        return checked(inputSize * 3 / 4);
    }

    /// <summary>Default LoginGate implementation selects the N codec.</summary>
    public static byte[] Encode6BitBuf(ReadOnlySpan<byte> source) => Encode6BitBufN(source);
    public static byte[] Decode6BitBuf(ReadOnlySpan<byte> source) => Decode6BitBufN(source);

    public static byte[] Encode6BitBufN(ReadOnlySpan<byte> source)
    {
        var result = new byte[GetEncodeSize(source.Length)];
        var carry = 0;
        var carryBits = 0;
        var output = 0;
        foreach (var value in source)
        {
            var sextet = (carry | (value >> (2 + carryBits))) & 0x3f;
            carry = ((value << (8 - (2 + carryBits))) >> 2) & 0x3f;
            carryBits += 2;
            result[output++] = (byte)(sextet + 0x3c);
            if (carryBits == 6)
            {
                result[output++] = (byte)(carry + 0x3c);
                carry = 0;
                carryBits = 0;
            }
        }
        if (carryBits > 0) result[output] = (byte)(carry + 0x3c);
        return result;
    }

    public static byte[] Decode6BitBufN(ReadOnlySpan<byte> source)
    {
        var result = new byte[GetDecodeSize(source.Length)];
        var carry = 0;
        var carryBits = 0;
        var output = 0;
        foreach (var encoded in source)
        {
            if (encoded < 0x3c || encoded >= 0x7c)
                return new byte[result.Length]; // Delphi clears the full destination on invalid input.
            var value = encoded - 0x3c;
            if (carryBits > 0)
            {
                if (output < result.Length)
                    result[output++] = (byte)(carry | (value >> (carryBits - 2)));
                carry = value << (8 - (carryBits - 2));
                carryBits -= 2;
            }
            else
            {
                carryBits = 6;
                carry = (value << 2) & 0xfc;
            }
        }
        return result;
    }

    // Explicit capacity overloads mirror the pointer-based Delphi entry points. They never
    // write beyond the supplied destination and preserve the source's truncation rule.
    public static int Encode6BitBuf(ReadOnlySpan<byte> source, Span<byte> destination)
        => Encode6BitInto(source, destination);
    public static int Decode6BitBuf(ReadOnlySpan<byte> source, Span<byte> destination)
        => Decode6BitInto(source, destination);

    public static int Encode6BitInto(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        var size = source.Length;
        if (GetEncodeSize(size) > destination.Length) size = GetDecodeSize(destination.Length);
        var count = GetEncodeSize(size);
        Encode6BitBufN(source[..size]).CopyTo(destination);
        return count;
    }

    public static int Decode6BitInto(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        var size = source.Length;
        if (GetDecodeSize(size) > destination.Length) size = GetEncodeSize(destination.Length);
        var encoded = source[..size];
        if (!IsValidEncoded(encoded))
        {
            destination.Clear();
            return 0;
        }
        var count = GetDecodeSize(size);
        Decode6BitBufN(encoded).AsSpan(0, Math.Min(count, destination.Length)).CopyTo(destination);
        return count;
    }

    private static bool IsValidEncoded(ReadOnlySpan<byte> source)
    {
        foreach (var value in source)
            if (value < 0x3c || value >= 0x7c) return false;
        return true;
    }

    public static DefaultMessage MakeDefaultMsg(ushort ident, long recog, ushort param, ushort tag, ushort series)
        => new(recog, ident, param, tag, series);

    public static byte[] EncodeMessage(DefaultMessage message)
    {
        Span<byte> packed = stackalloc byte[16];
        BinaryPrimitives.WriteInt64LittleEndian(packed, message.Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[8..], message.Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[10..], message.Param);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[12..], message.Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[14..], message.Series);
        return Encode6BitBuf(packed);
    }

    public static int EncodeMessage(DefaultMessage message, Span<byte> destination)
    {
        Span<byte> packed = stackalloc byte[16];
        BinaryPrimitives.WriteInt64LittleEndian(packed, message.Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[8..], message.Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[10..], message.Param);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[12..], message.Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(packed[14..], message.Series);
        return Encode6BitInto(packed, destination);
    }

    public static DefaultMessage DecodeMessage(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty) return default;
        Span<byte> packed = stackalloc byte[16];
        Decode6BitInto(source, packed);
        return new DefaultMessage(BinaryPrimitives.ReadInt64LittleEndian(packed),
            BinaryPrimitives.ReadUInt16LittleEndian(packed[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(packed[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(packed[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(packed[14..]));
    }

    public static byte[] EncodeString(ReadOnlySpan<byte> value) => Encode6BitBuf(value);
    public static byte[] EncodeBuffer(ReadOnlySpan<byte> value) => Encode6BitBuf(value);
    public static byte[] DecodeString(ReadOnlySpan<byte> value) => Decode6BitBuf(value);
    public static byte[] DecodeBuffer(ReadOnlySpan<byte> value) => Decode6BitBuf(value);
    public static int EncodeString(ReadOnlySpan<byte> value, Span<byte> destination) => Encode6BitInto(value, destination);
    public static int EncodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => Encode6BitInto(value, destination);
    public static int DecodeString(ReadOnlySpan<byte> value, Span<byte> destination) => Decode6BitInto(value, destination);
    public static int DecodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => Decode6BitInto(value, destination);

    public static byte[] EncodeStringK(ReadOnlySpan<byte> value) => EncodeString(value);
    public static byte[] DecodeStringK(ReadOnlySpan<byte> value) => DecodeString(value);
    public static byte[] ZEncodeString(ReadOnlySpan<byte> value) => EncodeString(value);
    public static byte[] ZEncodeBuffer(ReadOnlySpan<byte> value) => EncodeBuffer(value);
    public static byte[] ZDecodeString(ReadOnlySpan<byte> value) => DecodeString(value);
    public static byte[] ZDecodeBuffer(ReadOnlySpan<byte> value) => DecodeBuffer(value);

    public static byte[] ZLibEncodeString(ReadOnlySpan<byte> value) => Encode6BitBuf(Compress(value));
    public static byte[] ZLibEncodeBuffer(ReadOnlySpan<byte> value) => ZLibEncodeString(value);
    public static byte[] ZLibDecodeString(ReadOnlySpan<byte> value) => Decompress(Decode6BitBuf(value));
    public static byte[] ZLibDecodeBuffer(ReadOnlySpan<byte> value) => ZLibDecodeString(value);
    public static byte[] ZLibCompressString(ReadOnlySpan<byte> value) => Compress(value);
    public static byte[] ZLibCompressBuffer(ReadOnlySpan<byte> value) => Compress(value);
    public static byte[] ZLibDecompressString(ReadOnlySpan<byte> value) => Decompress(value);
    public static byte[] ZLibDecompressBuffer(ReadOnlySpan<byte> value) => Decompress(value);

    public static int ZLibEncodeString(ReadOnlySpan<byte> value, Span<byte> destination)
        => Encode6BitInto(Compress(value), destination);
    public static int ZLibEncodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination)
        => ZLibEncodeString(value, destination);
    public static int ZLibDecodeString(ReadOnlySpan<byte> value, Span<byte> destination)
        => CopyIfFits(Decompress(Decode6BitBuf(value)), destination);
    public static int ZLibDecodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination)
        => ZLibDecodeString(value, destination);
    public static int ZLibCompressString(ReadOnlySpan<byte> value, Span<byte> destination)
        => CopyIfFits(Compress(value), destination);
    public static int ZLibCompressBuffer(ReadOnlySpan<byte> value, Span<byte> destination)
        => ZLibCompressString(value, destination);
    public static int ZLibDecompressString(ReadOnlySpan<byte> value, Span<byte> destination)
        => CopyIfFits(Decompress(value), destination);
    public static int ZLibDecompressBuffer(ReadOnlySpan<byte> value, Span<byte> destination)
        => ZLibDecompressString(value, destination);

    private static int CopyIfFits(byte[] value, Span<byte> destination)
    {
        if (value.Length > destination.Length) return 0;
        value.CopyTo(destination);
        return value.Length;
    }

    private static byte[] Compress(ReadOnlySpan<byte> input)
    {
        if (input.IsEmpty) return Array.Empty<byte>();
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(input);
        return output.ToArray();
    }

    private static byte[] Decompress(ReadOnlySpan<byte> input)
    {
        if (input.IsEmpty) return Array.Empty<byte>();
        try
        {
            using var source = new MemoryStream(input.ToArray(), writable: false);
            using var zlib = new ZLibStream(source, CompressionMode.Decompress);
            using var output = new MemoryStream();
            zlib.CopyTo(output);
            return output.ToArray();
        }
        catch (InvalidDataException)
        {
            return Array.Empty<byte>();
        }
    }
}
