using GameOfGeeM2.CSharp.ClientHge.ReadResources;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

uint tick = 0;
var archive = new FakeArchive(3);
var renderer = new FakeRenderer();
using var images = new GameImages(archive, renderer, tickCount: () => tick);

_ = images.GetCachedImage(0, out _, out _);
_ = images.GetCachedImage(1, out _, out _);
_ = images.GetCachedImage(2, out _, out _);
Check(images.NormalCacheOrder.SequenceEqual(new[] { 0, 1, 2 }), "initial cache order");

tick = 10_001;
_ = images.GetCachedImage(0, out _, out _);
Check(renderer.DisposeCount == 3, "full reverse sweep releases both stale entries");
Check(images.NormalCacheOrder.SequenceEqual(new[] { 0 }), "fresh entry remains in cache");
Check(archive.ReadCount == 4, "fresh entry was reloaded after stale eviction");

Console.WriteLine("GameImages full sweep checks passed.");

sealed class FakeArchive : IGameImageArchive
{
    private readonly int _count;
    public FakeArchive(int count) => _count = count;
    public int ImageCount => _count;
    public string FileName => "cache.wzl";
    public int ReadCount { get; private set; }
    public bool TryGetImageSize(int index, out int width, out int height, out short originX, out short originY)
    { width = height = 1; originX = originY = 0; return (uint)index < (uint)_count; }
    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false)
    {
        if ((uint)index >= (uint)_count) return null;
        ReadCount++;
        return new GameImagePixels(1, 1, 0, 0, 32, new byte[] { 1, 2, 3, 255 });
    }
    public void Dispose() { }
}

sealed class FakeRenderer : IGameImageRenderer
{
    public int DisposeCount { get; private set; }
    public object CreateTexture(GameImagePixels image, GameImageVariant variant, uint transparentColor, bool d3dFormat) => new object();
    public object CreateBitmap(GameImagePixels image) => new object();
    public void DrawZoom(object canvas, object bitmap, int x, int y, int width, int height) { }
    public void DrawZoomEx(object canvas, int x, int y, object bitmap, int width, int height, bool leftZero) { }
    public void DisposeResource(object resource) => DisposeCount++;
}
