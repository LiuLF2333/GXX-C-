using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Operations queued for the remote database server.</summary>
public enum DbTaskType
{
    LoadHuman, SaveHuman, LoadDummy, LoadHero, SaveHero, RenameCharacter, ChangeGold,
    GetRankData, QueryHumanInfo, CacheRankData, BuyPlayer, SellPlayerDelegator
}

/// <summary>Delphi TDefaultMessage equivalent; fields are serialized explicitly as little-endian.</summary>
public readonly record struct DbDefaultMessage(long Recog, ushort Ident, ushort Param, ushort Tag, ushort Series);

public readonly record struct DbWireMessage(DbDefaultMessage Message, byte[] Payload);

public enum DbWireParseError
{
    None,
    NeedMoreData,
    InvalidLength,
    CodeMismatch,
    CrcMismatch
}

public enum DbResponseKind : ushort
{
    Unknown = 0,
    LoadHuman = 11000,
    SaveHuman = 11001,
    RenameHuman = 11002,
    LoadHero = 11003,
    SaveHero = 11004,
    NewHero = 11005,
    DeleteHero = 11006,
    QueryStorageHero = 11007,
    AssessHero = 11008,
    RenameHero = 11009,
    LoadDummy = 11010,
    GetRankData = 11011,
    QueryHumanInfo = 11012,
    ChangeGold = 11013,
    CheckConnect = 11014,
    SaveMagicList = 11015,
    SaveStdItemList = 11016,
    CacheRankData = 11017,
    BuyPlayer = 11018,
    SellPlayerDelegator = 11019,
    ServerFailure = 8888
}

public enum DbResponseDisposition
{
    /// <summary>Delphi would call UserEngine.AddDBResult or mutate M2 global state.</summary>
    HostAction,
    /// <summary>A valid response handled only for logging/acknowledgement or deliberately ignored.</summary>
    ObserveOnly,
    /// <summary>DBR_M2CACHERANKDATA's Recog=-1 empty-payload sentinel.</summary>
    NotModified,
    /// <summary>Declared Recog does not satisfy the opcode-specific payload-length rule.</summary>
    LengthMismatch,
    /// <summary>A slash-delimited response is missing its record terminator.</summary>
    MissingDelimiter,
    /// <summary>DBServer's DBR_FAIL notice for an unrecognized request.</summary>
    ServerFailure,
    /// <summary>The response ident has no modeled Delphi ProcessRecv branch.</summary>
    Unsupported
}

public enum DbResponseStatusSource
{
    None,
    Series,
    Param
}

/// <summary>
/// Local diagnostic identity for an outbound request. Delphi's TDBTaskInfo.TaskID is not written to
/// the wire and responses do not echo a request id, so this token is never used to reject a
/// current-connection response on opcode mismatch.
/// </summary>
public readonly record struct DbRequestToken(
    long ConnectionGeneration,
    long RequestSequence,
    DbTaskType? TaskType,
    ushort RequestIdent,
    ushort ExpectedResponseIdent,
    long SentAtMilliseconds);

public readonly record struct DbResponseContext(
    long ConnectionGeneration,
    bool IsCurrentConnection,
    long ReceivedAtMilliseconds,
    DbRequestToken? Request,
    long RequestAgeMilliseconds)
{
    public bool HasMatchedRequest => Request is not null;

    public bool IsRequestOlderThan(long timeoutMilliseconds) =>
        timeoutMilliseconds > 0 && Request is not null && RequestAgeMilliseconds >= timeoutMilliseconds;
}

public readonly record struct DbResponse(
    DbWireMessage Wire,
    DbResponseKind Kind,
    DbResponseDisposition Disposition,
    DbResponseStatusSource StatusSource,
    ushort StatusCode,
    bool? IsSuccess,
    bool HasRecordDelimiter,
    ReadOnlyMemory<byte> RecordBytes,
    ReadOnlyMemory<byte> ResultBytes,
    DbResponseContext Context)
{
    public DbDefaultMessage Message => Wire.Message;
    public ReadOnlyMemory<byte> Payload => Wire.Payload;
    public bool IsHostActionable => Disposition == DbResponseDisposition.HostAction;
}

public interface IDbDataCodec
{
    /// <summary>Converts a Delphi packed/unpacked record to its exact legacy byte layout.</summary>
    byte[] EncodeTask(DbTaskType type, object recordValue);
    /// <summary>Encodes Delphi's legacy 6-bit byte representation.</summary>
    byte[] EncodeBytes(ReadOnlySpan<byte> data);
    /// <summary>Converts text through the Delphi process ANSI code page before 6-bit encoding.</summary>
    byte[] EncodeLegacyText(string text);
    /// <summary>Compresses Delphi record payload using the legacy ZLibEx format.</summary>
    byte[] CompressRecord(ReadOnlySpan<byte> data);
}

public interface IDbEngineHost
{
    string Address { get; }
    int Port { get; }
    bool CacheRankData { get; }
    long RankingTick { get; }
    IReadOnlyList<(int Attribute, ushort Id, string Name)> SnapshotMagicList();
    IReadOnlyList<string> SnapshotStandardItemNames();
    void OnWireMessage(DbWireMessage message);
    void OnConnected(string address, int port);
    void OnDisconnected();
    void OnProtocolError(string reason);
    long MonotonicMilliseconds { get; }
}

/// <summary>
/// Optional host adapter. When implemented, valid frames are delivered once through
/// OnResponse instead of the legacy raw OnWireMessage callback.
/// </summary>
public interface IDbEngineResponseHost : IDbEngineHost
{
    void OnResponse(DbResponse response);
}

