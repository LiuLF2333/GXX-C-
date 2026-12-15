using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace GameOfGeeM2.CSharp.TcpListServer;

/// <summary>
/// Thread-safe byte FIFO corresponding to the observable TLinearBuffer behavior
/// recovered in TcpServer.pas. Peek never consumes; Consume with a null target
/// discards bytes. The original segmented allocation layout is not reproduced.
/// </summary>
public sealed class TByteQueue
{
    private readonly object _gate = new();
    private byte[] _data;
    private int _head;
    private int _tail;

    public TByteQueue(int capacity = 0) => _data = new byte[Math.Max(0, capacity)];

    public int QueueCount
    {
        get { lock (_gate) return _tail - _head; }
    }

    public void QueueAppend(byte[]? data, int length)
    {
        if (data is null || length <= 0) return;
        if (length > data.Length) throw new ArgumentOutOfRangeException(nameof(length));
        lock (_gate)
        {
            EnsureCapacity(length);
            Buffer.BlockCopy(data, 0, _data, _tail, length);
            _tail += length;
        }
    }

    public void QueueAppend(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return;
        lock (_gate)
        {
            EnsureCapacity(data.Length);
            data.CopyTo(_data.AsSpan(_tail));
            _tail += data.Length;
        }
    }

    public bool QueuePeek(byte[]? destination, int size)
    {
        if (size < 0) return false;
        lock (_gate)
        {
            if (_tail - _head < size) return false;
            if (destination is not null)
            {
                if (destination.Length < size) return false;
                Buffer.BlockCopy(_data, _head, destination, 0, size);
            }
            return true;
        }
    }

    public bool QueueConsume(byte[]? destination, int size)
    {
        if (size < 0) return false;
        lock (_gate)
        {
            if (_tail - _head < size) return false;
            if (destination is not null)
            {
                if (destination.Length < size) return false;
                Buffer.BlockCopy(_data, _head, destination, 0, size);
            }
            _head += size;
            if (_head >= _tail) _head = _tail = 0;
            return true;
        }
    }

    public void QueueClear()
    {
        lock (_gate) _head = _tail = 0;
    }

    private void EnsureCapacity(int appendLength)
    {
        if (_tail + appendLength <= _data.Length) return;
        var count = _tail - _head;
        if (_head > 0)
        {
            Buffer.BlockCopy(_data, _head, _data, 0, count);
            _head = 0;
            _tail = count;
        }
        var required = checked(_tail + appendLength);
        if (required <= _data.Length) return;
        var capacity = Math.Max(256, _data.Length == 0 ? 256 : _data.Length * 2);
        if (capacity < required) capacity = required;
        Array.Resize(ref _data, capacity);
    }
}

/// <summary>Per-connection state and receive/send buffers.</summary>
public sealed class TSocketContextBase : IDisposable
{
    private int _closed;
    private int _closeAfterSend;
    internal readonly SemaphoreSlim SendSignal = new(0, int.MaxValue);
    internal Socket? ClientSocket { get; set; }

    public TSocketContextBase()
    {
        RecvBuffer = new TByteQueue(0x1000);
        SendQueue = new TByteQueue(0x1000);
    }

    public TByteQueue RecvBuffer { get; }
    public TByteQueue SendQueue { get; }
    public int SendTag { get; set; }
    public nuint Socket { get; internal set; }
    public string PeerAddr { get; set; } = string.Empty;
    public ushort PeerPort { get; set; }
    public bool IsClosed => Volatile.Read(ref _closed) != 0;
    public bool CloseAfterSend => Volatile.Read(ref _closeAfterSend) != 0;

    public void QueueAppend(byte[]? data, int length) => RecvBuffer.QueueAppend(data, length);
    public int QueueCount() => RecvBuffer.QueueCount;
    public bool QueuePeek(byte[]? destination, int size) => RecvBuffer.QueuePeek(destination, size);
    public bool QueueConsume(byte[]? destination, int size) => RecvBuffer.QueueConsume(destination, size);
    public void QueueClear() => RecvBuffer.QueueClear();
    public void MarkClosed() => Interlocked.Exchange(ref _closed, 1);
    public void RequestCloseAfterSend() => Interlocked.Exchange(ref _closeAfterSend, 1);

