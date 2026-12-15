using GameOfGeeM2.CSharp.ClientHge.GUI.Mir;

var host = new TestHost();
var dialog = new HeroWindowsDialog(host);
Check(host.Events.SequenceEqual(new[] { "construct" }), "base construction runs first");
Check(host.ClientVersion == 2, "hero version selected");
dialog.Dispose();
dialog.Dispose();
Check(host.Events.SequenceEqual(new[] { "construct", "destroy" }), "base destruction runs once");

try
{
    _ = new HeroWindowsDialog(null!);
    throw new Exception("null host should fail");
}
catch (ArgumentNullException) { }

Console.WriteLine("HeroWindows specialization checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception(message);
}

sealed class TestHost : IHeroWindowsHost
{
    public byte ClientVersion { get; set; }
    public List<string> Events { get; } = new();
    public void ConstructSerialWindows() => Events.Add("construct");
    public void DestroySerialWindows() => Events.Add("destroy");
}
