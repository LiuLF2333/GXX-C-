using System.Buffers.Binary;
using System.Text.Json;
using GameOfGeeM2.CSharp.MicroServer;
using GameOfGeeM2.CSharp.MircroServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}; expected {expected}, got {actual}");
}

static void CheckManifest()
{
    string? root = FindRepositoryRoot(Directory.GetCurrentDirectory()) ?? FindRepositoryRoot(AppContext.BaseDirectory);
    Check(root is not null, "repository root located");
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root!, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json")));
    var task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "072");
    var expected = new Dictionary<string, string[]>
    {
        ["MircroServer\\DelphiSource\\uCacheFile.pas"] = ["CSharpPort\\staged\\MicroServer\\uCacheFile.cs"],
        ["MircroServer\\DelphiSource\\uDirWalk.pas"] = ["CSharpPort\\staged\\MicroServer\\uDirWalk.cs"],
        ["MircroServer\\DelphiSource\\uFrmAddProtectFile.pas"] = ["CSharpPort\\staged\\MicroServer\\uFrmAddProtectFile.cs"],
        ["MircroServer\\DelphiSource\\uFrmAddProtectFile.ports.pas"] = [],
        ["MircroServer\\DelphiSource\\uFrmAddProtectFileIndex.pas"] = ["CSharpPort\\staged\\MicroServer\\uFrmAddProtectFileIndex.cs"]
    };
    var actual = task.GetProperty("files").EnumerateArray().ToDictionary(
        item => item.GetProperty("source").GetString()!,
        item => item.GetProperty("stagedCandidates").EnumerateArray().Select(value => value.GetString()!).ToArray());
    Check(actual.Count == expected.Count, "manifest 072 file count");
    foreach (var pair in expected)
    {
        Check(actual.TryGetValue(pair.Key, out var candidates), $"manifest source {pair.Key}");
        Check(pair.Value.SequenceEqual(candidates!), $"manifest candidates {pair.Key}");
    }
    string staged = Path.Combine(root!, "GameOfGeeM2", "CSharpPort", "staged", "MicroServer");
    Check(File.Exists(Path.Combine(staged, "uCacheFile.cs")), "uCacheFile candidate exists");
    Check(File.Exists(Path.Combine(staged, "uDirWalk.cs")), "uDirWalk candidate exists");
    Check(File.Exists(Path.Combine(staged, "uFrmAddProtectFile.cs")), "uFrmAddProtectFile candidate exists");
    Check(File.Exists(Path.Combine(staged, "uFrmAddProtectFileIndex.cs")), "uFrmAddProtectFileIndex candidate exists");
}

static string? FindRepositoryRoot(string start)
{
    var directory = new DirectoryInfo(start);
    while (directory is not null)
    {
        if (File.Exists(Path.Combine(directory.FullName, "GameOfGeeM2", "CSharpPort", "validation", "wave11", "audit-assignments.json")))
            return directory.FullName;
        directory = directory.Parent;
    }
    return null;
}

static void CheckCacheFile()
{
    Equal(0xDBC66688u, TCacheFile.CacheCrc(ReadOnlySpan<byte>.Empty), "empty custom CRC");
    Equal(0x9BA2A085u, TCacheFile.CacheCrc("abc"u8), "abc custom CRC");
    byte[] source = "manifest072 cache payload"u8.ToArray();
    byte[] encoded = TCacheFile.Encode(source);
    Equal(TCacheFile.CacheCrc(source), BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(0, 4)), "source CRC");
    Equal(TCacheFile.CacheCrc(encoded.AsSpan(TCacheFile.CACHE_HEADER_SIZE)), BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(4, 4)), "body CRC");
    Check(TCacheFile.TryUnpack(encoded, out var unpacked) && unpacked!.SequenceEqual(source), "zlib round trip");
    Check(!TCacheFile.TryUnpack([0, 1, 2], out var tooShort) && tooShort is null, "short cache rejected");

    string directory = Path.Combine(Path.GetTempPath(), "manifest072-cache-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    try
    {
        string sourcePath = Path.Combine(directory, "source.map");
        string cachePath = TCacheFile.CacheNameOf(sourcePath);
        File.WriteAllBytes(sourcePath, source);
        Check(!TCacheFile.IsUpToDate(sourcePath, cachePath), "missing cache is stale");
        TCacheFile.WriteCache(sourcePath, cachePath);
        Check(TCacheFile.IsUpToDate(sourcePath, cachePath), "fresh cache is current");
        Check(TCacheFile.ReadCache(cachePath).SequenceEqual(source), "file cache round trip");

        byte[] crcOnlyHeader = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32LittleEndian(crcOnlyHeader, TCacheFile.CacheCrc(source));
        File.WriteAllBytes(cachePath, crcOnlyHeader);
        Check(TCacheFile.IsUpToDate(sourcePath, cachePath), "source cache validity compares the readable first CRC only");
        Check(TCacheFile.HeaderCrcOf(cachePath, out uint crc) && crc == TCacheFile.CacheCrc(source), "four-byte cache header accepted");
        File.WriteAllBytes(cachePath, [1, 2, 3]);
        Check(!TCacheFile.HeaderCrcOf(cachePath, out crc) && crc == 0, "short cache header rejected");
    }
    finally { Directory.Delete(directory, recursive: true); }
}

