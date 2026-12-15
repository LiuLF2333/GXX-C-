using GameOfGeeM2.CSharp.LoginSrv;
using GameOfGeeM2.CSharp.M2Engine;

var renderer = new RecordingRenderer();
var random = new ZeroRandom();
M2VerifyCodeUtils.MakeVerifyCode(
    "A7bZ",
    renderer,
    new VerifyFont("TestSans", 12, 1, 0x000000FF),
    waveValue: 0,
    random: random);

Check(renderer.Events[0] == "smoothing", "M2 sets anti-aliased smoothing first");
Check(renderer.HatchCount == 1, "M2 always paints the hatched background");
Check(renderer.EllipseCount > 0 && renderer.LineCount > 0,
    "M2 always paints both background dot and line noise");
Check(renderer.Text == "A7bZ" && renderer.BlitCount == 1,
    "M2 draws and composites the caller-provided text");
Check(renderer.CurveCount > 0,
    "M2 defaults DrawNoise to true and paints the final arbitrary shape");
Check(random.Calls > renderer.EllipseCount * 2,
    "background speckle and line geometry consume the caller's source-compatible random stream");

var emptyRenderer = new RecordingRenderer();
M2VerifyCodeUtils.MakeVerifyCode(
    string.Empty,
    emptyRenderer,
    new VerifyFont("TestSans", 12, 0, 0),
    waveValue: 0,
    random: new ZeroRandom());
Check(emptyRenderer.HatchCount == 1 && emptyRenderer.EllipseCount > 0 && emptyRenderer.LineCount > 0,
    "the M2 source paints the background before its empty-code text guard");
Check(emptyRenderer.BlitCount == 0 && emptyRenderer.CurveCount > 0,
    "empty code skips text while the default final curve is still drawn");

Console.WriteLine("M2Engine verification-code facade checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class ZeroRandom : IVerifyCodeRandom
{
    public int Calls { get; private set; }
    public int Next(int maxExclusive)
    {
        Calls++;
        return maxExclusive <= 0 ? 0 : 0;
    }
}

sealed class RecordingBitmap(int width, int height) : IVerifyCodeBitmap
{
    private readonly int[] _pixels = new int[checked(width * height)];
    public int Width { get; } = width;
    public int Height { get; } = height;
    public int GetPixel(int x, int y) => _pixels[checked(y * Width + x)];
    public void SetPixel(int x, int y, int color) => _pixels[checked(y * Width + x)] = color;
    public void Dispose() { }
}

sealed class RecordingRenderer : IVerifyCodeRenderer
{
    private readonly List<string> _events = new();
    public IReadOnlyList<string> Events => _events;
    public VerifyRect ClipRect => new(0, 0, 120, 40);
    public int Width => 120;
    public int Height => 40;
    public int HatchCount { get; private set; }
    public int EllipseCount { get; private set; }
    public int LineCount { get; private set; }
    public int CurveCount { get; private set; }
    public int BlitCount { get; private set; }
    public string? Text { get; private set; }

    public int ColorToRgb(int delphiColor) => delphiColor;
    public void SetSmoothingMode(VerifySmoothingMode mode) => _events.Add("smoothing");
    public void SetTextRenderingHint(VerifyTextRenderingHint hint) => _events.Add("text-hint");
    public void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle,
        uint foregroundArgb, uint backgroundArgb)
    {
        HatchCount++;
        _events.Add("hatch");
    }
    public void FillEllipse(float x, float y, float width, float height,
        uint foregroundArgb, uint backgroundArgb)
    {
        EllipseCount++;
        _events.Add("dot");
    }
    public void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width)
    {
        LineCount++;
        _events.Add("line");
    }
    public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension,
        uint colorArgb, float width)
    {
        CurveCount++;
        _events.Add("curve");
    }
    public IVerifyCodeBitmap CreateBitmap(int width, int height) => new RecordingBitmap(width, height);
    public void FillBitmap(IVerifyCodeBitmap bitmap, int color)
    {
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++) bitmap.SetPixel(x, y, color);
        _events.Add("bitmap-fill");
    }
    public bool IsFontFamilyAvailable(string familyName, byte style) => true;
    public void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName,
        byte style, float sizePoints, VerifyRectF layout, VerifyStringAlignment horizontalAlignment,
        VerifyStringAlignment verticalAlignment, VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb)
    {
        Text = text;
        _events.Add("text");
        bitmap.SetPixel(0, 0, unchecked((int)colorArgb));
    }
    public void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX,
        int destinationY, int transparentColor)
    {
        BlitCount++;
        _events.Add("blit");
    }
}
