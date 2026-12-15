using GameOfGeeM2.CSharp.MicroServer;

var api = new FakeFindApi();
api.Add(@"C:\assets\*.*",
    new DirectoryFindEntry("first.dat", false),
    new DirectoryFindEntry("sub", true),
    new DirectoryFindEntry("second.dat", false),
    new DirectoryFindEntry(".", true),
    new DirectoryFindEntry("..", true));
api.Add(@"C:\assets\sub\*.*", new DirectoryFindEntry("nested.dat", false), new DirectoryFindEntry("deeper", true));
api.Add(@"C:\assets\sub\deeper\*.*", new DirectoryFindEntry("deep.dat", false));
var walker = new DirectoryWalker(api);
var sink = new RecordingSink();
walker.Walk(@"C:\assets", "*.*", recurse: true, sink);
var expected = new[] { @"C:\assets\first.dat", @"C:\assets\sub\nested.dat", @"C:\assets\sub\deeper\deep.dat", @"C:\assets\second.dat" };
if (!sink.Paths.SequenceEqual(expected))
    throw new Exception("Recursive traversal must preserve native order and descend inline.");
if (!api.Patterns.SequenceEqual(new[] { @"C:\assets\*.*", @"C:\assets\sub\*.*", @"C:\assets\sub\deeper\*.*" }))
    throw new Exception("Recursive search patterns were not constructed from the directory and mask.");

var flatApi = new FakeFindApi();
flatApi.Add(@"D:\root\*.pak", new DirectoryFindEntry("a.pak", false), new DirectoryFindEntry("inner", true), new DirectoryFindEntry("b.pak", false));
var flat = new DirectoryWalker(flatApi);
var existing = new List<string> { "prefix" };
flat.WalkToList(@"D:\root\", "*.pak", recurse: false, existing);
if (!existing.SequenceEqual(new[] { "prefix", @"D:\root\a.pak", @"D:\root\b.pak" }))
    throw new Exception("List sink must append results and non-recursive walk must skip directories.");
if (flat.CountFiles(@"D:\root", "*.pak", recurse: false) != 2)
    throw new Exception("Count sink mismatch.");

var emptyApi = new FakeFindApi();
new DirectoryWalker(emptyApi).Walk("", "*.*", true, new RecordingSink());
if (emptyApi.Patterns.Count != 0)
    throw new Exception("Empty root should return without enumerating.");

if (OperatingSystem.IsWindows())
{
    var tempRoot = Path.Combine(Path.GetTempPath(), "uDirWalk-" + Guid.NewGuid().ToString("N"));
    try
    {
        Directory.CreateDirectory(Path.Combine(tempRoot, "sub"));
        File.WriteAllText(Path.Combine(tempRoot, "root.dat"), "root");
        File.WriteAllText(Path.Combine(tempRoot, "extensionless"), "plain");
        File.WriteAllText(Path.Combine(tempRoot, "sub", "nested.dat"), "nested");
        var nativeWalker = new DirectoryWalker(new Win32DirectoryFindApi());
        var nativeFiles = nativeWalker.WalkToList(tempRoot, "*.*", recurse: true);
        if (nativeFiles.Count != 3 || !nativeFiles.Any(x => x.EndsWith("root.dat", StringComparison.Ordinal))
            || !nativeFiles.Any(x => x.EndsWith("extensionless", StringComparison.Ordinal))
            || !nativeFiles.Any(x => x.EndsWith(@"sub\nested.dat", StringComparison.Ordinal)))
            throw new Exception("Native Win32 adapter failed recursive wildcard enumeration.");
    }
    finally
    {
        if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
    }
}

var missingApi = new FakeFindApi();
new DirectoryWalker(missingApi).Walk(@"Z:\missing", "*.*", true, new RecordingSink());
Console.WriteLine("uDirWalk compatibility checks passed.");

sealed class RecordingSink : IDirWalkSink
{
    public List<string> Paths { get; } = new();
    public void Accept(string fullPath) => Paths.Add(fullPath);
}

sealed class FakeFindApi : IDirectoryFindApi
{
    private readonly Dictionary<string, DirectoryFindEntry[]> _results = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Patterns { get; } = new();
    public void Add(string pattern, params DirectoryFindEntry[] entries) => _results[pattern] = entries;
    public IEnumerable<DirectoryFindEntry> Enumerate(string searchPattern)
    {
        Patterns.Add(searchPattern);
        return _results.TryGetValue(searchPattern, out var result) ? result : Array.Empty<DirectoryFindEntry>();
    }
}

