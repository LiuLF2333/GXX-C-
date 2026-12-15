// Behavior slice port of RunGate-NewIOCP2/common/IocpTcpClient.pas.
// .NET Socket already uses IOCP on Windows. The runtime interface preserves the
// source's socket setup/ConnectEx boundary and makes connection lifecycle testable.
// Retry scheduling is owned by RunGateUtils (8-second retry); this unit itself starts
// one asynchronous connection attempt whenever Active changes false -> true.
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2.Common;

public enum TIocpClientErrorType { Iocpet_Error = 0, Iocpet_Info = 1 }

public interface IIocpClientSocket : IDisposable
{
    bool IsOpen { get; }
    Task ConnectAsync(string address, ushort port, CancellationToken cancellationToken);
    ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken);
    ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken);
}

public interface IIocpTcpClientRuntime
{
    IIocpClientSocket CreateTcpSocket();
    /// <summary>Source binds to AF_INET/INADDR_ANY with an ephemeral local port.</summary>
    void BindAnyEphemeral(IIocpClientSocket socket);
    /// <summary>.NET associates Windows sockets with IOCP internally; fakes can reject setup.</summary>
    bool AssociateWithCompletionPort(IIocpClientSocket socket, TIocpTcpClientCore core, TIocpRemoteContext context);
}

/// <summary>Production runtime: Windows .NET sockets are completion-port based internally.</summary>
public sealed class ManagedIocpTcpClientRuntime : IIocpTcpClientRuntime
{
    public static ManagedIocpTcpClientRuntime Instance { get; } = new();
    private ManagedIocpTcpClientRuntime() { }
    public IIocpClientSocket CreateTcpSocket() => new ManagedIocpClientSocket();

    public void BindAnyEphemeral(IIocpClientSocket socket)
    {
        if (socket is not ManagedIocpClientSocket managed)
            throw new ArgumentException("Socket was not created by this runtime.", nameof(socket));
        managed.BindAnyEphemeral();
    }

    public bool AssociateWithCompletionPort(IIocpClientSocket socket, TIocpTcpClientCore core, TIocpRemoteContext context) => true;

    private sealed class ManagedIocpClientSocket : IIocpClientSocket
    {
        private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        private int _disposed;
        public bool IsOpen => Volatile.Read(ref _disposed) == 0;
        public void BindAnyEphemeral() => _socket.Bind(new IPEndPoint(IPAddress.Any, 0));
        public Task ConnectAsync(string address, ushort port, CancellationToken cancellationToken)
        {
            IPAddress ip;
            if (string.IsNullOrEmpty(address)) ip = IPAddress.Any;
            else if (!IPAddress.TryParse(address, out ip!))
                throw new SocketException((int)SocketError.HostNotFound);
            return _socket.ConnectAsync(new IPEndPoint(ip, port), cancellationToken).AsTask();
        }
        public ValueTask<int> ReceiveAsync(Memory<byte> buffer, CancellationToken cancellationToken) =>
            _socket.ReceiveAsync(buffer, SocketFlags.None, cancellationToken);
        public ValueTask<int> SendAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken) =>
            _socket.SendAsync(buffer, SocketFlags.None, cancellationToken);
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            try { _socket.Shutdown(SocketShutdown.Both); } catch { }
            _socket.Dispose();
        }
    }
}

public delegate void TIocpClientContextConnectEvent(TIocpTcpClientCore sender, TIocpRemoteContext context);
public delegate void TIocpClientContextDisconnectEvent(TIocpTcpClientCore sender, TIocpRemoteContext context, IIocpClientSocket? socket);
public delegate void TIocpClientDataBufferEvent(TIocpTcpClientCore sender, TIocpRemoteContext context, byte[] buffer, uint length, uint workerId);
public delegate void TIocpClientErrorEvent(TIocpTcpClientCore sender, string error, TIocpClientErrorType type, int errorCode);

