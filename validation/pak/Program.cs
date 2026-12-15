using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.ReadResources;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;
using ClientDesUtils = GameOfGeeM2.CSharp.ClientHge.ReadResources.DesUtils;
using LegacyAES = GameOfGeeM2.CSharp.Common.AESUtils;

byte[] cryptoProbe = Enumerable.Range(0, 256).Select(i => (byte)i).ToArray();
byte[] cryptoCipher = EncryptLegacyDes(cryptoProbe, "1234567890");
byte[] cryptoPlain = (byte[])typeof(PakArchiveReader).GetMethod("DecryptLegacyDes", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, new object[] { cryptoCipher, "1234567890" })!;
Assert(cryptoProbe.SequenceEqual(cryptoPlain), "legacy DES-CBC roundtrip");
var palette = new byte[1024];
for (int i = 0; i < 256; i++) { palette[i * 4] = (byte)i; palette[i * 4 + 1] = 20; palette[i * 4 + 2] = 30; palette[i * 4 + 3] = 255; }
var dibRows = new byte[] { 1, 2, 3, 0, 4, 5, 6, 0 }; // bottom-up 3x2, with DIB stride padding
var topDown = new byte[] { 4, 5, 6, 0, 1, 2, 3, 0 };
foreach (var mode in new[] { "raw", "zlib", "rle" })
{
    byte[] packed = mode switch { "raw" => dibRows, "zlib" => Compress(dibRows), _ => new byte[] { 0x05, 1, 2, 3, 4, 5, 6 } };
    string path = MakeLz(PakArchiveType.LzPakV0, packed, 3, 2,
        compression: mode switch { "rle" => (byte)1, "zlib" => (byte)2, _ => (byte)0 });
    using var reader = new PakArchiveReader(path, paletteBgra: palette);
    Assert(reader.ArchiveType == PakArchiveType.LzPakV0 && reader.ImageCount == 1, "LZ V0 header/index");
    var image = reader.ReadDecodedImage(0) ?? throw new Exception($"LZ V0 {mode} image missing");
    Assert(image.Info.Width == 3 && image.Info.Height == 2 && image.Color.BitsPerPixel == 8, "V0 metadata");
    Assert(image.Color.Pixels.Span.SequenceEqual(topDown), $"V0 {mode} pixels");
    Assert(reader.TryGetImageSize(0, out int w, out int h, out short x, out short y) && w == 3 && h == 2 && x == -2 && y == 5, "V0 size/origin");
    reader.Dispose(); File.Delete(path);
}
foreach (bool compress in new[] { false, true })
{
    byte[] packed = compress ? Compress(dibRows) : dibRows;
    string path = MakeLz(PakArchiveType.LzPakV1, packed, 3, 2, pixelFormat: 3, compress: compress);
    using var reader = new PakArchiveReader(path, paletteBgra: palette);
    Assert(reader.ArchiveType == PakArchiveType.LzPakV1, "LZ V1 header version");
    var image = reader.ReadDecodedImage(0) ?? throw new Exception("V1 image missing");
    Assert(image.Color.Pixels.Span.SequenceEqual(topDown), "V1 raw/zlib pixels");
    reader.Dispose(); File.Delete(path);
}
{
    byte[] compact = new byte[] { 0x00, 0xF8, 0xE0, 0x07, 0x1F, 0x00, 0x20, 0x00, 0xAA, 0x02, 0xF1, 0x5E, 0x8B, 0x40, 0x7D, 0xC3 };
    string path = MakeLz(PakArchiveType.LzPakV1, Compress(compact), 3, 2, pixelFormat: 5, compress: true);
    using var reader = new PakArchiveReader(path);
    var image = reader.ReadDecodedImage(0) ?? throw new Exception("Packed-alpha image missing");
    Assert(image.Color.BitsPerPixel == 16 && image.Alpha.Length == 6, "Packed alpha shape");
    Assert(image.Alpha.Span.SequenceEqual(new byte[] { 136, 187, 68, 119, 221, 204 }), "Packed alpha nibble expansion");
    reader.Dispose(); File.Delete(path);
}

