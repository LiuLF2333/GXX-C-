using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var host = new RecordingHost();
VerifyCodeNoisePolicy.MakeVerifyCode(drawNoise: false, host);
Check(host.Events.SequenceEqual(new[] { "smoothing", "background+hatch+dots+lines", "captcha+wave" }),
    "DrawNoise=false still draws the complete background noise and captcha in source order");

host.Events.Clear();
VerifyCodeNoisePolicy.MakeVerifyCode(drawNoise: true, host);
Check(host.Events.SequenceEqual(new[]
{
    "smoothing", "background+hatch+dots+lines", "captcha+wave", "arbitrary-curve"
}), "DrawNoise=true adds only the final arbitrary-shape operation");

host.Events.Clear();
host.ThrowAt = "background+hatch+dots+lines";
Expect<InvalidOperationException>(() => VerifyCodeNoisePolicy.MakeVerifyCode(drawNoise: true, host),
    "drawing errors propagate");
Check(host.Events.SequenceEqual(new[] { "smoothing", "background+hatch+dots+lines" }),
    "an operation failure prevents later rendering operations");

bool nullHostRejected = false;
try { VerifyCodeNoisePolicy.MakeVerifyCode(false, null!); }
catch (ArgumentNullException) { nullHostRejected = true; }
Check(nullHostRejected, "required rendering host is validated");

Console.WriteLine("VerifyCodeNoisePolicy checks passed.");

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
    public string? ThrowAt { get; set; }

    public void SetAntiAliasSmoothing() => Record("smoothing");
    public void DrawBackgroundAndHatchNoise() => Record("background+hatch+dots+lines");
    public void DrawCaptchaTextAndWave() => Record("captcha+wave");
    public void DrawArbitraryShapeNoise() => Record("arbitrary-curve");

    private void Record(string item)
    {
        Events.Add(item);
        if (item == ThrowAt) throw new InvalidOperationException(item);
    }
}
