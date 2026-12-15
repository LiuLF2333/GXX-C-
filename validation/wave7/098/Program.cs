using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost();
var files = new List<string>();
host.First.Enqueue((0, new BackupSearchEntry("first.txt", 0)));
host.Next.Enqueue((0, new BackupSearchEntry("sub", 0x10)));
host.Next.Enqueue((0, new BackupSearchEntry("second.txt", 0)));
host.Next.Enqueue((1, default));
host.ChildEntries["C:\\root\\sub\\"] = new Queue<(int, BackupSearchEntry)>([(0, new BackupSearchEntry("nested.txt", 0)), (1, default)]);
BackupFileTraversalPolicy.SearchFiles("C:\\root", files, host);
Check(files.SequenceEqual(["C:\\root\\first.txt", "C:\\root\\sub\\nested.txt", "C:\\root\\second.txt"]), "first result, recursive traversal, and subsequent siblings retain source order");
Check(host.Calls.SequenceEqual([
    "first:C:\\root\\*.*:63", "next:C:\\root\\", "first:C:\\root\\sub\\*.*:63",
    "next:C:\\root\\sub\\", "close:C:\\root\\sub\\", "messages", "next:C:\\root\\",
    "messages", "next:C:\\root\\", "close:C:\\root\\"]), "find/message/recursive-close order: " + string.Join(" | ", host.Calls));

var noMatch = new FakeHost();
noMatch.First.Enqueue((1, default));
BackupFileTraversalPolicy.SearchFiles("", [], noMatch);
Check(noMatch.Calls.SequenceEqual(["first:*.*:63", "next:", "close:"]), "empty path is passed unchanged and close runs even on first-search miss");

var stopped = new FakeHost { StopSearch = true };
stopped.First.Enqueue((0, new BackupSearchEntry("a", 0)));
stopped.Next.Enqueue((0, new BackupSearchEntry("b", 0)));
stopped.Next.Enqueue((0, new BackupSearchEntry("c", 0)));
var stoppedFiles = new List<string>();
BackupFileTraversalPolicy.SearchFiles("D:\\x\\", stoppedFiles, stopped);
Check(stoppedFiles.SequenceEqual(["D:\\x\\a", "D:\\x\\b"]), "stop flag is read only after processing one FindNext result");
Check(stopped.Calls.Last() == "close:D:\\x\\", "FindClose still runs after stop request");

var failure = new FakeHost();
failure.First.Enqueue((0, new BackupSearchEntry("a", 0)));
failure.NextException = new IOException("next");
bool propagated = false;
try { BackupFileTraversalPolicy.SearchFiles("E:\\r", [], failure); }
catch (IOException ex) when (ex.Message == "next") { propagated = true; }
Check(propagated && failure.Calls.Last() == "close:E:\\r\\", "FindClose runs on enumeration exception and original error propagates");

var closeFailure = new FakeHost { CloseException = new InvalidOperationException("close") };
closeFailure.First.Enqueue((1, default));
bool closePropagated = false;
try { BackupFileTraversalPolicy.SearchFiles("E:\\r", [], closeFailure); }
catch (InvalidOperationException ex) when (ex.Message == "close") { closePropagated = true; }
Check(closePropagated, "FindClose exception propagates from finally");

Console.WriteLine("BackupFileTraversalPolicy checks passed.");

sealed class FakeHost : IBackupFileTraversalHost
{
    private sealed record SearchFrame(string Path, Queue<(int Result, BackupSearchEntry Entry)> Entries);
    public Queue<(int Result, BackupSearchEntry Entry)> First { get; } = new();
    public Queue<(int Result, BackupSearchEntry Entry)> Next { get; } = new();
    public Dictionary<string, Queue<(int Result, BackupSearchEntry Entry)>> ChildEntries { get; } = new(StringComparer.Ordinal);
    public List<string> Calls { get; } = new();
    public bool StopSearch { get; set; }
    public Exception? FirstException { get; set; }
    public Exception? NextException { get; set; }
    public Exception? CloseException { get; set; }
    private readonly Stack<SearchFrame> _frames = new();

    public int FindFirst(string wildcardPath, int attributes, out BackupSearchEntry entry)
    {
        Calls.Add($"first:{wildcardPath}:{attributes}");
        if (FirstException is not null) throw FirstException;
        int marker = wildcardPath.IndexOf("*.*", StringComparison.Ordinal);
        string path = marker < 0 ? wildcardPath : wildcardPath[..marker];
        bool isRoot = _frames.Count == 0;
        var entries = isRoot ? First : ChildEntries.GetValueOrDefault(path) ?? new Queue<(int Result, BackupSearchEntry Entry)>();
        if (entries.Count == 0) { entry = default; _frames.Push(new SearchFrame(path, entries)); return 1; }
        var next = entries.Dequeue();
        entry = next.Entry;
        _frames.Push(new SearchFrame(path, isRoot ? Next : entries));
        return next.Result;
    }

    public int FindNext(ref BackupSearchEntry entry)
    {
        string path = _frames.Count == 0 ? string.Empty : _frames.Peek().Path;
        Calls.Add("next:" + path);
        if (NextException is not null) throw NextException;
        var queue = _frames.Count == 0 ? Next : _frames.Peek().Entries;
        if (queue.Count == 0) return 1;
        var next = queue.Dequeue();
        entry = next.Entry;
        return next.Result;
    }

    public void FindClose(ref BackupSearchEntry entry)
    {
        string path = _frames.Count == 0 ? string.Empty : _frames.Peek().Path;
        Calls.Add("close:" + path);
        if (_frames.Count > 0) _frames.Pop();
        if (CloseException is not null) throw CloseException;
    }

    public void ProcessMessages() => Calls.Add("messages");
}
