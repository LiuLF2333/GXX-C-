// Managed port of RunGate-NewIOCP2/common/IocpTcpServer.pas.
// .NET Socket uses IOCP internally on Windows. This source preserves the public
// context pool, accept filtering, connection lifecycle, data callbacks, send queue,
// and heartbeat configuration. Delphi's IODataPool/OVERLAPPED scheduling and VCL
// message pumping are intentionally replaced by managed asynchronous operations.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

public enum TIocpErrorType { Iocpet_Error = 0, Iocpet_Info = 1 }
public enum TCloseFrom { cfOther, cfPostWSASendCache1, cfPostWSASendCache2, cfProcessIOQueued }

public sealed class TIocpCore
{
    private readonly object _eventLock = new();
    internal TIocpCore(TIocpTcpServer owner) => Owner = owner;
    public TIocpTcpServer Owner { get; }
    public Socket? Socket { get; internal set; }
    public int WorkerThreadCount { get; set; } = Math.Max(1, Environment.ProcessorCount);
    public int RecvDataDefaultSize { get; set; } = 512;
    public TIocpContextConnectEvent? OnContextConnect { get; set; }
    public TIocpContextDisconnectEvent? OnContextDisconnect { get; set; }
    public TIocpDataBufferEvent? OnRecvDataBuffer { get; set; }
    public TIocpDataBufferEvent? OnSendDataBuffer { get; set; }
    public TIocpErrorEvent? OnError { get; set; }
    internal void Connect(TIocpContext context) { lock (_eventLock) OnContextConnect?.Invoke(this, context); }
    internal void Disconnect(TIocpContext context, Socket socket) { lock (_eventLock) OnContextDisconnect?.Invoke(this, context, socket); }
    internal void Receive(TIocpContext context, byte[] bytes, uint workerId) { lock (_eventLock) OnRecvDataBuffer?.Invoke(this, context, bytes, (uint)bytes.Length, workerId); }
    internal void Send(TIocpContext context, byte[] bytes, uint workerId) { lock (_eventLock) OnSendDataBuffer?.Invoke(this, context, bytes, (uint)bytes.Length, workerId); }
    internal void Error(string message, TIocpErrorType type, int code = 0) { lock (_eventLock) OnError?.Invoke(this, message, type, code); }
}

/// <summary>Managed connection context corresponding to Delphi TIocpContext.</summary>
public class TIocpContext : IDisposable
{
    private readonly object _sendGate = new();
    private readonly Queue<byte[]> _sendQueue = new();
    private readonly SemaphoreSlim _sendSignal = new(0, int.MaxValue);
    private readonly CancellationTokenSource _closedToken = new();
    private readonly MemoryStream _receiveCache = new();
    private int _closing;
    private Socket? _socket;
    private bool _sendLoopStarted;
    private long _sendBlockCount, _sendByteCount, _recvBlockCount, _recvByteCount;
    private long _connectionTick, _lastSendTick, _lastReceiveTick;

    public TIocpContext(TIocpCore core, Socket? socket = null)
    {
        IocpCore = core ?? throw new ArgumentNullException(nameof(core));
        _socket = socket;
        ResetStats();
    }

    public TIocpCore IocpCore { get; internal set; }
    public Socket? Socket { get => Volatile.Read(ref _socket); internal set => Volatile.Write(ref _socket, value); }
    public bool IsUsing => Socket is { Connected: true } && Volatile.Read(ref _closing) == 0;
    public bool IsBusying => false; // managed async operations are tracked by their tasks
    public bool IsWaitingGiveBack { get; set; }
    public bool IsPostedCloseQuest { get; set; }
    public long SendBlockCount => Interlocked.Read(ref _sendBlockCount);
    public long SendBytesSize => Interlocked.Read(ref _sendByteCount);
    public long RecvBlockCount => Interlocked.Read(ref _recvBlockCount);
    public long RecvBytesSize => Interlocked.Read(ref _recvByteCount);
    public uint ConnectionTick => unchecked((uint)Interlocked.Read(ref _connectionTick));
    public uint LastSendDataTick => unchecked((uint)Interlocked.Read(ref _lastSendTick));
    public uint LastRecvDataTick => unchecked((uint)Interlocked.Read(ref _lastReceiveTick));
    protected virtual void DoConnect() => IocpCore.Connect(this);
    protected virtual void DoDisconnect(Socket socket) => IocpCore.Disconnect(this, socket);
    protected virtual bool DoCheckRecvBuffer(ReadOnlyMemory<byte> data) => false;

