using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Managed lifecycle states corresponding to TSockThreadStutas.</summary>
public enum ClientSocketThreadStatus
{
    Connecting = 0,
    Connected = 1,
    TimedOut = 2
}

/// <summary>
/// Host boundary for LoginGate globals (logging, connect notifications, UI status and
/// legacy ANSI conversion). Socket creation/configuration stays in the managed client.
/// </summary>
public interface ILoginGateClientThreadHost
{
    Encoding LegacyEncoding { get; }
    bool IsLogEnabled(int level);
    void Log(int level, string message);
    void ClientConnected(TClientThread client, bool connected);
    void ClientClosed(TClientThread client);
    void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status);
}

/// <summary>
/// Managed port of the LoginGate server-connection thread. It preserves the source's
/// reconnect-on-disconnect loop, 128 KiB receive staging buffer, 32 KiB receive chunks,
/// 512 KiB pending send buffer, connection events, receive callback and partial-frame
/// ReaderDone contract. The original WinSock event loop is represented with cancellable
/// async Socket operations. Host-owned TBaseThread/UI/logging behavior is injected.
/// </summary>
public sealed class TClientThread : IAsyncDisposable, IDisposable
{
    public const int ReadPacketLength = 32 * 1024;
    public const int ReadBufferLength = 128 * 1024;
    public const int SendBufferLength = 512 * 1024;
    public const int TemporaryBufferLength = 64 * 1024;
    public const int SocketSendBufferLength = 64 * 1024;
    public const int SocketReceiveBufferLength = 64 * 1024;

    private readonly ILoginGateClientThreadHost _host;
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly object _sendQueueGate = new();
    private readonly object _workerGate = new();
    private readonly byte[] _pendingSend = new byte[SendBufferLength];
    private readonly byte[] _receiveBuffer = new byte[ReadBufferLength + 64];
    private readonly byte[] _legacySendBuffer = new byte[TemporaryBufferLength + 64];
    private readonly byte[] _legacyReceiveBuffer = new byte[TemporaryBufferLength + 64];
    private CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _connectionInterrupt;
    private Task? _runTask;
    private Task _sendTail = Task.CompletedTask;
    private Socket? _socket;
    private int _active;
    private int _working;
    private int _pendingReconnectRequest;
    private int _disposed;
    private int _reconnect = 1;
    private int _closeObserved;
    private int _pendingSendLength;
    private int _receiveLength;
    private int _lastSocketError;

    public TClientThread(ILoginGateClientThreadHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        m_tSockThreadStutas = ClientSocketThreadStatus.Connecting;
        m_dwKeepAliveTick = TickCount;
        m_fKeepAlive = true;
        DisconnectReConnect = true;
    }

    public int m_nPos { get; set; }
    public uint m_dwSendBytes { get; set; }
    public uint m_dwRecvBytes { get; set; }
    public ClientSocketThreadStatus m_tSockThreadStutas { get; private set; }
    public uint m_dwKeepAliveTick { get; set; }
    public bool m_fKeepAlive { get; set; }
    public Memory<byte> SendStagingBuffer => _legacySendBuffer;
    public Memory<byte> ReceiveStagingBuffer => _legacyReceiveBuffer;

    public Action<TClientThread, ReadOnlyMemory<byte>, int>? OnReadEvent { get; set; }
    public Action<TClientThread, bool>? OnConnectEvent { get; set; }
    public Action<TClientThread>? OnCloseEvent { get; set; }

    public string ServerIP { get; set; } = string.Empty;
    public int ServerPort { get; set; }
    public int ID { get; set; }
    public bool DisconnectReConnect
    {
        get => Volatile.Read(ref _reconnect) != 0;
        set
        {
            Volatile.Write(ref _reconnect, value ? 1 : 0);
        }
    }

    public bool Active
    {
        get => Volatile.Read(ref _active) != 0;
        set
        {
            ThrowIfDisposed();
            if (value)
            {
                Interlocked.Exchange(ref _pendingReconnectRequest, 1);
                StartWorkerIfNeeded();
                return;
            }
            // Delphi Active=False wakes the current socket event loop. It does not
            // terminate the thread or disable its reconnect loop. When already
            // disconnected (including while a connect is still pending), it is a no-op.
            if (Active)
            {
                try { Volatile.Read(ref _connectionInterrupt)?.Cancel(); }
                catch (ObjectDisposedException) { }
            }
        }
    }