    internal void SignalSend()
    {
        try { SendSignal.Release(); }
        catch (SemaphoreFullException) { }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        MarkClosed();
        RecvBuffer.QueueClear();
        SendQueue.QueueClear();
        SendSignal.Dispose();
    }
}

public delegate void TSocketConnect(nuint socketHandle, TSocketContextBase context);
public delegate void TSocketDisconnect(nuint socketHandle, TSocketContextBase context);
public delegate void TSocketRecv(nuint socketHandle, TSocketContextBase context, byte[] data, int length);
public delegate void TSocketError(nuint socketHandle, TSocketContextBase context, int errorCode);
public delegate void TSocketSent(nuint socketHandle, TSocketContextBase context);
public delegate void TSocketSendBufferCompleted(nuint socketHandle, TSocketContextBase context,
    byte[] buffer, uint length, int tag, int errorCode);
public delegate void TSocketAccept(string address, ref bool allowAccept);
public delegate TSocketContextBase? TSocketContextMaker();

/// <summary>
/// Managed listener/connection host replacing the unavailable Delphi DIOCP
/// engine. It preserves the public callback shape, FIFO byte stream, no-added-
/// header send semantics, per-connection kick, and close-after-send behavior.
/// It does not implement IOCP WorkerCount scheduling or per-buffer completion
/// notifications because the original engine's callback boundaries are absent.
/// </summary>
public sealed class TTcpServer : IDisposable
{
    private sealed class Connection
    {
        public required Socket Client { get; init; }
        public required TSocketContextBase Context { get; init; }
        public required CancellationTokenSource Stop { get; init; }
        public Task Worker { get; set; } = Task.CompletedTask;
    }

    private readonly object _gate = new();
    private readonly ConcurrentDictionary<nuint, Connection> _connections = new();
    private TcpListener? _listener;
    private CancellationTokenSource? _acceptStop;
    private Task? _acceptTask;
    private int _active;
    private int _maxSilenceTime = 5000;
    private int _disposed;

    public TTcpServer(object? unused, object? owner) { }
    public TTcpServer() : this(null, null) { }

    public int Port { get; set; }
    /// <summary>Stored for compatibility. This reconstruction uses one async task per connection.</summary>
    public int WorkerCount { get; set; }
    public bool Active => Volatile.Read(ref _active) != 0;
    public int MaxSlienceTime => Volatile.Read(ref _maxSilenceTime);
    public int MaxSilenceTime => MaxSlienceTime;
    public TSocketConnect? OnSocketConnect { get; set; }
    public TSocketDisconnect? OnSocketDisconnect { get; set; }
    public TSocketRecv? OnSocketRecv { get; set; }
    public TSocketError? OnSocketError { get; set; }
    public TSocketSent? OnSocketSent { get; set; }
    public TSocketSendBufferCompleted? OnSocketSendBufferCompleted { get; set; }
    public TSocketAccept? OnSocketAccept { get; set; }
    public TSocketContextMaker? SocektContextMaker { get; set; }

    // Offset-style aliases used by the recovered Delphi form port.
    public TSocketConnect? Event0108 { get => OnSocketConnect; set => OnSocketConnect = value; }
    public TSocketDisconnect? Event0110 { get => OnSocketDisconnect; set => OnSocketDisconnect = value; }
    public TSocketRecv? Event0118 { get => OnSocketRecv; set => OnSocketRecv = value; }
    public TSocketError? Event0120 { get => OnSocketError; set => OnSocketError = value; }
    public TSocketSent? Event0128 { get => OnSocketSent; set => OnSocketSent = value; }
    public TSocketSendBufferCompleted? Event0130 { get => OnSocketSendBufferCompleted; set => OnSocketSendBufferCompleted = value; }
    public TSocketAccept? Event0138 { get => OnSocketAccept; set => OnSocketAccept = value; }
    public TSocketContextMaker? Event0140 { get => SocektContextMaker; set => SocektContextMaker = value; }

