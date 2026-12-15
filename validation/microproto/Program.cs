using System.Buffers.Binary;
using System.IO.Compression;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.MircroServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

byte[] body = "123456789"u8.ToArray();
Check(MicroProto.MicroCrc32(body) == CheckUnit.Crc32(body), "Custom CRC bridge mismatch");
MicroProto.MicroCheckCodeHashes(12345, 0x89ABCDEF, out uint h1, out uint h2);
Check(h1 != 0 && h2 != 0, "Challenge hashes should produce values");
MicroProto.MicroCheckCodeHashes(12345, 0x89ABCDEF, out uint h1Again, out uint h2Again);
Check((h1, h2) == (h1Again, h2Again), "Challenge hash repeatability");

var clientHeader = new MicroProto.TMicroClientHeader(MicroProto.MICRO_SOCKET_FLAG, 17, 1002,
    MicroProto.TMicroDataType.mdtImageWzl, 3, 22, 9);
Check(MicroProto.TMicroClientHeader.FromBytes(clientHeader.ToBytes()) == clientHeader, "Client header roundtrip");
var serverHeader = new MicroProto.TMicroServerHeader(MicroProto.MICRO_SOCKET_FLAG, 17, 5004, 1, 0x12345678, 9);
Check(MicroProto.TMicroServerHeader.FromBytes(serverHeader.ToBytes()) == serverHeader, "Server header roundtrip");

byte[] compressed = MicroProto.MicroCompress(body);
using (var input = new MemoryStream(compressed))
using (var zlib = new ZLibStream(input, CompressionMode.Decompress))
using (var output = new MemoryStream())
{
    zlib.CopyTo(output);
    Check(output.ToArray().SequenceEqual(body), "zlib roundtrip");
}
Check(MicroProto.MicroCompress([]).Length == 0, "empty compression");

string tempRoot = Path.Combine(Path.GetTempPath(), "microproto-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
try
{
    string wzl = Path.Combine(tempRoot, "sample.wzl");
    // 64-byte source header, one embedded absolute offset at byte 64, then image header and 3 payload bytes.
    byte[] wzlBytes = new byte[64 + 4 + 16 + 3];
    BinaryPrimitives.WriteInt32LittleEndian(wzlBytes.AsSpan(44), 1);
    BinaryPrimitives.WriteInt32LittleEndian(wzlBytes.AsSpan(64), 68);
    BinaryPrimitives.WriteInt32LittleEndian(wzlBytes.AsSpan(68 + 12), 3);
    wzlBytes[84] = 0xA1; wzlBytes[85] = 0xB2; wzlBytes[86] = 0xC3;
    File.WriteAllBytes(wzl, wzlBytes);
    Check(MicroProto.MicroWzlIndexPayload(wzl, out byte[] idx, out string why), "WZL index: " + why);
    Check(idx.Length == 8 && BinaryPrimitives.ReadInt32LittleEndian(idx) == 1, "WZL index framing");
    Check(MicroProto.MicroWzlImagePayload(wzl, 0, out byte[] image, out why), "WZL image: " + why);
    Check(image.Length == 19 && image.AsSpan(16).SequenceEqual(new byte[] { 0xA1, 0xB2, 0xC3 }), "WZL record data");
    Check(!MicroProto.MicroWzlImagePayload(wzl, 1, out _, out _), "WZL bounds rejection");

    string pak = Path.Combine(tempRoot, "sample.pak");
    File.WriteAllBytes(pak, [1, 2, 3]);
    string pakCache = pak + ".cache";
    byte[] cache = new byte[186 + 4 + 9 + 3];
    BinaryPrimitives.WriteUInt32LittleEndian(cache, UPakPwd.PakSourceTag(pak));
    BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(8), 1); // TPakKey.ImageCount
    BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(186), 190);
    cache[190] = 1;
    BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(191), 3);
    BinaryPrimitives.WriteUInt32LittleEndian(cache.AsSpan(195), 0xABCDEF01);
    cache[199] = 9; cache[200] = 8; cache[201] = 7;
    File.WriteAllBytes(pakCache, cache);
    Check(MicroProto.MicroPakIndexPayload(pak, out byte[] pakIndex, out why), "PAK index: " + why);
    Check(pakIndex.Length == 178 && BinaryPrimitives.ReadInt32LittleEndian(pakIndex) == 1, "PAK key payload");
    Check(MicroProto.MicroPakImagePayload(pak, 0, out byte[] pakImage, out why), "PAK image: " + why);
    Check(pakImage.SequenceEqual(new byte[] { 9, 8, 7 }), "PAK blob payload");

    string source = Path.Combine(tempRoot, "whole.bin");
    File.WriteAllBytes(source, body);
    byte[] cacheBody = MicroProto.MicroCompress(body);
    byte[] wholeCache = new byte[9 + cacheBody.Length];
    BinaryPrimitives.WriteUInt32LittleEndian(wholeCache, LocalCacheCrc(body));
    wholeCache[8] = 1;
    cacheBody.CopyTo(wholeCache, 9);
    File.WriteAllBytes(source + ".cache", wholeCache);
    Check(MicroProto.MicroServeWholeFile(source, out var kind, out byte[] served, out why), "whole file: " + why);
    Check(kind == MicroProto.TMicroServeKind.mskCompData && served.SequenceEqual(cacheBody), "valid cache is reused");
    File.WriteAllText(source + ".cache", "broken");
    Check(MicroProto.MicroServeWholeFile(source, out kind, out served, out why), "fallback whole file");
    Check(kind == MicroProto.TMicroServeKind.mskCompData && served.Length > 0, "source compressed on cache miss");
}
finally { Directory.Delete(tempRoot, recursive: true); }

Console.WriteLine("MicroProto wire/cache/resource smoke tests passed.");

static uint LocalCacheCrc(ReadOnlySpan<byte> data)
{
    uint[] table = new uint[256];
    for (uint i = 0; i < 256; i++)
    {
        uint c = i;
        for (int bit = 0; bit < 8; bit++) c = (c & 1) != 0 ? (c >> 1) ^ 0xEDB88320 : c >> 1;
        table[i] = c;
    }
    uint value = 0x24399977;
    foreach (byte b in data) value = (value >> 8) ^ table[(value ^ b) & 0xff];
    return value ^ 0xffffffff;
}
