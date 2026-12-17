using System.Text;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp936 = Encoding.GetEncoding(936);

Check(Wave9_073_DropLimitMapShortStringPolicy.Store(new string('A', 29), cp936) == new string('A', 29),
    "values shorter than the 30-byte capacity remain unchanged");
Check(Wave9_073_DropLimitMapShortStringPolicy.Store(new string('A', 31), cp936) == new string('A', 30),
    "ASCII map names truncate at 30 encoded bytes");
Check(Wave9_073_DropLimitMapShortStringPolicy.Store(new string('中', 16), cp936) == new string('中', 15),
    "CP936 double-byte map names truncate at 15 characters");
Check(cp936.GetByteCount(Wave9_073_DropLimitMapShortStringPolicy.Store(new string('中', 16), cp936)) == 30,
    "truncated map name fits the fixed byte capacity");
Check(Wave9_073_DropLimitMapShortStringPolicy.Store(null, cp936) == string.Empty,
    "nil managed string becomes an empty ShortString");

string root = Path.Combine(Path.GetTempPath(), "Wave9_073_" + Guid.NewGuid().ToString("N"));
try
{
    var runtime = new FakeRuntime(root, cp936);
    using var manager = new TDropLimitManager(runtime);
    TDropLimitItem item = manager.AddItem("Sword") ?? throw new InvalidOperationException("Enabled manager rejected item.");

    var incoming = new TDropItemRule { MapName = new string('中', 16) };
    TDropItemRule stored = item.Add(incoming);
    Check(stored.MapName == new string('中', 15), "manager insertion must apply the runtime ANSI ShortString limit to incoming rules");
    Check(cp936.GetByteCount(stored.MapName) == 30, "the stored production model value must fit exactly 30 CP936 bytes");
    Check(incoming.MapName == new string('中', 16), "insertion should preserve the caller-owned rule");

    // The ShortString assignment converts É through CP936 best-fit to the
    // same retained bytes as é, while SysUtils.SameText folds ASCII only.
    TDropItemRule unicodeMapRule = item.Add(new TDropItemRule
    {
        MapName = "École", LimitCount = 0, DropedCount = 0
    });
    Check(!manager.CanDropItem(new FakeEnvironment("école"), "Sword"),
        "CP936 best-fit canonicalizes the stored rule before ASCII-only SameText");
    Check(manager.CanDropItem(new FakeEnvironment("ÉCOLE"), "Sword"),
        "non-ASCII map-name letters remain case-sensitive under Delphi SameText");
    Check(!manager.CanDropItem(new FakeEnvironment("éCOLE"), "Sword"),
        "ASCII letters in a non-ASCII map name still compare case-insensitively");
    item.Remove(unicodeMapRule);

    item.Add(new TDropItemRule { MapName = "MapA", LimitCount = 0, DropedCount = 0 });
    Check(!manager.CanDropItem(new FakeEnvironment("mapa"), "Sword"),
        "ordinary ASCII map names compare case-insensitively");

    stored.MapName = new string('A', 31);
    Check(stored.MapName == new string('A', 30), "subsequent MapName edits must keep the stored rule within its ANSI ShortString capacity");

    string immediateParent = Path.Combine(root, "existing-parent");
    Directory.CreateDirectory(immediateParent);
    string singleLevelLog = Path.Combine(immediateParent, "log");
    using (var singleLevelManager = new TDropLimitManager(new FakeRuntime(root, cp936, singleLevelLog)))
        Check(Directory.Exists(singleLevelLog), "log directory is created when its immediate parent exists");

    string missingParentLog = Path.Combine(root, "missing-parent", "nested", "log");
    using (var missingParentManager = new TDropLimitManager(new FakeRuntime(root, cp936, missingParentLog)))
        Check(!Directory.Exists(Path.Combine(root, "missing-parent")),
            "log creation does not recursively create missing parent directories");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

Console.WriteLine("Wave9/073 drop-limit map ShortString checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeRuntime(string root, Encoding encoding, string? logDirectory = null) : IDropLimitRuntime
{
    public bool DropLimitEnabled => true;
    public string ConfigDirectory => Path.Combine(root, "config");
    public string LogDirectory => logDirectory ?? Path.Combine(root, "log");
    public DateTime Now => new(2025, 1, 1);
    public Encoding LegacyEncoding { get; } = encoding;
    public IDropLimitIni OpenIni(string path) => throw new NotSupportedException();
    public void WriteLogError(string message) => throw new InvalidOperationException(message);
}

sealed class FakeEnvironment(string mapName) : IDropLimitEnvironment
{
    public string MapName { get; } = mapName;
    public string MainMapName => MapName;
    public bool IsMirror => false;
    public bool IsFb => false;
}