foreach (var type in new[] { PakArchiveType.Pak1, PakArchiveType.Pak2, PakArchiveType.Pak3 })
foreach (bool compressed in new[] { false, true })
{
    string path = MakeClassic(type, dibRows, compressed);
    using var reader = new PakArchiveReader(path, paletteBgra: palette);
    Assert(reader.ArchiveType == type && reader.ImageCount == 1, $"{type} header/index decode");
    Assert(reader.TryGetImageSize(0, out int w, out int h, out short x, out short y) && w == 3 && h == 2 && x == -3 && y == 7, $"{type} image header decrypt");
    var image = reader.ReadDecodedImage(0) ?? throw new Exception($"{type} image missing");
    Assert(image.Color.Pixels.Span.SequenceEqual(topDown), $"{type} pixel orientation");
    reader.Dispose(); File.Delete(path);
}

// Delphi's LoadDxImage installs a 1x1 NULLTexture for tiny entries instead of
// reporting a missing image. Keep the same result and preserve the image origin.
{
    string tinyPath = MakeLz(PakArchiveType.LzPakV0, new byte[] { 0 }, 2, 2);
    using (var tiny = new PakArchiveReader(tinyPath, paletteBgra: palette))
    {
        var tinyImage = tiny.ReadDecodedImage(0) ?? throw new Exception("tiny V0 placeholder missing");
        Assert(tinyImage.Color.Width == 1 && tinyImage.Color.Height == 1 &&
               tinyImage.Color.OriginX == -2 && tinyImage.Color.OriginY == 5 &&
               tinyImage.Color.Pixels.Span.SequenceEqual(new byte[4]),
            "tiny PAK entries use Delphi's 1x1 NULLTexture placeholder");
    }
    File.Delete(tinyPath);
}
try { PakArchiveReader.DecodeRle(new byte[] { 0xFF, 1 }, 2, 2, 1); throw new Exception("oversized RLE run accepted"); }
catch (InvalidDataException) { }
Console.WriteLine("PAK validation passed: Pak1/2/3 header/index/image crypto; LZ V0 raw/RLE/zlib; LZ V1 raw/zlib/packed alpha; orientation and malformed RLE.");

static string MakeLz(PakArchiveType type, byte[] payload, int width, int height, byte compression = 0,
    int pixelFormat = 3, bool compress = false)
{
    (uint[] legacyKeyData, byte[] chain) = LegacyMaterial("GEEM2", 0x8F);
    int imageHeaderSize = type == PakArchiveType.LzPakV0 ? 12 : 16;
    int imageOffset = 263, imageRecordSize = imageHeaderSize + payload.Length;
    int indexOffset = imageOffset + imageRecordSize, indexSize = type == PakArchiveType.LzPakV0 ? 8 : 4;
    byte[] header = MakePlainHeader(1, type == PakArchiveType.LzPakV0 ? (byte)0 : (byte)1, (uint)indexOffset, 8, "D3DM2", legacyKeyData, chain);
    byte[] encryptedHeader = EncryptLegacyDes(header, "442517066");
    byte[] imageHeader = new byte[imageHeaderSize];
    if (type == PakArchiveType.LzPakV0)
    {
        imageHeader[0] = compression;
        SetImageCoordinates(imageHeader, width, height, -2, 5);
    }
    else
    {
        imageHeader[0] = (byte)pixelFormat;
        SetImageCoordinates(imageHeader, width, height, -2, 5);
        BinaryPrimitives.WriteInt32LittleEndian(imageHeader.AsSpan(12, 4), compress ? payload.Length : 0);
    }
    byte[] encryptedImageHeader = EncryptLegacy(imageHeader, legacyKeyData, chain);
    byte[] index = new byte[indexSize]; BinaryPrimitives.WriteInt32LittleEndian(index, imageOffset);
    if (type == PakArchiveType.LzPakV0) BinaryPrimitives.WriteInt32LittleEndian(index.AsSpan(4), imageRecordSize);
    byte[] encryptedIndex = EncryptLegacy(index, legacyKeyData, chain);
    byte[] file = new byte[indexOffset + indexSize]; Encoding.ASCII.GetBytes("HXM2.").CopyTo(file, 0);
    encryptedHeader.CopyTo(file, 5); file[261] = 0; encryptedImageHeader.CopyTo(file, imageOffset);
    payload.CopyTo(file, imageOffset + imageHeaderSize); encryptedIndex.CopyTo(file, indexOffset);
    return WriteTemp(file);
}

