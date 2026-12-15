using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of the active (EDCODEBEIJING=0) Common/EDcode.pas codec.
/// The default Delphi build selects the N six-bit codec. Encoded bytes are
/// values 0x3c..0x7b, so callers handling AnsiString should use the byte APIs or
/// configure <see cref="LegacyEncoding"/> to match the Delphi build's code page.
/// C/S table-mask variants are compile-time alternatives and are not selected by
/// this unit's checked-in EDCODEBEIJING setting.
/// </summary>
public static class EDcode
{
    public const int EDCODEBEIJING = 0;
    private static Encoding _legacyEncoding = Encoding.Latin1;

    /// <summary>Encoding used by string overloads; defaults to a reversible byte mapping.</summary>
    public static Encoding LegacyEncoding
    {
        get => _legacyEncoding;
        set => _legacyEncoding = value ?? throw new ArgumentNullException(nameof(value));
    }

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

    /// <summary>Checked-in Common/EDcode.pas dispatch selects Encode6BitBuf_N.</summary>
    public static int Encode6BitBuf(ReadOnlySpan<byte> source, Span<byte> destination) =>
        Encode6BitBufN(source, destination);

    /// <summary>Checked-in Common/EDcode.pas dispatch selects Decode6BitBuf_N.</summary>
    public static int Decode6BitBuf(ReadOnlySpan<byte> source, Span<byte> destination) =>
        Decode6BitBufN(source, destination);

    public static int Encode6BitBufN(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        int sourceLength = source.Length;
        if (GetEncodeSize(sourceLength) > destination.Length)
            sourceLength = Math.Min(sourceLength, GetDecodeSize(destination.Length));

        byte surplusValue = 0;
        int surplusCount = 0;
        int output = 0;
        for (int i = 0; i < sourceLength; i++)
        {
            byte value = source[i];
            byte current = (byte)((surplusValue | (value >> (2 + surplusCount))) & 0x3f);
            surplusValue = (byte)(((value << (8 - (2 + surplusCount))) >> 2) & 0x3f);
            surplusCount += 2;
            if (output >= destination.Length) return output;
            destination[output++] = (byte)(current + 0x3c);

            if (surplusCount == 6)
            {
                if (output >= destination.Length) return output;
                destination[output++] = (byte)(surplusValue + 0x3c);
                surplusValue = 0;
                surplusCount = 0;
            }
        }

        if (surplusCount > 0 && output < destination.Length)
            destination[output++] = (byte)(surplusValue + 0x3c);
        return GetEncodeSize(sourceLength);
    }

    public static int Decode6BitBufN(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        int sourceLength = source.Length;
        if (GetDecodeSize(sourceLength) > destination.Length)
            sourceLength = Math.Min(sourceLength, GetEncodeSize(destination.Length));

        byte surplusValue = 0;
        int surplusCount = 0;
        int output = 0;
        for (int i = 0; i < sourceLength; i++)
        {
            byte encoded = source[i];
            if (encoded < 0x3c || encoded >= 0x7c)
            {
                destination.Clear(); // Delphi FillChar(Dest, DestLen, 0), then returns 0.
                return 0;
            }

            byte value = (byte)(encoded - 0x3c);
            if (surplusCount > 0)
            {
                if (output < destination.Length)
                    destination[output++] = (byte)(surplusValue | (value >> (surplusCount - 2)));
                surplusValue = (byte)(value << (8 - (surplusCount - 2)));
                surplusCount -= 2;
            }
            else
            {
                surplusCount = 6;
                surplusValue = (byte)((value << 2) & 0xfc);
            }
        }

        return GetDecodeSize(sourceLength);
    }

    public static byte[] Encode6BitBuf(ReadOnlySpan<byte> source)
    {
        byte[] result = new byte[GetEncodeSize(source.Length)];
        int written = Encode6BitBuf(source, result);
        return written == result.Length ? result : result.AsSpan(0, written).ToArray();
    }

    public static byte[] Decode6BitBuf(ReadOnlySpan<byte> source)
    {
        byte[] result = new byte[GetDecodeSize(source.Length)];
        int written = Decode6BitBuf(source, result);
        return written == result.Length ? result : result.AsSpan(0, Math.Max(0, written)).ToArray();
    }

