using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading.Channels;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Managed .NET port of the SelGate AcceptEx/IOCP user and socket pipeline.
/// Socket async I/O is backed by IOCP on Windows. Native AcceptEx extension
/// lookup, OVERLAPPED layout, VCL message logging, and the Delphi memory pools
/// are replaced by the corresponding managed socket/task and bounded-user APIs.
/// </summary>
public static class AcceptExConstants
{
    public const int MAX_GAME_USER = 1000;
    public const int MAX_LOGIN_USER = MAX_GAME_USER + 48;
    public const int USER_ARRAY_COUNT = MAX_GAME_USER + 48;
    public const int SOCKET_READ = 1;
    public const int SOCKET_SEND = 2;
    public const int SOCKET_ACCEPT = 3;
    public const int RECV_BUFFER_LEN = 8 * 1024;
    public const int RECV_PACKET_LEN = 1 * 1024;
    public const int TEMP_ENCODE_LEN = 64 * 1024;
    public const int BIND_MAX_COUNT = 100;
    public const int MAX_SERVER_COUNT = 32;
    public const int MAX_WORK_THREAD = MAX_SERVER_COUNT;
    public const int LOGIN_BUFFER_LEN = 128;
    public const int ACCEPTEX_POST_COUNT = 128;
}

public interface IGameServerConnection
{
    bool Active { get; }
}

public sealed record TServerInfo(int Port, IGameServerConnection Client)
{
    internal Socket? ListenSocket { get; set; }
}

public delegate bool TOnReadEvent(object? userData, byte[] buffer, ref int consumedLength);
public delegate void TOnUserEvent(TUserManager sender, TUserObj user);
public delegate void TOnCompPortEvent(object sender, IntPtr completionPort);
public delegate void TOnBroadcastEvent(TUserObj user, uint wParam, uint lParam);

/// <summary>One live client record corresponding to Delphi's TUserObj.</summary>
public sealed class TUserObj
{
    internal TUserObj(uint id, Socket socket, IPEndPoint remote, IPEndPoint local)
    {
        UID = id;
        Socket = socket;
        IPAddress = remote.Address;
        Port = remote.Port;
        LocalIPAddress = local.Address;
        LocalPort = local.Port;
        ConnectedAt = Environment.TickCount64;
    }

    public uint UID { get; }
    public Socket Socket { get; }
    public object? Data { get; set; }
    public IGameServerConnection? GameServ { get; internal set; }
    public IPAddress IPAddress { get; }
    public int IPAddressValue => TIOCPAccepter.ToDelphiIPv4(IPAddress);
    public int Port { get; }
    public IPAddress LocalIPAddress { get; }
    public int LocalIPAddressValue => TIOCPAccepter.ToDelphiIPv4(LocalIPAddress);
    public int LocalPort { get; }
    public TIOCPReader? Reader { get; internal set; }
    public TIOCPWriter? Writer { get; internal set; }
    internal CancellationTokenSource Lifetime { get; } = new();
    internal long ConnectedAt { get; }
    internal long LastSendAt { get; set; }
    internal int? IpFilterNativeAddress { get; set; }
    internal IpAddrFilter? IpFilter { get; set; }
    internal int Removed;
    public bool IsConnected => Volatile.Read(ref Removed) == 0 && Socket.Connected;
    public override string ToString() => $"{IPAddress}:{Port}";
}

/// <summary>Thread-safe bounded registry of active users with enter/leave notifications.</summary>
public sealed class TUserManager : IDisposable
{
    private readonly ConcurrentDictionary<uint, TUserObj> _users = new();
    private readonly int _maxUsers;
    private int _nextId;
    private int _maxInUse;
    private int _disposed;

    public TUserManager(int maxUser)
    {
        if (maxUser <= 0) throw new ArgumentOutOfRangeException(nameof(maxUser));
        _maxUsers = maxUser;
    }

