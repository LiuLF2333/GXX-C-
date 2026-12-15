using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Managed port of LoginGate's AcceptEx/IOCP connection pipeline.
/// Windows AcceptEx and completion-port handles are replaced by cancellable .NET
/// Socket async operations. Packet callbacks, per-user limits, address filtering,
/// serialized sends, and disconnect cleanup retain the original responsibilities.
/// </summary>
public static class AcceptExSettings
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

/// <summary>Application-specific address filtering used before admitting a client.</summary>
public interface ILoginGateAddressFilter
{
    bool IsBlockIP(IPAddress address);
    bool IsBlockIPArea(IPAddress address);
    bool OverConnectOfIP(IPAddress address);
}

/// <summary>Logging adapter for the original global log manager.</summary>
public interface ILoginGateLogger
{
    bool CheckLevel(int level);
    void Add(string message);
}

/// <summary>Represents the game/login server associated with a listening port.</summary>
public interface ILoginGateServer
{
    bool Active { get; }
}

/// <summary>
/// Called with all currently buffered bytes. Set <paramref name="consumedLength"/>
/// to the number of bytes consumed by the parser; zero retains the bytes and waits
/// for more input, matching TIOCPReader.ReadDone.
/// </summary>
public delegate bool TOnReadEvent(TUserObj user, ReadOnlyMemory<byte> buffer, ref int consumedLength);

public delegate void TOnUserEvent(TUserManager sender, TUserObj user);
public delegate void TOnBroadCastEvent(TUserObj user, int wParam, int lParam);
public delegate void TOnCompPortEvent(object sender, object? completionPort);

/// <summary>A connected user and the address/socket data retained by the Delphi record.</summary>
public sealed class TUserObj
{
    internal TUserObj(Socket socket, uint uid, ILoginGateServer? gameServer)
    {
        Socket = socket;
        dwUID = uid;
        GameServ = gameServer;
        RemoteEndPoint = socket.RemoteEndPoint as IPEndPoint;
        LocalEndPoint = socket.LocalEndPoint as IPEndPoint;
        pszIPAddr = RemoteEndPoint?.Address.ToString() ?? string.Empty;
        nIPAddr = ToNetworkOrderAddress(RemoteEndPoint?.Address);
        Port = RemoteEndPoint?.Port ?? 0;
        pszLocalIPAddr = LocalEndPoint?.Address.ToString() ?? string.Empty;
        nLocalIPAddr = ToNetworkOrderAddress(LocalEndPoint?.Address);
        nLocalPort = LocalEndPoint?.Port ?? 0;
    }

    public Socket Socket { get; }
    public ILoginGateServer? GameServ { get; internal set; }
    public TUserManager? UserManager { get; internal set; }
    public uint dwUID { get; }
    public string pszIPAddr { get; }
    public int nIPAddr { get; }
    public int Port { get; }
    public string pszLocalIPAddr { get; }
    public int nLocalIPAddr { get; }
    public int nLocalPort { get; }
    public IPEndPoint? RemoteEndPoint { get; }
    public IPEndPoint? LocalEndPoint { get; }
    public object? tData { get; set; }
    public bool IsConnected => Socket.Connected;

    private static int ToNetworkOrderAddress(IPAddress? address)
    {
        if (address is null || address.AddressFamily != AddressFamily.InterNetwork)
            return 0;
        return unchecked((int)BitConverter.ToUInt32(address.GetAddressBytes()));
    }
}

/// <summary>
/// Owns live users and ensures each connection's leave callback and reader/writer
/// cleanup happen once, even when read and send failures race.
/// </summary>
public sealed class TUserManager : IDisposable
{
    private readonly ConcurrentDictionary<Socket, TUserObj> _users = new();
    private readonly int _maxUsers;
    private int _nextUid;
    private int _disposed;

    public TUserManager(int maxUser)
    {
        if (maxUser <= 0) throw new ArgumentOutOfRangeException(nameof(maxUser));
        _maxUsers = maxUser + 4; // Delphi pool reserved four extra records.
    }

    public TOnUserEvent? OnUserLeave { get; set; }
    public TOnUserEvent? OnUserEnter { get; set; }
    public TIOCPReader? Reader { get; internal set; }
    public TIOCPWriter? Writer { get; internal set; }
    public int InUseBlock => _users.Count;
    public int MaxInUseBlock => _maxUsers;
    public IReadOnlyCollection<TUserObj> Users => _users.Values.ToArray();