static string MakeClassic(PakArchiveType type, byte[] pixels, bool compressed)
{
    const string password = "GEEM2";
    (uint[] legacyPakKeyData, byte[] chain) = LegacyMaterial(password, 0x60);
    uint[] pak3 = type == PakArchiveType.Pak3 ? DerivePak3(legacyPakKeyData, chain) : Array.Empty<uint>();
    const int fileTypeSize = 10, imageOffset = 266;
    byte[] image = new byte[16]; image[0] = 3; SetImageCoordinates(image, 3, 2, -3, 7);
    byte[] payload = compressed ? Compress(pixels) : pixels;
    BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(12, 4), compressed ? payload.Length : 0);
    byte[] encryptedImage;
    if (type == PakArchiveType.Pak1)
    {
        encryptedImage = EncryptLegacy(image, legacyPakKeyData, chain);
    }
    else if (type == PakArchiveType.Pak2)
    {
        uint[] twisted = (uint[])legacyPakKeyData.Clone(); for (int i = 0; i < twisted.Length; i += 2) twisted[i] ^= twisted[i + 1];
        byte[] first = EncryptLegacy(image, legacyPakKeyData, chain);
        encryptedImage = EncryptLegacy(first, twisted, chain);
    }
    else
    {
        encryptedImage = TransformPak3Image(pak3, image, 0);
    }
    int indexOffset = imageOffset + image.Length + payload.Length;
    byte[] header = MakePlainHeader(1, 2, (uint)indexOffset, 8, "GEEM2", legacyPakKeyData, chain);
    byte[] encryptedHeader = type switch
    {
        PakArchiveType.Pak1 => EncryptLegacyDes(header, "3698175006"),
        PakArchiveType.Pak2 => EncryptNew(header, "3698175006"),
        PakArchiveType.Pak3 => TransformAes(pak3, header),
        _ => throw new InvalidOperationException()
    };
    byte[] index = new byte[4];
    uint encodedOffset = (uint)imageOffset;
    if (type == PakArchiveType.Pak2) encodedOffset ^= chain[0];
    if (type == PakArchiveType.Pak3) encodedOffset ^= pak3[0] ^ ~0u;
    BinaryPrimitives.WriteUInt32LittleEndian(index, encodedOffset);
    byte[] encryptedIndex = index;
    if (type is PakArchiveType.Pak1 or PakArchiveType.Pak2)
    {
        int passes = type == PakArchiveType.Pak2 ? 2 : 1;
        for (int pass = 0; pass < passes; pass++) encryptedIndex = EncryptLegacy(encryptedIndex, legacyPakKeyData, chain);
    }
    byte[] file = new byte[indexOffset + index.Length];
    string magic = type switch { PakArchiveType.Pak1 => "GEEM2", PakArchiveType.Pak2 => "GEEPAK2", _ => "GEEPAK3" };
    file[0] = (byte)magic.Length; Encoding.ASCII.GetBytes(magic).CopyTo(file, 1);
    encryptedHeader.CopyTo(file, fileTypeSize); encryptedImage.CopyTo(file, imageOffset);
    payload.CopyTo(file, imageOffset + image.Length); encryptedIndex.CopyTo(file, indexOffset);
    return WriteTemp(file);
}