    public static DefaultMessage MakeDefaultMsg(ushort ident, long recog, ushort param, ushort tag, ushort series) =>
        new(recog, ident, param, tag, series);

    /// <summary>Delphi TDefaultMessage: Int64 Recog followed by four little-endian Words (16 bytes).</summary>
    public static byte[] EncodeMessage(DefaultMessage message)
    {
        Span<byte> raw = stackalloc byte[DefaultMessage.Size];
        message.WriteTo(raw);
        return Encode6BitBuf(raw);
    }

    public static int EncodeMessage(DefaultMessage message, Span<byte> destination)
    {
        Span<byte> raw = stackalloc byte[DefaultMessage.Size];
        message.WriteTo(raw);
        return Encode6BitBuf(raw, destination);
    }

    public static DefaultMessage DecodeMessage(ReadOnlySpan<byte> encoded)
    {
        Span<byte> raw = stackalloc byte[DefaultMessage.Size];
        int count = Decode6BitBuf(encoded, raw);
        if (count < DefaultMessage.Size) return default;
        return DefaultMessage.ReadFrom(raw);
    }

    public static byte[] EncodeString(ReadOnlySpan<byte> source) => Encode6BitBuf(source);
    public static int EncodeString(ReadOnlySpan<byte> source, Span<byte> destination) =>
        source.IsEmpty ? 0 : Encode6BitBuf(source, destination);
    public static byte[] EncodeBuffer(ReadOnlySpan<byte> source) => Encode6BitBuf(source);
    public static int EncodeBuffer(ReadOnlySpan<byte> source, Span<byte> destination) =>
        source.IsEmpty ? 0 : Encode6BitBuf(source, destination);

    public static byte[] DecodeString(ReadOnlySpan<byte> source) => Decode6BitBuf(source);
    public static int DecodeString(ReadOnlySpan<byte> source, Span<byte> destination) =>
        source.IsEmpty ? 0 : Decode6BitBuf(source, destination);
    public static byte[] DecodeBuffer(ReadOnlySpan<byte> source) => Decode6BitBuf(source);
    public static int DecodeBuffer(ReadOnlySpan<byte> source, Span<byte> destination) =>
        source.IsEmpty ? 0 : Decode6BitBuf(source, destination);

    public static byte[] EncodeStringK(ReadOnlySpan<byte> source) => EncodeString(source);
    public static byte[] DecodeStringK(ReadOnlySpan<byte> source) => DecodeString(source);
    public static byte[] ZEncodeString(ReadOnlySpan<byte> source) => EncodeString(source);
    public static byte[] ZEncodeBuffer(ReadOnlySpan<byte> source) => EncodeBuffer(source);
    public static byte[] ZDecodeString(ReadOnlySpan<byte> source) => DecodeString(source);
    public static byte[] ZDecodeBuffer(ReadOnlySpan<byte> source) => DecodeBuffer(source);

    public static string EncodeString(string value) => LegacyEncoding.GetString(EncodeString(LegacyEncoding.GetBytes(value)));
    public static string DecodeString(string value) => LegacyEncoding.GetString(DecodeString(LegacyEncoding.GetBytes(value)));
    public static string ZEncodeString(string value) => EncodeString(value);
    public static string ZDecodeString(string value) => DecodeString(value);