    public TUserObj? AddUser(Socket socket, ILoginGateServer? gameServer = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_users.Count >= _maxUsers) return null;
        var user = new TUserObj(socket, unchecked((uint)Interlocked.Increment(ref _nextUid)), gameServer)
        {
            UserManager = this
        };
        return _users.TryAdd(socket, user) ? user : null;
    }

    public bool IsAvailayUser(TUserObj? user) =>
        user is not null && _users.TryGetValue(user.Socket, out var current) && ReferenceEquals(user, current);

    public void DeleteUser(TUserObj? user)
    {
        if (user is null || !_users.TryRemove(new KeyValuePair<Socket, TUserObj>(user.Socket, user)))
            return;

        try
        {
            OnUserLeave?.Invoke(this, user);
        }
        catch
        {
            // Preserve cleanup even if application event handlers throw.
        }
        Reader?.DeleteLoginUser(user);
        Writer?.DeleteLoginUser(user);
        try { user.Socket.Shutdown(SocketShutdown.Both); } catch (SocketException) { }
        try { user.Socket.Dispose(); } catch (ObjectDisposedException) { }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        foreach (var user in _users.Values) DeleteUser(user);
    }
}

/// <summary>
/// Socket acceptor corresponding to TIOCPAccepter. A separate asynchronous accept
/// loop is run for each configured port; accepted sockets enter the same user,
/// filtering, read and write lifecycle as the IOCP implementation.
/// </summary>
public sealed class TIOCPAccepter : IAsyncDisposable
{
    private sealed record ListenerInfo(int Port, ILoginGateServer? Client, Socket? ListenSocket);
    private readonly object _gate = new();
    private readonly List<ListenerInfo> _servers = new();
    private readonly int _maxLoginUser;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly ILoginGateAddressFilter? _ipFilter;
    private readonly ILoginGateLogger? _logger;
    private Task[] _acceptTasks = Array.Empty<Task>();
    private CancellationTokenSource? _runCancellation;
    private int _active;
    private int _disposed;

    public TIOCPAccepter(int maxLogin, TUserManager userManager,
        ILoginGateAddressFilter? ipFilter = null, ILoginGateLogger? logger = null)
    {
        if (maxLogin <= 0) throw new ArgumentOutOfRangeException(nameof(maxLogin));
        UserManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
        _maxLoginUser = maxLogin;
        _ipFilter = ipFilter;
        _logger = logger;
    }

    public TUserManager UserManager { get; }
    public TIOCPReader? RecvSocket { get; set; }
    public TIOCPWriter? SendSocket { get; set; }
    public int ThreadCount { get; set; } = Environment.ProcessorCount;
    public int ServerCount { get { lock (_gate) return _servers.Count; } }
    public int InUseBlock => UserManager.InUseBlock;
    public int MaxInUseBlock => UserManager.MaxInUseBlock;
    public bool Active => Volatile.Read(ref _active) != 0;
    public TOnCompPortEvent? OnInitCompPortFinished { get; set; }
    public TOnCompPortEvent? OnCleanupComPortEnd { get; set; }
    /// <summary>Completion-port handles have no managed equivalent; async socket tasks replace them.</summary>
    public object? CompPort => null;
    public IReadOnlyList<(int Port, ILoginGateServer? Client)> ServerInfo
    {
        get { lock (_gate) return _servers.Select(s => (s.Port, s.Client)).ToArray(); }
    }

