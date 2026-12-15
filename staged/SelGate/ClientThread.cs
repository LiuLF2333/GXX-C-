using System.Net;
using System.Net.Sockets;
using System.Text;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Buffer capacities retained from SelGate/ClientThread.pas.</summary>
public static class ClientThreadConstants
{
    public const int ReadPacketLength = 32 * 1024;
    public const int ReadBufferLength = 128 * 1024;
    public const int SendBufferLength = 512 * 1024;
    public const int TemporaryBufferLength = 64 * 1024;
    public const int SendSocketBufferLength = 64 * 1024;
    public const int ReceiveSocketBufferLength = 64 * 1024;
    public const int ReadBufferPadding = 64;
    public const int SendBufferPadding = 64;
}

public delegate void TGameServerReadEvent(TClientThread clientThread, byte[] buffer, uint bufferLength);
public delegate void TOnClientEvent(object sender);
public delegate void TOnConnectEvent(object sender, bool connected);

public interface IClientThreadLog
{
    bool CheckLevel(int level);
    void Add(string message);
}

/// <summary>
/// Managed equivalent of SelGate's reconnecting upstream game-server socket thread.
/// The source uses WSAEventSelect and a VCL TBaseThread. This port uses a dedicated
/// worker task and managed Socket async I/O; callback order, reconnect delay, receive
/// buffer acknowledgement, counters, and the legacy fixed-size send queue are retained.
/// Delphi pointer parameters are represented by a stable byte array valid during the
/// synchronous OnReadEvent callback. OnReadEvent should call ReaderDone before returning.
/// </summary>
public sealed class TClientThread : IDisposable, IAsyncDisposable
{
    private readonly SemaphoreSlim _activation = new(0, 1);
    private readonly CancellationTokenSource _lifetime = new();
    private readonly object _stateLock = new();
    private readonly object _bufferLock = new();
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private readonly byte[] _receiveBuffer = new byte[ClientThreadConstants.ReadBufferLength + ClientThreadConstants.ReadBufferPadding];
    private readonly byte[] _sendBuffer = new byte[ClientThreadConstants.SendBufferLength + ClientThreadConstants.SendBufferPadding];
    private readonly byte[] _publicSendBuffer = new byte[ClientThreadConstants.TemporaryBufferLength + ClientThreadConstants.ReadBufferPadding];
    private readonly byte[] _publicReceiveBuffer = new byte[ClientThreadConstants.TemporaryBufferLength + ClientThreadConstants.ReadBufferPadding];
    private readonly Task _worker;
    private CancellationTokenSource? _connectionLifetime;
    private Socket? _socket;
    private int _receivePosition;
    private int _receiveLength = ClientThreadConstants.ReadPacketLength;
    private int _queuedSendLength;
    private int _active;
    private int _inWork;
    private int _disposed;
    private int _reconnect = 1;
    private int _isClose;
    private int _errorCode;
    private int _threadStatus = (int)TSockThreadStutas.stConnecting;
    private int _keepAlive = 1;
    private int _id;
    private string _serverIp = string.Empty;
    private int _serverPort;
    private long _receiveBytes;
    private long _sendBytes;
    private long _keepAliveTick;

    public TClientThread()
    {
        ThreadType = "Connection GS";
        ThreadStatus = TSockThreadStutas.stConnecting;
        KeepAlive = true;
        WaitTimeout = Timeout.Infinite;
        LegacyEncoding = Encoding.Latin1;
        _keepAliveTick = Environment.TickCount64;
        _worker = Task.Run(RunLoopAsync);
    }

    public string ThreadType { get; }
    public int Position { get; set; }
    public int m_nPos { get => Position; set => Position = value; }
    /// <summary>Legacy scratch buffers for packet builders that write before SendBuffer.</summary>
    public byte[] m_pszSendBuf => _publicSendBuffer;
    public byte[] m_pszRecvBuf => _publicReceiveBuffer;
    public uint m_dwSendBytes { get => unchecked((uint)Interlocked.Read(ref _sendBytes)); set => Interlocked.Exchange(ref _sendBytes, value); }
    public uint m_dwRecvBytes { get => unchecked((uint)Interlocked.Read(ref _receiveBytes)); set => Interlocked.Exchange(ref _receiveBytes, value); }
    public TSockThreadStutas m_tSockThreadStutas
    {
        get => (TSockThreadStutas)Volatile.Read(ref _threadStatus);
        set => Volatile.Write(ref _threadStatus, (int)value);
    }
    public TSockThreadStutas ThreadStatus { get => m_tSockThreadStutas; set => m_tSockThreadStutas = value; }
    public bool KeepAlive { get => Volatile.Read(ref _keepAlive) != 0; set => Interlocked.Exchange(ref _keepAlive, value ? 1 : 0); }
    public uint m_dwKeepAliveTick { get => unchecked((uint)Interlocked.Read(ref _keepAliveTick)); set => Interlocked.Exchange(ref _keepAliveTick, value); }
    public bool m_fKeepAlive { get; set; }

