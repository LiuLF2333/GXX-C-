using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2EngineVerifyCodeUtils.pas"));
Check(pas.Contains("procedure DrawBackGround(G: TGPGraphics; R: TRect);", StringComparison.Ordinal),
    "M2Engine DrawBackGround has no DrawNoise flag");
Check(pas.Contains("DrawNoise(G, R.Right - R.left, R.Bottom - R.Top);\r\n  DrawLineNoise(G, R.Right - R.left, R.Bottom - R.Top, CaptchaBackgroundColorTo);",
        StringComparison.Ordinal),
    "M2Engine background always draws dots and lines after the hatch");
Check(pas.Contains("DrawBackGround(G, Bitmap.Canvas.ClipRect);", StringComparison.Ordinal),
    "MakeVerifyCode always calls DrawBackGround without a noise flag");
Check(pas.Contains("if DrawNoise then\r\n      DrawArbitraryShape(G, Bitmap.Width, Bitmap.Height);", StringComparison.Ordinal),
    "DrawNoise gates only the final arbitrary curve");

var quiet = new RecordingHost();
VerifyCodeNoisePolicy.MakeVerifyCode(drawNoise: false, quiet);
Check(quiet.Events.SequenceEqual(new[] { "smoothing", "background+hatch+dots+lines", "captcha+wave" }),
    "DrawNoise=false still draws background dots, lines, captcha and wave in source order");

var noisy = new RecordingHost();
VerifyCodeNoisePolicy.MakeVerifyCode(drawNoise: true, noisy);
Check(noisy.Events.SequenceEqual(new[]
{
    "smoothing", "background+hatch+dots+lines", "captcha+wave", "arbitrary-curve"
}), "DrawNoise=true adds the final curve after the captcha and wave");

var failing = new RecordingHost { ThrowAt = "background+hatch+dots+lines" };
Expect<InvalidOperationException>(() => VerifyCodeNoisePolicy.MakeVerifyCode(true, failing),
    "renderer failures propagate");
Check(failing.Events.SequenceEqual(new[] { "smoothing", "background+hatch+dots+lines" }),
    "a background failure prevents later drawing operations");

bool nullHostRejected = false;
try { VerifyCodeNoisePolicy.MakeVerifyCode(false, null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "the required rendering host is validated");

Console.WriteLine("Wave9/040 M2Engine verify-code noise checks passed.");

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

sealed class RecordingHost : IVerifyCodeNoiseHost
{
    public List<string> Events { get; } = [];
    public string? ThrowAt { get; init; }

    public void SetAntiAliasSmoothing() => Record("smoothing");
    public void DrawBackgroundAndHatchNoise() => Record("background+hatch+dots+lines");
    public void DrawCaptchaTextAndWave() => Record("captcha+wave");
    public void DrawArbitraryShapeNoise() => Record("arbitrary-curve");

    private void Record(string operation)
    {
        Events.Add(operation);
        if (operation == ThrowAt)
            throw new InvalidOperationException(operation);
    }
}