    public event TOnUserEvent? OnUserEnter;
    public event TOnUserEvent? OnUserLeave;
    public int InUseBlock => _users.Count;
    public int MaxInUseBlock => Volatile.Read(ref _maxInUse);
    public IReadOnlyCollection<TUserObj> Users => _users.Values.ToArray();

    public TUserObj? AddUser(Socket socket, IPEndPoint remote, IPEndPoint local)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_users.Count >= _maxUsers) return null;
        var id = unchecked((uint)Interlocked.Increment(ref _nextId));
        if (id == 0) id = unchecked((uint)Interlocked.Increment(ref _nextId));
        var user = new TUserObj(id, socket, remote, local);
        if (!_users.TryAdd(id, user)) return null;
        UpdateMaximum(_users.Count);
        return user;
    }

    internal void RaiseUserEnter(TUserObj user) => OnUserEnter?.Invoke(this, user);

    public void DeleteUser(TUserObj? user)
    {
        if (user is null || !_users.TryRemove(user.UID, out var current) || !ReferenceEquals(user, current)) return;
        Interlocked.Exchange(ref user.Removed, 1);
        try { OnUserLeave?.Invoke(this, user); }
        finally
        {
            if (user.IpFilterNativeAddress is int nativeIp)
            {
                user.IpFilterNativeAddress = null;
                user.IpFilter?.ReleaseAcceptedConnection(nativeIp);
            }
            user.Lifetime.Cancel();
            try { user.Socket.Shutdown(SocketShutdown.Both); } catch (SocketException) { } catch (ObjectDisposedException) { }
            user.Socket.Dispose();
            user.Writer?.DeleteLoginUser(user);
            user.Lifetime.Dispose();
        }
    }

    public bool IsAvailayUser(TUserObj? user) => user is not null && _users.TryGetValue(user.UID, out var current) && ReferenceEquals(user, current);

    private void UpdateMaximum(int count)
    {
        var current = Volatile.Read(ref _maxInUse);
        while (count > current)
        {
            var previous = Interlocked.CompareExchange(ref _maxInUse, count, current);
            if (previous == current) break;
            current = previous;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        foreach (var user in _users.Values) DeleteUser(user);
    }
}

/// <summary>Per-user ordered send queue; each packet is sent completely before the next.</summary>
public sealed class TIOCPWriter : IAsyncDisposable
{
    private readonly ConcurrentDictionary<uint, SendState> _states = new();
    private readonly TUserManager _userManager;
    private readonly int _maxUser;
    private int _disposed;

    private sealed class SendState
    {
        public SendState(TUserObj user)
        {
            User = user;
            Queue = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
            Worker = Task.Run(DrainAsync);
        }
        public TUserObj User { get; }
        public Channel<byte[]> Queue { get; }
        public Task Worker { get; }
        public long QueuedBytes;
        private async Task DrainAsync()
        {
            try
            {
                await foreach (var packet in Queue.Reader.ReadAllAsync(User.Lifetime.Token).ConfigureAwait(false))
                {
                    var offset = 0;
                    while (offset < packet.Length)
                    {
                        var sent = await User.Socket.SendAsync(packet.AsMemory(offset), SocketFlags.None, User.Lifetime.Token).ConfigureAwait(false);
                        if (sent <= 0) throw new IOException("Socket send returned zero bytes.");
                        offset += sent;
                    }
                    Interlocked.Add(ref QueuedBytes, -packet.Length);
                    User.LastSendAt = Environment.TickCount64;
                }
            }
            catch (OperationCanceledException) { }
            catch (ObjectDisposedException) { }
            catch (SocketException) { User.Writer?.SignalSendFailure(User); }
            catch (IOException) { User.Writer?.SignalSendFailure(User); }
        }
    }

    public TIOCPWriter(int maxUser, TUserManager userManager)
    {
        if (maxUser <= 0) throw new ArgumentOutOfRangeException(nameof(maxUser));
        _maxUser = maxUser;
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
    }

