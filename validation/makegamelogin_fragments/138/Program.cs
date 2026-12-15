using GameOfGeeM2.CSharp.MakeGameLogin;

var collected = new List<string>();
var visitedDirectories = new List<string>();
IEnumerable<FilesConfigClientScanner.Entry> Enumerate(string path)
{
    visitedDirectories.Add(path);
    return path switch
    {
        "root" => Entries(
            new FilesConfigClientScanner.Entry("root/readable", true),
            new FilesConfigClientScanner.Entry("root/denied", true),
            new FilesConfigClientScanner.Entry("root/sibling", true)),
        "root/readable" => Entries(new FilesConfigClientScanner.Entry("root/readable/a.wil", false)),
        "root/denied" => PartialThenDenied(),
        "root/sibling" => Entries(new FilesConfigClientScanner.Entry("root/sibling/b.wil", false)),
        _ => throw new UnauthorizedAccessException(path)
    };
}

Check(FilesConfigClientScanner.Collect("root", true, Enumerate, static () => true, collected.Add), "scan continues after an inaccessible child");
Check(collected.SequenceEqual(new[] { "root/readable/a.wil", "root/denied/partial.wil", "root/sibling/b.wil" }), "partial entries and later readable siblings are retained");
Check(visitedDirectories.SequenceEqual(new[] { "root", "root/readable", "root/denied", "root/sibling" }), "each child directory is enumerated independently");

collected.Clear();
var processCalls = 0;
IEnumerable<FilesConfigClientScanner.Entry> CancelFixture(string path) => path switch
{
    "cancel-root" => Entries(new FilesConfigClientScanner.Entry("cancel-root/child", true), new FilesConfigClientScanner.Entry("cancel-root/after.txt", false)),
    "cancel-root/child" => Entries(new FilesConfigClientScanner.Entry("cancel-root/child/first.txt", false), new FilesConfigClientScanner.Entry("cancel-root/child/second.txt", false)),
    _ => throw new IOException(path)
};
bool KeepScanning()
{
    processCalls++;
    return processCalls < 3;
}

Check(!FilesConfigClientScanner.Collect("cancel-root", true, CancelFixture, KeepScanning, collected.Add), "cancellation propagates out of recursion");
Check(processCalls == 3 && collected.SequenceEqual(new[] { "cancel-root/child/first.txt" }), "cancellation is checked between entries before further files or siblings are visited");

collected.Clear();
visitedDirectories.Clear();
IEnumerable<FilesConfigClientScanner.Entry> FlatFixture(string path)
{
    visitedDirectories.Add(path);
    return Entries(new FilesConfigClientScanner.Entry("flat/file.txt", false), new FilesConfigClientScanner.Entry("flat/child", true));
}
Check(FilesConfigClientScanner.Collect("flat", false, FlatFixture, static () => true, collected.Add), "nonrecursive scan completes");
Check(collected.SequenceEqual(new[] { "flat/file.txt" }) && visitedDirectories.SequenceEqual(new[] { "flat" }), "nonrecursive scan ignores child directories");

Console.WriteLine("MakeGameLogin fragment 138 scanner checks passed.");

static IEnumerable<FilesConfigClientScanner.Entry> Entries(params FilesConfigClientScanner.Entry[] entries) => entries;

static IEnumerable<FilesConfigClientScanner.Entry> PartialThenDenied()
{
    yield return new FilesConfigClientScanner.Entry("root/denied/partial.wil", false);
    throw new UnauthorizedAccessException("fixture inaccessible child entry");
}

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}