/// <summary>Small client-specific counterpart to the Delphi TIocpCore callback surface.</summary>
public sealed class TIocpTcpClientCore
{
    private readonly object _eventGate = new();
    internal TIocpTcpClientCore(TIocpTcpClient owner) => Owner = owner;
    public TIocpTcpClient Owner { get; }
    public int RecvDataDefaultSize { get; set; } = 512;
    public TIocpClientContextConnectEvent? OnContextConnect { get; set; }
    public TIocpClientContextDisconnectEvent? OnContextDisconnect { get; set; }
    public TIocpClientDataBufferEvent? OnRecvDataBuffer { get; set; }
    public TIocpClientDataBufferEvent? OnSendDataBuffer { get; set; }
    public TIocpClientErrorEvent? OnError { get; set; }
    internal void Connect(TIocpRemoteContext context) { lock (_eventGate) OnContextConnect?.Invoke(this, context); }
    internal void Disconnect(TIocpRemoteContext context, IIocpClientSocket? socket) { lock (_eventGate) OnContextDisconnect?.Invoke(this, context, socket); }
    // Delphi supplies the IOCP worker's FWorkID. .NET does not expose its native
    // IOCP slot, so carry the actual managed completion thread ID through the same
    // callback parameter instead of reporting a synthetic constant zero.
    internal void Receive(TIocpRemoteContext context, byte[] data, uint workerId) { lock (_eventGate) OnRecvDataBuffer?.Invoke(this, context, data, (uint)data.Length, workerId); }
    internal void Send(TIocpRemoteContext context, byte[] data, uint workerId) { lock (_eventGate) OnSendDataBuffer?.Invoke(this, context, data, (uint)data.Length, workerId); }
    internal void Error(string text, TIocpClientErrorType type, int code) { lock (_eventGate) OnError?.Invoke(this, text, type, code); }
}

/// <summary>Managed equivalent of TIocpRemoteContext; reconnects only when caller reactivates it.</summary>
public class TIocpRemoteContext : IDisposable
{
    private readonly object _stateGate = new();
    private readonly ConcurrentQueue<byte[]> _sendQueue = new();
    private readonly SemaphoreSlim _sendSignal = new(0, int.MaxValue);
    private CancellationTokenSource? _connectionCancellation;
    private IIocpClientSocket? _socket;
    private bool _active;
    private bool _connecting;
    private bool _sendLoopStarted;
    private bool _disposed;
    private int _disconnectRaised;

    public TIocpRemoteContext(TIocpTcpClientCore core, IIocpTcpClientRuntime runtime)
    {
        IocpCore = core;
        Runtime = runtime;
    }

    public TIocpTcpClientCore IocpCore { get; }
    protected IIocpTcpClientRuntime Runtime { get; }
    public TIocpTcpClient? Owner { get; internal set; }
    public string Address { get; set; } = string.Empty;
    public ushort Port { get; set; }
    public bool Active
    {
        get { lock (_stateGate) return _active; }
        set => SetActive(value);
    }
    public bool IsConnecting { get { lock (_stateGate) return _connecting; } }
    public IIocpClientSocket? Socket { get { lock (_stateGate) return _socket; } }

    protected virtual void OnConnect() => IocpCore.Connect(this);
    protected virtual void OnDisconnect(IIocpClientSocket? socket) => IocpCore.Disconnect(this, socket);

    private void SetActive(bool value)
    {
        if (value)
        {
            CancellationToken cancellationToken;
            lock (_stateGate)
            {
                ObjectDisposedException.ThrowIf(_disposed, this);
                if (_active || _connecting) return;
                _connecting = true;
                Interlocked.Exchange(ref _disconnectRaised, 0);
                _connectionCancellation = new CancellationTokenSource();
                cancellationToken = _connectionCancellation.Token;
            }
            _ = ConnectCoreAsync(cancellationToken);
            return;
        }

        // Match the Delphi property check: Active := False is a no-op if the
        // asynchronous ConnectEx has not completed yet. Dispose/Close can force-close it.
        lock (_stateGate)
        {
            if (!_active) return;
        }
        CloseContextSocket(null, 0);
    }

