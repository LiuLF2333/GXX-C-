using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge.Engine;
using GameOfGeeM2.CSharp.ClientHge.Readiness;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var missing = ClientHostReadiness.FindMissingComponents([Assembly.GetExecutingAssembly(), typeof(TActor).Assembly]);
Check(missing.Contains("WinForms client main host / message loop"), "no fake IClientMainHost is present");
Check(missing.Contains("client actor runtime (map, scene, images, audio)"), "no fake IClientActorRuntime is present");
Check(missing.Contains("HGE canvas/device renderer"), "no fake HGE renderer is present");
Check(missing.Contains("live game map adapter"), "map host absence is explicit");
Check(missing.Contains("live play-scene/effect-list adapter"), "scene host absence is explicit");
Check(missing.Contains("game image-library/resource host"), "image-library host absence is explicit");
Check(missing.Contains("client audio provider bindings for indexed/named/global sounds (BASS remains excluded)"), "audio provider absence is explicit");
string report = ClientHostReadiness.FormatReport(missing);
Check(report.Contains("not ready to launch", StringComparison.Ordinal), "report refuses to claim playable readiness");
Check(report.Contains("does not load native plug-ins", StringComparison.Ordinal), "report guarantees no native plugin load");
Check(report.Contains("live game map adapter", StringComparison.Ordinal), "report lists map host gap");
Check(report.Contains("live play-scene/effect-list adapter", StringComparison.Ordinal), "report lists scene host gap");
Check(report.Contains("game image-library/resource host", StringComparison.Ordinal), "report lists image host gap");

// Exercise the diagnostic's successful-format path and input guards as well as
// the expected not-ready path above. A host implementation must never be
// inferred merely because the caller supplied an empty assembly set.
string emptyReport = ClientHostReadiness.FormatReport(Array.Empty<string>());
Check(emptyReport.Contains("All required host components are present", StringComparison.Ordinal),
    "empty missing-list report remains deterministic");
Check(emptyReport.Contains("does not launch the game client", StringComparison.Ordinal),
    "successful report still states that this target is diagnostic-only");
try
{
    _ = ClientHostReadiness.FindMissingComponents(null!);
    throw new InvalidOperationException("FAILED: null assembly input must be rejected");
}
catch (ArgumentNullException)
{
    // expected
}
try
{
    _ = ClientHostReadiness.FormatReport(null!);
    throw new InvalidOperationException("FAILED: null missing-list input must be rejected");
}
catch (ArgumentNullException)
{
    // expected
}
Console.WriteLine("Client host readiness diagnostics checks passed.");