    public TGameServerReadEvent? OnReadEvent { get; set; }
    public TOnConnectEvent? OnConnectEvent { get; set; }
    public TOnClientEvent? OnCloseEvent { get; set; }
    public IClientThreadLog? Log { get; set; }
    public Encoding LegacyEncoding { get; set; }
    public int WaitTimeout { get; set; }
    public int ErrorCode => Volatile.Read(ref _errorCode);
    public bool InWork => Volatile.Read(ref _inWork) != 0;
    public bool IsActive => Volatile.Read(ref _active) != 0;

    /// <summary>Activation is a signal as in Delphi; a disconnect starts automatic retries when enabled.</summary>
    public bool Active
    {
        get => IsActive;
        set
        {
            ThrowIfDisposed();
            if (value)
            {
                if (Volatile.Read(ref _active) == 0 && _activation.CurrentCount == 0)
                    _activation.Release();
            }
            else if (Volatile.Read(ref _inWork) != 0)
            {
                _connectionLifetime?.Cancel();
            }
        }
    }

    public string ServerIP
    {
        get => _serverIp;
        set => _serverIp = value ?? string.Empty;
    }

    public int ServerPort
    {
        get => _serverPort;
        set => _serverPort = value;
    }

    public int ID { get => _id; set => _id = value; }

    public bool DisconnectReConnect
    {
        get => Volatile.Read(ref _reconnect) != 0;
        set => Interlocked.Exchange(ref _reconnect, value ? 1 : 0);
    }

    public void SetClientID(int value) => ID = value;
    public void SetServerIP(string value) => ServerIP = value;
    public void SetServerPort(int value) => ServerPort = value;
    public void SetDisconnectConnect(bool value) => DisconnectReConnect = value;