/// <summary>A record task. The host must provide records matching the corresponding Delphi layout.</summary>
public sealed record DbTask(DbTaskType Type, object Record, string Account = "", string CharacterName = "");

/// <summary>Operation metadata required to select the exact legacy hero request opcode.</summary>
public interface IHeroLoadOperation
{
    HeroLoadOperation Operation { get; }
    bool IsDeputyHero { get; }
}

/// <summary>Rename metadata: Delphi TDBRenameChr.boHuman selects human or hero rename.</summary>
public interface IRenameCharacterOperation
{
    bool IsHuman { get; }
}

public enum HeroLoadOperation
{
    Create, Delete, Load, CreateDeputy, DeleteDeputy, LoadDeputy, QueryStorage, QueryAssess, Assess
}

/// <summary>
/// Managed first-pass port of the M2Engine database worker. It preserves FIFO task ordering,
/// one-task-at-a-time send throttling, 10-second reconnect/keepalive timers, CRC framing and
/// the initial magic/item list exchange. Domain records and response dispatch remain host adapters.
/// </summary>
public sealed class DataEngine : IAsyncDisposable
{
    public const uint RunGateCode = 0xAA55AA55;
    public const int MaxPendingSaves = 1000;
    public const int MaxWirePayloadLength = 64 * 1024 * 1024;
    public const int WireHeaderSize = 28; // packed: code(4), CRC(4), DefaultMessage(16), length(4)
    public const int ReconnectIntervalMilliseconds = 10_000;
    public const int KeepAliveIntervalMilliseconds = 10_000;
    public const int RankCacheIntervalMilliseconds = 30_000;
    public const int SendThrottleMilliseconds = 5_000;
    public const int ConnectTimeoutMilliseconds = 10_000;
    public const int WriteTimeoutMilliseconds = 60_000;
    private const int MaxTrackedRequests = 1024;
    private readonly IDbEngineHost _host;
    private readonly IDbEngineResponseHost? _responseHost;
    private readonly IDbDataCodec _codec;
    private readonly Queue<DbTask> _tasks = new();
    private readonly object _taskLock = new();
    private readonly object _receiveLock = new();
    private readonly List<byte> _receiveBuffer = new();
    private readonly List<DbRequestToken> _trackedRequests = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _stateLock = new();
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _connectionCts;
    private Task? _reader;
    private TaskCompletionSource<bool>? _connectCallbackNotification;
    private int _connectCallbackThreadId;
    private TaskCompletionSource<bool>? _disconnectCompletion;
    private int _disconnectCallbackThreadId;
    private long _connectionGeneration;
    private long _receiveGeneration;
    private long _requestSequence;
    private Task? _worker;
    private Task? _disposeTask;
    private int _taskId;
    private int _humanSaveCount;
    private int _heroSaveCount;
    private long _lastConnectAttempt;
    private long _lastKeepAlive;
    private long _lastSend;
    private long _lastRankCache;
    private bool _active;
    private bool _connected;
    private bool _canSend = true;
    private bool _sentInitialLists;
    private int _disposed;

