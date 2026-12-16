using System.Buffers.Binary;
using System.Net.Sockets;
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
    public const int WireHeaderSize = 28; // packed: code(4), CRC(4), DefaultMessage(16), length(4)
    private readonly IDbEngineHost _host;
    private readonly IDbDataCodec _codec;
    private readonly Queue<DbTask> _tasks = new();
    private readonly object _taskLock = new();
    private readonly object _receiveLock = new();
    private readonly List<byte> _receiveBuffer = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _stateLock = new();
    private TcpClient? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _connectionCts;
    private Task? _reader;
    private long _connectionGeneration;
    private Task? _worker;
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
            if (!value) _ = DisconnectAsync();
        }
    }

    public bool Connected => Volatile.Read(ref _connected);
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
                    if (Active && _host.MonotonicMilliseconds - _lastConnectAttempt > 10_000)
                    {
                        _lastConnectAttempt = _host.MonotonicMilliseconds;
                        await TryConnectAsync(cancellationToken).ConfigureAwait(false);
                    }
                    await Task.Delay(1, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                if (!_sentInitialLists)
                {
                    _sentInitialLists = true;
                    await SendInitialListsAsync(cancellationToken).ConfigureAwait(false);
                }
                else if (_host.MonotonicMilliseconds - _lastKeepAlive >= 10_000)
                {
                    _lastKeepAlive = _host.MonotonicMilliseconds;
                    await SendMessageAsync(new DbDefaultMessage(0, 1014, 0, 0, 0), ReadOnlyMemory<byte>.Empty, true, cancellationToken).ConfigureAwait(false);
                }

                await ProcessAvailableFramesAsync(cancellationToken).ConfigureAwait(false);
                await ProcessOneTaskAsync(cancellationToken).ConfigureAwait(false);
                if (_host.CacheRankData && _host.MonotonicMilliseconds - _lastRankCache >= 30_000)
                {
                    _lastRankCache = _host.MonotonicMilliseconds;
                    Enqueue(new DbTask(DbTaskType.CacheRankData, 0L));
                }
                await Task.Delay(1, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                _host.OnProtocolError($"DataEngine worker: {ex.Message}");
                await DisconnectCoreAsync(resetReconnectTimers: true).ConfigureAwait(false);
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
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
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

        lock (_stateLock)
        {
            if (!_active || Volatile.Read(ref _disposed) != 0 || attempt.IsCancellationRequested ||
                !ReferenceEquals(_connectionCts, attempt))
            {
                client.Dispose();
                return;
            }

            NetworkStream stream = client.GetStream();
            long generation = ++_connectionGeneration;
            _client = client;
            _stream = stream;
            Volatile.Write(ref _connected, true);
            _sentInitialLists = false;
            _canSend = true;
            lock (_receiveLock) _receiveBuffer.Clear();
            _lastSend = _host.MonotonicMilliseconds;
            _host.OnConnected(address, port);
            if (_connected && generation == _connectionGeneration && ReferenceEquals(_connectionCts, attempt))
                _reader = ReadSocketAsync(generation, client, stream, attempt.Token);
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
                lock (_receiveLock) _receiveBuffer.AddRange(buffer.AsSpan(0, count).ToArray());
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception ex)
        {
            bool report;
            lock (_stateLock)
                report = Volatile.Read(ref _disposed) == 0 && _connected &&
                         generation == _connectionGeneration && !cancellationToken.IsCancellationRequested;
            if (report) _host.OnProtocolError($"DB socket read: {ex.Message}");
        }
        finally { await DisconnectCoreAsync(resetReconnectTimers: false, expectedGeneration: generation).ConfigureAwait(false); }
    }

    private async Task ProcessOneTaskAsync(CancellationToken cancellationToken)
    {
        DbTask? task;
        lock (_taskLock)
        {
            if (!_canSend || _tasks.Count == 0)
            {
                if (!_canSend && _host.MonotonicMilliseconds - _lastSend >= 5_000) _canSend = true;
                return;
            }
            task = _tasks.Dequeue();
        }
        _canSend = false;
        _lastSend = _host.MonotonicMilliseconds;
        if (task.Type == DbTaskType.CacheRankData) _lastRankCache = _host.MonotonicMilliseconds;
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
        await SendMessageAsync(id, payload, false, cancellationToken).ConfigureAwait(false);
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

    private async Task SendInitialListsAsync(CancellationToken cancellationToken)
    {
        var magic = string.Concat(_host.SnapshotMagicList().Select(m => $"{m.Attribute}/{m.Id}/{m.Name}/"));
        await SendMessageAsync(new DbDefaultMessage(0, 1015, 0, 0, 0), _codec.EncodeLegacyText(magic), true, cancellationToken).ConfigureAwait(false);
        var items = string.Concat(_host.SnapshotStandardItemNames().Select(n => n + "/"));
        await SendMessageAsync(new DbDefaultMessage(0, 1016, 0, 0, 0), _codec.EncodeLegacyText(items), true, cancellationToken).ConfigureAwait(false);
    }

    private async Task SendMessageAsync(DbDefaultMessage message, ReadOnlyMemory<byte> payload, bool exemptFromThrottle, CancellationToken cancellationToken)
    {
        NetworkStream? stream;
        CancellationToken connectionToken;
        lock (_stateLock)
        {
            stream = _stream;
            if (stream is null || !_connected) return;
            connectionToken = _connectionCts?.Token ?? CancellationToken.None;
        }
        var wire = CreateWireFrame(message, payload.Span);
        if (!exemptFromThrottle) { _canSend = false; _lastSend = _host.MonotonicMilliseconds; }
        using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, connectionToken);
        sendTimeout.CancelAfter(TimeSpan.FromSeconds(60));
        try
        {
            await stream.WriteAsync(wire, sendTimeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (connectionToken.IsCancellationRequested || cancellationToken.IsCancellationRequested)
        {
            return;
        }
        catch (OperationCanceledException)
        {
            throw new TimeoutException("DB socket write timed out after 60 seconds.");
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException &&
                                   (connectionToken.IsCancellationRequested || !Connected))
        {
            return;
        }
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
    {
        message = null;
        consumed = 0;
        error = null;
        if (input.Length < WireHeaderSize) return false;
        var code = BinaryPrimitives.ReadUInt32LittleEndian(input);
        var crc = BinaryPrimitives.ReadUInt32LittleEndian(input.Slice(4));
        var length = BinaryPrimitives.ReadInt32LittleEndian(input.Slice(24));
        if (length < 0 || length > 64 * 1024 * 1024)
        {
            error = $"Invalid DB frame length {length}.";
            return false;
        }
        if (input.Length < WireHeaderSize + length) return false;
        consumed = WireHeaderSize + length;
        if (code != RunGateCode)
        {
            error = "DB frame code mismatch.";
            return false;
        }
        var payload = input.Slice(WireHeaderSize, length);
        if (LegacyBufferCrc(payload) != crc)
        {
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

    private async Task ProcessAvailableFramesAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            byte[] frame = Array.Empty<byte>();
            bool invalidLength = false;
            lock (_receiveLock)
            {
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
                _canSend = true;
                _host.OnProtocolError("Invalid DB frame length; receive stream cleared.");
                return;
            }
            _canSend = true;
            if (!TryParseWireFrame(frame, out var parsed, out _, out var error))
            {
                _host.OnProtocolError(error ?? "Malformed DB frame.");
                continue;
            }
            _host.OnWireMessage(parsed!.Value);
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

    public Task DisconnectAsync() => DisconnectCoreAsync(resetReconnectTimers: true);

    private async Task DisconnectCoreAsync(bool resetReconnectTimers, long? expectedGeneration = null)
    {
        NetworkStream? stream;
        TcpClient? client;
        CancellationTokenSource? connectionCts;
        Task? reader;
        bool notifyDisconnected;
        lock (_stateLock)
        {
            if (expectedGeneration is long expected && expected != _connectionGeneration)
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
            _sentInitialLists = false;
            lock (_receiveLock) _receiveBuffer.Clear();
            if (resetReconnectTimers && wasConnected)
            {
                _lastConnectAttempt = _host.MonotonicMilliseconds;
                _lastKeepAlive = _lastConnectAttempt;
            }
        }

        try
        {
            try { connectionCts?.Cancel(); } catch (ObjectDisposedException) { }
            try { stream?.Dispose(); } catch { }
            try { client?.Dispose(); } catch { }
            if (reader is not null)
            {
                try { await reader.ConfigureAwait(false); } catch { }
            }
        }
        finally
        {
            connectionCts?.Dispose();
            if (notifyDisconnected) _host.OnDisconnected();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;
        _lifetime.Cancel();
        await DisconnectCoreAsync(resetReconnectTimers: true).ConfigureAwait(false);
        if (_worker is not null)
        {
            try { await _worker.ConfigureAwait(false); } catch (OperationCanceledException) { }
        }
        await DisconnectCoreAsync(resetReconnectTimers: true).ConfigureAwait(false);
        lock (_taskLock)
        {
            _tasks.Clear();
            _humanSaveCount = 0;
            _heroSaveCount = 0;
        }
        _lifetime.Dispose();
    }
}

/// <summary>Adapter marker used only by DeleteHuman's queued login identity predicate.</summary>
public interface IHumanLoadIdentity { int GateIndex { get; } int Socket { get; } }
