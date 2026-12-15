using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Need(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
}

var host = new FakeHost();
using var manager = new NoticeManager(host);
var output = new List<string>();

// A nil Delphi string is empty. All 100 initial slots therefore match during
// the cache pass, so GetNoticeMsg exits without checking the disk for ".txt".
string emptyName = NoticeNamePolicy.FromDelphiString(null);
Need(emptyName.Length == 0, "nil Delphi string normalizes to empty");
Need(!manager.GetNoticeMsg(emptyName, output), "empty-name cache entries return false");
Need(host.FileChecks.Count == 0, "a cached empty name must not fall through to disk lookup");
Need(output.Count == 0, "empty-name lookup appends no lines");

Need(NoticeNamePolicy.FromDelphiString("Notice") == "Notice", "non-null strings remain unchanged");
Console.WriteLine("Notice name compatibility checks passed.");

sealed class FakeHost : INoticeManagerHost
{
    public string NoticeDirectory => "notices\\";
    public List<string> FileChecks { get; } = [];
    public bool FileExists(string path)
    {
        FileChecks.Add(path);
        return true;
    }
    public IReadOnlyList<string> ReadAllLines(string path) => ["unexpected"];
    public void LogError(string message) { }
}
