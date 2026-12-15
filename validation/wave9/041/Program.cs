using GameOfGeeM2.CSharp.LoginSrv;

var quiet = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("Q", quiet, new VerifyFont("Arial", 10, 0, 0),
    waveValue: 0, drawNoise: false, random: new FixedRandom());
Check(quiet.Events.SequenceEqual(new[] { "smoothing", "hatch", "smoothing", "captcha" }),
    "DrawNoise=false keeps hatch and captcha but skips dots, lines, and arbitrary curve");
Check(quiet.Ellipses == 0 && quiet.Lines == 0 && quiet.Curves == 0 && quiet.PathText == "Q",
    "quiet production render emits no noise primitives and still draws the supplied code");

var noisy = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("Q", noisy, new VerifyFont("Arial", 10, 0, 0),
    waveValue: 0, drawNoise: true, random: new FixedRandom());
Check(noisy.Events.SequenceEqual(new[] { "smoothing", "hatch", "dot", "lines", "smoothing", "captcha", "curve" }),
    "DrawNoise=true preserves the Delphi rendering order");
Check(noisy.Ellipses == 81 && noisy.Lines == 97 && noisy.Curves == 1 && noisy.PathText == "Q",
    "production render emits expected dot, line, curve, and text operations");

var failing = new RecordingRenderer { ThrowAt = "dot" };
Expect<InvalidOperationException>(() => VerifyCodeUtils.MakeVerifyCode("Q", failing,
    new VerifyFont("Arial", 10, 0, 0), waveValue: 0, drawNoise: true, random: new FixedRandom()),
    "renderer failures propagate");
Check(failing.Events.SequenceEqual(new[] { "smoothing", "hatch", "dot" }),
    "a dot-rendering exception prevents subsequent production drawing operations");

Console.WriteLine("Wave9/041 production verify-code noise checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException($"Expected {typeof(TException).Name}: {message}");
}

sealed class FixedRandom : IVerifyCodeRandom
{
    public int Next(int maxExclusive) => 0;
}

sealed class ArrayBitmap : IVerifyCodeBitmap
{
    private readonly int[] _pixels;
    public ArrayBitmap(int width, int height) { Width = width; Height = height; _pixels = new int[width * height]; }
    public int Width { get; }
    public int Height { get; }
    public int GetPixel(int x, int y) => _pixels[y * Width + x];
    public void SetPixel(int x, int y, int color) => _pixels[y * Width + x] = color;
    public void Dispose() { }
}

sealed class RecordingRenderer : IVerifyCodeRenderer
{
    public VerifyRect ClipRect => new(0, 0, 120, 40);
    public int Width => 120;
    public int Height => 40;
    public List<string> Events { get; } = [];
    public int Ellipses;
    public int Lines;
    public int Curves;
    public string? PathText;
    public string? ThrowAt { get; init; }

    public int ColorToRgb(int delphiColor) => delphiColor;
    public void SetSmoothingMode(VerifySmoothingMode mode) => Events.Add("smoothing");
    public void SetTextRenderingHint(VerifyTextRenderingHint hint) { }
    public void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle,
        uint foregroundArgb, uint backgroundArgb) => Events.Add("hatch");
    public void FillEllipse(float x, float y, float width, float height,
        uint foregroundArgb, uint backgroundArgb)
    {
        if (Ellipses == 0) Record("dot");
        Ellipses++;
    }
    public void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width)
    {
        if (Lines == 0) Events.Add("lines");
        Lines++;
    }
    public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension,
        uint colorArgb, float width)
    {
        Events.Add("curve");
        Curves++;
    }
    public IVerifyCodeBitmap CreateBitmap(int width, int height) => new ArrayBitmap(width, height);
    public void FillBitmap(IVerifyCodeBitmap bitmap, int color)
    {
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++) bitmap.SetPixel(x, y, color);
    }
    public bool IsFontFamilyAvailable(string familyName, byte style) => true;
    public void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName,
        byte style, float sizePoints, VerifyRectF layout,
        VerifyStringAlignment horizontalAlignment, VerifyStringAlignment verticalAlignment,
        VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb)
    {
        Events.Add("captcha");
        PathText = text;
    }
    public void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX, int destinationY,
        int transparentColor) { }

    private void Record(string operation)
    {
        Events.Add(operation);
        if (operation == ThrowAt) throw new InvalidOperationException(operation);
    }
}