static void CheckDirectoryWalker()
{
    var api = new FakeDirectoryFindApi(new Dictionary<string, DirectoryFindEntry[]>
    {
        [$"root{Path.DirectorySeparatorChar}*.map"] = [new("a.map", false), new("sub", true), new(".", true)],
        [$"root{Path.DirectorySeparatorChar}sub{Path.DirectorySeparatorChar}*.map"] = [new("b.map", false)]
    });
    var walker = new DirectoryWalker(api);
    Check(walker.WalkToList("root", "*.map", false).SequenceEqual([$"root{Path.DirectorySeparatorChar}a.map"]), "non-recursive walk");
    Check(walker.WalkToList("root", "*.map", true).SequenceEqual([
        $"root{Path.DirectorySeparatorChar}a.map", $"root{Path.DirectorySeparatorChar}sub{Path.DirectorySeparatorChar}b.map"]), "recursive walk order and paths");
}

static void CheckDialogs()
{
    string error;
    Check(ProtectFileNameValidation.TryValidate("\u0001 image.PAK \u001f", out error) && error.Length == 0, "Delphi Trim removes all edge code units <= U+0020");
    Check(!ProtectFileNameValidation.TryValidate("archive", out error) && error == "未指定文件扩展名", "missing extension");
    Check(!ProtectFileNameValidation.TryValidate("archive.zip", out error) && error == "文件扩展名必须是.pak或.wzl", "unsupported extension");

    var parsed = AddProtectFileIndexParser.Parse("  12, 34;56|78  ");
    Check(parsed.Success && parsed.Indexes.SequenceEqual(new nint[] { 12, 34, 56, 78 }), "index separators");
    var controlWhitespace = AddProtectFileIndexParser.Parse("\u0001 12\u001f");
    Check(controlWhitespace.Success && controlWhitespace.Indexes.SequenceEqual(new nint[] { 12 }), "index fields use Delphi Trim U+0000..U+0020 semantics");
    var unicodeWhitespace = AddProtectFileIndexParser.Parse("\u00a012\u00a0");
    Check(!unicodeWhitespace.Success && unicodeWhitespace.Error == AddProtectIndexParseError.InvalidInteger, "Unicode whitespace beyond U+0020 is not trimmed by Delphi");
    var empty = AddProtectFileIndexParser.Parse(" ; | , ");
    Check(empty.Success && empty.Indexes.Length == 0, "separator-only input");
    var invalid = AddProtectFileIndexParser.Parse("4;nope;8");
    Check(!invalid.Success && invalid.Error == AddProtectIndexParseError.InvalidInteger && invalid.ErrorToken == "nope", "invalid index token");
    var negative = AddProtectFileIndexParser.Parse("1;-2;3");
    Check(!negative.Success && negative.Error == AddProtectIndexParseError.Negative, "negative index");
}

CheckManifest();
CheckCacheFile();
CheckDirectoryWalker();
CheckDialogs();
Console.WriteLine("Wave13 manifest_072 strict Delphi coverage checks passed.");

sealed class FakeDirectoryFindApi(IReadOnlyDictionary<string, DirectoryFindEntry[]> entries) : IDirectoryFindApi
{
    public IEnumerable<DirectoryFindEntry> Enumerate(string searchPattern) =>
        entries.TryGetValue(searchPattern, out var result) ? result : [];
}
