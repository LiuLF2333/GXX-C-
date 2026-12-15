using System.Buffers.Binary;
using System.IO.Compression;

namespace GameOfGeeM2.CSharp.MicroServer;

/// <summary>
/// Read/write support for the MicroServer resource cache format. Layout is
/// [CRC(source):u32 LE][CRC(zlib body):u32 LE][version:u8=1][zlib stream].
/// The format's historical CRC uses a custom initial value.
/// </summary>
public static class TCacheFile
{
    public const int CACHE_HEADER_SIZE = 9;
    public const int CACHE_VALIDATE_SIZE = 12;
    private const uint CrcInitial = 0x24399977;
    private static readonly uint[] CrcTable = CreateCrcTable();
    private const FileShare ReadShare = FileShare.ReadWrite | FileShare.Delete;

    private static uint[] CreateCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            uint c = i;
            for (int bit = 0; bit < 8; bit++)
                c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320 : c >> 1;
            table[i] = c;
        }
        return table;
    }

    public static uint CacheCrc(ReadOnlySpan<byte> data)
    {
        uint c = CrcInitial;
        foreach (byte value in data)
            c = (c >> 8) ^ CrcTable[(byte)(c ^ value)];
        return c ^ 0xFFFFFFFF;
    }

    public static bool IsCacheName(string fileName) =>
        string.Equals(Path.GetExtension(fileName), ".cache", StringComparison.OrdinalIgnoreCase);

    public static string CacheNameOf(string sourceFile) => sourceFile + ".cache";

    public static string SourceNameOf(string cacheFile) => IsCacheName(cacheFile)
        ? cacheFile[..^".cache".Length]
        : cacheFile;

    public static byte[] Encode(ReadOnlySpan<byte> source)
    {
        using var compressed = new MemoryStream();
        // The Delphi unit uses TCompressionStream(clDefault). Optimal is the
        // closest managed level; zlib versions can differ in compressed bytes.
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(source);

        byte[] body = compressed.ToArray();
        byte[] result = new byte[checked(CACHE_HEADER_SIZE + body.Length)];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0, 4), CacheCrc(source));
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), CacheCrc(body));
        result[8] = 1;
        body.CopyTo(result, CACHE_HEADER_SIZE);
        return result;
    }

    public static byte[] Unpack(ReadOnlySpan<byte> cache)
    {
        if (cache.Length < CACHE_HEADER_SIZE)
            throw new InvalidDataException($"缓存文件太短: {cache.Length} 字节");
        if (cache[8] != 1)
            throw new InvalidDataException($"未知的缓存版本: {cache[8]}(本实现只认版本 1)");

        using var input = new MemoryStream(cache[CACHE_HEADER_SIZE..].ToArray(), writable: false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    public static bool HeaderCrcOf(string cacheFile, out uint crc)
    {
        crc = 0;
        try
        {
            using var stream = new FileStream(cacheFile, FileMode.Open, FileAccess.Read, ReadShare);
            Span<byte> buffer = stackalloc byte[CACHE_VALIDATE_SIZE];
            int got = stream.Read(buffer);
            if (got < sizeof(uint)) return false;
            crc = BinaryPrimitives.ReadUInt32LittleEndian(buffer[..sizeof(uint)]);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool IsUpToDate(string sourceFile, string cacheFile)
    {
        if (!File.Exists(cacheFile) || !HeaderCrcOf(cacheFile, out uint cacheCrc)) return false;
        try
        {
            using var source = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, ReadShare);
            using var data = new MemoryStream();
            source.CopyTo(data);
            return CacheCrc(data.GetBuffer().AsSpan(0, checked((int)data.Length))) == cacheCrc;
        }
        catch
        {
            return false;
        }
    }

    public static byte[] ReadCache(string cacheFile)
    {
        byte[] cache;
        using (var stream = new FileStream(cacheFile, FileMode.Open, FileAccess.Read, ReadShare))
        using (var data = new MemoryStream())
        {
            stream.CopyTo(data);
            cache = data.ToArray();
        }
        return Unpack(cache);
    }

    public static void WriteCache(string sourceFile, string cacheFile)
    {
        byte[] source;
        using (var stream = new FileStream(sourceFile, FileMode.Open, FileAccess.Read, ReadShare))
        using (var data = new MemoryStream())
        {
            stream.CopyTo(data);
            source = data.ToArray();
        }

        byte[] blob = Encode(source);
        using var target = new FileStream(cacheFile, FileMode.Create, FileAccess.Write, FileShare.None);
        target.Write(blob);
    }

    public static bool TryUnpack(ReadOnlySpan<byte> cache, out byte[]? source)
    {
        try
        {
            source = Unpack(cache);
            return true;
        }
        catch
        {
            source = null;
            return false;
        }
    }

    public static bool ShouldCache(string fileName)
    {
        string name = Path.GetFileName(fileName);
        if (string.Equals(name, "sound.lst", StringComparison.OrdinalIgnoreCase)) return true;
        string ext = Path.GetExtension(name);
        return ext.Equals(".map", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".uib", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".mmap", StringComparison.OrdinalIgnoreCase)
            || ext.Equals(".wav", StringComparison.OrdinalIgnoreCase);
    }
}
