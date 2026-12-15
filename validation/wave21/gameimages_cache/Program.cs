using GameOfGeeM2.CSharp.ClientHge.ReadResources;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var tick = 0u;
var archive = new FakeArchive();
var renderer = new FakeRenderer();
using var images = new GameImages(archive, renderer, tickCount: () => tick);

object? first = images.GetCachedImage(0, out int x, out int y);
Check(first is not null && archive.ReadCount == 1, "initial lazy load");
Check(x == -3 && y == 7, "origin propagated");

tick = 2_000;
_ = images.GetCachedImage(0, out _, out _);
Check(renderer.DisposeCount == 0 && archive.ReadCount == 1,
    "cached texture remains live before ten seconds");

tick = 10_001;
object? second = images.GetCachedImage(0, out _, out _);
Check(second is not null && archive.ReadCount == 2,
    "stale texture is reloaded after the ten-second sweep");
Check(renderer.DisposeCount == 1,
    "three-second idle texture is released by FreeOldMemorys_Ex");

Console.WriteLine("GameImages cache sweep checks passed.");

sealed class FakeArchive : IGameImageArchive
{
    public int ImageCount => 1;
    public string FileName => "cache.wzl";
    public int ReadCount { get; private set; }
    public bool TryGetImageSize(int index, out int width, out int height, out short originX, out short originY)
    {
        width = 2; height = 2; originX = -3; originY = 7; return index == 0;
    }
    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false)
    {
        if (index != 0) return null;
        ReadCount++;
        return new GameImagePixels(2, 2, -3, 7, 32,
            new byte[] { 1, 2, 3, 255, 4, 5, 6, 255, 7, 8, 9, 255, 10, 11, 12, 255 });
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
