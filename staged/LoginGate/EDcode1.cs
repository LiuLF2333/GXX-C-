using System;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Compatibility surface for the older, non-variant LoginGate EDcode1 unit. Its active codec
/// is the same N six-bit algorithm and zlib framing as <see cref="EDcode"/>; this named facade
/// keeps the legacy unit's API separate without duplicating the algorithm or protocol symbols.
/// Delphi AnsiString/PChar payloads are represented as raw bytes.
/// </summary>
public static class EDcode1
{
    public readonly record struct DefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series);

    public static int GetEncodeSize(int inputSize) => EDcode.GetEncodeSize(inputSize);
    public static int GetDecodeSize(int inputSize) => EDcode.GetDecodeSize(inputSize);

    public static byte[] Encode6BitBuf(ReadOnlySpan<byte> source) => EDcode.Encode6BitBuf(source);
    public static byte[] Decode6BitBuf(ReadOnlySpan<byte> source) => EDcode.Decode6BitBuf(source);
    public static int Encode6BitBuf(ReadOnlySpan<byte> source, Span<byte> destination) => EDcode.Encode6BitBuf(source, destination);
    public static int Decode6BitBuf(ReadOnlySpan<byte> source, Span<byte> destination) => EDcode.Decode6BitBuf(source, destination);

    public static DefaultMessage MakeDefaultMsg(ushort ident, long recog, ushort param, ushort tag, ushort series)
        => new(recog, ident, param, tag, series);

    public static byte[] EncodeMessage(DefaultMessage message) =>
        EDcode.EncodeMessage(new EDcode.DefaultMessage(message.Recog, message.Ident, message.Param, message.Tag, message.Series));

    public static int EncodeMessage(DefaultMessage message, Span<byte> destination) =>
        EDcode.EncodeMessage(new EDcode.DefaultMessage(message.Recog, message.Ident, message.Param, message.Tag, message.Series), destination);

    public static DefaultMessage DecodeMessage(ReadOnlySpan<byte> source)
    {
        var value = EDcode.DecodeMessage(source);
        return new DefaultMessage(value.Recog, value.Ident, value.Param, value.Tag, value.Series);
    }

    public static byte[] EncodeString(ReadOnlySpan<byte> value) => EDcode.EncodeString(value);
    public static byte[] EncodeBuffer(ReadOnlySpan<byte> value) => EDcode.EncodeBuffer(value);
    public static byte[] DecodeString(ReadOnlySpan<byte> value) => EDcode.DecodeString(value);
    public static byte[] DecodeBuffer(ReadOnlySpan<byte> value) => EDcode.DecodeBuffer(value);
    public static int EncodeString(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.EncodeString(value, destination);
    public static int EncodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.EncodeBuffer(value, destination);
    public static int DecodeString(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.DecodeString(value, destination);
    public static int DecodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.DecodeBuffer(value, destination);

    public static byte[] EncodeStringK(ReadOnlySpan<byte> value) => EDcode.EncodeStringK(value);
    public static byte[] DecodeStringK(ReadOnlySpan<byte> value) => EDcode.DecodeStringK(value);

    public static byte[] ZEncodeString(ReadOnlySpan<byte> value) => EDcode.ZEncodeString(value);
    public static byte[] ZEncodeString(ReadOnlySpan<byte> source, int sourceLength) => EDcode.ZEncodeBuffer(source[..CheckedLength(source, sourceLength)]);
    public static byte[] ZDecodeString(ReadOnlySpan<byte> value) => EDcode.ZDecodeString(value);
    public static byte[] ZDecodeString(ReadOnlySpan<byte> source, int sourceLength) => EDcode.ZDecodeBuffer(source[..CheckedLength(source, sourceLength)]);
    public static byte[] ZEncodeBuffer(ReadOnlySpan<byte> source, int sourceLength) => EDcode.ZEncodeBuffer(source[..CheckedLength(source, sourceLength)]);
    public static byte[] ZDecodeBuffer(ReadOnlySpan<byte> value) => EDcode.ZDecodeBuffer(value);
    public static int ZDecodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.DecodeBuffer(value, destination);

    public static byte[] ZLibEncodeString(ReadOnlySpan<byte> value) => EDcode.ZLibEncodeString(value);
    public static int ZLibEncodeString(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibEncodeString(value, destination);
    public static byte[] ZLibEncodeBuffer(ReadOnlySpan<byte> value) => EDcode.ZLibEncodeBuffer(value);
    public static int ZLibEncodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibEncodeBuffer(value, destination);

    public static byte[] ZLibDecodeString(ReadOnlySpan<byte> value) => EDcode.ZLibDecodeString(value);
    public static int ZLibDecodeString(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibDecodeString(value, destination);
    public static byte[] ZLibDecodeBuffer(ReadOnlySpan<byte> value) => EDcode.ZLibDecodeBuffer(value);
    public static int ZLibDecodeBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibDecodeBuffer(value, destination);

    public static byte[] ZLibCompressString(ReadOnlySpan<byte> value) => EDcode.ZLibCompressString(value);
    public static int ZLibCompressString(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibCompressString(value, destination);
    public static byte[] ZLibCompressBuffer(ReadOnlySpan<byte> value) => EDcode.ZLibCompressBuffer(value);
    public static int ZLibCompressBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibCompressBuffer(value, destination);

    public static byte[] ZLibDecompressString(ReadOnlySpan<byte> value) => EDcode.ZLibDecompressString(value);
    public static int ZLibDecompressString(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibDecompressString(value, destination);
    public static byte[] ZLibDecompressBuffer(ReadOnlySpan<byte> value) => EDcode.ZLibDecompressBuffer(value);
    public static int ZLibDecompressBuffer(ReadOnlySpan<byte> value, Span<byte> destination) => EDcode.ZLibDecompressBuffer(value, destination);

    private static int CheckedLength(ReadOnlySpan<byte> source, int length)
    {
        if ((uint)length > (uint)source.Length) throw new ArgumentOutOfRangeException(nameof(length));
        return length;
    }
}