    public DataEngine(IDbEngineHost host, IDbDataCodec codec)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _responseHost = host as IDbEngineResponseHost;
        _codec = codec ?? throw new ArgumentNullException(nameof(codec));
        _lastConnectAttempt = _host.MonotonicMilliseconds;
        _lastKeepAlive = _lastConnectAttempt;
        _lastSend = _lastConnectAttempt;
    }

    public bool Active
    {
        get { lock (_stateLock) return _active; }
        set
        {
            lock (_stateLock)
            {
                if (value && Volatile.Read(ref _disposed) != 0)
                    return;
                _active = value;
                if (value && (_worker is null || _worker.IsCompleted))
                    _worker = Task.Run(() => RunAsync(_lifetime.Token));
            }
            if (!value) _ = DisconnectInBackgroundAsync(resetReconnectTimers: true);
        }
    }

    public bool Connected => Volatile.Read(ref _connected);
    public bool SendGateOpen => Volatile.Read(ref _canSend);
    public long ConnectionGeneration { get { lock (_stateLock) return _connectionGeneration; } }
    public int TrackedRequestCount { get { lock (_stateLock) return _trackedRequests.Count; } }
    public int PendingTaskCount { get { lock (_taskLock) return _tasks.Count; } }
    public bool IsIdle { get { lock (_taskLock) return _humanSaveCount == 0 && _heroSaveCount == 0; } }
    public bool IsFull => Volatile.Read(ref _humanSaveCount) + Volatile.Read(ref _heroSaveCount) > MaxPendingSaves;
    public int GetWaitSaveHumanCount() => Volatile.Read(ref _humanSaveCount);
    public int GetWaitSaveHeroCount() => Volatile.Read(ref _heroSaveCount);

    public int GetTaskId()
    {
        var id = Interlocked.Increment(ref _taskId);
        if (id > ushort.MaxValue)
        {
            Interlocked.Exchange(ref _taskId, 1);
            id = 1;
        }
        return id;
    }

    public void Enqueue(DbTask task)
    {
        ArgumentNullException.ThrowIfNull(task);
        lock (_taskLock)
        {
            _tasks.Enqueue(task);
            if (task.Type == DbTaskType.SaveHuman) Interlocked.Increment(ref _humanSaveCount);
            if (task.Type == DbTaskType.SaveHero) Interlocked.Increment(ref _heroSaveCount);
        }
    }

    public bool CheckHumanInSaveList(string account, string characterName)
    {
        lock (_taskLock) return _tasks.Any(t => t.Type == DbTaskType.SaveHuman && t.Account == account && t.CharacterName == characterName);
    }

    public bool CheckHeroInSaveList(string account, string heroName)
    {
        lock (_taskLock) return _tasks.Any(t => t.Type == DbTaskType.SaveHero && t.Account == account && t.CharacterName == heroName);
    }

    public void DeleteHuman(int gateIndex, int socket)
    {
        // Delphi scans from the tail and removes only the last matching login task.
        lock (_taskLock)
        {
            DbTask[] queued = _tasks.ToArray();
            int removeIndex = -1;
            for (int i = queued.Length - 1; i >= 0; i--)
            {
                DbTask task = queued[i];
                if (task.Type == DbTaskType.LoadHuman && task.Record is IHumanLoadIdentity id &&
                    id.GateIndex == gateIndex && id.Socket == socket)
                {
                    removeIndex = i;
                    break;
                }
            }
            if (removeIndex < 0)
                return;

            _tasks.Clear();
            for (int i = 0; i < queued.Length; i++)
                if (i != removeIndex)
                    _tasks.Enqueue(queued[i]);
        }
    }

    public void DeletePending(Func<DbTask, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        lock (_taskLock)
        {
            DbTask[] queued = _tasks.ToArray();
            bool[] remove = new bool[queued.Length];
            for (int i = 0; i < queued.Length; i++)
                remove[i] = predicate(queued[i]);

            _tasks.Clear();
            for (int i = 0; i < queued.Length; i++)
            {
                DbTask task = queued[i];
                if (!remove[i])
                {
                    _tasks.Enqueue(task);
                    continue;
                }
                if (task.Type == DbTaskType.SaveHuman) Interlocked.Decrement(ref _humanSaveCount);
                if (task.Type == DbTaskType.SaveHero) Interlocked.Decrement(ref _heroSaveCount);
            }
        }
    }

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!Connected)
                {
                    long now = _host.MonotonicMilliseconds;
                    if (Active && now - Volatile.Read(ref _lastConnectAttempt) > ReconnectIntervalMilliseconds)
                    {
                        Volatile.Write(ref _lastConnectAttempt, now);
                        await TryConnectAsync(cancellationToken).ConfigureAwait(false);
                    }
                    await Task.Delay(1, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (!TryGetActiveGeneration(out long generation))
                {
                    await Task.Delay(1, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (!Volatile.Read(ref _sentInitialLists))
                {
                    Volatile.Write(ref _sentInitialLists, true);
                    await SendInitialListsAsync(generation, cancellationToken).ConfigureAwait(false);
                }
                else if (_host.MonotonicMilliseconds - Volatile.Read(ref _lastKeepAlive) >= KeepAliveIntervalMilliseconds)
                {
                    Volatile.Write(ref _lastKeepAlive, _host.MonotonicMilliseconds);
                    await SendMessageAsync(
                        generation,
                        new DbDefaultMessage(0, 1014, 0, 0, 0),
                        ReadOnlyMemory<byte>.Empty,
                        expectedResponseIdent: 0,
                        taskType: null,
                        cancellationToken).ConfigureAwait(false);
                }

                await ProcessAvailableFramesAsync(generation, cancellationToken).ConfigureAwait(false);
                await ProcessOneTaskAsync(generation, cancellationToken).ConfigureAwait(false);
                if (_host.CacheRankData && _host.MonotonicMilliseconds - _lastRankCache >= RankCacheIntervalMilliseconds)
                {
                    _lastRankCache = _host.MonotonicMilliseconds;
                    Enqueue(new DbTask(DbTaskType.CacheRankData, 0L));
                }
                await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                NotifyProtocolError($"DataEngine worker: {ex.Message}");
                await DisconnectInBackgroundAsync(resetReconnectTimers: true).ConfigureAwait(false);
            }
        }
    }

    private async Task TryConnectAsync(CancellationToken cancellationToken)
    {
        await DisconnectCoreAsync(resetReconnectTimers: false).ConfigureAwait(false);
        string address = _host.Address;
        int port = _host.Port;
        var client = new TcpClient();
        CancellationTokenSource attempt;
        lock (_stateLock)
        {
            if (!_active || Volatile.Read(ref _disposed) != 0)
            {
                client.Dispose();
                return;
            }
            attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _connectionCts = attempt;
        }

        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(attempt.Token);
            timeout.CancelAfter(TimeSpan.FromMilliseconds(ConnectTimeoutMilliseconds));
            await client.ConnectAsync(address, port, timeout.Token).ConfigureAwait(false);
        }
        catch
        {
            client.Dispose();
            bool disposeAttempt = false;
            lock (_stateLock)
            {
                if (ReferenceEquals(_connectionCts, attempt))
                {
                    _connectionCts = null;
                    disposeAttempt = true;
                }
            }
            if (disposeAttempt) attempt.Dispose();
            return;
        }

        long generation;
        NetworkStream stream;
        TaskCompletionSource<bool> connectNotification;
        lock (_stateLock)
        {
            if (!_active || Volatile.Read(ref _disposed) != 0 || attempt.IsCancellationRequested ||
                !ReferenceEquals(_connectionCts, attempt))
            {
                client.Dispose();
                return;
            }

            stream = client.GetStream();
            generation = ++_connectionGeneration;
            _client = client;
            _stream = stream;
            Volatile.Write(ref _connected, true);
            Volatile.Write(ref _sentInitialLists, false);
            Volatile.Write(ref _canSend, true);
            lock (_receiveLock)
            {
                _receiveBuffer.Clear();
                _receiveGeneration = generation;
            }
            _trackedRequests.Clear();
            Volatile.Write(ref _lastSend, _host.MonotonicMilliseconds);
            connectNotification = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _connectCallbackNotification = connectNotification;
            _connectCallbackThreadId = Environment.CurrentManagedThreadId;
        }

        try
        {
            _host.OnConnected(address, port);
        }
        finally
        {
            lock (_stateLock)
            {
                if (ReferenceEquals(_connectCallbackNotification, connectNotification))
                {
                    _connectCallbackNotification = null;
                    _connectCallbackThreadId = 0;
                }
            }
            connectNotification.TrySetResult(true);
        }

        lock (_stateLock)
        {
            if (Volatile.Read(ref _connected) && generation == _connectionGeneration &&
                ReferenceEquals(_connectionCts, attempt) && !attempt.IsCancellationRequested)
            {
                _reader = ReadSocketAsync(generation, client, stream, attempt.Token);
            }
        }
    }

    private async Task ReadSocketAsync(long generation, TcpClient client, NetworkStream stream, CancellationToken cancellationToken)
    {
        await Task.Yield();
        var buffer = new byte[8192];
        try
        {
            while (!cancellationToken.IsCancellationRequested && client.Connected)
            {
                var count = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (count == 0) break;
                lock (_receiveLock)
                {
                    if (_receiveGeneration != generation) break;
                    _receiveBuffer.AddRange(buffer.AsSpan(0, count).ToArray());
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            bool report;
            lock (_stateLock)
                report = Volatile.Read(ref _disposed) == 0 && _connected &&
                         generation == _connectionGeneration && !cancellationToken.IsCancellationRequested;
            if (report) NotifyProtocolError($"DB socket read: {ex.Message}");
        }
        finally
        {
            try { await DisconnectCoreAsync(resetReconnectTimers: false, expectedGeneration: generation).ConfigureAwait(false); }
            catch { /* Background reader teardown must not fault the reader task. */ }
        }
    }

    private async Task ProcessOneTaskAsync(long generation, CancellationToken cancellationToken)
    {
        if (!IsConnectionCurrent(generation)) return;

        long now = _host.MonotonicMilliseconds;
        DbTask? task;
        lock (_taskLock)
        {
            if (!Volatile.Read(ref _canSend) || _tasks.Count == 0)
            {
                if (!Volatile.Read(ref _canSend) &&
                    now - Volatile.Read(ref _lastSend) >= SendThrottleMilliseconds)
                {
                    Volatile.Write(ref _canSend, true);
                }
                return;
            }
            task = _tasks.Dequeue();
            Volatile.Write(ref _canSend, false);
            Volatile.Write(ref _lastSend, now);
        }
        if (task.Type == DbTaskType.CacheRankData) _lastRankCache = now;
        if (task.Type == DbTaskType.SaveHuman) Interlocked.Decrement(ref _humanSaveCount);
        if (task.Type == DbTaskType.SaveHero) Interlocked.Decrement(ref _heroSaveCount);
        var raw = task.Type == DbTaskType.CacheRankData ? Array.Empty<byte>() : _codec.EncodeTask(task.Type, task.Record);
        var id = TaskMessage(task.Type, task.Record);
        byte[] payload;
        if (task.Type is DbTaskType.SaveHuman or DbTaskType.SaveHero)
        {
            payload = _codec.CompressRecord(raw);
            id = id with
            {
                Recog = payload.Length,
                Tag = unchecked((ushort)raw.Length),
                Series = unchecked((ushort)(raw.Length >> 16))
            };
        }
        else if (task.Type is not DbTaskType.CacheRankData)
        {
            payload = _codec.EncodeBytes(raw);
            if (task.Type is DbTaskType.RenameCharacter or DbTaskType.ChangeGold or DbTaskType.GetRankData or
                DbTaskType.QueryHumanInfo or DbTaskType.BuyPlayer or DbTaskType.SellPlayerDelegator)
                id = id with { Recog = payload.Length };
        }
        else payload = Array.Empty<byte>();
        ushort expectedResponse = (ushort)(id.Ident + 10_000);
        await SendMessageAsync(
            generation,
            id,
            payload,
            expectedResponse,
            task.Type,
            cancellationToken).ConfigureAwait(false);
    }

    private DbDefaultMessage TaskMessage(DbTaskType type, object record)
    {
        if (type == DbTaskType.CacheRankData)
            return new DbDefaultMessage(_host.RankingTick, 1017, 0, 0, 0);
        return TaskMessageForRecord(type, record);
    }

    private static DbDefaultMessage TaskMessageForRecord(DbTaskType type, object record) => type switch
    {
        DbTaskType.LoadHuman => new(0, 1000, 0, 0, 0),
        DbTaskType.SaveHuman => new(0, 1001, 0, 0, 0),
        DbTaskType.LoadDummy => new(0, 1010, 0, 0, 0),
        DbTaskType.LoadHero => HeroMessage(record),
        DbTaskType.SaveHero => new(0, 1004, 0, 0, 0),
        DbTaskType.RenameCharacter => RenameMessage(record),
        DbTaskType.ChangeGold => new(0, 1013, 0, 0, 0),
        DbTaskType.GetRankData => new(0, 1011, 0, 0, 0),
        DbTaskType.QueryHumanInfo => new(0, 1012, 0, 0, 0),
        DbTaskType.BuyPlayer => new(0, 1018, 0, 0, 0),
        DbTaskType.SellPlayerDelegator => new(0, 1019, 0, 0, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(type))
    };

    private static DbDefaultMessage RenameMessage(object record)
    {
        bool isHuman = record is not IRenameCharacterOperation operation || operation.IsHuman;
        return new DbDefaultMessage(0, (ushort)(isHuman ? 1002 : 1009), 0, 0, 0);
    }

    private static DbDefaultMessage HeroMessage(object record)
    {
        if (record is not IHeroLoadOperation operation)
            throw new InvalidOperationException("LoadHero records must provide IHeroLoadOperation metadata.");
        return operation.Operation switch
        {
            HeroLoadOperation.Create => new(0, 1005, 0, 0, 0),
            HeroLoadOperation.CreateDeputy => new(0, 1005, 1, 0, 0),
            HeroLoadOperation.Delete => new(0, 1006, 0, 0, 0),
            HeroLoadOperation.DeleteDeputy => new(0, 1006, 1, 0, 0),
            HeroLoadOperation.Load => new(0, 1003, 0, 0, 0),
            HeroLoadOperation.LoadDeputy => new(0, 1003, 1, 0, 0),
            HeroLoadOperation.QueryStorage or HeroLoadOperation.QueryAssess => new(0, 1007, 1, 0, 0),
            HeroLoadOperation.Assess => new(0, 1008, 1, 0, 0),
            _ => throw new ArgumentOutOfRangeException(nameof(operation.Operation))
        };
    }

    private async Task SendInitialListsAsync(long generation, CancellationToken cancellationToken)
    {
        var magic = string.Concat(_host.SnapshotMagicList().Select(m => $"{m.Attribute}/{m.Id}/{m.Name}/"));
        await SendMessageAsync(
            generation,
            new DbDefaultMessage(0, 1015, 0, 0, 0),
            _codec.EncodeLegacyText(magic),
            expectedResponseIdent: 11015,
            taskType: null,
            cancellationToken).ConfigureAwait(false);
        var items = string.Concat(_host.SnapshotStandardItemNames().Select(n => n + "/"));
        await SendMessageAsync(
            generation,
            new DbDefaultMessage(0, 1016, 0, 0, 0),
            _codec.EncodeLegacyText(items),
            expectedResponseIdent: 11016,
            taskType: null,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<bool> SendMessageAsync(
        long generation,
        DbDefaultMessage message,
        ReadOnlyMemory<byte> payload,
        ushort expectedResponseIdent,
        DbTaskType? taskType,
        CancellationToken cancellationToken)
    {
        NetworkStream? stream;
        CancellationToken connectionToken;
        lock (_stateLock)
        {
            if (!_connected || generation != _connectionGeneration) return false;
            stream = _stream;
            if (stream is null) return false;
            connectionToken = _connectionCts?.Token ?? CancellationToken.None;
        }
        var wire = CreateWireFrame(message, payload.Span);
        long sentAt = _host.MonotonicMilliseconds;
        using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, connectionToken);
        sendTimeout.CancelAfter(TimeSpan.FromMilliseconds(WriteTimeoutMilliseconds));
        try
        {
            await stream.WriteAsync(wire, sendTimeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (connectionToken.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
            return false;
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("DB socket write timed out after 60 seconds.");
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException &&
                                   (connectionToken.IsCancellationRequested || !IsConnectionCurrent(generation)))
        {
            return false;
        }

        if (expectedResponseIdent != 0)
            TrackRequest(generation, taskType, message.Ident, expectedResponseIdent, sentAt);
        return true;
    }

    /// <summary>Serializes the packed TDBMsgHeader plus payload using Delphi's little-endian layout.</summary>
    public static byte[] CreateWireFrame(DbDefaultMessage message, ReadOnlySpan<byte> payload)
    {
        var wire = new byte[WireHeaderSize + payload.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(wire, RunGateCode);
        BinaryPrimitives.WriteUInt32LittleEndian(wire.AsSpan(4), LegacyBufferCrc(payload));
        BinaryPrimitives.WriteInt64LittleEndian(wire.AsSpan(8), message.Recog);
        BinaryPrimitives.WriteUInt16LittleEndian(wire.AsSpan(16), message.Ident);
        BinaryPrimitives.WriteUInt16LittleEndian(wire.AsSpan(18), message.Param);
        BinaryPrimitives.WriteUInt16LittleEndian(wire.AsSpan(20), message.Tag);
        BinaryPrimitives.WriteUInt16LittleEndian(wire.AsSpan(22), message.Series);
        BinaryPrimitives.WriteInt32LittleEndian(wire.AsSpan(24), payload.Length);
        payload.CopyTo(wire.AsSpan(WireHeaderSize));
        return wire;
    }

    /// <summary>
    /// Parses one complete frame. A false return with no error means more input is needed; a false
    /// return with an error means the caller should discard/resynchronize the stream.
    /// </summary>
    public static bool TryParseWireFrame(ReadOnlySpan<byte> input, out DbWireMessage? message, out int consumed, out string? error)
        => TryParseWireFrame(input, out message, out consumed, out _, out error);

    public static bool TryParseWireFrame(
        ReadOnlySpan<byte> input,
        out DbWireMessage? message,
        out int consumed,
        out DbWireParseError parseError,
        out string? error)
    {
        message = null;
        consumed = 0;
        parseError = DbWireParseError.None;
        error = null;
        if (input.Length < WireHeaderSize)
        {
            parseError = DbWireParseError.NeedMoreData;
            return false;
        }
        var code = BinaryPrimitives.ReadUInt32LittleEndian(input);
        var crc = BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(4));
        var length = BinaryPrimitives.ReadInt32LittleEndian(input.Slice(24));
        if (length < 0 || length > MaxWirePayloadLength)
        {
            parseError = DbWireParseError.InvalidLength;
            error = $"Invalid DB frame length {length}.";
            return false;
        }
        if (input.Length < WireHeaderSize + length)
        {
            parseError = DbWireParseError.NeedMoreData;
            return false;
        }
        consumed = WireHeaderSize + length;
        if (code != RunGateCode)
        {
            parseError = DbWireParseError.CodeMismatch;
            error = "DB frame code mismatch.";
            return false;
        }
        var payload = input.Slice(WireHeaderSize, length);
        if (LegacyBufferCrc(payload) != crc)
        {
            parseError = DbWireParseError.CrcMismatch;
            error = "DB frame CRC mismatch.";
            return false;
        }
        var parsed = new DbDefaultMessage(
            BinaryPrimitives.ReadInt64LittleEndian(input.Slice(8)),
            BinaryPrimitives.ReadUInt16LittleEndian(input.Slice(16)),
            BinaryPrimitives.ReadUInt16LittleEndian(input.Slice(18)),
            BinaryPrimitives.ReadUInt16LittleEndian(input.Slice(20)),
            BinaryPrimitives.ReadUInt16LittleEndian(input.Slice(22)));
        message = new DbWireMessage(parsed, payload.ToArray());
        return true;
    }

    /// <summary>
    /// Decodes the envelope and status rules that Delphi's ProcessRecv checks before calling
    /// UserEngine.AddDBResult or updating M2 rank state. Record bodies remain opaque to this layer.
    /// </summary>
    public static DbResponse DecodeResponse(DbWireMessage wire) => DecodeResponse(wire, default);

    public static DbResponse DecodeResponse(DbWireMessage wire, DbResponseContext context)
    {
        byte[] payload = wire.Payload ?? Array.Empty<byte>();
        if (!ReferenceEquals(payload, wire.Payload))
            wire = new DbWireMessage(wire.Message, payload);

        DbDefaultMessage message = wire.Message;
        DbResponseKind kind = Enum.IsDefined(typeof(DbResponseKind), message.Ident)
            ? (DbResponseKind)message.Ident
            : DbResponseKind.Unknown;
        bool lengthMatches = message.Recog == payload.Length;
        int slashIndex = Array.IndexOf(payload, (byte)'/');
        bool hasDelimiter = slashIndex >= 0;
        ReadOnlyMemory<byte> all = payload.AsMemory();
        ReadOnlyMemory<byte> recordPart = hasDelimiter ? all.Slice(0, slashIndex) : all;
        ReadOnlyMemory<byte> resultPart = hasDelimiter ? all.Slice(slashIndex + 1) : ReadOnlyMemory<byte>.Empty;
        ReadOnlyMemory<byte> empty = ReadOnlyMemory<byte>.Empty;

        DbResponse Make(
            DbResponseDisposition disposition,
            DbResponseStatusSource source,
            ushort statusCode,
            bool? isSuccess,
            ReadOnlyMemory<byte> recordBytes,
            ReadOnlyMemory<byte> resultBytes,
            bool delimiterPresent) =>
            new(wire, kind, disposition, source, statusCode, isSuccess, delimiterPresent, recordBytes, resultBytes, context);

        switch (kind)
        {
            case DbResponseKind.LoadHuman:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                if (status != 0) return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, false, all, empty, false);
                if (!hasDelimiter) return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.Series, status, true, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Series, status, true, recordPart, resultPart, true);
            }
            case DbResponseKind.SaveHuman:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                if (status != 0 && payload.Length > 0)
                {
                    if (!hasDelimiter)
                        return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.Series, status, false, all, empty, false);
                    return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, false, recordPart, resultPart, true);
                }
                return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
            }
            case DbResponseKind.LoadDummy:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
            }
            case DbResponseKind.LoadHero:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                if (status != 0) return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, false, all, empty, false);
                if (!hasDelimiter) return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.Series, status, true, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Series, status, true, recordPart, resultPart, true);
            }
            case DbResponseKind.SaveHero:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                if (status != 0 && payload.Length > 0)
                {
                    if (!hasDelimiter)
                        return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.Series, status, false, all, empty, false);
                    return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, false, recordPart, resultPart, true);
                }
                return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
            }
            case DbResponseKind.NewHero:
            case DbResponseKind.DeleteHero:
            case DbResponseKind.AssessHero:
            case DbResponseKind.RenameHuman:
            case DbResponseKind.RenameHero:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
            }
            case DbResponseKind.QueryStorageHero:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                if (!hasDelimiter) return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Series, status, status == 0, recordPart, resultPart, true);
            }
            case DbResponseKind.GetRankData:
            {
                if (!lengthMatches)
                {
                    if (message.Recog < 0)
                        return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, message.Series, false, all, empty, false);
                    return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.None, 0, null, all, empty, false);
                }
                if (!hasDelimiter) return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.None, 0, null, all, empty, false);
                // Series is the result count on a valid DBR_GETRANKDATA response, not a status code.
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.None, 0, null, recordPart, resultPart, true);
            }
            case DbResponseKind.QueryHumanInfo:
            {
                ushort status = message.Series;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                if (!hasDelimiter) return Make(DbResponseDisposition.MissingDelimiter, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Series, status, status == 0, recordPart, resultPart, true);
            }
            case DbResponseKind.ChangeGold:
            {
                // Delphi intentionally does not inspect Recog or payload for DBR_HUMANCHANGEGOLD.
                ushort status = message.Series;
                return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.Series, status, status == 0, all, empty, false);
            }
            case DbResponseKind.CacheRankData:
            {
                if (message.Recog == -1 && payload.Length == 0)
                    return Make(DbResponseDisposition.NotModified, DbResponseStatusSource.None, 0, null, empty, empty, false);
                if (message.Recog <= 0 || !lengthMatches)
                    return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.None, 0, null, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.None, 0, null, empty, all, hasDelimiter);
            }
            case DbResponseKind.BuyPlayer:
            case DbResponseKind.SellPlayerDelegator:
            {
                ushort status = message.Param;
                if (!lengthMatches) return Make(DbResponseDisposition.LengthMismatch, DbResponseStatusSource.Param, status, status == 0, all, empty, false);
                return Make(DbResponseDisposition.HostAction, DbResponseStatusSource.Param, status, status == 0, all, empty, false);
            }
            case DbResponseKind.CheckConnect:
            case DbResponseKind.SaveMagicList:
            case DbResponseKind.SaveStdItemList:
                return Make(DbResponseDisposition.ObserveOnly, DbResponseStatusSource.None, 0, null, all, empty, false);
            case DbResponseKind.ServerFailure:
                return Make(DbResponseDisposition.ServerFailure, DbResponseStatusSource.None, 0, null, empty, empty, false);
            default:
                return Make(DbResponseDisposition.Unsupported, DbResponseStatusSource.None, 0, null, empty, empty, false);
        }
    }

    private async Task ProcessAvailableFramesAsync(long generation, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            byte[] frame = Array.Empty<byte>();
            bool invalidLength = false;
            lock (_receiveLock)
            {
                if (_receiveGeneration != generation) return;
                if (_receiveBuffer.Count < WireHeaderSize) return;
                var bytes = _receiveBuffer.ToArray();
                var payloadLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(24));
                if (payloadLength < 0 || payloadLength > 64 * 1024 * 1024)
                {
                    _receiveBuffer.Clear();
                    invalidLength = true;
                }
                else if (_receiveBuffer.Count < WireHeaderSize + payloadLength)
                {
                    return;
                }
                else
                {
                    frame = bytes.AsSpan(0, WireHeaderSize + payloadLength).ToArray();
                    _receiveBuffer.RemoveRange(0, frame.Length);
                }
            }
            if (invalidLength)
            {
                if (!IsConnectionCurrent(generation)) return;
                Volatile.Write(ref _canSend, true);
                NotifyProtocolError("Invalid DB frame length; receive stream cleared.");
                return;
            }
            if (!TryParseWireFrame(frame, out var parsed, out _, out _, out var error))
            {
                if (!IsConnectionCurrent(generation)) return;
                Volatile.Write(ref _canSend, true);
                NotifyProtocolError(error ?? "Malformed DB frame.");
                continue;
            }

            DbResponse response = DecodeResponse(parsed!.Value);
            DbResponseContext context = TakeResponseContext(generation, response.Kind);
            if (!context.IsCurrentConnection) return;
            response = response with { Context = context };

            try
            {
                if (_responseHost is not null)
                    _responseHost.OnResponse(response);
                else
                    _host.OnWireMessage(response.Wire);
            }
            finally
            {
                // Delphi reopens FIsCanSend only after ProcessRecv finishes dispatching the frame.
                if (IsConnectionCurrent(generation))
                    Volatile.Write(ref _canSend, true);
            }
            await Task.Yield();
        }
    }

    /// <summary>Exact CheckCrc.pas CRC32 seed/table variant used by BufferCrc.</summary>
    public static uint LegacyBufferCrc(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return 0;
        uint crc = 0xDBC66688u ^ 0xFFFFFFFFu;
        foreach (var value in data) crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static readonly uint[] CrcTable = BuildCrcTable();
    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            var c = i;
            for (var bit = 0; bit < 8; bit++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[i] = c;
        }
        return table;
    }

    private bool TryGetActiveGeneration(out long generation)
    {
        lock (_stateLock)
        {
            if (!_connected)
            {
                generation = 0;
                return false;
            }
            generation = _connectionGeneration;
            return true;
        }
    }

    private bool IsConnectionCurrent(long generation)
    {
        lock (_stateLock) return _connected && generation == _connectionGeneration;
    }

    private void TrackRequest(
        long generation,
        DbTaskType? taskType,
        ushort requestIdent,
        ushort expectedResponseIdent,
        long sentAtMilliseconds)
    {
        long sequence = Interlocked.Increment(ref _requestSequence);
        lock (_stateLock)
        {
            if (!_connected || generation != _connectionGeneration) return;
            if (_trackedRequests.Count >= MaxTrackedRequests) _trackedRequests.RemoveAt(0);
            _trackedRequests.Add(new DbRequestToken(
                generation,
                sequence,
                taskType,
                requestIdent,
                expectedResponseIdent,
                sentAtMilliseconds));
        }
    }

    private DbResponseContext TakeResponseContext(long generation, DbResponseKind kind)
    {
        long receivedAt = _host.MonotonicMilliseconds;
        lock (_stateLock)
        {
            bool current = _connected && generation == _connectionGeneration;
            DbRequestToken? matched = null;
            long age = 0;
            if (current)
            {
                ushort expectedResponse = (ushort)kind;
                for (int i = 0; i < _trackedRequests.Count; i++)
                {
                    DbRequestToken candidate = _trackedRequests[i];
                    if (candidate.ExpectedResponseIdent != expectedResponse) continue;
                    matched = candidate;
                    _trackedRequests.RemoveAt(i);
                    if (receivedAt >= candidate.SentAtMilliseconds)
                        age = receivedAt - candidate.SentAtMilliseconds;
                    break;
                }
            }
            return new DbResponseContext(generation, current, receivedAt, matched, age);
        }
    }

    private void NotifyProtocolError(string reason)
    {
        try { _host.OnProtocolError(reason); }
        catch { /* Diagnostics must not prevent socket teardown or worker recovery. */ }
    }

    private async Task DisconnectInBackgroundAsync(bool resetReconnectTimers, long? expectedGeneration = null)
    {
        try { await DisconnectCoreAsync(resetReconnectTimers, expectedGeneration).ConfigureAwait(false); }
        catch { /* Background callbacks must not fault the worker; DisconnectAsync still propagates. */ }
    }

    public Task DisconnectAsync() => DisconnectCoreAsync(resetReconnectTimers: true);

    private async Task DisconnectCoreAsync(bool resetReconnectTimers, long? expectedGeneration = null)
    {
        NetworkStream? stream = null;
        TcpClient? client = null;
        CancellationTokenSource? connectionCts = null;
        Task? reader = null;
        bool notifyDisconnected = false;
        TaskCompletionSource<bool>? completion = null;

        while (true)
        {
            Task? waitFor = null;
            lock (_stateLock)
            {
                if (expectedGeneration is long expected && expected != _connectionGeneration)
                    return;

                if (_connectCallbackNotification is not null &&
                    _connectCallbackThreadId != Environment.CurrentManagedThreadId)
                {
                    waitFor = _connectCallbackNotification.Task;
                }
                else if (_disconnectCompletion is not null)
                {
                    if (_disconnectCallbackThreadId == Environment.CurrentManagedThreadId)
                        return;
                    waitFor = _disconnectCompletion.Task;
                }
                else
                {
                    bool hasResources = _connected || _stream is not null || _client is not null ||
                                        _connectionCts is not null || _reader is not null;
                    if (!hasResources)
                        return;

                    bool wasConnected = _connected;
                    notifyDisconnected = wasConnected;
                    stream = _stream;
                    client = _client;
                    connectionCts = _connectionCts;
                    reader = expectedGeneration is null ? _reader : null;

                    _stream = null;
                    _client = null;
                    _connectionCts = null;
                    _reader = null;
                    Volatile.Write(ref _connected, false);
                    _connectionGeneration++;
                    Volatile.Write(ref _sentInitialLists, false);
                    _trackedRequests.Clear();
                    lock (_receiveLock)
                    {
                        _receiveBuffer.Clear();
                        _receiveGeneration = 0;
                    }
                    if (resetReconnectTimers && wasConnected)
                    {
                        long now = _host.MonotonicMilliseconds;
                        Volatile.Write(ref _lastConnectAttempt, now);
                        Volatile.Write(ref _lastKeepAlive, now);
                    }
                    completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                    _disconnectCompletion = completion;
                    break;
                }
            }

            try { await waitFor!.ConfigureAwait(false); }
            catch { /* The prior owner reports its callback failure; observe the resulting state. */ }
        }

        ExceptionDispatchInfo? failure = null;
        try
        {
            try { connectionCts?.Cancel(); } catch { }
            try { stream?.Dispose(); } catch { }
            try { client?.Dispose(); } catch { }
            if (reader is not null)
            {
                try { await reader.ConfigureAwait(false); } catch { }
            }
            try { connectionCts?.Dispose(); } catch { }
            if (notifyDisconnected)
            {
                lock (_stateLock) _disconnectCallbackThreadId = Environment.CurrentManagedThreadId;
                _host.OnDisconnected();
            }
        }
        catch (Exception ex)
        {
            failure = ExceptionDispatchInfo.Capture(ex);
        }

        lock (_stateLock)
        {
            if (ReferenceEquals(_disconnectCompletion, completion))
            {
                _disconnectCompletion = null;
                _disconnectCallbackThreadId = 0;
            }
        }
        if (failure is null)
            completion!.TrySetResult(true);
        else
            completion!.TrySetException(failure.SourceException);
        failure?.Throw();
    }

    public ValueTask DisposeAsync()
    {
        Task disposeTask;
        lock (_stateLock)
        {
            if (_disposeTask is null)
            {
                Interlocked.Exchange(ref _disposed, 1);
                _disposeTask = Task.Run(DisposeCoreAsync);
            }
            disposeTask = _disposeTask;
        }
        return new ValueTask(disposeTask);
    }

    private async Task DisposeCoreAsync()
    {
        _lifetime.Cancel();
        ExceptionDispatchInfo? callbackFailure = null;
        try { await DisconnectCoreAsync(resetReconnectTimers: true).ConfigureAwait(false); }
        catch (Exception ex) { callbackFailure = ExceptionDispatchInfo.Capture(ex); }

        Task? worker;
        lock (_stateLock) worker = _worker;
        if (worker is not null)
        {
            try { await worker.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (Exception ex) { callbackFailure ??= ExceptionDispatchInfo.Capture(ex); }
        }
        try { await DisconnectCoreAsync(resetReconnectTimers: true).ConfigureAwait(false); }
        catch (Exception ex) { callbackFailure ??= ExceptionDispatchInfo.Capture(ex); }

        lock (_taskLock)
        {
            _tasks.Clear();
            _humanSaveCount = 0;
            _heroSaveCount = 0;
        }
        lock (_stateLock) _trackedRequests.Clear();
        _lifetime.Dispose();
        callbackFailure?.Throw();
    }
}

/// <summary>Adapter marker used only by DeleteHuman's queued login identity predicate.</summary>
public interface IHumanLoadIdentity { int GateIndex { get; } int Socket { get; } }