    public bool Open()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        lock (_gate)
        {
            if (Active) return true;
            TcpListener listener;
            try
            {
                listener = new TcpListener(IPAddress.Any, Math.Clamp(Port, 0, ushort.MaxValue));
                listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Start(512);
            }
            catch (SocketException)
            {
                return false;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }

            _listener = listener;
            _acceptStop = new CancellationTokenSource();
            Volatile.Write(ref _active, 1);
            _acceptTask = AcceptLoopAsync(listener, _acceptStop.Token);
            return true;
        }
    }

    public void Close()
    {
        TcpListener? listener;
        CancellationTokenSource? cancellation;
        Task? acceptTask;
        lock (_gate)
        {
            listener = _listener;
            cancellation = _acceptStop;
            acceptTask = _acceptTask;
            _listener = null;
            _acceptStop = null;
            _acceptTask = null;
            Volatile.Write(ref _active, 0);
        }
        cancellation?.Cancel();
        try { listener?.Stop(); } catch (SocketException) { }
        foreach (var connection in _connections.Values)
            RequestClose(connection);

        // Do not synchronously wait here: Close can be called by a connection
        // callback, and waiting for that callback's own worker would deadlock.
        _ = ObserveShutdownAsync(acceptTask, cancellation, _connections.Values.ToArray());
    }

    private static async Task ObserveShutdownAsync(Task? acceptTask, CancellationTokenSource? cancellation,
        Connection[] connections)
    {
        try
        {
            var tasks = connections.Select(c => c.Worker).Append(acceptTask ?? Task.CompletedTask).ToArray();
            await Task.WhenAny(Task.WhenAll(tasks), Task.Delay(TimeSpan.FromSeconds(2))).ConfigureAwait(false);
        }
        catch { }
        cancellation?.Dispose();
    }

    public void SetMaxSilenceTime(int value) => Interlocked.Exchange(ref _maxSilenceTime, Math.Max(value, 5000));

    public bool SendBuffer(TSocketContextBase? context, byte[]? data, int tag, bool copyBuffer, uint dataSize)
    {
        if (context is null || data is null || dataSize == 0 || dataSize > data.Length || context.IsClosed)
            return false;
        context.SendTag = tag;
        // The Delphi option can borrow a caller buffer. This managed port always
        // copies because the caller's lifetime cannot be safely retained.
        context.SendQueue.QueueAppend(data, checked((int)dataSize));
        context.SignalSend();
        return true;
    }

    public bool SendBuffer(TSocketContextBase? context, ReadOnlySpan<byte> data, int tag = 0)
    {
        if (context is null || data.IsEmpty || context.IsClosed) return false;
        context.SendTag = tag;
        context.SendQueue.QueueAppend(data);
        context.SignalSend();
        return true;
    }

    public void KickConnection(nuint socketHandle)
    {
        if (_connections.TryGetValue(socketHandle, out var connection))
            RequestClose(connection);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            Socket client;
            try { client = await listener.AcceptSocketAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (token.IsCancellationRequested) { break; }
            catch (SocketException) { continue; }

            var remote = client.RemoteEndPoint as IPEndPoint;
            var allow = true;
            try { OnSocketAccept?.Invoke(remote?.Address.ToString() ?? string.Empty, ref allow); }
            catch { allow = false; }
            if (!allow)
            {
                client.Dispose();
                continue;
            }

            TSocketContextBase context;
            try { context = SocektContextMaker?.Invoke() ?? new TSocketContextBase(); }
            catch
            {
                client.Dispose();
                continue;
            }
            var handle = unchecked((nuint)client.Handle);
            context.ClientSocket = client;
            context.Socket = handle;
            context.PeerAddr = remote?.Address.ToString() ?? string.Empty;
            context.PeerPort = (ushort)(remote?.Port ?? 0);
            var connection = new Connection { Client = client, Context = context, Stop = new CancellationTokenSource() };
            if (!_connections.TryAdd(handle, connection))
            {
                context.Dispose();
                client.Dispose();
                continue;
            }
            connection.Worker = RunConnectionAsync(connection);
        }
    }

    private async Task RunConnectionAsync(Connection connection)
    {
        var client = connection.Client;
        var context = connection.Context;
        var handle = context.Socket;
        var cancellationToken = connection.Stop.Token;
        var receiveBuffer = new byte[8192];
        try
        {
            OnSocketConnect?.Invoke(handle, context);
            Task<int> receiveTask = client.ReceiveAsync(receiveBuffer.AsMemory(), SocketFlags.None, cancellationToken).AsTask();
            Task sendSignalTask = context.SendSignal.WaitAsync(cancellationToken);

            while (!cancellationToken.IsCancellationRequested)
            {
                await FlushSendAsync(client, context, cancellationToken).ConfigureAwait(false);
                if (context.CloseAfterSend && context.SendQueue.QueueCount == 0) break;

                var completed = await Task.WhenAny(receiveTask, sendSignalTask).ConfigureAwait(false);
                if (completed == sendSignalTask)
                {
                    await sendSignalTask.ConfigureAwait(false);
                    sendSignalTask = context.SendSignal.WaitAsync(cancellationToken);
                    continue;
                }

                var count = await receiveTask.ConfigureAwait(false);
                if (count == 0) break;
                var packet = receiveBuffer.AsSpan(0, count).ToArray();
                OnSocketRecv?.Invoke(handle, context, packet, count);
                receiveTask = client.ReceiveAsync(receiveBuffer.AsMemory(), SocketFlags.None, cancellationToken).AsTask();
                if (context.CloseAfterSend)
                    context.SignalSend();
            }

            await FlushSendAsync(client, context, cancellationToken).ConfigureAwait(false);
            OnSocketDisconnect?.Invoke(handle, context);
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException ex)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                try { OnSocketError?.Invoke(handle, context, ex.ErrorCode); } catch { }
            }
        }
        catch
        {
            try { OnSocketError?.Invoke(handle, context, -1); } catch { }
        }
        finally
        {
            context.MarkClosed();
            _connections.TryRemove(handle, out _);
            try { client.Shutdown(SocketShutdown.Both); } catch (SocketException) { }
            client.Dispose();
            context.ClientSocket = null;
            context.Dispose();
            connection.Stop.Dispose();
        }
    }

    private static async Task FlushSendAsync(Socket client, TSocketContextBase context, CancellationToken token)
    {
        var chunk = new byte[8192];
        while (context.SendQueue.QueueCount > 0)
        {
            var count = Math.Min(chunk.Length, context.SendQueue.QueueCount);
            if (!context.SendQueue.QueuePeek(chunk, count)) return;
            var sent = await client.SendAsync(chunk.AsMemory(0, count), SocketFlags.None, token).ConfigureAwait(false);
            if (sent <= 0) return;
            context.SendQueue.QueueConsume(null, sent);
        }
    }

    private static void RequestClose(Connection connection)
    {
        try { connection.Stop.Cancel(); } catch (ObjectDisposedException) { }
        try { connection.Client.Shutdown(SocketShutdown.Both); } catch (SocketException) { }
        catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Close();
    }
}

/// <summary>Static adapters matching the names used by the Delphi form handlers.</summary>
public static class TcpServerMethods
{
    public static void Method_6B104C(object? queue, int length, byte[]? data)
    {
        if (queue is TByteQueue bytes) bytes.QueueAppend(data, length);
    }

    public static int Method_6B0A40(object? queue) => queue is TByteQueue bytes ? bytes.QueueCount : 0;

    public static bool Method_6B0AEC(object? queue, int size, byte[]? destination) =>
        queue is TByteQueue bytes && bytes.QueuePeek(destination, size);

    public static bool Method_6B0EB0(object? queue, int size, byte[]? destination) =>
        queue is TByteQueue bytes && bytes.QueueConsume(destination, size);

    public static void Method_6AAD2C(TTcpServer? server, nuint socketHandle) => server?.KickConnection(socketHandle);
}
