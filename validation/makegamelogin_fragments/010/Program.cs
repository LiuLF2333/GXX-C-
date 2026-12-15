using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

var host = new FakeFilesConfigHost(
    wzl: ["A.wzl", "B.WZL", "keep.wzl", "a.WZL", "", "KEEP.WZL", "last.wzl"],
    wil: ["a.WZL", "b.wzl", "", "other.wil"]);
TFrmFilesDlgButtonDelWzlClick.Execute(host);

Assert(host.AssignCallCount == 1, "The handler assigns MemoWzl once, after processing both snapshots.");
Assert(host.WzlLines.SequenceEqual(["keep.wzl", "KEEP.WZL", "last.wzl"]),
    "Case-insensitive matches and every duplicate matching Wzl row are removed while order is preserved.");
Assert(host.WilLines.SequenceEqual(["a.WZL", "b.wzl", "", "other.wil"]), "MemoWil is unchanged.");

var noMatches = new FakeFilesConfigHost(["One.wzl", "Two.wzl", "Two.wzl"], ["not-present.wil"]);
TFrmFilesDlgButtonDelWzlClick.Execute(noMatches);
Assert(noMatches.WzlLines.SequenceEqual(["One.wzl", "Two.wzl", "Two.wzl"]),
    "Unmatched Wzl duplicates remain in their original order.");
Assert(noMatches.AssignCallCount == 1, "MemoWzl is assigned even when no row matches.");

var emptyWzl = new FakeFilesConfigHost([], ["anything.wil"]);
TFrmFilesDlgButtonDelWzlClick.Execute(emptyWzl);
Assert(emptyWzl.AssignCallCount == 1 && emptyWzl.WzlLines.Count == 0,
    "An empty Wzl memo is still assigned back.");

var emptyWil = new FakeFilesConfigHost(["", "Name.wzl", "name.WZL"], []);
TFrmFilesDlgButtonDelWzlClick.Execute(emptyWil);
Assert(emptyWil.WzlLines.SequenceEqual(["", "Name.wzl", "name.WZL"]),
    "An empty Wil memo removes nothing, including empty Wzl lines.");

Console.WriteLine("Fragment 010 Wzl deletion behavior checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeFilesConfigHost(IEnumerable<string> wzl, IEnumerable<string> wil)
    : IFilesConfigDelWzlClickHost
{
    public List<string> WzlLines { get; } = wzl.ToList();
    public List<string> WilLines { get; } = wil.ToList();
    public int AssignCallCount { get; private set; }

    public IReadOnlyList<string> ReadWzlMemoLines() => WzlLines;
    public IReadOnlyList<string> ReadWilMemoLines() => WilLines;

    public void AssignWzlMemoLines(IReadOnlyList<string> lines)
    {
        AssignCallCount++;
        WzlLines.Clear();
        WzlLines.AddRange(lines);
    }
}