static byte[] MakePlainHeader(uint count, byte kind, uint indexOffset, ushort bitCount, string check, uint[] keyData, byte[] chain)
{
    byte[] header = new byte[256]; BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(46, 4), count);
    header[50] = kind; BinaryPrimitives.WriteUInt32LittleEndian(header.AsSpan(54, 4), indexOffset);
    BinaryPrimitives.WriteUInt16LittleEndian(header.AsSpan(58, 2), bitCount); header[68] = (byte)check.Length;
    byte[] encoded = EncryptLegacy(Encoding.ASCII.GetBytes(check), keyData, chain);
    encoded.CopyTo(header, 69); return header;
}

static void SetImageCoordinates(byte[] info, int width, int height, short x, short y)
{
    BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(4, 2), (short)width);
    BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(6, 2), (short)height);
    BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(8, 2), x);
    BinaryPrimitives.WriteInt16LittleEndian(info.AsSpan(10, 2), y);
}

static byte[] EncryptNew(byte[] input, string key)
{
    byte[] output = new byte[input.Length]; ClientDesUtils.EncryptDesNew(input, output, key); return output;
}

static byte[] TransformPak3Image(uint[] p, byte[] input, int index)
{
    uint i = (uint)index; uint[] words = [p[i % 64] ^ p[(i + 14) % 64], p[(i + 12) % 64] & p[(i + 19) % 64], p[(i + 28) % 64] ^ ~p[(i + 10) % 64], p[(i + 1) % 64]];
    byte[] key = new byte[16]; for (int w = 0; w < 4; w++) BinaryPrimitives.WriteUInt32LittleEndian(key.AsSpan(w * 4, 4), words[w]);
    byte[] output = new byte[input.Length]; LegacyAES.AESEncrypt(key, 16, input, output, input.Length); return output;
}

static byte[] TransformAes(uint[] password, byte[] input)
{
    byte[] key = new byte[16]; Buffer.BlockCopy(password, 0, key, 0, 16);
    byte[] output = new byte[input.Length]; LegacyAES.AESEncrypt(key, 16, input, output, input.Length); return output;
}

