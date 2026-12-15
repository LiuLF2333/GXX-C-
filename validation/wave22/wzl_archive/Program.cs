using System.Buffers.Binary;
using GameOfGeeM2.CSharp.ClientHge.ReadResources;

var root = Path.Combine(Path.GetTempPath(), "wzl-archive-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string wzlPath = Path.Combine(root, "sample.wzl");
    string wzxPath = Path.Combine(root, "sample.wzx");
    const int imageOffset = 64;
    const int width = 3;
    const int height = 2;
    const int stride = 4;
    byte[] wzl = new byte[imageOffset + 16 + stride * height];
    wzl[0] = 25;
    System.Text.Encoding.ASCII.GetBytes("WEMADE Entertainment inc.").CopyTo(wzl, 1);
    BinaryPrimitives.WriteInt32LittleEndian(wzl.AsSpan(44), 1);
    BinaryPrimitives.WriteInt32LittleEndian(wzl.AsSpan(48), 256);
    BinaryPrimitives.WriteInt32LittleEndian(wzl.AsSpan(52), 1024);
    wzl[imageOffset] = (byte)WzlPixelFormat.EightBit;
    BinaryPrimitives.WriteInt16LittleEndian(wzl.AsSpan(imageOffset + 4), width);
    BinaryPrimitives.WriteInt16LittleEndian(wzl.AsSpan(imageOffset + 6), height);
    BinaryPrimitives.WriteInt16LittleEndian(wzl.AsSpan(imageOffset + 8), -2);
    BinaryPrimitives.WriteInt16LittleEndian(wzl.AsSpan(imageOffset + 10), 5);
    // Delphi TDIB rows are bottom-up in the archive.
    new byte[] { 1, 2, 3, 0, 4, 5, 6, 0 }.CopyTo(wzl, imageOffset + 16);
    File.WriteAllBytes(wzlPath, wzl);

    byte[] wzx = new byte[52];
    wzx[0] = 25;
    System.Text.Encoding.ASCII.GetBytes("WEMADE Entertainment inc.").CopyTo(wzx, 1);
    BinaryPrimitives.WriteInt32LittleEndian(wzx.AsSpan(44), 1);
    BinaryPrimitives.WriteInt32LittleEndian(wzx.AsSpan(48), imageOffset);
    File.WriteAllBytes(wzxPath, wzx);

    var palette = new byte[1024];
    using var reader = new WzlArchiveReader(wzlPath, wzxPath, palette);
    if (reader.ImageCount != 1 || reader.IndexCount != 1)
        throw new Exception("WZL/WZX header or index parse failed.");
    if (!reader.TryGetImageSize(0, out int w, out int h, out short x, out short y) ||
        w != width || h != height || x != -2 || y != 5)
        throw new Exception("WZL metadata projection failed.");
    var decoded = reader.ReadImage(0, GameImageVariant.Normal) ?? throw new Exception("WZL image was not decoded.");
    if (!decoded.Pixels.Span.SequenceEqual(new byte[] { 4, 5, 6, 0, 1, 2, 3, 0 }) ||
        decoded.Palette.Length != 1024)
        throw new Exception("WZL bottom-up row normalization or palette projection failed.");
    if (!reader.TryGetImageInfo(0, out var info) || info.PixelFormat != WzlPixelFormat.EightBit)
        throw new Exception("WZL image info projection failed.");
    Console.WriteLine("WZL/WZX metadata, index, palette, and shared archive projection checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}
