using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var encoding = Encoding.GetEncoding(1252);
var bytes = BuildRecord(1, "Map", 4, 5, "Alice", 1, "Potion", 42, "Bob", 10, 11, "trade", new DateTime(2025, 1, 2, 3, 4, 5))
    .Concat(BuildRecord(2, "Map", 0, 0, "Other", 6, "Potion", 42, "Carol", 0, 0, "other", new DateTime(2025, 1, 2)))
    .ToArray();
var source = new MemorySource(bytes);
var observer = new Observer();
await using var manager = new SearchManager(2, source, observer, encoding);
manager.SearchActions[1] = true;
manager.SearchWhere = 1 | 2 | 4 | 8 | 16;
manager.SearchObjName = "ali";
manager.SearchActObjType = (int)LogActorType.Human;
manager.SearchActObjName = "bo";
manager.SearchItemName = "POT";
manager.SearchItemID = 42;
var completed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
manager.OnTaskComplete += task => { if (task.TaskId == 4) completed.TrySetResult(); };
manager.AddTask(new SearchTask(4, "fixture.nlf"));
await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
var matches = manager.SearchDataList.ToArray();
Assert(matches.Length == 1, $"expected one match, got {matches.Length}");
Assert(matches[0].Index == 4_000_001, $"unexpected compatibility index {matches[0].Index}");
Assert(matches[0].Timestamp == new DateTime(2025, 1, 2, 3, 4, 5), "TDateTime/OA date mismatch");
Assert(observer.Shown.SequenceEqual(new[] { "fixture.nlf" }), "filename observer was not called");
Assert(observer.Completed == 1, "completion observer was not called once");

// The Delphi reader stops at an incomplete trailing record and preserves preceding records.
manager.ClearResults();
manager.SearchWhere = 0;
source.Set("truncated.nlf", BuildRecord(3, "Map", 0, 0, "Kept", 1, "", 0, "", 0, 0, "", new DateTime(2025, 1, 3)).Concat(new byte[] { 1, 2, 3 }).ToArray());
var truncatedDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
manager.OnTaskComplete += task => { if (task.TaskId == 5) truncatedDone.TrySetResult(); };
manager.AddTask(new SearchTask(5, "truncated.nlf"));
await truncatedDone.Task.WaitAsync(TimeSpan.FromSeconds(5));
Assert(manager.SearchDataList.Count == 1, "truncated trailing record should not erase prior entries");

// Delphi opens with fmShareDenyRead: a search reader prevents a second read handle,
// but permits a writer. Verify the default file source keeps that sharing contract.
var sharedModePath = Path.Combine(Path.GetTempPath(), $"file-search-share-{Guid.NewGuid():N}.nlf");
try
{
    await File.WriteAllBytesAsync(sharedModePath, Array.Empty<byte>());
    using (SharedSearchLogFileSource.Instance.OpenRead(sharedModePath))
    {
        AssertThrows<IOException>(() => new FileStream(sharedModePath, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete), "a second reader must be denied");

        using var writer = new FileStream(sharedModePath, FileMode.Open, FileAccess.Write, FileShare.Read);
        writer.WriteByte(0x5a);
    }
}
finally
{
    File.Delete(sharedModePath);
}

// Delphi CancelAndClearAllTask frees queued tasks without calling OnTaskComplete;
// only a task already assigned to a worker reaches the completion callback.
var blockingSource = new BlockingSource();
await using (var cancelManager = new SearchManager(1, blockingSource, legacyEncoding: encoding))
{
    var completedIds = new System.Collections.Concurrent.ConcurrentQueue<int>();
    cancelManager.OnTaskComplete += task => completedIds.Enqueue(task.TaskId);
    var activeTask = new SearchTask(6, "active.nlf");
    var queuedTask = new SearchTask(7, "queued.nlf");
    cancelManager.AddTask(activeTask);
    await blockingSource.OpenStarted.WaitAsync(TimeSpan.FromSeconds(5));
    cancelManager.AddTask(queuedTask);

    cancelManager.CancelAndClearAllTask();
    Assert(queuedTask.IsCanceled && queuedTask.IsFinished, "queued task should be canceled and marked finished");
    Assert(!completedIds.Contains(queuedTask.TaskId), "clearing a pending task must not report task completion");

    blockingSource.Release();
    Assert(System.Threading.SpinWait.SpinUntil(() => completedIds.Contains(activeTask.TaskId), TimeSpan.FromSeconds(5)),
        "active task should still notify completion");
    Assert(completedIds.Count == 1 && completedIds.TryPeek(out int finishedId) && finishedId == activeTask.TaskId,
        "only the active task should report completion");
    activeTask.Dispose();
    queuedTask.Dispose();
}
Console.WriteLine("FileSearchPool behavior checks passed.");

static byte[] BuildRecord(int server, string map, int x, int y, string actor, byte actorType,
    string item, int itemIndex, string target, int data1, int data2, string description, DateTime timestamp)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream, Encoding.GetEncoding(1252), leaveOpen: true);
    writer.Write(server);
    writer.Write(server + 10);
    writer.Write((uint)1);
    WriteString(writer, map);
    writer.Write(x);
    writer.Write(y);
    WriteString(writer, actor);
    writer.Write(actorType);
    WriteString(writer, item);
    writer.Write(itemIndex);
    WriteString(writer, target);
    writer.Write(data1);
    writer.Write(data2);
    WriteString(writer, description);
    writer.Write(timestamp.ToOADate());
    return stream.ToArray();
}

static void WriteString(BinaryWriter writer, string value)
{
    var bytes = Encoding.GetEncoding(1252).GetBytes(value);
    writer.Write(bytes.Length);
    writer.Write(bytes);
}

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void AssertThrows<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

sealed class MemorySource(byte[] data) : ISearchLogFileSource
{
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal) { ["fixture.nlf"] = data };
    public Stream OpenRead(string path) => new MemoryStream(_files[path], writable: false);
    public void Set(string path, byte[] value) => _files[path] = value;
}

sealed class Observer : ISearchTaskObserver
{
    public List<string> Shown { get; } = new();
    public int Completed { get; private set; }
    public void ShowFileName(SearchTask task, string fileName) => Shown.Add(fileName);
    public void TaskCompleted(SearchTask task) => Completed++;
}

sealed class BlockingSource : ISearchLogFileSource
{
    private readonly ManualResetEventSlim _release = new(false);
    private readonly TaskCompletionSource _openStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task OpenStarted => _openStarted.Task;

    public Stream OpenRead(string path)
    {
        _openStarted.TrySetResult();
        _release.Wait(TimeSpan.FromSeconds(5));
        return new MemoryStream();
    }

    public void Release() => _release.Set();
}