    private async Task ConnectCoreAsync(CancellationToken cancellationToken)
    {
        IIocpClientSocket? socket = null;
        bool connectStarted = false;
        try
        {
            socket = Runtime.CreateTcpSocket();
            lock (_stateGate) _socket = socket;
            Runtime.BindAnyEphemeral(socket);
            if (!Runtime.AssociateWithCompletionPort(socket, IocpCore, this))
            {
                ResetAfterSetupFailure(socket);
                return;
            }
            connectStarted = true;
            await socket.ConnectAsync(Address, Port, cancellationToken).ConfigureAwait(false);
            bool aborted;
            lock (_stateGate)
            {
                aborted = _disposed || cancellationToken.IsCancellationRequested;
                if (!aborted)
                {
                    _connecting = false;
                    _active = true;
                }
            }
            // A cancellation can win the race immediately after ConnectAsync
            // completes.  Close the just-connected socket before returning;
            // otherwise _socket remains open while the context still reports a
            // connecting/inactive state and no receive loop owns its lifetime.
            if (aborted)
            {
                CloseContextSocket(socket, 0);
                return;
            }
            OnConnect();
            StartSendLoop();
            await ReceiveLoopAsync(socket, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            if (connectStarted) CloseContextSocket(socket, 0);
            else ResetAfterSetupFailure(socket);
        }
        catch (ObjectDisposedException)
        {
            if (connectStarted) CloseContextSocket(socket, 0);
            else ResetAfterSetupFailure(socket);
        }
        catch (Exception ex)
        {
            // ConnectEx failure is handled by the IOCP close path in the source;
            // it reports disconnect but does not raise the public error callback.
            if (connectStarted) CloseContextSocket(socket, ex is SocketException se ? (int)se.SocketErrorCode : -1);
            else ResetAfterSetupFailure(socket);
        }
    }

    private void ResetAfterSetupFailure(IIocpClientSocket? expectedSocket)
    {
        lock (_stateGate)
        {
            if (expectedSocket is not null && !ReferenceEquals(expectedSocket, _socket)) return;
            _socket = null;
            _active = false;
            _connecting = false;
            _connectionCancellation?.Dispose();
            _connectionCancellation = null;
        }
        try { expectedSocket?.Dispose(); } catch { }
    }

    private async Task ReceiveLoopAsync(IIocpClientSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[Math.Max(1, IocpCore.RecvDataDefaultSize)];
        try
        {
            while (!cancellationToken.IsCancellationRequested && Active)
            {
                int received = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (received <= 0) break;
                IocpCore.Receive(this, buffer.AsSpan(0, received).ToArray(), unchecked((uint)Environment.CurrentManagedThreadId));
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            IocpCore.Error("TIocpTcpClient receive error", TIocpClientErrorType.Iocpet_Info,
                ex is SocketException se ? (int)se.SocketErrorCode : -1);
        }
        finally { CloseContextSocket(socket, 0); }
    }

    public void PostSendBuffer(byte[]? buffer, int length)
    {
        if (buffer is null || length <= 0 || length > buffer.Length || !Active) return;
        _sendQueue.Enqueue(buffer.AsSpan(0, length).ToArray());
        try { _sendSignal.Release(); } catch (SemaphoreFullException) { }
        StartSendLoop();
    }

    public void PostSendText(string text, Encoding? encoding = null)
    {
        byte[] bytes = (encoding ?? Encoding.Latin1).GetBytes(text ?? string.Empty);
        PostSendBuffer(bytes, bytes.Length);
    }

    private void StartSendLoop()
    {
        lock (_stateGate)
        {
            if (_sendLoopStarted || _disposed) return;
            _sendLoopStarted = true;
            _ = Task.Run(SendLoopAsync);
        }
    }

    private async Task SendLoopAsync()
    {
        try
        {
            while (true)
            {
                CancellationToken token;
                lock (_stateGate)
                {
                    if (_disposed || !_active || _connectionCancellation is null) return;
                    token = _connectionCancellation.Token;
                }
                await _sendSignal.WaitAsync(token).ConfigureAwait(false);
                if (!_sendQueue.TryDequeue(out var data)) continue;
                IIocpClientSocket? socket = Socket;
                if (socket is null) return;
                int offset = 0;
                while (offset < data.Length)
                {
                    int sent = await socket.SendAsync(data.AsMemory(offset), token).ConfigureAwait(false);
                    if (sent <= 0) throw new SocketException((int)SocketError.ConnectionReset);
                    IocpCore.Send(this, data.AsSpan(offset, sent).ToArray(), unchecked((uint)Environment.CurrentManagedThreadId));
                    offset += sent;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (Exception ex)
        {
            int code = ex is SocketException se ? (int)se.SocketErrorCode : -1;
            IocpCore.Error("TIocpTcpClient send error", TIocpClientErrorType.Iocpet_Info, code);
            CloseContextSocket(Socket, code);
        }
        finally
        {
            lock (_stateGate) _sendLoopStarted = false;
            if (Active && !_sendQueue.IsEmpty) StartSendLoop();
        }
    }

    public void Close() => CloseContextSocket(null, 0);
    public void CloseContextSocket(IIocpClientSocket? expectedSocket, int errorCode)
    {
        IIocpClientSocket? socket;
        CancellationTokenSource? cancellation;
        lock (_stateGate)
        {
            if (expectedSocket is not null && !ReferenceEquals(expectedSocket, _socket)) return;
            socket = _socket;
            if (socket is null && !_connecting && !_active) return;
            _socket = null;
            _active = false;
            _connecting = false;
            cancellation = _connectionCancellation;
            _connectionCancellation = null;
        }
        cancellation?.Cancel();
        cancellation?.Dispose();
        try { socket?.Dispose(); } catch { }
        while (_sendQueue.TryDequeue(out _)) { }
        try { _sendSignal.Release(); } catch (SemaphoreFullException) { }
        if (Interlocked.Exchange(ref _disconnectRaised, 1) == 0 && socket is not null) OnDisconnect(socket);
    }

    public void ClearSendCache() { while (_sendQueue.TryDequeue(out _)) { } }
    public void ClearSendCacheUnLock() => ClearSendCache();

    public virtual void Dispose()
    {
        lock (_stateGate)
        {
            if (_disposed) return;
            _disposed = true;
        }
        CloseContextSocket(null, 0);
        _sendSignal.Dispose();
    }
}

/// <summary>Component-style context collection and event forwarding matching TIocpTcpClient.</summary>
public sealed class TIocpTcpClient : IDisposable
{
    private readonly object _gate = new();
    private readonly List<TIocpRemoteContext> _contexts = new();
    private readonly IIocpTcpClientRuntime _runtime;
    private Func<TIocpTcpClientCore, IIocpTcpClientRuntime, TIocpRemoteContext>? _contextFactory;
    private bool _disposed;

    public TIocpTcpClient(IIocpTcpClientRuntime? runtime = null)
    {
        _runtime = runtime ?? ManagedIocpTcpClientRuntime.Instance;
        IocpCore = new TIocpTcpClientCore(this);
    }

    public TIocpTcpClientCore IocpCore { get; }
    public int Count { get { lock (_gate) return _contexts.Count; } }
    public TIocpRemoteContext? this[int index] { get { lock (_gate) return (uint)index < (uint)_contexts.Count ? _contexts[index] : null; } }
    public TIocpClientContextConnectEvent? OnContextConnect { get => IocpCore.OnContextConnect; set => IocpCore.OnContextConnect = value; }
    public TIocpClientContextDisconnectEvent? OnContextDisconnect { get => IocpCore.OnContextDisconnect; set => IocpCore.OnContextDisconnect = value; }
    public TIocpClientDataBufferEvent? OnRecvDataBuffer { get => IocpCore.OnRecvDataBuffer; set => IocpCore.OnRecvDataBuffer = value; }
    public TIocpClientDataBufferEvent? OnSendDataBuffer { get => IocpCore.OnSendDataBuffer; set => IocpCore.OnSendDataBuffer = value; }
    public TIocpClientErrorEvent? OnError { get => IocpCore.OnError; set => IocpCore.OnError = value; }

    public void RegisterContextClass(Func<TIocpTcpClientCore, IIocpTcpClientRuntime, TIocpRemoteContext> factory) =>
        _contextFactory = factory ?? throw new ArgumentNullException(nameof(factory));

    public TIocpRemoteContext Add()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            var context = _contextFactory?.Invoke(IocpCore, _runtime) ?? new TIocpRemoteContext(IocpCore, _runtime);
            context.Owner = this;
            _contexts.Add(context);
            return context;
        }
    }

    public void ClearContexts()
    {
        TIocpRemoteContext[] contexts;
        lock (_gate) { contexts = _contexts.ToArray(); _contexts.Clear(); }
        foreach (var context in contexts) context.Dispose();
    }

    public void Dispose()
    {
        lock (_gate) { if (_disposed) return; _disposed = true; }
        ClearContexts();
    }
}