    public Socket? ConnectedSocket => Volatile.Read(ref _socket);

    private static uint TickCount => unchecked((uint)Environment.TickCount64);

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            await WaitForReconnectRequestAsync(cancellationToken).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested) break;

            Interlocked.Exchange(ref _working, 1);
            bool connectionAttempted = false;
            using var connectionInterrupt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            Volatile.Write(ref _connectionInterrupt, connectionInterrupt);
            try
            {
                connectionAttempted = true;
                await ConnectOnceAsync(connectionInterrupt.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (OperationCanceledException) when (connectionInterrupt.IsCancellationRequested)
            {
                // Active=False ended just this connection; normal cleanup below may
                // schedule a reconnect according to DisconnectReConnect.
            }
            catch (Exception ex)
            {
                _lastSocketError = ex is SocketException se ? se.ErrorCode : ex.HResult;
                if (_host.IsLogEnabled(8))
                    _host.Log(8, $"{ServerIP}:{ServerPort} disconnected: {_lastSocketError}");
            }
            finally
            {
                Interlocked.Exchange(ref _working, 0);
                await CleanupSocketAsync(connectionAttempted).ConfigureAwait(false);
                Interlocked.CompareExchange(ref _connectionInterrupt, null, connectionInterrupt);
            }

            if (cancellationToken.IsCancellationRequested) break;
            if (!DisconnectReConnect) continue;
            try { await Task.Delay(TimeSpan.FromSeconds(4), cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private void StartWorkerIfNeeded()
    {
        lock (_workerGate)
        {
            if (_runTask is null || _runTask.IsCompleted)
            {
                _lifetime.Dispose();
                _lifetime = new CancellationTokenSource();
                _runTask = Task.Run(() => RunAsync(_lifetime.Token));
            }
        }
    }

    private async Task WaitForReconnectRequestAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested && Volatile.Read(ref _active) == 0 &&
               !DisconnectReConnect && Volatile.Read(ref _pendingReconnectRequest) == 0)
        {
            await Task.Delay(250, token).ConfigureAwait(false);
        }
        Interlocked.Exchange(ref _pendingReconnectRequest, 0);
    }

    private async Task ConnectOnceAsync(CancellationToken token)
    {
        Interlocked.Exchange(ref _closeObserved, 0);
        Interlocked.Exchange(ref _active, 0);
        SetStatus(ClientSocketThreadStatus.Connecting);
        var address = await ResolveAddressAsync(ServerIP, token).ConfigureAwait(false);
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
        {
            NoDelay = true,
            SendBufferSize = SocketSendBufferLength,
            ReceiveBufferSize = SocketReceiveBufferLength
        };
        _socket = socket;
        await socket.ConnectAsync(new IPEndPoint(address, ServerPort), token).ConfigureAwait(false);

        _receiveLength = 0;
        _pendingSendLength = 0;
        m_dwRecvBytes = 0;
        m_dwSendBytes = 0;
        m_dwKeepAliveTick = TickCount;
        Interlocked.Exchange(ref _active, 1);
        SetStatus(ClientSocketThreadStatus.Connected);
        try
        {
            OnConnectEvent?.Invoke(this, true);
            _host.ClientConnected(this, true);
        }
        catch (Exception ex)
        {
            LogCallbackFailure("connect", ex);
        }
        if (_host.IsLogEnabled(3))
            _host.Log(3, $"({m_nPos}) connected to {ServerIP}:{ServerPort}");

        await ReceiveLoopAsync(socket, token).ConfigureAwait(false);
    }

    private static async Task<IPAddress> ResolveAddressAsync(string host, CancellationToken token)
    {
        if (IPAddress.TryParse(host, out var parsed)) return parsed;
        var addresses = await Dns.GetHostAddressesAsync(host, token).ConfigureAwait(false);
        return addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork)
            ?? addresses.FirstOrDefault()
            ?? throw new SocketException((int)SocketError.HostNotFound);
    }

    private async Task ReceiveLoopAsync(Socket socket, CancellationToken token)
    {
        var chunk = new byte[ReadPacketLength];
        while (!token.IsCancellationRequested && Active && ReferenceEquals(socket, _socket))
        {
            int receiveLength;
            lock (_receiveBuffer)
            {
                int available = ReadBufferLength - _receiveLength;
                if (available == 0)
                {
                    // ReaderDone(0) in Delphi resets a completely full buffer before
                    // the next receive. If there is partial space, recv is limited to
                    // that space so an incomplete frame is never discarded early.
                    _receiveLength = 0;
                    available = ReadBufferLength;
                }
                receiveLength = Math.Min(ReadPacketLength, available);
            }

            int received = await socket.ReceiveAsync(chunk.AsMemory(0, receiveLength), SocketFlags.None, token).ConfigureAwait(false);
            if (received == 0)
            {
                Interlocked.Exchange(ref _closeObserved, 1);
                return;
            }

            lock (_receiveBuffer)
            {
                // Delphi ReaderDone resets the receive cursor to zero if no space
                // remains. Preserve that legacy overflow recovery (old partial data
                // is dropped rather than growing the native fixed-size buffer).
                if (_receiveLength > ReadBufferLength - received)
                    _receiveLength = 0;
                chunk.AsSpan(0, received).CopyTo(_receiveBuffer.AsSpan(_receiveLength));
                _receiveLength += received;
                m_dwRecvBytes = unchecked(m_dwRecvBytes + (uint)_receiveLength);

                try
                {
                    if (OnReadEvent is null)
                        ReaderDone((uint)received);
                    else
                        OnReadEvent.Invoke(this, _receiveBuffer.AsMemory(0, _receiveLength), _receiveLength);
                }
                catch (Exception ex)
                {
                    ReaderDone((uint)received);
                    if (_host.IsLogEnabled(6)) _host.Log(6, "Recv Buffer From Server Error: " + ex.Message);
                }
            }

            // The original callback calls ReaderDone with the consumed byte offset. If a
            // host callback did not, leave bytes staged and let it explicitly acknowledge.
        }
    }

    private async ValueTask CleanupSocketAsync(bool connectionAttempted)
    {
        var socket = Interlocked.Exchange(ref _socket, null);
        if (socket is not null)
        {
            try { socket.Shutdown(SocketShutdown.Both); } catch { }
            try { socket.Dispose(); } catch { }
        }

        if (Interlocked.Exchange(ref _active, 0) == 0)
        {
            try
            {
                OnConnectEvent?.Invoke(this, false);
                _host.ClientConnected(this, false);
            }
            catch (Exception ex) { LogCallbackFailure("disconnect", ex); }
        }
        try
        {
            OnCloseEvent?.Invoke(this);
            _host.ClientClosed(this);
        }
        catch (Exception ex) { LogCallbackFailure("close", ex); }
        if (_host.IsLogEnabled(5) && connectionAttempted)
            _host.Log(5, $"server connection closed: {ServerIP}:{ServerPort}");
        await ValueTask.CompletedTask;
    }

    private void SetStatus(ClientSocketThreadStatus status)
    {
        m_tSockThreadStutas = status;
        try { _host.SetSocketStatus(this, status); }
        catch (Exception ex) { LogCallbackFailure("status", ex); }
    }

    /// <summary>Updates the Delphi-shaped connection status through the managed host callback.</summary>
    public void SetHostSocketStatus(ClientSocketThreadStatus status) => SetStatus(status);

    private void LogCallbackFailure(string action, Exception exception)
    {
        if (_host.IsLogEnabled(6)) _host.Log(6, $"ClientThread {action} callback error: {exception.Message}");
    }

    private void StopWorker()
    {
        try { _lifetime.Cancel(); } catch (ObjectDisposedException) { }
        try { _socket?.Dispose(); } catch { }
    }

    /// <summary>
    /// Queue bytes with the source's 512 KiB pending-send cap. The serialized send gate
    /// replaces the Delphi critical section; partial writes stay queued until drained.
    /// </summary>
    public void SendBuffer(ReadOnlySpan<byte> buffer)
    {
        if (!Active) return;
        m_dwSendBytes = unchecked(m_dwSendBytes + (uint)buffer.Length);
        byte[] copy = buffer.ToArray();
        lock (_sendQueueGate)
            _sendTail = SendInOrderAsync(_sendTail, copy);
    }

    private async Task SendInOrderAsync(Task previous, byte[] payload)
    {
        try { await previous.ConfigureAwait(false); }
        catch { /* The prior failed send already initiated socket cleanup. */ }
        await SendBufferAsync(payload).ConfigureAwait(false);
    }

    public void SendText(string text, int length)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (length < 0 || length > text.Length) throw new ArgumentOutOfRangeException(nameof(length));
        SendBuffer(_host.LegacyEncoding.GetBytes(text.Substring(0, length)));
    }

    private async Task SendBufferAsync(byte[] bytes)
    {
        try
        {
            await _sendGate.WaitAsync(_lifetime.Token).ConfigureAwait(false);
            try
            {
                var socket = _socket;
                if (!Active || socket is null) return;
                if (_pendingSendLength > 0 && _pendingSendLength + bytes.Length >= SendBufferLength)
                    throw new IOException("The LoginGate pending-send buffer is full.");

                if (_pendingSendLength > 0)
                {
                    bytes.CopyTo(_pendingSend, _pendingSendLength);
                    _pendingSendLength += bytes.Length;
                }
                else if (bytes.Length > 0)
                {
                    int sent = 0;
                    while (sent < bytes.Length)
                    {
                        int count = await socket.SendAsync(bytes.AsMemory(sent), SocketFlags.None, _lifetime.Token).ConfigureAwait(false);
                        if (count <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                        sent += count;
                    }
                }
                await FlushPendingAsync(socket, _lifetime.Token).ConfigureAwait(false);
            }
            finally { _sendGate.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _lastSocketError = ex is SocketException se ? se.ErrorCode : ex.HResult;
            if (_host.IsLogEnabled(6)) _host.Log(6, $"Send to {ServerIP}:{ServerPort} failed: {ex.Message}");
            // The Delphi sender closes only the current socket and lets the worker
            // cleanup/reconnect loop run; it does not terminate the worker itself.
            try { _socket?.Dispose(); } catch { }
        }
    }

    private async Task FlushPendingAsync(Socket socket, CancellationToken token)
    {
        while (_pendingSendLength > 0)
        {
            int sent = await socket.SendAsync(_pendingSend.AsMemory(0, _pendingSendLength), SocketFlags.None, token).ConfigureAwait(false);
            if (sent <= 0) throw new SocketException((int)SocketError.ConnectionReset);
            _pendingSendLength -= sent;
            if (_pendingSendLength > 0) Buffer.BlockCopy(_pendingSend, sent, _pendingSend, 0, _pendingSendLength);
        }
    }

    /// <summary>Legacy explicit send completion entry point; a zero count just drains queued data.</summary>
    public void WriteReady() => _ = SendBufferAsync(Array.Empty<byte>());

    public void LockBuffer() => Monitor.Enter(_receiveBuffer);
    public void UnLockBuffer() => Monitor.Exit(_receiveBuffer);

    /// <summary>
    /// Acknowledge bytes consumed from the read callback. A zero count compacts the whole
    /// remaining frame to offset zero; a positive partial count drops exactly that prefix.
    /// </summary>
    public void ReaderDone(uint ioLength)
    {
        lock (_receiveBuffer)
        {
            if (ioLength >= _receiveLength)
            {
                _receiveLength = 0;
                return;
            }
            if (ioLength > 0)
            {
                int consumed = checked((int)ioLength);
                _receiveLength -= consumed;
                Buffer.BlockCopy(_receiveBuffer, consumed, _receiveBuffer, 0, _receiveLength);
            }
        }
    }

    public void ResetByteCounters()
    {
        m_dwSendBytes = 0;
        m_dwRecvBytes = 0;
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Interlocked.Exchange(ref _reconnect, 0);
        StopWorker();
        if (_runTask is not null)
        {
            try { await _runTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        try { await _sendTail.ConfigureAwait(false); } catch { }
        _lifetime.Dispose();
    }

    public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

    private void ThrowIfDisposed()
    {
        if (Volatile.Read(ref _disposed) != 0) throw new ObjectDisposedException(nameof(TClientThread));
    }
}
