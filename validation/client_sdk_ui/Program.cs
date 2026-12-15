using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
{
    [@".\Gui\Mir.ui"] = [1, 2, 3],
    [@".\Gui\Mir.GUI"] = [4, 5],
    [@"C:\client\Mir.GUI"] = [6, 7, 8]
};
using var stream = new MemoryStream([99, 99, 99, 99]);
MemoryStream? current = stream;
var loader = new ClientSdkUiLoader();

bool loaded = loader.TryLoadUiFile(ref current, "Mir.UI", useCustomUi: true, @"C:\client",
    out string actual, files.ContainsKey,
    path => path.EndsWith(".ui", StringComparison.OrdinalIgnoreCase)
        ? throw new IOException("corrupt custom candidate")
        : files[path]);
Check(loaded, "corrupt custom candidate continues to built-in candidate");
Check(actual.Equals(@".\Gui\Mir.GUI", StringComparison.OrdinalIgnoreCase), "custom folder precedes executable folder");
Check(current!.Position == 0 && current.ToArray().SequenceEqual(new byte[] { 4, 5 }), "successful candidate replaces stream contents and rewinds");
Check(loader.FellBackToBuiltInUi, "custom request falling back to .GUI marks built-in fallback state");

loader.ResetFallbackState();
files[@".\Gui\Mir.ui"] = [9];
loaded = loader.TryLoadUiFile(ref current, "Mir.UI", useCustomUi: true, @"C:\client",
    out actual, files.ContainsKey, path => files[path]);
Check(loaded && actual.Equals(@".\Gui\Mir.ui", StringComparison.OrdinalIgnoreCase), "custom .ui candidate has priority");
Check(!loader.FellBackToBuiltInUi, "custom .ui load does not mark fallback");

loaded = loader.TryLoadUiFile(ref current, "Mir.UI", useCustomUi: false, @"C:\client",
    out actual, _ => false, _ => throw new IOException("unreachable"));
Check(!loaded && actual.Length == 0, "missing candidates report false and empty loaded path");

// For built-in UI requests Delphi probes an explicit extension first, then
// the generic .GUI/.UI fallbacks.  Keep that ordering even when the name
// contains a relative directory and the executable directory differs only
// by case.
var ordered = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
{
    [@"themes\Mir.UI"] = [0x21],
    [@"C:\CLIENT\Mir.GUI"] = [0x22]
};
loaded = loader.TryLoadUiFile(ref current, @"themes\Mir.UI", useCustomUi: false, @"c:\client",
    out actual, ordered.ContainsKey, path => ordered[path]);
Check(loaded && actual.Equals(@"themes\Mir.UI", StringComparison.OrdinalIgnoreCase),
    "explicit built-in extension is probed before generic fallback and preserves relative directory");
Check(current!.ToArray().SequenceEqual(new byte[] { 0x21 }) && current.Position == 0,
    "explicit-extension candidate replaces and rewinds the stream");

// A failed read must leave the stream empty, matching Delphi's Clear-before-LoadFromFile.
files[@".\Gui\Broken.GUI"] = [8, 8, 8];
current!.SetLength(3);
current.Write([7, 7, 7]);
current.Position = 0;
loaded = loader.TryLoadUiFile(ref current, "Broken.GUI", useCustomUi: false, @"C:\client",
    out actual, files.ContainsKey, _ => throw new IOException("broken candidate"));
Check(!loaded && actual.Length == 0, "broken candidate reports false");
Check(current!.Length == 0 && current.Position == 0, "failed candidate clears stale stream bytes");

Console.WriteLine("Client SDK UI loader checks passed.");
