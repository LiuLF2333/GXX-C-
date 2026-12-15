using GameOfGeeM2.CSharp.ClientHge.ReadResources;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var archive = new TestArchive();
var renderer = new RecordingRenderer();
using var images = new GameImages(archive, renderer);
object canvas = new();

images.DrawZoomEx(canvas, 17, 31, 0, 1.5, leftZero: false);
Check(renderer.DrawCalls.Count == 1, "non-unit zoom draws the decoded bitmap");
DrawCall first = renderer.DrawCalls[0];
Check(ReferenceEquals(first.Canvas, canvas), "draw receives the original canvas");
Check(ReferenceEquals(first.Bitmap, renderer.Bitmap), "draw receives the decoded bitmap");
Check(first.X == 17 && first.Y == 31, "draw preserves the Delphi origin coordinates");
Check(first.Width == 20 && first.Height == 10, "zoom 1.5 applies Delphi nearest-even sizing to 13x7");
Check(!first.LeftZero, "draw preserves the non-left-zero placement mode");

images.DrawZoomEx(canvas, 3, 4, 0, 0.5, leftZero: true);
DrawCall second = renderer.DrawCalls[1];
Check(second.X == 3 && second.Y == 4, "second draw preserves its origin coordinates");
Check(second.Width == 6 && second.Height == 4, "zoom 0.5 rounds 6.5x3.5 to 6x4 using Delphi nearest-even rounding");
Check(second.LeftZero, "draw preserves the left-zero placement mode");

images.DrawZoomEx(canvas, 0, 0, 0, 0.04, leftZero: true);
Check(renderer.DrawCalls.Count == 2, "rounded zero-sized zoom is not drawn");

Console.WriteLine("GameImages DrawZoomEx Wave13/019 checks passed.");

sealed class TestArchive : IGameImageArchive
{
    public int ImageCount => 1;
    public string FileName => "test.wil";
    public bool TryGetImageSize(int index, out int width, out int height, out short originX, out short originY)
    {
        width = 13;
        height = 7;
        originX = -2;
        originY = 3;
        return index == 0;
    }

    public GameImagePixels? ReadImage(int index, GameImageVariant variant, bool resetWzlAlpha = false) =>
        index == 0 ? new GameImagePixels(13, 7, -2, 3, 32, new byte[13 * 7 * 4]) : null;

    public void Dispose() { }
}

sealed record DrawCall(object Canvas, int X, int Y, object Bitmap, int Width, int Height, bool LeftZero);

sealed class RecordingRenderer : IGameImageRenderer
{
    public object Bitmap { get; } = new();
    public List<DrawCall> DrawCalls { get; } = new();
    public object CreateTexture(GameImagePixels image, GameImageVariant variant, uint transparentColor, bool d3dFormat) => new();
    public object CreateBitmap(GameImagePixels image) => Bitmap;
    public void DrawZoom(object canvas, object bitmap, int x, int y, int width, int height) { }
    public void DrawZoomEx(object canvas, int x, int y, object bitmap, int width, int height, bool leftZero) =>
        DrawCalls.Add(new DrawCall(canvas, x, y, bitmap, width, height, leftZero));
    public void DisposeResource(object resource) { }
}