    public int CurrentUser => _states.Count;
    public event TOnBroadcastEvent? OnBroadcastEvent;
    public int QueuePacketLimit { get; set; } = 8 * 1024;

    internal bool AddLoginUser(TUserObj user)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_states.Count >= _maxUser) return false;
        var state = new SendState(user);
        if (!_states.TryAdd(user.UID, state))
        {
            state.Queue.Writer.TryComplete();
            return false;
        }
        user.Writer = this;
        return true;
    }

    internal void DeleteLoginUser(TUserObj user)
    {
        if (_states.TryRemove(user.UID, out var state)) state.Queue.Writer.TryComplete();
    }

    public bool SendData(TUserObj? user, ReadOnlySpan<byte> buffer)
    {
        if (user is null || buffer.Length == 0 || buffer.Length > QueuePacketLimit || !_states.TryGetValue(user.UID, out var state)) return false;
        var bytes = buffer.ToArray();
        Interlocked.Add(ref state.QueuedBytes, bytes.Length);
        if (!state.Queue.Writer.TryWrite(bytes))
        {
            Interlocked.Add(ref state.QueuedBytes, -bytes.Length);
            _userManager.DeleteUser(user);
            return false;
        }
        return true;
    }

    public void PostAllUserSend(ReadOnlySpan<byte> buffer)
    {
        foreach (var user in _userManager.Users)
            if (user.IsConnected) SendData(user, buffer);
    }

    public void BroadUserMsg(uint wParam, uint lParam)
    {
        var callback = OnBroadcastEvent;
        if (callback is null) return;
        foreach (var user in _userManager.Users) callback(user, wParam, lParam);
    }

    public void DeleteSocket(TUserObj user) => _userManager.DeleteUser(user);

    public void PollSendSocket(ref uint wakeTime)
    {
        _ = wakeTime;
        var now = Environment.TickCount64;
        foreach (var state in _states.Values)
            if (now - state.User.LastSendAt > 5000 && Interlocked.Read(ref state.QueuedBytes) > 0)
                _userManager.DeleteUser(state.User);
    }

    private void SignalSendFailure(TUserObj user) => _userManager.DeleteUser(user);

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        foreach (var state in _states.Values) state.Queue.Writer.TryComplete();
        var workers = _states.Values.Select(s => s.Worker).ToArray();
        try { await Task.WhenAll(workers).ConfigureAwait(false); } catch (OperationCanceledException) { }
        _states.Clear();
    }
}

/// <summary>Framed receive loop retaining the legacy 1 KiB read quantum and 8 KiB buffer.</summary>
public sealed class TIOCPReader : IAsyncDisposable
{
    private readonly ConcurrentDictionary<uint, Task> _readTasks = new();
    private readonly TUserManager _userManager;
    private readonly int _maxUser;
    private int _disposed;

    public TIOCPReader(int maxUser, TIOCPWriter sendSocket, TUserManager userManager)
    {
        if (maxUser <= 0) throw new ArgumentOutOfRangeException(nameof(maxUser));
        _maxUser = maxUser;
        SendSocket = sendSocket ?? throw new ArgumentNullException(nameof(sendSocket));
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
    }

    public TIOCPWriter SendSocket { get; }
    public int CurrentUser => _readTasks.Count;
    /// <summary>The callback sets consumedLength to the number of bytes processed; false closes the user.</summary>
    public TOnReadEvent? OnReadEvent { get; set; }

