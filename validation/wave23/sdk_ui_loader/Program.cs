using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
{
[@".\Gui\Mir.ui"] = [1], [@".\Gui\Mir.GUI"] = [2, 3], [@"C:\client\Mir.GUI"] = [4]
};
using var initial = new MemoryStream();
initial.Write([9, 9]);
initial.Position = 0;
MemoryStream? stream = initial;
var loader = new ClientSdkUiLoader();
var ok = loader.TryLoadUiFile(ref stream, "Mir.UI", true, @"C:\client", out var loaded,
files.ContainsKey, path => path.EndsWith(".ui", StringComparison.OrdinalIgnoreCase)
? throw new IOException("bad custom") : files[path]);
Check(ok && loaded.Equals(@".\Gui\Mir.GUI", StringComparison.OrdinalIgnoreCase), "custom fallback ordering");
Check(stream!.Position == 0 && stream.ToArray().SequenceEqual(new byte[] { 2, 3 }), "stream replacement");
Check(loader.FellBackToBuiltInUi, "fallback flag");
stream!.SetLength(4); stream.Position = 0; stream.Write([8, 8, 8, 8]); stream.Position = 0;
ok = loader.TryLoadUiFile(ref stream, "Broken.GUI", false, @"C:\client", out loaded,
_ => true, _ => throw new IOException("broken"));
Check(!ok && loaded.Length == 0 && stream!.Length == 0 && stream.Position == 0, "failed probe clears stream");
Console.WriteLine("Wave23 SDK UI loader checks passed.");