    public static byte[] ZLibEncodeString(ReadOnlySpan<byte> source) => ZLibEncodeBuffer(source);
    public static byte[] ZLibEncodeBuffer(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty) return Array.Empty<byte>();
        byte[] compressed = Compress(source);
        return Encode6BitBuf(compressed);
    }

    public static int ZLibEncodeString(ReadOnlySpan<byte> source, Span<byte> destination) => ZLibEncodeBuffer(source, destination);
    public static int ZLibEncodeBuffer(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        if (source.IsEmpty) return 0;
        byte[] compressed = Compress(source);
        // Delphi asserts on a short destination in Debug, then delegates to
        // Encode6BitBuf in Release. That codec shortens its input to the
        // largest prefix that fits and returns the resulting encoded length.
        return Encode6BitBuf(compressed, destination);
    }

    public static byte[] ZLibDecodeString(ReadOnlySpan<byte> source) => ZLibDecodeBuffer(source);
    public static byte[] ZLibDecodeBuffer(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty) return Array.Empty<byte>();
        try { return Decompress(Decode6BitBuf(source)); }
        catch (InvalidDataException) { return Array.Empty<byte>(); }
        catch (ArgumentException) { return Array.Empty<byte>(); }
    }

    public static int ZLibDecodeString(ReadOnlySpan<byte> source, Span<byte> destination) => ZLibDecodeBuffer(source, destination);
    public static int ZLibDecodeBuffer(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        byte[] decoded = ZLibDecodeBuffer(source);
        if (decoded.Length > destination.Length) return 0;
        decoded.CopyTo(destination);
        return decoded.Length;
    }

    public static string ZLibEncodeString(string value) => LegacyEncoding.GetString(ZLibEncodeString(LegacyEncoding.GetBytes(value)));
    public static string ZLibDecodeString(string value) => LegacyEncoding.GetString(ZLibDecodeString(LegacyEncoding.GetBytes(value)));

    /// <summary>Compresses to the raw Delphi CompressBuf zlib framing without six-bit encoding.</summary>
    public static byte[] ZLibCompressString(ReadOnlySpan<byte> source) => ZLibCompressBuffer(source);
    public static byte[] ZLibCompressBuffer(ReadOnlySpan<byte> source) => source.IsEmpty ? Array.Empty<byte>() : Compress(source);
    public static int ZLibCompressString(ReadOnlySpan<byte> source, Span<byte> destination) => ZLibCompressBuffer(source, destination);
    public static int ZLibCompressBuffer(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        byte[] compressed = ZLibCompressBuffer(source);
        if (compressed.Length > destination.Length) return 0;
        compressed.CopyTo(destination);
        return compressed.Length;
    }

    public static byte[] ZLibDecompressString(ReadOnlySpan<byte> source) => ZLibDecompressBuffer(source);
    public static byte[] ZLibDecompressBuffer(ReadOnlySpan<byte> source)
    {
        if (source.IsEmpty) return Array.Empty<byte>();
        try { return Decompress(source); }
        catch (InvalidDataException) { return Array.Empty<byte>(); }
        catch (ArgumentException) { return Array.Empty<byte>(); }
    }

    public static int ZLibDecompressString(ReadOnlySpan<byte> source, Span<byte> destination) => ZLibDecompressBuffer(source, destination);
    public static int ZLibDecompressBuffer(ReadOnlySpan<byte> source, Span<byte> destination)
    {
        byte[] decoded = ZLibDecompressBuffer(source);
        if (decoded.Length > destination.Length) return 0;
        decoded.CopyTo(destination);
        return decoded.Length;
    }

    public static string ZLibCompressString(string value) => LegacyEncoding.GetString(ZLibCompressString(LegacyEncoding.GetBytes(value)));
    public static string ZLibDecompressString(string value) => LegacyEncoding.GetString(ZLibDecompressString(LegacyEncoding.GetBytes(value)));

    private static byte[] Compress(ReadOnlySpan<byte> source)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(source);
        return output.ToArray();
    }

    private static byte[] Decompress(ReadOnlySpan<byte> source)
    {
        using var input = new MemoryStream(source.ToArray(), writable: false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }
}

public readonly record struct DefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series)
{
    public const int Size = 16;

    public void WriteTo(Span<byte> destination)
    {
        if (destination.Length < Size) throw new ArgumentException("Destination is too small.", nameof(destination));
        BinaryPrimitives.WriteInt64LittleEndian(destination, Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[8..], Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[10..], Param);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[12..], Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(destination[14..], Series);
    }

    public static DefaultMessage ReadFrom(ReadOnlySpan<byte> source)
    {
        if (source.Length < Size) throw new ArgumentException("Source is too small.", nameof(source));
        return new DefaultMessage(
            BinaryPrimitives.ReadInt64LittleEndian(source),
            BinaryPrimitives.ReadUInt16LittleEndian(source[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[10..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(source[14..]));
    }
}