    public void InitServer(int port, ILoginGateServer? client)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        lock (_gate)
        {
            if (_servers.Count >= AcceptExSettings.MAX_SERVER_COUNT)
                throw new InvalidOperationException("打开端口数目超过限制...");
            if (Active) throw new InvalidOperationException("Cannot add a listening port while the accepter is active.");
            _servers.Add(new ListenerInfo(port, client, null));
        }
    }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (Interlocked.CompareExchange(ref _active, 1, 0) != 0) return;
        ListenerInfo[] servers;
        CancellationTokenSource runCancellation;
        try
        {
            lock (_gate)
            {
                if (_servers.Count == 0) throw new InvalidOperationException("No login ports have been configured.");
                for (var i = 0; i < _servers.Count; i++)
                {
                    var listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    try
                    {
                        listener.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                        listener.Bind(new IPEndPoint(IPAddress.Any, _servers[i].Port));
                        listener.Listen(AcceptExSettings.BIND_MAX_COUNT);
                        _servers[i] = _servers[i] with { ListenSocket = listener };
                    }
                    catch
                    {
                        listener.Dispose();
                        throw;
                    }
                }
                servers = _servers.ToArray();
            }
            UserManager.Reader = RecvSocket;
            UserManager.Writer = SendSocket;
            OnInitCompPortFinished?.Invoke(this, null);
            runCancellation = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token, cancellationToken);
            _runCancellation = runCancellation;
            _acceptTasks = servers
                .SelectMany(s => Enumerable.Range(0, AcceptExSettings.ACCEPTEX_POST_COUNT)
                    .Select(_ => AcceptLoopAsync(s, runCancellation.Token)))
                .ToArray();
            await Task.Yield(); // StartAsync starts the loops without waiting for shutdown.
        }
        catch
        {
            Interlocked.Exchange(ref _active, 0);
            _runCancellation?.Cancel();
            _runCancellation?.Dispose();
            _runCancellation = null;
            CloseListenSockets();
            throw;
        }
    }

    public async Task StopAsync()
    {
        if (Interlocked.Exchange(ref _active, 0) == 0) return;
        _runCancellation?.Cancel();
        CloseListenSockets();
        var tasks = _acceptTasks;
        _acceptTasks = Array.Empty<Task>();
        try { await Task.WhenAll(tasks).ConfigureAwait(false); }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        _runCancellation?.Dispose();
        _runCancellation = null;
        OnCleanupComPortEnd?.Invoke(this, null);
    }

    /// <summary>Legacy property-style activation; callers that need completion should use StartAsync/StopAsync.</summary>
    public bool SetActive(bool value)
    {
        if (value) _ = StartAsync();
        else _ = StopAsync();
        return value;
    }

    private async Task AcceptLoopAsync(ListenerInfo server, CancellationToken cancellationToken)
    {
        if (server.ListenSocket is null) return;
        while (!cancellationToken.IsCancellationRequested)
        {
            Socket socket;
            try { socket = await server.ListenSocket.AcceptAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException ex)
            {
                Log(5, $"Accept error on port {server.Port}: {ex.SocketErrorCode}");
                continue;
            }

            try { AdmitSocket(socket, server.Client); }
            catch (Exception ex)
            {
                Log(5, $"HandleAcceptFinished Error: {ex.Message}");
                socket.Dispose();
            }
        }
    }

    private void AdmitSocket(Socket socket, ILoginGateServer? server)
    {
        if (server is { Active: false }) { socket.Dispose(); return; }
        if (UserManager.InUseBlock >= Math.Min(AcceptExSettings.MAX_GAME_USER, _maxLoginUser))
        {
            Log(5, "当前用户数太多");
            socket.Dispose();
            return;
        }
        var remote = (socket.RemoteEndPoint as IPEndPoint)?.Address;
        if (remote is not null && (_ipFilter?.IsBlockIP(remote) == true || _ipFilter?.IsBlockIPArea(remote) == true || _ipFilter?.OverConnectOfIP(remote) == true))
        {
            Log(5, $"Block IP: {remote}");
            socket.Dispose();
            return;
        }

        socket.NoDelay = true;
        var user = UserManager.AddUser(socket, server);
        if (user is null) { socket.Dispose(); return; }
        try
        {
            if (SendSocket is null || !SendSocket.AddLoginUser(user))
            {
                UserManager.DeleteUser(user);
                return;
            }
            UserManager.OnUserEnter?.Invoke(UserManager, user);
            if (RecvSocket is null || !RecvSocket.AddLoginUser(user))
            {
                UserManager.DeleteUser(user);
                return;
            }
            Log(7, $"用户登陆: {user.pszIPAddr}");
        }
        catch
        {
            UserManager.DeleteUser(user);
            throw;
        }
    }

    private void CloseListenSockets()
    {
        lock (_gate)
        {
            for (var i = 0; i < _servers.Count; i++)
            {
                var socket = _servers[i].ListenSocket;
                _servers[i] = _servers[i] with { ListenSocket = null };
                try { socket?.Dispose(); } catch (ObjectDisposedException) { }
            }
        }
    }

    private void Log(int level, string message)
    {
        if (_logger?.CheckLevel(level) == true) _logger.Add(message);
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        await StopAsync().ConfigureAwait(false);
        _lifetime.Dispose();
    }
}

