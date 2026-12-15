using System.Buffers.Binary;
using System.IO.Compression;

namespace GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

/// <summary>
/// Managed port of the byte-buffer, string and stream helpers from ZLibEx.pas.
/// The original unit embeds zlib 1.2.3; this implementation uses the runtime's
/// zlib/deflate implementation and therefore preserves the data format, but does
/// not promise byte-for-byte identical compressed output.
/// </summary>
public static class ZLibEx
{
    public enum CompressionLevel
    {
        None = 0,
        Fastest = 1,
        Default = 2,
        Maximum = 3,
        Level1 = 4,
        Level2 = 5,
        Level3 = 6,
        Level4 = 7,
        Level5 = 8,
        Level6 = 9,
        Level7 = 10,
        Level8 = 11,
        Level9 = 12
    }

    public enum Strategy
    {
        Default = 0,
        Filtered = 1,
        HuffmanOnly = 2,
        RunLength = 3,
        Fixed = 4
    }

    public static byte[] Compress(ReadOnlySpan<byte> input,
        CompressionLevel level = CompressionLevel.Default) =>
        CompressCore(input, level, windowBits: 15, strategy: Strategy.Default);

    public static byte[] Compress2(ReadOnlySpan<byte> input,
        CompressionLevel level, int windowBits, int memoryLevel = 8,
        Strategy strategy = Strategy.Default)
    {
        // zlib accepts memory levels 1..9. The managed implementation has no
        // corresponding tuning knob, so validate the source API's input range.
        if (memoryLevel is < 1 or > 9)
            throw new ArgumentOutOfRangeException(nameof(memoryLevel));
        if (!Enum.IsDefined(strategy))
            throw new ArgumentOutOfRangeException(nameof(strategy));
        return CompressCore(input, level, windowBits, strategy);
    }

    public static byte[] CompressWeb(ReadOnlySpan<byte> input) =>
        CompressCore(input, CompressionLevel.Fastest, windowBits: -15, Strategy.Default);

    public static byte[] Decompress(ReadOnlySpan<byte> input, int outputEstimate = 0) =>
        DecompressCore(input, windowBits: 15, outputEstimate);

    public static byte[] Decompress2(ReadOnlySpan<byte> input, int windowBits,
        int outputEstimate = 0) => DecompressCore(input, windowBits, outputEstimate);

    /// <summary>Compresses bytes and prepends the original byte length as a little-endian Int32.</summary>
    public static byte[] CompressEx(ReadOnlySpan<byte> input,
        CompressionLevel level = CompressionLevel.Default)
    {
        byte[] compressed = Compress(input, level);
        byte[] result = new byte[checked(sizeof(int) + compressed.Length)];
        BinaryPrimitives.WriteInt32LittleEndian(result, input.Length);
        compressed.CopyTo(result.AsSpan(sizeof(int)));
        return result;
    }

    /// <summary>Reads the little-endian uncompressed byte count used by ZCompressStringEx.</summary>
    public static byte[] DecompressEx(ReadOnlySpan<byte> input)
    {
        if (input.Length < sizeof(int))
            throw new InvalidDataException("The ZLibEx length-prefixed payload is shorter than its header.");
        int expectedLength = BinaryPrimitives.ReadInt32LittleEndian(input);
        if (expectedLength < 0)
            throw new InvalidDataException("The ZLibEx payload declares a negative output length.");
        return Decompress(input[sizeof(int)..], expectedLength);
    }

    public static byte[] CompressUnicode(string value,
        CompressionLevel level = CompressionLevel.Default)
    {
        ArgumentNullException.ThrowIfNull(value);
        return Compress(System.Text.Encoding.Unicode.GetBytes(value), level);
    }

    public static string DecompressUnicode(ReadOnlySpan<byte> input) =>
        System.Text.Encoding.Unicode.GetString(Decompress(input));

    public static byte[] CompressUnicodeEx(string value,
        CompressionLevel level = CompressionLevel.Default)
    {
        ArgumentNullException.ThrowIfNull(value);
        return CompressEx(System.Text.Encoding.Unicode.GetBytes(value), level);
    }

    public static string DecompressUnicodeEx(ReadOnlySpan<byte> input) =>
        System.Text.Encoding.Unicode.GetString(DecompressEx(input));

    public static byte[] CompressBufferZ(ReadOnlySpan<byte> input) =>
        Compress(input, CompressionLevel.Maximum);

    public static byte[] DecompressBufferZ(ReadOnlySpan<byte> input,
        int outputEstimate = 0) => Decompress(input, outputEstimate);

    public static int CompressToUserBuffer(ReadOnlySpan<byte> input, Span<byte> output,
        CompressionLevel level = CompressionLevel.Maximum)
    {
        byte[] compressed = Compress(input, level);
        if (compressed.Length > output.Length)
            throw new InvalidOperationException("ZLib error: target buffer may be too small.");
        compressed.CopyTo(output);
        return compressed.Length;
    }

    public static int DecompressToUserBuffer(ReadOnlySpan<byte> input, Span<byte> output)
    {
        byte[] decompressed = Decompress(input, output.Length);
        if (decompressed.Length > output.Length)
            throw new InvalidOperationException("ZLib error: target buffer may be too small.");
        decompressed.CopyTo(output);
        return decompressed.Length;
    }

