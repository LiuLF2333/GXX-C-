using System.Buffers.Binary;
using GameOfGeeM2.CSharp.ClientHge.ReadResources;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string root = Path.Combine(Path.GetTempPath(), "gxx-wis-archive-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
string file = Path.Combine(root, "fixture.wis");
byte[] palette = new byte[256 * 4];
for (int i = 0; i < 256; i++)
{
    palette[i * 4] = (byte)i;
    palette[i * 4 + 1] = (byte)(255 - i);
    palette[i * 4 + 2] = (byte)(i / 2);
    palette[i * 4 + 3] = 0;
}

try
{
    // One 3x2 uncompressed WIS image at offset 512, followed by the 12-byte
    // reverse index record scanned by TWisImages.LoadIndex.
    byte[] bytes = new byte[512 + 12 + 6 + 12];
    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(512 + 4), 3);
    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(512 + 6), 2);
    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(512 + 8), -7);
    BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(512 + 10), 9);
    new byte[] { 1, 2, 3, 4, 5, 6 }.CopyTo(bytes, 512 + 12);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(530), 512);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(534), 6);
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(538), 0);
    File.WriteAllBytes(file, bytes);

    string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Wis.pas"));
    Check(pascal.Contains("Move(SrcP^, Source.ScanLine[I]^, nWidth)", StringComparison.Ordinal),
        "Delphi source writes sequential WIS rows into indexed DIB scan lines");

    using var archive = new WisGameImageArchive(file, palette);
    Check(archive.ImageCount == 1, "WIS trailing index is exposed by the archive adapter");
    Check(archive.TryGetImageSize(0, out int width, out int height, out short x, out short y),
        "image metadata is readable before first pixel load");
    Check(width == 3 && height == 2 && x == -7 && y == 9, "width, height and signed origins are preserved");

    GameImagePixels? normal = archive.ReadImage(0, GameImageVariant.Normal);
    Check(normal is not null, "common archive path can decode a WIS image");
    Check(normal!.BitsPerPixel == 8 && normal.Palette.Length == 1024, "WIS pixels retain the supplied BGRA palette");
    Check(normal.Pixels.Span.SequenceEqual(new byte[] { 4, 5, 6, 1, 2, 3 }),
        "WIS bottom-up DIB rows are normalized for the common top-down contract");
    Check(normal.OriginX == -7 && normal.OriginY == 9, "decoded pixel origins are preserved");
    Check(archive.ReadImage(1, GameImageVariant.Normal) is null, "out-of-range index returns no image");
    Check(archive.ReadImage(0, GameImageVariant.Gray)!.Pixels.Span.SequenceEqual(normal.Pixels.Span),
        "variant transforms remain owned by the shared renderer");

    var sharedRenderer = new ProbeRenderer();
    using (var library = new GameImages(new WisGameImageArchive(file, palette), sharedRenderer,
               tickCount: () => 20_000))
    {
        Check(library.ImageCount == 1, "the common GameImages cache accepts the WIS adapter");
        Check(ReferenceEquals(library.GetCachedImage(0, out int imageX, out int imageY), sharedRenderer.Texture),
            "the shared renderer creates and returns the cached WIS texture");
        Check(imageX == -7 && imageY == 9 && sharedRenderer.LastImage is { BitsPerPixel: 8 },
            "the shared renderer receives normalized WIS pixels and signed origin");
    }
    Check(sharedRenderer.Disposed == 1, "GameImages owns and releases its texture while disposing the WIS archive");

    bool rejectedPalette = false;
    try { using var invalid = new WisGameImageArchive(file, new byte[12]); }
    catch (ArgumentException) { rejectedPalette = true; }
    Check(rejectedPalette, "short WIS palette is rejected before rendering");

    Console.WriteLine("WIS common archive adapter checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

sealed class ProbeRenderer : IGameImageRenderer
{
    public object Texture { get; } = new();
    public GameImagePixels? LastImage { get; private set; }
    public int Disposed { get; private set; }

    public object CreateTexture(GameImagePixels image, GameImageVariant variant, uint transparentColor, bool d3dFormat)
    {
        LastImage = image;
        return Texture;
    }

    public object CreateBitmap(GameImagePixels image) => new object();
    public void DrawZoom(object canvas, object bitmap, int x, int y, int width, int height) { }
    public void DrawZoomEx(object canvas, int x, int y, object bitmap, int width, int height, bool leftZero) { }
    public void DisposeResource(object resource) => Disposed++;
}
