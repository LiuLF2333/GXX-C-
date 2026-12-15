using System.Buffers.Binary;
using GameOfGeeM2.CSharp.MicroServer;

Check(TCacheFile.CACHE_HEADER_SIZE == 9 && TCacheFile.CACHE_VALIDATE_SIZE == 12, "format constants");
Check(TCacheFile.CacheCrc(ReadOnlySpan<byte>.Empty) == 0xDBC66688, "empty custom CRC vector");
Check(TCacheFile.CacheCrc("abc"u8) == 0x9BA2A085, "abc custom CRC vector");

Check(TCacheFile.IsCacheName("THING.CaChE"), "extension is case insensitive");
Check(!TCacheFile.IsCacheName("thing.cache2"), "extension exact match");
Check(TCacheFile.CacheNameOf("a.map") == "a.map.cache", "cache path append");
Check(TCacheFile.SourceNameOf("a.map.CACHE") == "a.map", "source path strips cache extension");
Check(TCacheFile.SourceNameOf("a.map") == "a.map", "source path leaves non-cache unchanged");
Check(TCacheFile.ShouldCache("SOUND.LST"), "special sound list");
Check(TCacheFile.ShouldCache("world.MAP") && TCacheFile.ShouldCache("hud.uib") &&
      TCacheFile.ShouldCache("a.mmap") && TCacheFile.ShouldCache("a.wav"), "supported extensions");
Check(!TCacheFile.ShouldCache("music.lst") && !TCacheFile.ShouldCache("a.pak"), "unsupported extensions");

foreach (byte[] source in new[]
{
    Array.Empty<byte>(),
    new byte[] { 0x00 },
    "cache-format payload with repeated repeated repeated content"u8.ToArray(),
    Enumerable.Range(0, 100_000).Select(i => (byte)(i * 31)).ToArray()
})
{
    byte[] cache = TCacheFile.Encode(source);
    Check(cache.Length >= TCacheFile.CACHE_HEADER_SIZE, "header present");
    Check(BinaryPrimitives.ReadUInt32LittleEndian(cache.AsSpan(0, 4)) == TCacheFile.CacheCrc(source), "source CRC little endian");
    Check(BinaryPrimitives.ReadUInt32LittleEndian(cache.AsSpan(4, 4)) == TCacheFile.CacheCrc(cache.AsSpan(9)), "compressed CRC little endian");
    Check(cache[8] == 1, "version one");
    Check(TCacheFile.Unpack(cache).SequenceEqual(source), "zlib round trip");
    Check(TCacheFile.TryUnpack(cache, out var result) && result!.SequenceEqual(source), "try unpack success");
}

Check(!TCacheFile.TryUnpack(new byte[] { 1, 2, 3 }, out var tooShort) && tooShort is null, "short header rejected");
Check(!TCacheFile.TryUnpack(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 2 }, out var unknown) && unknown is null, "unknown version rejected");

string temp = Path.Combine(Path.GetTempPath(), "gxx-cache-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(temp);
try
{
    string sourcePath = Path.Combine(temp, "source.map");
    string cachePath = TCacheFile.CacheNameOf(sourcePath);
    byte[] sourceBytes = Enumerable.Range(0, 4096).Select(i => (byte)(i ^ (i >> 3))).ToArray();
    File.WriteAllBytes(sourcePath, sourceBytes);
    Check(!TCacheFile.IsUpToDate(sourcePath, cachePath), "missing cache invalid");

    TCacheFile.WriteCache(sourcePath, cachePath);
    Check(TCacheFile.IsUpToDate(sourcePath, cachePath), "fresh cache is current");
    Check(TCacheFile.ReadCache(cachePath).SequenceEqual(sourceBytes), "file unpack round trip");
    Check(TCacheFile.HeaderCrcOf(cachePath, out var crc) && crc == TCacheFile.CacheCrc(sourceBytes), "file header CRC");

    File.WriteAllBytes(sourcePath, sourceBytes.Concat(new byte[] { 0xFE }).ToArray());
    Check(!TCacheFile.IsUpToDate(sourcePath, cachePath), "changed source is stale");

    // Historical validation checks only that four header bytes are readable and
    // match the source CRC; it does not validate version/body/decompression here.
    byte[] crcOnly = new byte[4];
    BinaryPrimitives.WriteUInt32LittleEndian(crcOnly, TCacheFile.CacheCrc(File.ReadAllBytes(sourcePath)));
    File.WriteAllBytes(cachePath, crcOnly);
    Check(TCacheFile.IsUpToDate(sourcePath, cachePath), "source validity check compares only first CRC field");
    Check(TCacheFile.HeaderCrcOf(cachePath, out crc) && crc == TCacheFile.CacheCrc(File.ReadAllBytes(sourcePath)), "four-byte header accepted");
    File.WriteAllBytes(cachePath, new byte[] { 1, 2, 3 });
    Check(!TCacheFile.HeaderCrcOf(cachePath, out crc) && crc == 0, "less than four header bytes rejected");

    // Ensure every file handle has left scope before rename/delete.
    TCacheFile.WriteCache(sourcePath, cachePath);
    string movedPath = cachePath + ".moved";
    File.Move(cachePath, movedPath);
    File.Delete(movedPath);
}
finally
{
    Directory.Delete(temp, recursive: true);
}

Console.WriteLine("uCacheFile compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