    public bool AddLoginUser(TUserObj user)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_readTasks.Count >= _maxUser || OnReadEvent is null || !user.IsConnected) return false;
        user.Reader = this;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var task = Task.Run(async () =>
        {
            await start.Task.ConfigureAwait(false);
            await ReadLoopAsync(user).ConfigureAwait(false);
        });
        if (!_readTasks.TryAdd(user.UID, task))
        {
            start.TrySetCanceled();
            return false;
        }
        start.SetResult();
        return true;
    }

    private async Task ReadLoopAsync(TUserObj user)
    {
        var buffer = new byte[AcceptExConstants.RECV_BUFFER_LEN + 64];
        var receivedLength = 0;
        try
        {
            while (!user.Lifetime.IsCancellationRequested)
            {
                var free = buffer.Length - 64 - receivedLength;
                if (free <= 0) throw new InvalidDataException("Receive buffer is full without progress.");
                var requested = Math.Min(AcceptExConstants.RECV_PACKET_LEN, free);
                var received = await user.Socket.ReceiveAsync(buffer.AsMemory(receivedLength, requested), SocketFlags.None, user.Lifetime.Token).ConfigureAwait(false);
                if (received == 0) break;
                receivedLength += received;
                var consumed = receivedLength;
                var handler = OnReadEvent;
                // Delphi passes TSessionObj to UserReadBuffer, not user.tData.
                // The callback also needs the socket/user record for packet
                // size policy and deletion, so pass the live TUserObj whose
                // Data member owns that session.
                if (handler is null || !handler(user, buffer, ref consumed)) break;
                if (consumed < 0 || consumed > receivedLength) throw new InvalidDataException("Read callback returned an invalid consumed length.");
                if (consumed >= receivedLength) receivedLength = 0;
                else
                {
                    var remaining = receivedLength - consumed;
                    if (consumed > 0) Buffer.BlockCopy(buffer, consumed, buffer, 0, remaining);
                    receivedLength = remaining;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (SocketException) { }
        catch (Exception) { /* Delphi catches callback/socket exceptions at the IOCP worker boundary. */ }
        finally
        {
            _readTasks.TryRemove(user.UID, out _);
            _userManager.DeleteUser(user);
        }
    }

    public void DeleteLoginUser(TUserObj user) => _readTasks.TryRemove(user.UID, out _);

    public bool PostIORecv(TUserObj user) => user.IsConnected && _readTasks.ContainsKey(user.UID);
    public void PollRecvSocket(ref uint wakeTime) => _ = wakeTime;

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        foreach (var user in _userManager.Users) _userManager.DeleteUser(user);
        var tasks = _readTasks.Values.ToArray();
        try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch (OperationCanceledException) { }
        _readTasks.Clear();
    }
}

/// <summary>
/// TCP listener and accept lifecycle corresponding to TIOCPAccepter. Windows' managed
/// Socket implementation uses IOCP internally; AcceptEx-specific address-buffer layout
/// and completion keys are intentionally not exposed in the managed API.
/// </summary>
public sealed class TIOCPAccepter : IAsyncDisposable
{
    private readonly TUserManager _userManager;
    private readonly int _maxLoginUser;
    private readonly IpAddrFilter? _addressFilter;
    private readonly List<TServerInfo> _servers = new();
    private readonly List<Task> _acceptTasks = new();
    private CancellationTokenSource? _lifetime;
    private TIOCPReader? _recvSocket;
    private TIOCPWriter? _sendSocket;
    private int _active;
    private int _threadCount;

    public TIOCPAccepter(int maxLogin, TUserManager userManager, IpAddrFilter? addressFilter = null)
    {
        if (maxLogin <= 0) throw new ArgumentOutOfRangeException(nameof(maxLogin));
        _maxLoginUser = maxLogin;
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        _addressFilter = addressFilter;
    }

    public bool Active
    {
        get => Volatile.Read(ref _active) != 0;
        set { if (value) Start(); else Stop(); }
    }
    public int ServerCount => _servers.Count;
    public int InUseBlock => _userManager.InUseBlock;
    public int MaxInUseBlock => _userManager.MaxInUseBlock;
    public int ThreadCount { get => _threadCount; set => _threadCount = Math.Clamp(value, 1, 256); }
    public TIOCPWriter? SendSocket { get => _sendSocket; set => _sendSocket = value; }
    public TIOCPReader? RecvSocket { get => _recvSocket; set => _recvSocket = value; }
    public IReadOnlyList<TServerInfo> ServerInfo => _servers;
    public IpAddrFilter? AddressFilter => _addressFilter;
    public event TOnCompPortEvent? OnInitCompPortFinished;
    public event TOnCompPortEvent? OnCleanupComPortEnd;
    public event Action<string, int>? OnLog;
    /// <summary>Optional host veto in addition to the accepter's always-applied IP address filter.</summary>
    public Func<IPAddress, bool>? IsBlocked { get; set; }

    public void InitServer(int port, IGameServerConnection client)
    {
        if (Active) throw new InvalidOperationException("Servers must be configured before activation.");
        if (_servers.Count >= AcceptExConstants.MAX_SERVER_COUNT) throw new EAcceptExSocket("Opened port count exceeded the limit.");
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        _servers.Add(new TServerInfo(port, client ?? throw new ArgumentNullException(nameof(client))));
    }

    public void Start()
    {
        if (Interlocked.CompareExchange(ref _active, 1, 0) != 0) return;
        if (_recvSocket is null || _sendSocket is null) { Interlocked.Exchange(ref _active, 0); throw new InvalidOperationException("Assign RecvSocket and SendSocket before activation."); }
        _lifetime = new CancellationTokenSource();
        try
        {
            foreach (var server in _servers)
            {
                var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                listener.Bind(new IPEndPoint(IPAddress.Any, server.Port));
                listener.Listen(AcceptExConstants.BIND_MAX_COUNT);
                server.ListenSocket = listener;
                for (var i = 0; i < AcceptExConstants.ACCEPTEX_POST_COUNT; i++)
                    _acceptTasks.Add(AcceptLoopAsync(server, listener, _lifetime.Token));
            }
            OnInitCompPortFinished?.Invoke(this, IntPtr.Zero); // Managed Socket owns its IOCP association on Windows.
        }
        catch
        {
            Stop();
            throw;
        }
    }

    public void Stop()
    {
        if (Interlocked.Exchange(ref _active, 0) == 0) return;
        _lifetime?.Cancel();
        foreach (var server in _servers)
        {
            try { server.ListenSocket?.Dispose(); } catch (SocketException) { }
            server.ListenSocket = null;
        }
        OnCleanupComPortEnd?.Invoke(this, IntPtr.Zero);
    }

    public void CloseWorkerThread() => Stop();

    private async Task AcceptLoopAsync(TServerInfo server, Socket listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            Socket? client = null;
            try
            {
                client = await listener.AcceptAsync(cancellationToken).ConfigureAwait(false);
                client.NoDelay = true;
                client.ReceiveBufferSize = 64 * 1024;
                client.SendBufferSize = 64 * 1024;
                if (!server.Client.Active) { client.Dispose(); continue; }
                if (_userManager.InUseBlock >= AcceptExConstants.MAX_GAME_USER) { client.Dispose(); continue; }
                var remote = (IPEndPoint?)client.RemoteEndPoint;
                var local = (IPEndPoint?)client.LocalEndPoint;
                if (remote is null || local is null) { client.Dispose(); continue; }
                if (IsBlocked?.Invoke(remote.Address) == true || _addressFilter?.ShouldBlock(remote.Address) == true)
                {
                    OnLog?.Invoke($"Blocked IP: {remote.Address}", 5);
                    client.Dispose();
                    continue;
                }
                int? nativeIp = null;
                if (_addressFilter is not null && !_addressFilter.TryAcquireConnection(remote.Address, out nativeIp))
                {
                    OnLog?.Invoke($"Too many connections from IP: {remote.Address}", 5);
                    client.Dispose();
                    continue;
                }
                var user = _userManager.AddUser(client, remote, local);
                if (user is not null)
                {
                    user.IpFilter = _addressFilter;
                    user.IpFilterNativeAddress = nativeIp;
                }
                if (user is null || _sendSocket is null || !_sendSocket.AddLoginUser(user))
                {
                    if (user is not null) _userManager.DeleteUser(user);
                    else
                    {
                        if (_addressFilter is not null && nativeIp is int acquiredIp) _addressFilter.ReleaseAcceptedConnection(acquiredIp);
                        client.Dispose();
                    }
                    continue;
                }
                user.GameServ = server.Client;
                try { _userManager.RaiseUserEnter(user); }
                catch (Exception exception) { OnLog?.Invoke($"User enter callback failed: {exception.Message}", 5); _userManager.DeleteUser(user); continue; }
                if (_recvSocket is null || !_recvSocket.AddLoginUser(user))
                {
                    _userManager.DeleteUser(user);
                    continue;
                }
                OnLog?.Invoke($"User logged in: {remote.Address}", 7);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException exception)
            {
                if (cancellationToken.IsCancellationRequested) break;
                OnLog?.Invoke($"Accept failed: {exception.Message}", 5);
                client?.Dispose();
                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                OnLog?.Invoke($"Accept processing failed: {exception.Message}", 5);
                client?.Dispose();
            }
        }
    }

    public void PollAcceptExSocket(ref uint wakeTime)
    {
        _ = wakeTime;
        var now = Environment.TickCount64;
        foreach (var user in _userManager.Users)
            if (now - user.ConnectedAt > 3000 && !user.IsConnected) _userManager.DeleteUser(user);
    }

    internal static int ToDelphiIPv4(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return 0;
        return unchecked((int)System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(address.GetAddressBytes()));
    }

    public async ValueTask DisposeAsync()
    {
        Stop();
        var tasks = _acceptTasks.ToArray();
        try { await Task.WhenAll(tasks).ConfigureAwait(false); } catch (OperationCanceledException) { } catch (SocketException) { }
        _acceptTasks.Clear();
        _lifetime?.Dispose();
        _lifetime = null;
    }
}

