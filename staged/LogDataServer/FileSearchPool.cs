// C# port of GameOfGeeM2/LogDataServer/FileSearchPool.pas.
// The Delphi TThreadPool/VCL status-panel dependencies are represented by
// injectable file-source and observer interfaces; the log record format and
// action/filter semantics are kept here.

using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.LogDataServer;

/// <summary>Opens log files. Hosts can supply their own sharing policy.</summary>
public interface ISearchLogFileSource
{
    Stream OpenRead(string path);
}

/// <summary>Receives the two UI updates performed by the Delphi search worker. Implementations marshal to the UI thread when required.</summary>
public interface ISearchTaskObserver
{
    void ShowFileName(SearchTask task, string fileName);
    void TaskCompleted(SearchTask task);
}

public sealed class SharedSearchLogFileSource : ISearchLogFileSource
{
    public static SharedSearchLogFileSource Instance { get; } = new();
    private SharedSearchLogFileSource() { }

    // Delphi opens with fmOpenRead or fmShareDenyRead: concurrent readers are denied,
    // while another handle may still open the file for writing.
    public Stream OpenRead(string path) => new FileStream(path, FileMode.Open, FileAccess.Read,
        FileShare.Write, bufferSize: 64 * 1024, FileOptions.SequentialScan);
}

/// <summary>A queued search task. Cancellation is cooperative at record boundaries.</summary>
public sealed class SearchTask : IDisposable
{
    private readonly CancellationTokenSource _cancellation = new();

    public SearchTask(int taskId, string fileName)
    {
        TaskId = taskId;
        FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
    }

    public int TaskId { get; }
    public string FileName { get; }
    public bool IsCanceled => _cancellation.IsCancellationRequested;
    public bool IsFinished { get; internal set; }
    internal CancellationToken CancellationToken => _cancellation.Token;
    public void Cancel() => _cancellation.Cancel();
    public void Dispose() => _cancellation.Dispose();
}

/// <summary>
/// Searches the binary .nlf records with the same filters and per-file index
/// encoding as the Delphi TSearchManager. Configure properties before queuing
/// tasks; results are safe to consume while workers are still completing.
/// </summary>
public sealed class SearchManager : IAsyncDisposable
{
    private readonly ConcurrentQueue<SearchTask> _pending = new();
    private readonly SemaphoreSlim _available = new(0);
    private readonly List<Task> _workers = new();
    private readonly ISearchLogFileSource _fileSource;
    private readonly ISearchTaskObserver? _observer;
    private readonly Encoding _legacyEncoding;
    private int _disposed;

    public SearchManager(int threadCount, ISearchLogFileSource? fileSource = null,
        ISearchTaskObserver? observer = null, Encoding? legacyEncoding = null)
    {
        if (threadCount < 1) throw new ArgumentOutOfRangeException(nameof(threadCount));
        _fileSource = fileSource ?? SharedSearchLogFileSource.Instance;
        _observer = observer;
        _legacyEncoding = legacyEncoding ?? SearchLogEncoding.CreateLegacyEncoding();
        SearchActions = new bool[256];
        SearchDataList = new ConcurrentBag<LogEntry>();
        _workers = Enumerable.Range(0, threadCount)
            .Select(i => Task.Run(() => WorkerLoopAsync(i)))
            .ToList();
    }

    /// <summary>Mirrors Delphi's array[Byte] of Boolean.</summary>
    public bool[] SearchActions { get; }
    /// <summary>Bit mask: object name 1, actor type 2, action target 4, item name 8, item ID 16.</summary>
    public int SearchWhere { get; set; }
    public string SearchObjName { get; set; } = string.Empty;
    public string SearchActObjName { get; set; } = string.Empty;
    public int SearchActObjType { get; set; }
    public string SearchItemName { get; set; } = string.Empty;
    public int SearchItemID { get; set; }
    public ConcurrentBag<LogEntry> SearchDataList { get; }

    /// <summary>Raised after the observer has received the task completion notification.</summary>
    public event Action<SearchTask>? OnTaskComplete;

    /// <summary>
    /// Enqueues a task. As in Delphi, workers take queued items in FIFO order
    /// and a completed task is not retried if its file cannot be read.
    /// </summary>
    public void AddTask(SearchTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        _pending.Enqueue(task);
        _available.Release();
    }

    /// <summary>Cancels active tasks and drops/cancels tasks that have not started.</summary>
    public void CancelAndClearAllTask()
    {
        while (_pending.TryDequeue(out var task))
        {
            task.Cancel();
            task.IsFinished = true;
        }
        // Active tasks are tracked by the worker-local current-task slot below.
        foreach (var task in _activeTasks.Values) task.Cancel();
    }

    public void ClearResults()
    {
        while (SearchDataList.TryTake(out _)) { }
    }

    private readonly ConcurrentDictionary<int, SearchTask> _activeTasks = new();

