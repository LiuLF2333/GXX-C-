using GameOfGeeM2.CSharp.ClientHge.ReadResources;

var tempDirectory = Path.Combine(Path.GetTempPath(), "gxx-uib-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDirectory);
try
{
    var decoder = new Decoder();
    var renderer = new Renderer();
    var updates = new Updates();
    using var images = new TUibImages(decoder, renderer, updates, () => 1000);
    if (images.GetSurfaceByName(Path.Combine(tempDirectory, "before-init.dib")) is not null || images.FileNames.Count != 0)
        throw new Exception("Names property must not register or load images before Initialize.");
    images.Initialize();
    int index = images.GetIndexByName(Path.Combine(tempDirectory, "image.dib"));
    if (index != 0 || images.GetIndexByName(Path.Combine(tempDirectory, "IMAGE.DIB")) != 0)
        throw new Exception("Case-insensitive name indexing failed.");
    if (images.GetCachedImage(index, out int px, out int py) is null || px != -2 || py != 3)
        throw new Exception("Normal image load/origin failed.");
    if (images.GetCachedImage(index, out _, out _) is null || decoder.LoadCount != 1)
        throw new Exception("Normal image cache failed.");
    if (images.GetCachedGrayImage(index, out _, out _) is null || images.GetCachedBrightImage(index, out _, out _) is null)
        throw new Exception("Gray/bright variants failed.");
    if (!images.GetCachedImageSize(index, out int width, out int height, out px, out py) || width != 2 || height != 2 || px != -2 || py != 3)
        throw new Exception("Image-size lookup failed.");

    string surfacePath = Path.Combine(tempDirectory, "surface.dib");
    object? namedSurface = images.GetSurfaceByName(surfacePath);
    if (namedSurface is null || !ReferenceEquals(namedSurface, images.GetSurfaceByName(surfacePath)) || updates.Calls != 0)
        throw new Exception("Names property should load/cache directly without update requests.");

    string tinyPath = Path.Combine(tempDirectory, "tiny.dib");
    if (images.GetSurfaceByName(tinyPath) is not null)
        throw new Exception("Names property must retain LoadDxImage's width*height > 4 guard.");

    int missing = images.GetIndexByName(Path.Combine(tempDirectory, "missing.dib"));
    if (images.GetSurfaceByName(Path.Combine(tempDirectory, "missing.dib")) is not null || updates.Calls != 0)
        throw new Exception("Names property must not request automatic update for a missing file.");
    _ = images.GetCachedImage(missing, out _, out _);
    _ = images.GetCachedImage(missing, out _, out _);
    if (updates.Calls != 1) throw new Exception($"Missing-image update should be requested once; got {updates.Calls}, decoder {decoder.LoadCount}.");
    updates.LastCallback!(new MemoryStream(new byte[] { 1, 2, 3 }));
    if (!File.ReadAllBytes(Path.Combine(tempDirectory, "missing.dib")).SequenceEqual(new byte[] { 1, 2, 3 }))
        throw new Exception("Update callback did not save payload.");
    images.ReleaseGraphicsResources();
    if (renderer.Disposals < 3) throw new Exception("Reusable graphics-resource release did not free cached variants.");
    images.Initialize();
    if (!images.Initialized) throw new Exception("UIB image library must remain reusable after device-resource release.");
    if (images.GetCachedImage(index, out _, out _) is null)
        throw new Exception("UIB cache must rebuild after reusable graphics-resource release.");
    Console.WriteLine("PASS: UIB naming, lazy cache, variants, size metadata and update callback");
}
finally
{
    Directory.Delete(tempDirectory, recursive: true);
}

sealed class Decoder : IUibImageDecoder
{
    public int LoadCount { get; private set; }
    public GameImagePixels? Load(string fileName)
    {
        LoadCount++;
        if (fileName.EndsWith("missing.dib", StringComparison.OrdinalIgnoreCase) && !File.Exists(fileName)) return null;
        if (fileName.EndsWith("surface.dib", StringComparison.OrdinalIgnoreCase))
            return new GameImagePixels(3, 2, -2, 3, 32, new byte[24]);
        return new GameImagePixels(2, 2, -2, 3, 32, new byte[16]);
    }
}

sealed class Renderer : IGameImageRenderer
{
    public int Disposals { get; private set; }
    public object CreateTexture(GameImagePixels image, GameImageVariant variant, uint transparentColor, bool d3dFormat) => new object();
    public object CreateBitmap(GameImagePixels image) => new object();
    public void DrawZoom(object canvas, object bitmap, int x, int y, int width, int height) { }
    public void DrawZoomEx(object canvas, int x, int y, object bitmap, int width, int height, bool leftZero) { }
    public void DisposeResource(object resource) => Disposals++;
}

sealed class Updates : IUibImageUpdateHost
{
    public bool AutoUpdate => true;
    public bool DeviceInitialized => true;
    public int Calls { get; private set; }
    public Action<Stream?>? LastCallback { get; private set; }
    public bool Add(string fileName, int imageIndex, Action<Stream?> completed)
    {
        Calls++;
        LastCallback = completed;
        return true;
    }
}