static uint[] DerivePak3(uint[] keyData, byte[] chain)
{
    uint[] p = new uint[64];
    for (int i = 0; i < 32; i++) p[i * 2] = keyData[31 - i];
    for (int i = 0; i < 5; i++) p[1 + i * 2 + (i > 0 ? 4 : 0)] = 0; // overwritten below with exact source indices
    p[1] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(0, 4)); p[7] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(4, 4));
    p[11] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(8, 4)); p[13] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(12, 4)); p[15] = BinaryPrimitives.ReadUInt32LittleEndian(chain.AsSpan(16, 4));
    unchecked
    {
        int len = 32, k = 0; uint a = 0xBCA24215, b = 0xBD194331, c = 0xB99EAC12;
        while (len >= 3) { a += keyData[k]; b += keyData[k + 1]; c += keyData[k + 2]; Mix1(ref a, ref b, ref c); k += 3; len -= 3; }
        c += 32; if (len >= 1) a += keyData[k]; if (len >= 2) a += keyData[k + 1]; Tail1(ref a, ref b, ref c);
        p[3] = a; p[5] = b; p[9] = c; c = 1315423911; for (int i = 0; i <= 16; i++) c ^= (c << 5) + p[i] + (c >> 2); p[17] = c;
        c = 5381; for (int i = 0; i <= 17; i++) c = ((c << 5) + c) + p[i]; p[19] = c;
        for (int i = 10; i <= 31; i++)
        {
            len = i * 2; k = 0; a = 0x16B997C8; b = 0x48744D94; c = 0xBA06742F;
            while (len >= 3) { a += p[k]; b += p[k + 1]; c += p[k + 2]; Mix2(ref a, ref b, ref c); k += 3; len -= 3; }
            c += (uint)(i * 2); if (len >= 1) a += p[k]; if (len >= 2) a += p[k + 1]; Tail2(ref a, ref b, ref c); p[i * 2 + 1] = c;
        }
    }
    return p;
}
static void Mix1(ref uint a, ref uint b, ref uint c)
{
    a-=b;a-=c;a^=c>>8;b-=c;b-=a;b^=a<<9;c-=a;c-=b;c^=b>>13; a-=b;a-=c;a^=c>>9;b-=c;b-=a;b^=a<<6;c-=a;c-=b;c^=b>>4; a-=b;a-=c;a^=c>>8;b-=c;b-=a;b^=a<<3;c-=a;c-=b;c^=b>>15;
}
static void Tail1(ref uint a, ref uint b, ref uint c)
{
    a-=b;a-=c;a^=c>>4;b-=c;b-=a;b^=a<<9;c-=a;c-=b;c^=b>>19; a-=b;a-=c;a^=c>>11;b-=c;b-=a;b^=a<<14;c-=a;c-=b;c^=b>>5; a-=b;a-=c;a^=c>>9;b-=c;b-=a;b^=a<<12;c-=a;c-=b;c^=b>>3;
}
static void Mix2(ref uint a, ref uint b, ref uint c)
{
    a-=b;a-=c;a^=c>>9;b-=c;b-=a;b^=a<<3;c-=a;c-=b;c^=b>>12; a-=b;a-=c;a^=c>>11;b-=c;b-=a;b&=a<<7;c-=a;c-=b;c^=b>>10; a-=b;a-=c;a^=c>>4;b-=c;b-=a;b^=a<<1;c-=a;c-=b;c^=b>>8;
}
static void Tail2(ref uint a, ref uint b, ref uint c)
{
    a-=b;a-=c;a^=c>>11;b-=c;b-=a;b^=a<<1;c-=a;c-=b;c^=b>>15; a-=b;a-=c;a^=c>>2;b-=c;b-=a;b^=a<<7;c-=a;c-=b;c^=b>>9; a-=b;a-=c;a^=c>>1;b-=c;b-=a;b^=a<<3;c-=a;c-=b;c|=b>>5;
}
static (uint[] Schedule, byte[] Chain) LegacyMaterial(string password, byte ivByte)
{
    object result = typeof(PakArchiveReader).GetMethod("CreateLegacyKeyMaterial", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.Invoke(null, new object[] { password, ivByte })!;
    var type = result.GetType();
    return ((uint[])type.GetField("Item1")!.GetValue(result)!, (byte[])type.GetField("Item2")!.GetValue(result)!);
}
static byte[] EncryptLegacyDes(byte[] input, string password)
{
    var (schedule, chain) = LegacyMaterial(password, 0x8F);
    return EncryptLegacy(input, schedule, chain);
}
static byte[] EncryptLegacy(byte[] input, uint[] schedule, byte[] chain)
{
    byte[] output = new byte[input.Length];
    typeof(PakArchiveReader).GetMethod("EncryptLegacyCbc", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(byte[]), typeof(byte[]), typeof(uint[]), typeof(byte[]) }, null)!.Invoke(null, new object[] { input, output, schedule, chain });
    return output;
}
static byte[] Compress(byte[] input) { using var output = new MemoryStream(); using (var z = new ZLibStream(output, CompressionLevel.SmallestSize, true)) z.Write(input); return output.ToArray(); }
static string WriteTemp(byte[] file) { string path = Path.Combine(Path.GetTempPath(), $"pak-{Guid.NewGuid():N}.pak"); File.WriteAllBytes(path, file); return path; }
static void Assert(bool ok, string why) { if (!ok) throw new Exception(why); }