    private async Task WorkerLoopAsync(int workerId)
    {
        while (true)
        {
            await _available.WaitAsync().ConfigureAwait(false);
            if (Volatile.Read(ref _disposed) != 0 && !_pending.TryPeek(out _)) return;
            if (!_pending.TryDequeue(out var task))
            {
                if (Volatile.Read(ref _disposed) != 0) return;
                continue;
            }

            _activeTasks[workerId] = task;
            try
            {
                await ProcessTaskAsync(task).ConfigureAwait(false);
            }
            catch
            {
                // The Delphi worker swallowed file/record exceptions and proceeded to completion.
            }
            finally
            {
                _activeTasks.TryRemove(workerId, out _);
                task.IsFinished = true;
                NotifyComplete(task);
            }
        }
    }

    private async Task ProcessTaskAsync(SearchTask task)
    {
        _observer?.ShowFileName(task, task.FileName);
        using var stream = _fileSource.OpenRead(task.FileName);
        if (!stream.CanRead || !stream.CanSeek) throw new IOException("Search input must be readable and seekable.");
        using var reader = new BinaryReader(stream, _legacyEncoding, leaveOpen: true);
        var recordNumber = 0;
        while (stream.Position < stream.Length)
        {
            task.CancellationToken.ThrowIfCancellationRequested();
            if (!TryReadEntry(reader, task.TaskId * 1_000_000 + recordNumber + 1, out var entry)) break;
            recordNumber++;
            if (IsActionChecked(entry.Action) && Matches(entry)) SearchDataList.Add(entry);
            // Avoid monopolizing a worker when parsing a large log on a busy UI/server.
            if ((recordNumber & 0x3ff) == 0) await Task.Yield();
        }
    }

    private bool IsActionChecked(uint action)
    {
        var word = (ushort)(action & 0xffff);
        var low = (byte)(word & 0xff);
        var high = (byte)(word >> 8);
        return SearchActions[low] || SearchActions[high];
    }

    private bool Matches(LogEntry entry)
    {
        if (SearchWhere <= 0) return true;
        if ((SearchWhere & 1) != 0 && !ContainsText(entry.ObjectName, SearchObjName)) return false;
        if ((SearchWhere & 2) != 0 && (int)entry.ObjectType != SearchActObjType) return false;
        if ((SearchWhere & 4) != 0 && !ContainsText(entry.ActionObjectName, SearchActObjName)) return false;
        if ((SearchWhere & 8) != 0 && !ContainsText(entry.ItemName, SearchItemName)) return false;
        if ((SearchWhere & 16) != 0 && entry.ItemIndex != SearchItemID) return false;
        return true;
    }

    private static bool ContainsText(string text, string value) =>
        CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, value, CompareOptions.IgnoreCase) >= 0;

    private void NotifyComplete(SearchTask task)
    {
        _observer?.TaskCompleted(task);
        OnTaskComplete?.Invoke(task);
    }

    private bool TryReadEntry(BinaryReader reader, int index, out LogEntry entry)
    {
        entry = default!;
        try
        {
            var serverNumber = reader.ReadInt32();
            var serverIndex = reader.ReadInt32();
            var action = reader.ReadUInt32();
            var mapName = ReadLengthPrefixedString(reader);
            var x = reader.ReadInt32();
            var y = reader.ReadInt32();
            var objectName = ReadLengthPrefixedString(reader);
            var actor = reader.ReadByte();
            var itemName = ReadLengthPrefixedString(reader);
            var itemId = reader.ReadInt32();
            var actionObjectName = ReadLengthPrefixedString(reader);
            var data1 = reader.ReadInt32();
            var data2 = reader.ReadInt32();
            var description = ReadLengthPrefixedString(reader);
            var timestamp = DateTime.FromOADate(reader.ReadDouble());
            entry = new LogEntry(index, serverNumber, serverIndex, action, mapName, x, y, objectName,
                actor <= (byte)LogActorType.Monster ? (LogActorType)actor : LogActorType.None,
                itemName, itemId, actionObjectName, data1, data2, description, timestamp);
            return true;
        }
        catch (EndOfStreamException) { return false; }
        catch (ArgumentOutOfRangeException) { return false; }
        catch (IOException) { return false; }
    }

    private string ReadLengthPrefixedString(BinaryReader reader)
    {
        var length = reader.ReadInt32();
        // Delphi only reads the payload when nLen > 0. A negative length thus
        // contributes an empty string and leaves the stream at the next field.
        if (length <= 0) return string.Empty;
        if (length > 16 * 1024 * 1024) throw new IOException("Invalid .nlf string length.");
        var bytes = reader.ReadBytes(length);
        if (bytes.Length != length) throw new EndOfStreamException();
        return _legacyEncoding.GetString(bytes);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        CancelAndClearAllTask();
        foreach (var _ in _workers) _available.Release();
        await Task.WhenAll(_workers).ConfigureAwait(false);
        _available.Dispose();
    }
}