/// <summary>
/// Per-user receive loop corresponding to TIOCPReader. It accumulates up to the
/// original 8 KiB receive capacity and lets the packet handler retain incomplete
/// packet tails between socket reads.
/// </summary>
public sealed class TIOCPReader : IAsyncDisposable
{
    private readonly ConcurrentDictionary<TUserObj, CancellationTokenSource> _reads = new();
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
    public TOnReadEvent? OnReadEvent { get; set; }
    public int CurrentUser => _reads.Count;

    public bool AddLoginUser(TUserObj user)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_reads.Count >= _maxUser || OnReadEvent is null) return false;
        // The source accept pipeline creates the send-side IOCP record before
        // any UserEnter callback can send the initial session seed. Keep the
        // managed reader/writer registration atomic at this boundary as well.
        if (!SendSocket.EnsureLoginUser(user)) return false;
        var cts = new CancellationTokenSource();
        if (!_reads.TryAdd(user, cts))
        {
            cts.Dispose();
            SendSocket.DeleteLoginUser(user);
            return false;
        }
        _ = ReceiveLoopAsync(user, cts);
        return true;
    }

    private async Task ReceiveLoopAsync(TUserObj user, CancellationTokenSource owner)
    {
        var buffer = new byte[AcceptExSettings.RECV_BUFFER_LEN];
        var buffered = 0;
        try
        {
            while (!owner.IsCancellationRequested)
            {
                if (buffered == buffer.Length) throw new IOException("Receive buffer exceeded 8 KiB without a complete packet.");
                var receiveLimit = Math.Min(AcceptExSettings.RECV_PACKET_LEN, buffer.Length - buffered);
                var received = await user.Socket.ReceiveAsync(buffer.AsMemory(buffered, receiveLimit), SocketFlags.None, owner.Token).ConfigureAwait(false);
                if (received == 0) break;
                buffered += received;

                var consumed = 0;
                var handler = OnReadEvent;
                if (handler is null || !handler(user, buffer.AsMemory(0, buffered), ref consumed)) break;
                if (consumed < 0 || consumed > buffered)
                    throw new InvalidDataException($"Read callback returned invalid consumed length {consumed} for {buffered} buffered bytes.");
                if (consumed > 0)
                {
                    buffered -= consumed;
                    if (buffered > 0) Buffer.BlockCopy(buffer, consumed, buffer, 0, buffered);
                }
            }
        }
        catch (OperationCanceledException) when (owner.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (owner.IsCancellationRequested) { }
        catch (SocketException) when (owner.IsCancellationRequested) { }
        catch (Exception ex)
        {
            // The worker catches per-operation errors and removes the affected user.
            _ = ex;
        }
        finally
        {
            _reads.TryRemove(new KeyValuePair<TUserObj, CancellationTokenSource>(user, owner));
            owner.Dispose();
            _userManager.DeleteUser(user);
        }
    }

    public void DeleteLoginUser(TUserObj user)
    {
        if (_reads.TryGetValue(user, out var cts)) cts.Cancel();
    }

    public void PollRecvSocket(ref uint wakeTime) { }

    public ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return ValueTask.CompletedTask;
        foreach (var cancellation in _reads.Values) cancellation.Cancel();
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Ordered per-user send queues corresponding to TIOCPWriter/TSendQueue. A single
/// consumer per socket handles partial sends and keeps packet order intact.
/// </summary>
public sealed class TIOCPWriter : IAsyncDisposable
{
    private sealed class SendQueue
    {
        public readonly Channel<byte[]> Channel = System.Threading.Channels.Channel.CreateUnbounded<byte[]>(
            new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
        public readonly CancellationTokenSource Cancellation = new();
        public Task? Pump;
    }

    private readonly ConcurrentDictionary<TUserObj, SendQueue> _queues = new();
    private readonly TUserManager _userManager;
    private readonly int _maxUser;
    private int _disposed;

    public TIOCPWriter(int maxUser, TUserManager userManager)
    {
        if (maxUser <= 0) throw new ArgumentOutOfRangeException(nameof(maxUser));
        _maxUser = maxUser;
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
    }

    public int CurrentUser => _queues.Count;
    public TOnBroadCastEvent? OnBroadcastEvent { get; set; }

    public bool AddLoginUser(TUserObj user)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_queues.Count >= _maxUser) return false;
        var queue = new SendQueue();
        if (!_queues.TryAdd(user, queue)) { queue.Cancellation.Dispose(); return false; }
        queue.Pump = SendPumpAsync(user, queue);
        return true;
    }

    /// <summary>Creates the source accept pipeline's send queue before UserEnter, or confirms it already exists.</summary>
    public bool EnsureLoginUser(TUserObj user)
    {
        if (_queues.ContainsKey(user)) return true;
        return AddLoginUser(user);
    }

    public bool SendData(TUserObj user, ReadOnlySpan<byte> buffer)
    {
        if (!_queues.TryGetValue(user, out var queue) || queue.Cancellation.IsCancellationRequested) return false;
        return queue.Channel.Writer.TryWrite(buffer.ToArray());
    }

    public void PostAllUserSend(ReadOnlySpan<byte> buffer)
    {
        var copy = buffer.ToArray();
        foreach (var user in _queues.Keys)
            if (_userManager.IsAvailayUser(user) && _queues.TryGetValue(user, out var queue))
                queue.Channel.Writer.TryWrite(copy.ToArray());
    }

    public void BroadUserMsg(int wParam, int lParam, TOnBroadCastEvent callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        foreach (var user in _queues.Keys) callback(user, wParam, lParam);
    }

    private async Task SendPumpAsync(TUserObj user, SendQueue queue)
    {
        try
        {
            await foreach (var packet in queue.Channel.Reader.ReadAllAsync(queue.Cancellation.Token).ConfigureAwait(false))
            {
                var sent = 0;
                while (sent < packet.Length)
                {
                    var count = await user.Socket.SendAsync(packet.AsMemory(sent), SocketFlags.None, queue.Cancellation.Token).ConfigureAwait(false);
                    if (count <= 0) throw new IOException("Socket closed while sending data.");
                    sent += count;
                }
            }
        }
        catch (OperationCanceledException) when (queue.Cancellation.IsCancellationRequested) { }
        catch (ObjectDisposedException) when (queue.Cancellation.IsCancellationRequested) { }
        catch (SocketException) when (queue.Cancellation.IsCancellationRequested) { }
        catch
        {
            _userManager.DeleteUser(user);
        }
        finally
        {
            queue.Cancellation.Dispose();
        }
    }

    public void DeleteLoginUser(TUserObj user)
    {
        if (!_queues.TryRemove(user, out var queue)) return;
        queue.Channel.Writer.TryComplete();
        queue.Cancellation.Cancel();
    }

    public void DeleteSocket(TUserObj user) => _userManager.DeleteUser(user);
    public void PollSendSocket(ref uint wakeTime) { }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        var pumps = new List<Task>();
        foreach (var user in _queues.Keys)
        {
            if (_queues.TryRemove(user, out var queue))
            {
                queue.Channel.Writer.TryComplete();
                queue.Cancellation.Cancel();
                if (queue.Pump is not null) pumps.Add(queue.Pump);
            }
        }
        try { await Task.WhenAll(pumps).ConfigureAwait(false); } catch (OperationCanceledException) { }
    }
}

/// <summary>
/// Lifecycle wrapper for the former blocking IOCP worker. Completion work is now
/// performed by the accepter's socket tasks, so this class only coordinates their
/// cancellation and offers an awaitable shutdown point.
/// </summary>
public sealed class TAcceptExWorkedThread : IAsyncDisposable
{
    private readonly TIOCPAccepter _accepter;
    private int _started;

    public TAcceptExWorkedThread(TIOCPWriter sendSocket, TIOCPReader recvSocket,
        TIOCPAccepter acceptExSocket, object? completionPort = null)
    {
        SendSocket = sendSocket;
        RecvSocket = recvSocket;
        _accepter = acceptExSocket ?? throw new ArgumentNullException(nameof(acceptExSocket));
        _ = completionPort; // Native completion-port handle is superseded by .NET async sockets.
    }

    public TIOCPWriter SendSocket { get; }
    public TIOCPReader RecvSocket { get; }

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;
        await _accepter.StartAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task CloseThreadAsync()
    {
        if (Interlocked.Exchange(ref _started, 0) == 0) return;
        await _accepter.StopAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync() => await CloseThreadAsync().ConfigureAwait(false);
}