public sealed class TAcceptExWorkedThread
{
    private readonly TIOCPWriter _sendSocket;
    private readonly TIOCPReader _recvSocket;
    private readonly TIOCPAccepter _acceptor;
    private readonly IntPtr _completionPort;

    public TAcceptExWorkedThread(TIOCPWriter sendSocket, TIOCPReader recvSocket, TIOCPAccepter acceptExSocket, IntPtr completionPort = default)
    {
        _sendSocket = sendSocket ?? throw new ArgumentNullException(nameof(sendSocket));
        _recvSocket = recvSocket ?? throw new ArgumentNullException(nameof(recvSocket));
        _acceptor = acceptExSocket ?? throw new ArgumentNullException(nameof(acceptExSocket));
        _completionPort = completionPort;
    }

    /// <summary>Activates the managed socket loops that replace the blocking IOCP worker thread.</summary>
    public void Run() => _acceptor.Active = true;

    /// <summary>Compatibility hook: managed async socket operations are cancelled by deactivating the acceptor.</summary>
    public void CloseThread() => _acceptor.Active = false;

    public bool HandleSendEvent(TUserObj user, ReadOnlySpan<byte> buffer, int bytesTransferred)
    {
        if (bytesTransferred < 0 || bytesTransferred > buffer.Length) return false;
        return _sendSocket.SendData(user, buffer[..bytesTransferred]);
    }

    public bool HandleRecvEvent(TUserObj user, byte[] buffer, ref int consumedLength)
    {
        var callback = _recvSocket.OnReadEvent;
        return callback is not null && callback(user, buffer, ref consumedLength);
    }

    public void HandleAllError(TUserObj? user) { if (user is not null) user.Writer?.DeleteSocket(user); }
}

public sealed class EAcceptExSocket : IOException { public EAcceptExSocket(string message) : base(message) { } }
public sealed class EIOCPReader : IOException { public EIOCPReader(string message) : base(message) { } }
public sealed class EIOCPWriter : IOException { public EIOCPWriter(string message) : base(message) { } }
