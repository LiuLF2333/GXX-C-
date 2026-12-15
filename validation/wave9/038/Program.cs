using GameOfGeeM2.CSharp.LoginSrv;

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RunGateVerifyCodeUtils.pas"));
string loginSrvDelphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LoginSrvVerifyCodeUtils.pas"));
Check(delphi.Contains("procedure DrawBackGround(G: TGPGraphics; R: TRect);", StringComparison.Ordinal),
    "RunGate background routine has no DrawNoise gate");
Check(delphi.Contains("DrawNoise(G, R.Right - R.Left, R.Bottom - R.Top);", StringComparison.Ordinal) &&
      delphi.Contains("DrawLineNoise(G, R.Right - R.Left, R.Bottom - R.Top, CaptchaBackgroundColorTo);", StringComparison.Ordinal),
    "RunGate background always draws dot and line noise");
Check(delphi.Contains("DrawBackGround(G, Bitmap.Canvas.ClipRect);", StringComparison.Ordinal) &&
      delphi.Contains("if DrawNoise then\r\n      DrawArbitraryShape", StringComparison.Ordinal),
    "RunGate DrawNoise flag gates only the arbitrary shape");
Check(loginSrvDelphi.Contains("procedure DrawBackGround(G: TGPGraphics; R: TRect; IsDrawNoise: Boolean);", StringComparison.Ordinal) &&
      loginSrvDelphi.Contains("if IsDrawNoise then", StringComparison.Ordinal) &&
      loginSrvDelphi.Contains("DrawBackGround(G, Bitmap.Canvas.ClipRect, DrawNoise);", StringComparison.Ordinal),
    "LoginSrv has a separate DrawNoise gate for the background marks");

// Exercise the staged production renderer entry point against RunGate's source contract.
var quiet = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("Q", quiet, new VerifyFont("Arial", 10, 0, 0),
    waveValue: 0, drawNoise: false, random: new FixedRandom(), drawBackgroundNoise: true);
Check(quiet.Events.SequenceEqual(new[] { "smoothing", "hatch", "dots", "lines", "smoothing", "text", "blit" }),
    "RunGate DrawNoise=false retains background marks and suppresses only the curve");
Check(quiet.Ellipses == 81 && quiet.Lines == 97 && quiet.Curves == 0,
    "false path emits dot and line noise without the arbitrary curve");

var noisy = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("Q", noisy, new VerifyFont("Arial", 10, 0, 0),
    waveValue: 0, drawNoise: true, random: new FixedRandom(), drawBackgroundNoise: true);
Check(noisy.Events.SequenceEqual(new[] { "smoothing", "hatch", "dots", "lines", "smoothing", "text", "blit", "curve" }),
    "production LoginSrv DrawNoise=true emits all noise in source order");
Check(noisy.Ellipses == 81 && noisy.Lines == 97 && noisy.Curves == 1,
    "production true path retains all background and shape noise");

var loginSrvQuiet = new RecordingRenderer();
VerifyCodeUtils.MakeVerifyCode("Q", loginSrvQuiet, new VerifyFont("Arial", 10, 0, 0),
    waveValue: 0, drawNoise: false, random: new FixedRandom());
Check(loginSrvQuiet.Ellipses == 0 && loginSrvQuiet.Lines == 0 && loginSrvQuiet.Curves == 0,
    "LoginSrv default keeps its own DrawNoise=false background contract");

Console.WriteLine("Wave9/038 RunGate verify-code DrawNoise checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FixedRandom : IVerifyCodeRandom
{
    public int Next(int maxExclusive) => maxExclusive <= 0 ? 0 : 0;
}

sealed class ArrayBitmap : IVerifyCodeBitmap
{
    private readonly int[] _pixels;
    public ArrayBitmap(int width, int height) { Width = width; Height = height; _pixels = new int[checked(width * height)]; }
    public int Width { get; }
    public int Height { get; }
    public int GetPixel(int x, int y) => _pixels[checked(y * Width + x)];
    public void SetPixel(int x, int y, int color) => _pixels[checked(y * Width + x)] = color;
    public void Dispose() { }
}

sealed class RecordingRenderer : IVerifyCodeRenderer
{
    public VerifyRect ClipRect => new(0, 0, 120, 40);
    public int Width => 120;
    public int Height => 40;
    public List<string> Events { get; } = [];
    public int Ellipses { get; private set; }
    public int Lines { get; private set; }
    public int Curves { get; private set; }
    public int ColorToRgb(int delphiColor) => delphiColor;
    public void SetSmoothingMode(VerifySmoothingMode mode) => Events.Add("smoothing");
    public void SetTextRenderingHint(VerifyTextRenderingHint hint) { }
    public void FillHatchRectangle(VerifyRect rectangle, VerifyHatchStyle hatchStyle,
        uint foregroundArgb, uint backgroundArgb) => Events.Add("hatch");
    public void FillEllipse(float x, float y, float width, float height,
        uint foregroundArgb, uint backgroundArgb)
    {
        if (Ellipses++ == 0) Events.Add("dots");
    }
    public void DrawLine(float x1, float y1, float x2, float y2, uint colorArgb, float width)
    {
        if (Lines++ == 0) Events.Add("lines");
    }
    public void DrawClosedCurve(ReadOnlySpan<VerifyPointF> points, float tension, uint colorArgb, float width)
    { Curves++; Events.Add("curve"); }
    public IVerifyCodeBitmap CreateBitmap(int width, int height) => new ArrayBitmap(width, height);
    public void FillBitmap(IVerifyCodeBitmap bitmap, int color)
    {
        for (int y = 0; y < bitmap.Height; y++)
            for (int x = 0; x < bitmap.Width; x++) bitmap.SetPixel(x, y, color);
    }
    public bool IsFontFamilyAvailable(string familyName, byte style) => true;
    public void FillStringPath(IVerifyCodeBitmap bitmap, string text, string familyName, byte style,
        float sizePoints, VerifyRectF layout, VerifyStringAlignment horizontalAlignment,
        VerifyStringAlignment verticalAlignment, VerifyHotkeyPrefix hotkeyPrefix, uint colorArgb) => Events.Add("text");
    public void DrawBitmapColorKey(IVerifyCodeBitmap source, int destinationX, int destinationY,
        int transparentColor) => Events.Add("blit");
}
