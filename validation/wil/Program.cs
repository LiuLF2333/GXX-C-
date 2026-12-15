using System.Buffers.Binary;
using GameOfGeeM2.CSharp.ClientHge.ReadResources;

var root = Path.Combine(Path.GetTempPath(), "wil-port-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    var wilPath = Path.Combine(root, "sample.wil");
    var wixPath = Path.Combine(root, "sample.wix");
    const int paletteOffset = 56;
    const int paletteLength = 256 * 4;
    const int imageOffset = paletteOffset + paletteLength;
    var wil = new byte[imageOffset + 8 + 8];
    wil[0] = 25;
    System.Text.Encoding.ASCII.GetBytes("WEMADE Entertainment inc.").CopyTo(wil, 1);
    BinaryPrimitives.WriteInt32LittleEndian(wil.AsSpan(44), 1);
    BinaryPrimitives.WriteInt32LittleEndian(wil.AsSpan(48), 256);
    BinaryPrimitives.WriteInt32LittleEndian(wil.AsSpan(52), paletteLength);
    BinaryPrimitives.WriteInt32LittleEndian(wil.AsSpan(56), 0);
    // Entry 0 is BGRA; the remaining entries are also present, as in a full WIL palette.
    wil[paletteOffset + 0] = 10;
    wil[paletteOffset + 1] = 20;
    wil[paletteOffset + 2] = 30;
    wil[paletteOffset + 3] = 255;
    BinaryPrimitives.WriteInt16LittleEndian(wil.AsSpan(imageOffset), 3);
    BinaryPrimitives.WriteInt16LittleEndian(wil.AsSpan(imageOffset + 2), 2);
    BinaryPrimitives.WriteInt16LittleEndian(wil.AsSpan(imageOffset + 4), -2);
    BinaryPrimitives.WriteInt16LittleEndian(wil.AsSpan(imageOffset + 6), 5);
    // Width=3 indexed pixels means four-byte DIB scan lines; file/DIB order is bottom-up.
    new byte[] { 10, 11, 12, 0, 20, 21, 22, 0 }.CopyTo(wil, imageOffset + 8);
    File.WriteAllBytes(wilPath, wil);

    var wix = new byte[52];
    wix[0] = 25;
    System.Text.Encoding.ASCII.GetBytes("WEMADE Entertainment inc.").CopyTo(wix, 1);
    BinaryPrimitives.WriteInt32LittleEndian(wix.AsSpan(44), 1);
    BinaryPrimitives.WriteInt32LittleEndian(wix.AsSpan(48), imageOffset);
    File.WriteAllBytes(wixPath, wix);

    using var reader = new WilImageArchive(wilPath, wixPath);
    if (reader.ImageCount != 1 || reader.IndexCount != 1 || reader.BitsPerPixel != 8)
        throw new Exception("WIL/WIX header or color-depth parse failed.");
    if (!reader.TryGetImageSize(0, out int width, out int height, out short x, out short y) ||
        width != 3 || height != 2 || x != -2 || y != 5)
        throw new Exception("WIL image metadata parse failed.");
    var pixels = reader.ReadImage(0, GameImageVariant.Normal) ?? throw new Exception("Image record not decoded.");
    if (!pixels.Pixels.Span.SequenceEqual(new byte[] { 20, 21, 22, 0, 10, 11, 12, 0 }))
        throw new Exception("DIB row normalization failed.");
    if (pixels.Palette.Length != 1024 || pixels.Palette.Span[2] != 30)
        throw new Exception("Palette read failed.");
    Console.WriteLine("WIL/WIX synthetic header, metadata, palette, and bottom-up pixel tests passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}