    internal void Start()
    {
        ResetStats();
        DoConnect();
        StartSendLoop();
    }

    internal async Task ReceiveLoopAsync(uint workerId, CancellationToken serverToken)
    {
        Socket? socket = Socket;
        if (socket is null) return;
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(serverToken, _closedToken.Token);
        var buffer = new byte[Math.Max(1, IocpCore.RecvDataDefaultSize)];
        try
        {
            while (!linked.IsCancellationRequested)
            {
                int read = await socket.ReceiveAsync(buffer, SocketFlags.None, linked.Token).ConfigureAwait(false);
                if (read <= 0) break;
                byte[] data = buffer.AsSpan(0, read).ToArray();
                Interlocked.Increment(ref _recvBlockCount);
                Interlocked.Add(ref _recvByteCount, read);
                Interlocked.Exchange(ref _lastReceiveTick, Environment.TickCount64);
                IocpCore.Receive(this, data, workerId);
                lock (_receiveCache)
                {
                    _receiveCache.Write(data);
                    if (_receiveCache.Length > 1_048_576) _receiveCache.SetLength(0);
                }
                if (DoCheckRecvBuffer(data)) continue;
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException ex) when (linked.IsCancellationRequested || ex.SocketErrorCode == SocketError.OperationAborted) { }
        catch (SocketException ex) { IocpCore.Error("TIocpContext receive error", TIocpErrorType.Iocpet_Info, (int)ex.SocketErrorCode); }
        finally { CloseContextSocket(0, TCloseFrom.cfOther); }
    }

    public void PostSendBuffer(byte[]? buffer, int length)
    {
        if (buffer is null || length <= 0 || length > buffer.Length || !IsUsing || IsPostedCloseQuest) return;
        byte[] copy = buffer.AsSpan(0, length).ToArray();
        lock (_sendGate) _sendQueue.Enqueue(copy);
        _sendSignal.Release();
        if (!_sendLoopStarted) StartSendLoop();
    }

    public void PostSendText(string text, Encoding? encoding = null) =>
        PostSendBuffer((encoding ?? Encoding.Latin1).GetBytes(text ?? string.Empty), (encoding ?? Encoding.Latin1).GetByteCount(text ?? string.Empty));

    private void StartSendLoop()
    {
        lock (_sendGate)
        {
            if (_sendLoopStarted) return;
            _sendLoopStarted = true;
            _ = Task.Run(SendLoopAsync);
        }
    }

    private async Task SendLoopAsync()
    {
        try
        {
            while (!_closedToken.IsCancellationRequested)
            {
                await _sendSignal.WaitAsync(_closedToken.Token).ConfigureAwait(false);
                byte[]? data;
                lock (_sendGate) data = _sendQueue.Count == 0 ? null : _sendQueue.Dequeue();
                if (data is null) continue;
                Socket? socket = Socket;
                if (socket is null) break;
                int sent = 0;
                while (sent < data.Length)
                {
                    int count = await socket.SendAsync(data.AsMemory(sent), SocketFlags.None, _closedToken.Token).ConfigureAwait(false);
                    if (count <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                    sent += count;
                    byte[] part = data.AsSpan(sent - count, count).ToArray();
                    Interlocked.Increment(ref _sendBlockCount);
                    Interlocked.Add(ref _sendByteCount, count);
                    Interlocked.Exchange(ref _lastSendTick, Environment.TickCount64);
                    IocpCore.Send(this, part, 0);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException ex) { if (!IsClosing) IocpCore.Error("TIocpContext send error", TIocpErrorType.Iocpet_Info, (int)ex.SocketErrorCode); CloseContextSocket((int)ex.SocketErrorCode, TCloseFrom.cfOther); }
        catch (Exception ex) { IocpCore.Error("TIocpContext send error: " + ex.Message, TIocpErrorType.Iocpet_Error); CloseContextSocket(-1, TCloseFrom.cfOther); }
    }

    private bool IsClosing => Volatile.Read(ref _closing) != 0;
    public void Close() => CloseContextSocket(0, TCloseFrom.cfOther);
    public virtual void CloseContextSocket(int errorCode, TCloseFrom closeFrom)
    {
        if (Interlocked.Exchange(ref _closing, 1) != 0) return;
        Socket? socket = Interlocked.Exchange(ref _socket, null);
        _closedToken.Cancel();
        try { _sendSignal.Release(); } catch (SemaphoreFullException) { }
        if (socket is not null)
        {
            try { socket.Shutdown(SocketShutdown.Both); } catch { }
            try { socket.Close(); } catch { }
            DoDisconnect(socket);
        }
        lock (_sendGate) _sendQueue.Clear();
    }
    public void NotifyStopWork() => CloseContextSocket(0, TCloseFrom.cfOther);
    public void ClearSendCache() { lock (_sendGate) _sendQueue.Clear(); }
    public void ClearSendCacheUnLock() => ClearSendCache();
    protected void ResetStats()
    {
        Interlocked.Exchange(ref _sendBlockCount, 0); Interlocked.Exchange(ref _sendByteCount, 0);
        Interlocked.Exchange(ref _recvBlockCount, 0); Interlocked.Exchange(ref _recvByteCount, 0);
        long now = Environment.TickCount64;
        Interlocked.Exchange(ref _connectionTick, now); Interlocked.Exchange(ref _lastSendTick, now); Interlocked.Exchange(ref _lastReceiveTick, now);
    }
    public virtual void Dispose()
    {
        CloseContextSocket(0, TCloseFrom.cfOther);
        _receiveCache.Dispose(); _closedToken.Dispose(); _sendSignal.Dispose();
    }
}

public sealed class TIocpClientContext : TIocpContext
{
    public TIocpClientContext(TIocpCore core, Socket socket) : base(core, socket) { }
    public int ContextID { get; internal set; } = -1;
    public IPAddress? RemoteAddrValue => RemoteEndPoint?.Address;
    public string RemoteAddr => RemoteEndPoint?.Address.ToString() ?? string.Empty;
    public ushort RemotePort => checked((ushort)(RemoteEndPoint?.Port ?? 0));
    public IPEndPoint? RemoteEndPoint => Socket?.RemoteEndPoint as IPEndPoint;
    public TIocpClientContextPool? ContextPool { get; internal set; }
    public override void CloseContextSocket(int errorCode, TCloseFrom closeFrom)
    {
        bool wasUsing = IsUsing;
        base.CloseContextSocket(errorCode, closeFrom);
        if (wasUsing) ContextPool?.Returned(this);
    }
}

public sealed class TIocpClientContextPool : IDisposable
{
    public const int MaxContextCount = 5000;
    private readonly object _gate = new();
    private readonly List<TIocpClientContext> _all = new();
    private readonly List<TIocpClientContext> _online = new();
    // Closed contexts remain in _all so ContextID/index lookups stay stable. Unlike
    // Delphi's reusable object instances, this managed pass does not reuse a context
    // while an old socket task can still reference it; admission is capped by live count.
    private readonly Queue<TIocpClientContext> _unused = new();
    private int _maxOnlineContextCount;
    private Func<TIocpCore, Socket, TIocpClientContext> _contextFactory = static (core, socket) => new TIocpClientContext(core, socket);
    private static readonly Lazy<TIocpClientContextPool> Shared = new(() => new TIocpClientContextPool());
    public static TIocpClientContextPool Instance => Shared.Value;
    public int MaxOnlineContextCount => Volatile.Read(ref _maxOnlineContextCount);
    public int OnlineContextCount { get { lock (_gate) return _online.Count; } }
    public int NoUseContextCount { get { lock (_gate) return _unused.Count; } }
    public int ContextCount { get { lock (_gate) return _all.Count; } }
    public void RegisterClientContextClass(Func<TIocpCore, Socket, TIocpClientContext> factory) =>
        _contextFactory = factory ?? throw new ArgumentNullException(nameof(factory));
    public TIocpClientContext? this[int index] { get { lock (_gate) return (uint)index < (uint)_all.Count ? _all[index] : null; } }
    public TIocpClientContext Register(Socket socket, TIocpTcpServer server)
    {
        lock (_gate)
        {
            if (_online.Count >= MaxContextCount) throw new InvalidOperationException("Maximum number of concurrent connections");
            var context = _contextFactory(server.IocpCore, socket);
            context.ContextPool = this;
            context.ContextID = _all.Count;
            _all.Add(context); _online.Add(context);
            if (_online.Count > _maxOnlineContextCount) _maxOnlineContextCount = _online.Count;
            return context;
        }
    }
    public void TryCloseContext(TIocpClientContext context) => context.Close();
    public IReadOnlyList<TIocpClientContext> GetOnlineContextList() { lock (_gate) return _online.AsEnumerable().Reverse().ToArray(); }
    public void ClearOnlineContexts() { lock (_gate) foreach (var context in _online) _unused.Enqueue(context); }
    internal void Returned(TIocpClientContext context) { lock (_gate) { _online.Remove(context); if (!_unused.Contains(context)) _unused.Enqueue(context); } }
    public void Dispose() { lock (_gate) { foreach (var c in _all) c.Dispose(); _all.Clear(); _online.Clear(); _unused.Clear(); } }
}

public delegate void TIocpAcceptConnectEvent(TIocpTcpServer sender, string remoteAddress, ushort remotePort, ref bool isAccept);
public delegate void TIocpContextConnectEvent(TIocpCore sender, TIocpContext context);
public delegate void TIocpContextDisconnectEvent(TIocpCore sender, TIocpContext context, Socket socket);
public delegate void TIocpDataBufferEvent(TIocpCore sender, TIocpContext context, byte[] buffer, uint length, uint workerId);
public delegate void TIocpErrorEvent(TIocpCore sender, string error, TIocpErrorType type, int code = 0);

/// <summary>Managed replacement for Delphi TIocpTcpServer.</summary>
public sealed class TIocpTcpServer : IDisposable
{
    private readonly object _gate = new();
    private readonly CancellationTokenSource _shutdown = new();
    private TcpListener? _listener;
    private Task? _acceptTask;
    private int _active;
    private int _disposed;
    private uint _workerID;
    public TIocpTcpServer() { IocpCore = new TIocpCore(this); }
    public TIocpCore IocpCore { get; }
    public string Address { get; set; } = string.Empty;
    public ushort Port { get; set; }
    public bool Active { get => Volatile.Read(ref _active) != 0; set { if (value) Open(); else Close(); } }
    public bool SystemSocketHeartState { get; set; }
    public object? BindObject { get; set; }
    public int WorkerThreadCount { get => IocpCore.WorkerThreadCount; set => IocpCore.WorkerThreadCount = value; }
    public bool IsActive => Active;
    public TIocpAcceptConnectEvent? OnAcceptConnect { get; set; }
    public TIocpContextConnectEvent? OnContextConnect { get => IocpCore.OnContextConnect; set => IocpCore.OnContextConnect = value; }
    public TIocpContextDisconnectEvent? OnContextDisconnect { get => IocpCore.OnContextDisconnect; set => IocpCore.OnContextDisconnect = value; }
    public TIocpDataBufferEvent? OnRecvDataBuffer { get => IocpCore.OnRecvDataBuffer; set => IocpCore.OnRecvDataBuffer = value; }
    public TIocpDataBufferEvent? OnSendDataBuffer { get => IocpCore.OnSendDataBuffer; set => IocpCore.OnSendDataBuffer = value; }
    public TIocpErrorEvent? OnError { get => IocpCore.OnError; set => IocpCore.OnError = value; }

    public bool Open()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        lock (_gate)
        {
            if (Active) return true;
            try
            {
                IPAddress address = string.IsNullOrEmpty(Address) ? IPAddress.Any : IPAddress.Parse(Address);
                _listener = new TcpListener(address, Port);
                _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                // The Delphi server configures SO_KEEPALIVE on the listening socket
                // as well as on each accepted client socket. Keep that startup
                // behavior here; failure to initialize the requested heartbeat must
                // prevent the server from entering the active state.
                if (SystemSocketHeartState)
                    _listener.Server.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true);
                _listener.Start(20);
                IocpCore.Socket = _listener.Server;
                Volatile.Write(ref _active, 1);
                _acceptTask = AcceptLoopAsync(_listener, _shutdown.Token);
                return true;
            }
        catch (Exception ex) when (ex is SocketException or ArgumentException)
            {
                try { _listener?.Stop(); } catch { }
                _listener = null;
                IocpCore.Socket = null;
                IocpCore.Error("TIocpTcpServer open error", TIocpErrorType.Iocpet_Error, ex is SocketException se ? (int)se.SocketErrorCode : -1);
                return false;
            }
        }
    }

    public void Close()
    {
        TcpListener? listener;
        lock (_gate) { if (!Active) return; Volatile.Write(ref _active, 0); listener = _listener; _listener = null; }
        try { listener?.Stop(); } catch { }
        foreach (var context in TIocpClientContextPool.Instance.GetOnlineContextList()) context.Close();
        try { _acceptTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        IocpCore.Socket = null;
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (Active && !cancellationToken.IsCancellationRequested)
        {
            Socket socket;
            try { socket = await listener.AcceptSocketAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException ex) { if (Active) IocpCore.Error("TAcceptListenerThread WSAAccept error", TIocpErrorType.Iocpet_Info, (int)ex.SocketErrorCode); continue; }
            var ep = socket.RemoteEndPoint as IPEndPoint;
            if (SystemSocketHeartState)
            {
                try { socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.KeepAlive, true); }
                catch (SocketException ex) { IocpCore.Error("TIocpTcpServer InitializeSocketHeart error", TIocpErrorType.Iocpet_Error, (int)ex.SocketErrorCode); socket.Dispose(); continue; }
            }
            bool allow = true;
            try { OnAcceptConnect?.Invoke(this, ep?.Address.ToString() ?? string.Empty, checked((ushort)(ep?.Port ?? 0)), ref allow); }
            catch (Exception ex) { IocpCore.Error("OnAcceptConnect error: " + ex.Message, TIocpErrorType.Iocpet_Error); allow = false; }
            if (!allow) { socket.Dispose(); continue; }
            try
            {
                var context = TIocpClientContextPool.Instance.Register(socket, this);
                context.Start();
                _ = context.ReceiveLoopAsync(Interlocked.Increment(ref _workerID), cancellationToken);
            }
            catch (InvalidOperationException)
            { IocpCore.Error("Maximum number of concurrent connections", TIocpErrorType.Iocpet_Info, -999); socket.Dispose(); }
            catch (Exception ex)
            { IocpCore.Error("Accept context creation error: " + ex.Message, TIocpErrorType.Iocpet_Error); socket.Dispose(); }
        }
    }

    public void DoError(string text, TIocpErrorType type, int code = 0) => IocpCore.Error(text, type, code);
    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        Close(); _shutdown.Cancel(); _shutdown.Dispose();
    }
}