    private async Task RunLoopAsync()
    {
        try
        {
            while (!_lifetime.IsCancellationRequested)
            {
                try { await _activation.WaitAsync(_lifetime.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
                if (_lifetime.IsCancellationRequested) break;

                Interlocked.Exchange(ref _inWork, 1);
                try
                {
                    await ConnectAndProcessAsync(_lifetime.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { break; }
                catch (Exception exception)
                {
                    if (_errorCode == 0) _errorCode = exception is SocketException socketException
                        ? (int)socketException.SocketErrorCode : -1;
                    HandleError();
                }
                finally
                {
                    Interlocked.Exchange(ref _inWork, 0);
                    await CleanupClientSocketAsync().ConfigureAwait(false);
                }

                if (_lifetime.IsCancellationRequested) break;
                if (DisconnectReConnect)
                {
                    try { await Task.Delay(TimeSpan.FromSeconds(4), _lifetime.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                    if (_activation.CurrentCount == 0) _activation.Release();
                }
            }
        }
        catch (ObjectDisposedException) { }
    }

    private async Task ConnectAndProcessAsync(CancellationToken lifetimeToken)
    {
        _errorCode = 0;
        Interlocked.Exchange(ref _isClose, 0);
        var localConnectionLifetime = CancellationTokenSource.CreateLinkedTokenSource(lifetimeToken);
        _connectionLifetime = localConnectionLifetime;
        Socket? socket = null;
        try
        {
            socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)
            {
                NoDelay = true,
                ReceiveBufferSize = ClientThreadConstants.ReceiveSocketBufferLength,
                SendBufferSize = ClientThreadConstants.SendSocketBufferLength,
                Blocking = true
            };
            _socket = socket;
            await socket.ConnectAsync(new IPEndPoint(IPAddress.Parse(ServerIP), ServerPort), localConnectionLifetime.Token).ConfigureAwait(false);
            _receivePosition = 0;
            _receiveLength = ClientThreadConstants.ReadPacketLength;
            _queuedSendLength = 0;
            _isClose = 0;
            Interlocked.Exchange(ref _receiveBytes, 0);
            Interlocked.Exchange(ref _sendBytes, 0);
            Interlocked.Exchange(ref _active, 1);
            ThreadStatus = TSockThreadStutas.stConnected;
            m_dwKeepAliveTick = TickCount;
            OnConnectEvent?.Invoke(this, true);
            await ReceiveLoopAsync(socket, localConnectionLifetime.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (Volatile.Read(ref _active) == 0 && !lifetimeToken.IsCancellationRequested)
        {
            // A caller requested Active=false while connected; cleanup below preserves the
            // legacy reconnect switch behavior.
        }
        catch (SocketException exception)
        {
            _errorCode = (int)exception.SocketErrorCode;
            if (Volatile.Read(ref _isClose) == 0) HandleError();
        }
        finally
        {
            if (socket is not null)
            {
                try { socket.Shutdown(SocketShutdown.Both); } catch (SocketException) { } catch (ObjectDisposedException) { }
                socket.Dispose();
            }
            _socket = null;
            _connectionLifetime = null;
            localConnectionLifetime.Dispose();
        }
    }

    private async Task ReceiveLoopAsync(Socket socket, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            if (_receivePosition >= ClientThreadConstants.ReadBufferLength)
            {
                // Delphi's ReaderDone drops the leading region only when the buffer is full.
                _receivePosition = 0;
                _receiveLength = ClientThreadConstants.ReadPacketLength;
            }
            var desired = Math.Min(ClientThreadConstants.ReadPacketLength, ClientThreadConstants.ReadBufferLength - _receivePosition);
            if (desired <= 0) desired = ClientThreadConstants.ReadPacketLength;
            int received;
            try
            {
                received = await socket.ReceiveAsync(_receiveBuffer.AsMemory(_receivePosition, desired), SocketFlags.None, cancellationToken).ConfigureAwait(false);
            }
            catch (SocketException exception) when (exception.SocketErrorCode is SocketError.WouldBlock or SocketError.IOPending)
            {
                await Task.Delay(5, cancellationToken).ConfigureAwait(false);
                continue;
            }
            if (received <= 0)
            {
                Interlocked.Exchange(ref _isClose, 1);
                _errorCode = 0;
                break;
            }

            _receivePosition = checked(_receivePosition + received);
            // Source increments by the aggregate unread length before dispatch.
            Interlocked.Add(ref _receiveBytes, _receivePosition);
            OnReadEvent?.Invoke(this, _receiveBuffer, checked((uint)_receivePosition));
            await FlushSendQueueAsync(socket, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Acknowledge the prefix consumed by the read callback. IOLen=0 preserves all bytes;
    /// IOLen at least the current length clears the buffer; an intermediate value compacts
    /// the unconsumed suffix just like the pointer arithmetic in Delphi ReaderDone.
    /// </summary>
    public void ReaderDone(uint ioLen)
    {
        lock (_bufferLock)
        {
            int consumed = ioLen > int.MaxValue ? int.MaxValue : (int)ioLen;
            if (consumed >= _receivePosition)
            {
                _receivePosition = 0;
                _receiveLength = ClientThreadConstants.ReadPacketLength;
                return;
            }

            if (consumed > 0)
            {
                var remaining = _receivePosition - consumed;
                Buffer.BlockCopy(_receiveBuffer, consumed, _receiveBuffer, 0, remaining);
                _receivePosition = remaining;
            }

            var available = ClientThreadConstants.ReadBufferLength - _receivePosition;
            if (available <= 0)
            {
                available = ClientThreadConstants.ReadPacketLength;
                _receivePosition = 0;
            }
            _receiveLength = Math.Min(available, ClientThreadConstants.ReadPacketLength);
        }
    }

    public void SendBuffer(byte[]? buffer, int bufferLength)
    {
        if (!IsActive || buffer is null || bufferLength < 0 || bufferLength > buffer.Length) return;
        Interlocked.Add(ref _sendBytes, bufferLength);
        if (!SafeSend(buffer.AsSpan(0, bufferLength)))
        {
            try { _socket?.Dispose(); } catch (ObjectDisposedException) { }
            Active = false;
        }
    }

    public void SendBuffer(ReadOnlySpan<byte> buffer) => SendBuffer(buffer.ToArray(), buffer.Length);

    public void SendText(string text, uint length)
    {
        var bytes = LegacyEncoding.GetBytes(text);
        int count = checked((int)Math.Min(length, (uint)bytes.Length));
        SendBuffer(bytes, count);
    }

    public bool SafeSend(ReadOnlySpan<byte> buffer)
    {
        if (!IsActive) return false;
        lock (_bufferLock)
        {
            int total = _queuedSendLength + buffer.Length;
            if (_queuedSendLength > 0 && total >= ClientThreadConstants.SendBufferLength)
            {
                // Keep the source's strict capacity test and its reset-on-overflow behavior.
                _queuedSendLength = 0;
                return false;
            }
            if (_queuedSendLength == 0 && buffer.Length >= ClientThreadConstants.SendBufferLength)
                return false;
            if (_queuedSendLength > 0)
                buffer.CopyTo(_sendBuffer.AsSpan(_queuedSendLength));
            else
                buffer.CopyTo(_sendBuffer);
            _queuedSendLength = total;
        }

        var socket = _socket;
        var token = _connectionLifetime?.Token ?? CancellationToken.None;
        if (socket is not null && IsActive)
            _ = FlushSendQueueAsync(socket, token).AsTask();
        return true;
    }

    private async ValueTask FlushSendQueueAsync(Socket socket, CancellationToken cancellationToken)
    {
        if (!await _sendGate.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return;
        try
        {
            while (IsActive && !cancellationToken.IsCancellationRequested)
            {
                byte[] packet;
                lock (_bufferLock)
                {
                    if (_queuedSendLength == 0) return;
                    packet = _sendBuffer.AsSpan(0, _queuedSendLength).ToArray();
                    _queuedSendLength = 0;
                }

                var offset = 0;
                while (offset < packet.Length)
                {
                    var sent = await socket.SendAsync(packet.AsMemory(offset), SocketFlags.None, cancellationToken).ConfigureAwait(false);
                    if (sent <= 0) throw new IOException("Socket send returned zero bytes.");
                    offset += sent;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException exception)
        {
            _errorCode = (int)exception.SocketErrorCode;
            Active = false;
        }
        catch (IOException)
        {
            Active = false;
        }
        finally { _sendGate.Release(); }
    }

    public void LockBuffer() => Monitor.Enter(_bufferLock);
    public void UnLockBuffer() => Monitor.Exit(_bufferLock);

    private async ValueTask CleanupClientSocketAsync()
    {
        bool wasActive = Interlocked.Exchange(ref _active, 0) != 0;
        if (!wasActive)
        {
            try { OnConnectEvent?.Invoke(this, false); }
            catch (Exception exception) { LogIfEnabled(6, "Connect To Server Error: " + exception.Message); }
        }
        else
            ThreadStatus = TSockThreadStutas.stConnecting;

        try { OnCloseEvent?.Invoke(this); }
        catch (Exception exception) { LogIfEnabled(6, "Connect To Server Error: " + exception.Message); }
        await Task.CompletedTask;
    }

    private void HandleError()
    {
        if (_errorCode == 0) _errorCode = -1;
        LogIfEnabled(8, $"{ServerIP}:{ServerPort} 断开连接");
    }

    public void DoActive(bool active) => Active = active;

    private uint TickCount => unchecked((uint)Environment.TickCount64);
    private void LogIfEnabled(int level, string message)
    {
        if (Log?.CheckLevel(level) == true) Log.Add(message);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Interlocked.Exchange(ref _reconnect, 0);
        _lifetime.Cancel();
        _connectionLifetime?.Cancel();
        try { _socket?.Shutdown(SocketShutdown.Both); } catch (SocketException) { } catch (ObjectDisposedException) { }
        try { _socket?.Dispose(); } catch (ObjectDisposedException) { }
        if (_activation.CurrentCount == 0) _activation.Release();
        try { _worker.GetAwaiter().GetResult(); } catch (OperationCanceledException) { }
        _activation.Dispose();
        _sendGate.Dispose();
        _lifetime.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Interlocked.Exchange(ref _reconnect, 0);
        _lifetime.Cancel();
        _connectionLifetime?.Cancel();
        try { _socket?.Shutdown(SocketShutdown.Both); } catch (SocketException) { } catch (ObjectDisposedException) { }
        try { _socket?.Dispose(); } catch (ObjectDisposedException) { }
        if (_activation.CurrentCount == 0) _activation.Release();
        try { await _worker.ConfigureAwait(false); } catch (OperationCanceledException) { }
        _activation.Dispose();
        _sendGate.Dispose();
        _lifetime.Dispose();
    }
}