    /// <summary>Creates a compressor that leaves the caller's destination stream open.</summary>
    public static Stream CreateCompressionStream(Stream destination,
        CompressionLevel level = CompressionLevel.Default) =>
        new ZLibStream(destination, MapLevel(level), leaveOpen: true);

    /// <summary>Creates a decompressor that leaves the caller's source stream open.</summary>
    public static Stream CreateDecompressionStream(Stream source) =>
        new ZLibStream(source, CompressionMode.Decompress, leaveOpen: true);

    /// <summary>Raw-DEFLATE web variant corresponding to windowBits=-15.</summary>
    public static Stream CreateWebCompressionStream(Stream destination) =>
        new DeflateStream(destination, MapLevel(CompressionLevel.Fastest), leaveOpen: true);

    /// <summary>Compresses all bytes from a stream using the zlib wrapper.</summary>
    public static void CompressStream(Stream source, Stream destination,
        CompressionLevel level = CompressionLevel.Default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        using Stream compressor = CreateCompressionStream(destination, level);
        source.CopyTo(compressor);
    }

    /// <summary>Decompresses a zlib stream into a destination stream.</summary>
    public static void DecompressStream(Stream source, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        using Stream decompressor = CreateDecompressionStream(source);
        decompressor.CopyTo(destination);
    }

    /// <summary>Raw-DEFLATE variant corresponding to ZCompressStreamWeb.</summary>
    public static void CompressWebStream(Stream source, Stream destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);
        using Stream compressor = CreateWebCompressionStream(destination);
        source.CopyTo(compressor);
    }

    public static uint Adler32(ReadOnlySpan<byte> data, uint adler = 1)
    {
        const uint baseValue = 65521;
        uint s1 = adler & 0xffff;
        uint s2 = adler >> 16;
        int offset = 0;
        while (offset < data.Length)
        {
            int count = Math.Min(data.Length - offset, 5552);
            int end = offset + count;
            for (; offset < end; offset++)
            {
                s1 += data[offset];
                s2 += s1;
            }
            s1 %= baseValue;
            s2 %= baseValue;
        }
        return (s2 << 16) | s1;
    }

    public static uint Crc32(ReadOnlySpan<byte> data, uint crc = 0)
    {
        crc = ~crc;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) != 0 ? 0xedb88320u : 0u);
        }
        return ~crc;
    }

    private static byte[] CompressCore(ReadOnlySpan<byte> input, CompressionLevel level,
        int windowBits, Strategy strategy)
    {
        ValidateWindowBits(windowBits);
        if (!Enum.IsDefined(level))
            throw new ArgumentOutOfRangeException(nameof(level));

        using var output = new MemoryStream(Math.Max(64, input.Length / 2));
        using (Stream compressor = windowBits < 0
                   ? new DeflateStream(output, MapLevel(level), leaveOpen: true)
                   : new ZLibStream(output, MapLevel(level), leaveOpen: true))
        {
            compressor.Write(input);
        }
        // Strategy is kept in the API for source compatibility. The .NET
        // compression streams don't expose zlib's deflate strategy setting.
        _ = strategy;
        return output.ToArray();
    }

    private static byte[] DecompressCore(ReadOnlySpan<byte> input, int windowBits,
        int outputEstimate)
    {
        ValidateWindowBits(windowBits, allowHeaderWindowBits: true);
        if (outputEstimate < 0)
            throw new ArgumentOutOfRangeException(nameof(outputEstimate));

        using var source = new MemoryStream(input.ToArray(), writable: false);
        using Stream decompressor = windowBits < 0
            ? new DeflateStream(source, CompressionMode.Decompress, leaveOpen: true)
            : new ZLibStream(source, CompressionMode.Decompress, leaveOpen: true);
        using var output = outputEstimate == 0
            ? new MemoryStream()
            : new MemoryStream(outputEstimate);
        decompressor.CopyTo(output);
        return output.ToArray();
    }

    private static void ValidateWindowBits(int windowBits, bool allowHeaderWindowBits = false)
    {
        // zlib's inflateInit2 accepts zero to use the window size encoded in the
        // zlib header. ZLibStream handles that header automatically, so zero is
        // equivalent to the largest supported zlib window for decompression.
        if (allowHeaderWindowBits && windowBits == 0)
            return;
        if (windowBits is >= 8 and <= 15 or >= -15 and <= -8)
            return;
        throw new ArgumentOutOfRangeException(nameof(windowBits),
            "Managed ZLibEx supports zlib windowBits 8..15 and raw-DEFLATE windowBits -8..-15.");
    }

    private static System.IO.Compression.CompressionLevel MapLevel(CompressionLevel level) => level switch
    {
        CompressionLevel.None => System.IO.Compression.CompressionLevel.NoCompression,
        CompressionLevel.Fastest or CompressionLevel.Level1 or CompressionLevel.Level2 =>
            System.IO.Compression.CompressionLevel.Fastest,
        CompressionLevel.Maximum or CompressionLevel.Level9 =>
            System.IO.Compression.CompressionLevel.SmallestSize,
        _ => System.IO.Compression.CompressionLevel.Optimal
    };
}
