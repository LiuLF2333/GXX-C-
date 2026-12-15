using GameOfGeeM2.CSharp.LoginSrv;

var renderer = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("A7bZ", renderer, new VerifyFont("MissingFont", 12, 1, 0x000000FF),
    waveValue: 0, drawNoise: true, random: new FixedRandom());
if (!renderer.Hatch || renderer.Ellipses <= 0 || renderer.Lines <= 0 || renderer.Curves != 1 ||
    renderer.PathText != "A7bZ" || renderer.Blit != 1 || renderer.UsedFallback != "Arial")
    throw new Exception("captcha render smoke test failed");

var wave = new ArrayBitmap(3, 2);
for (int y = 0; y < wave.Height; y++)
    for (int x = 0; x < wave.Width; x++)
        wave.SetPixel(x, y, (y * wave.Width) + x + 1);
VerifyCodeUtils.ProduceWave(wave, 0);
if (wave.GetPixel(0, 0) != 1 || wave.GetPixel(2, 1) != 6)
    throw new Exception("zero-distortion pixel copy failed");
// Delphi keeps the hatch background but gates background dots, lines, and the arbitrary curve.
var quietRenderer = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("Q", quietRenderer, new VerifyFont("Arial", 10, 0, 0),
    waveValue: 0, drawNoise: false, random: new FixedRandom());
if (!quietRenderer.Hatch || quietRenderer.Ellipses != 0 || quietRenderer.Lines != 0 || quietRenderer.Curves != 0 || quietRenderer.PathText != "Q")
    throw new Exception("drawNoise=false must keep the hatch and captcha while suppressing background dots/lines and the arbitrary curve");

Console.WriteLine("verify-code smoke checks passed");

sealed class FixedRandom : IVerifyCodeRandom
{
    public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : 0;
}

sealed class ArrayBitmap : IVerifyCodeBitmap
{
    private readonly int[] _data;
    public ArrayBitmap(int width, int height) { Width = width; Height = height; _data = new int[width * height]; }
    public int Width { get; }
    public int Height { get; }
    public int GetPixel(int x, int y) => _data[y * Width + x];
    public void SetPixel(int x, int y, int color) => _data[y * Width + x] = color;
    public void Dispose() { }
}

sealed class RecordingRenderer : IVerifyCodeRenderer
{
    public VerifyRect ClipRect => new(0, 0, 120, 40);
    public int Width => 120;
    public int Height => 40;
    public bool Hatch;
    public int Ellipses;
    public int Lines;
    public int Curves;
    public int Blit;
    public string? PathText;
    public string? UsedFallback;
    public int ColorToRgb(int delphiColor) => delphiColor;
    public void SetSmoothingMode(VerifySmoothingMode mode) { }
    public void SetTextRenderingHint(VerifyTextRenderingHint hint) { }
    public void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle, uint foregroundArgb, uint backgroundArgb) => Hatch = true;
    public void FillEllipse(float x, float y, float width, float height, uint foregroundArgb, uint backgroundArgb) => Ellipses++;
    public void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width) => Lines++;
    public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension, uint colorArgb, float width) => Curves++;
    public IVerifyCodeBitmap CreateBitmap(int width, int height) => new ArrayBitmap(width, height);
    public void FillBitmap(IVerifyCodeBitmap bitmap, int color)
    {
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++) bitmap.SetPixel(x, y, color);
    }
    public bool IsFontFamilyAvailable(string familyName, byte style) => false;
    public void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName, byte style, float sizePoints,
        VerifyRectF layout, VerifyStringAlignment horizontalAlignment, VerifyStringAlignment verticalAlignment,
        VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb)
    { PathText = text; UsedFallback = familyName; bitmap.SetPixel(1, 1, unchecked((int)colorArgb)); }
    public void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX, int destinationY, int transparentColor) => Blit++;
}
