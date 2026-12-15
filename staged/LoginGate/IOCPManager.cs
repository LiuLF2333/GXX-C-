using System.Net;

namespace GameOfGeeM2.CSharp.LoginGate;

public delegate void TNotifyEvent(object sender);

/// <summary>Failure raised while opening or closing the LoginGate listener service.</summary>
public sealed class EIOCPServer : IOException
{
    public EIOCPServer(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Coordinates the LoginGate user, reader, writer and listener services.
/// .NET Socket async operations own their IOCP workers; ThreadCount and the
/// completion lifecycle callbacks remain available for callers that used the
/// corresponding Delphi properties.
/// </summary>
public sealed class TIOCPServer : IDisposable, IAsyncDisposable
{
    private TUserManager? _userList;
    private TIOCPReader? _recvSocket;
    private TIOCPWriter? _sendSocket;
    private TIOCPAccepter? _acceptExSocket;
    private int _isStarted;
    private int _gameServerCount;
    private int _readBytes;
    private int _writeBytes;
    private int _threadCount;
    private int _disposed;
    private readonly int _processorCount;
    private readonly Action<int> _cleanupDelay;

    public TIOCPServer(int? processorCount = null, Action<int>? cleanupDelay = null,
        ILoginGateAddressFilter? addressFilter = null, ILoginGateLogger? logger = null)
    {
        _processorCount = processorCount ?? Environment.ProcessorCount;
        _cleanupDelay = cleanupDelay ?? Thread.Sleep;
        CreateComponents(addressFilter, logger);
    }

    public bool IsStarted => Volatile.Read(ref _isStarted) != 0;
    public int GameServerCount
    {
        get => Volatile.Read(ref _gameServerCount);
        set
        {
            if (IsStarted) return;
            Interlocked.Exchange(ref _gameServerCount, value);
        }
    }
    public int ReadBytes { get => Volatile.Read(ref _readBytes); set => Interlocked.Exchange(ref _readBytes, value); }
    public int WriteBytes { get => Volatile.Read(ref _writeBytes); set => Interlocked.Exchange(ref _writeBytes, value); }
    public event TNotifyEvent? OnStartEvent;
    public event TNotifyEvent? OnStopEvent;
    public TIOCPReader Reader => _recvSocket ?? throw new ObjectDisposedException(nameof(TIOCPServer));
    public TIOCPWriter Writer => _sendSocket ?? throw new ObjectDisposedException(nameof(TIOCPServer));
    public TIOCPAccepter AcceptExSocket => _acceptExSocket ?? throw new ObjectDisposedException(nameof(TIOCPServer));
    public TUserManager UserManager => _userList ?? throw new ObjectDisposedException(nameof(TIOCPServer));
    public int ThreadCount => Volatile.Read(ref _threadCount);

    private void CreateComponents(ILoginGateAddressFilter? addressFilter, ILoginGateLogger? logger)
    {
        var users = new TUserManager(AcceptExSettings.MAX_GAME_USER);
        var writer = new TIOCPWriter(AcceptExSettings.MAX_GAME_USER, users);
        var reader = new TIOCPReader(AcceptExSettings.MAX_GAME_USER, writer, users);
        var accepter = new TIOCPAccepter(AcceptExSettings.MAX_LOGIN_USER, users, addressFilter, logger)
        {
            SendSocket = writer,
            RecvSocket = reader,
            OnInitCompPortFinished = CompPortInit,
            OnCleanupComPortEnd = CompPortCleanup
        };
        users.Reader = reader;
        users.Writer = writer;
        _userList = users;
        _sendSocket = writer;
        _recvSocket = reader;
        _acceptExSocket = accepter;
    }

    private void CompPortInit(object sender, object? completionPort)
    {
        _ = sender;
        _ = completionPort; // No native completion-port handle in the managed acceptor.
        var count = unchecked(_processorCount * 2 + 2);
        _threadCount = Math.Min(count, AcceptExSettings.MAX_WORK_THREAD);
        AcceptExSocket.ThreadCount = _threadCount;
        // TIOCPAccepter starts its asynchronous accept loops itself. Creating
        // Delphi's blocking worker wrappers here would start/stop that same
        // acceptor repeatedly, so the managed socket runtime owns these workers.
    }

    private void CompPortCleanup(object sender, object? completionPort)
    {
        _ = sender;
        _ = completionPort;
        _cleanupDelay(1);
    }

    public void StartService()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (IsStarted) return;
        try
        {
            // Match the Delphi lifecycle: mark started before activation so a
            // partial start can still be reclaimed through StopService.
            Interlocked.Exchange(ref _isStarted, 1);
            // StartAsync reaches its configured accept loops after an async yield.
            // Run it away from a WinForms synchronization context so this legacy
            // synchronous API cannot deadlock while waiting for that yield.
            Task.Run(() => AcceptExSocket.StartAsync()).GetAwaiter().GetResult();
            OnStartEvent?.Invoke(this);
        }
        catch (Exception ex)
        {
            throw new EIOCPServer($"打开服务失败：{ex.Message}...", ex);
        }
    }

    public void StopService()
    {
        if (!IsStarted) return;
        try
        {
            Task.Run(() => AcceptExSocket.StopAsync()).GetAwaiter().GetResult();
            Interlocked.Exchange(ref _threadCount, 0);
            DisposeComponent(ref _acceptExSocket);
            DisposeComponent(ref _sendSocket);
            DisposeComponent(ref _recvSocket);
            OnStopEvent?.Invoke(this);
            DisposeComponent(ref _userList);
            Interlocked.Exchange(ref _isStarted, 0);
        }
        catch (Exception ex)
        {
            throw new EIOCPServer($"关闭服务失败，错误消息为：{ex.Message}...", ex);
        }
    }

    private static void DisposeComponent<T>(ref T? component) where T : class
    {
        var value = component;
        component = null;
        if (value is null) return;
        switch (value)
        {
            case IAsyncDisposable asyncDisposable:
                asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
                break;
            case IDisposable disposable:
                disposable.Dispose();
                break;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try
        {
            if (IsStarted) StopService();
            else
            {
                Interlocked.Exchange(ref _threadCount, 0);
                DisposeComponent(ref _acceptExSocket);
                DisposeComponent(ref _sendSocket);
                DisposeComponent(ref _recvSocket);
                DisposeComponent(ref _userList);
            }
        }
        catch
        {
            Interlocked.Exchange(ref _disposed, 0);
            throw;
        }
    }

    public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
}

/// <summary>One configured upstream game-server connection.</summary>
public sealed record TGameInfo(int Port, TClientThread ClientThread);

/// <summary>Owns the fixed-capacity list of upstream game-server threads.</summary>
public sealed class TGameServerManager : IDisposable
{
    private readonly List<TGameInfo> _gameList = new(AcceptExSettings.MAX_SERVER_COUNT);
    private readonly Func<TClientThread> _clientThreadFactory;
    private readonly Action<int> _delay;
    private int _disposed;

    /// <param name="clientThreadFactory">Creates a LoginGate client thread with its host callbacks attached.</param>
    public TGameServerManager(Func<TClientThread> clientThreadFactory, Action<int>? delay = null)
    {
        _clientThreadFactory = clientThreadFactory ?? throw new ArgumentNullException(nameof(clientThreadFactory));
        _delay = delay ?? Thread.Sleep;
    }

    public int GameServerCount => _gameList.Count;
    public TClientThread this[int index] => _gameList[index].ClientThread;
    public IReadOnlyList<TGameInfo> GameList => _gameList.AsReadOnly();

    public TClientThread? InitGameServer(int port, string ip)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_gameList.Count >= AcceptExSettings.MAX_SERVER_COUNT) return null;
        var client = _clientThreadFactory();
        try
        {
            client.ServerPort = port;
            client.ServerIP = ip;
            _gameList.Add(new TGameInfo(port, client));
            return client;
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public TClientThread? FindGameServer(int port) =>
        _gameList.FirstOrDefault(item => item.Port == port)?.ClientThread;

    public void CloseAllGameServer()
    {
        foreach (var game in _gameList)
        {
            game.ClientThread.DisconnectReConnect = false;
            game.ClientThread.OnCloseEvent = null;
            game.ClientThread.Active = false;
            _delay(50);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        foreach (var game in _gameList) game.ClientThread.Dispose();
        _gameList.Clear();
    }
}

/// <summary>Maps a LoginGate upstream client to the listener's server-active contract.</summary>
public sealed class LoginGateClientServerAdapter : ILoginGateServer, IGameServerConnection, ILoginGateSessionServer, ILoginGateKeepAliveServer
{
    private readonly TClientThread _clientThread;
    public LoginGateClientServerAdapter(TClientThread clientThread) =>
        _clientThread = clientThread ?? throw new ArgumentNullException(nameof(clientThread));
    public TClientThread ClientThread => _clientThread;
    public bool Active { get => _clientThread.Active; set => _clientThread.Active = value; }
    public string ServerIp => _clientThread.ServerIP;
    public int ServerPort => _clientThread.ServerPort;
    public uint KeepAliveTick { get => _clientThread.m_dwKeepAliveTick; set => _clientThread.m_dwKeepAliveTick = value; }
    public bool KeepAliveEnabled => _clientThread.m_fKeepAlive;
    bool IGameServerConnection.Active => _clientThread.Active;
    public void SetSocketStatus(ClientSocketThreadStatus status) => _clientThread.SetHostSocketStatus(status);
    public void SendBuffer(ReadOnlyMemory<byte> buffer) => _clientThread.SendBuffer(buffer.Span);
    public void SendBuffer(ReadOnlySpan<byte> buffer) => _clientThread.SendBuffer(buffer);
}

/// <summary>Owns the listener and limits configured gate ports to the Delphi maximum of 32.</summary>
public sealed class TIOCPManager : IDisposable, IAsyncDisposable
{
    private readonly TIOCPServer _iocpServer;
    private uint _count;
    private int _disposed;

    public TIOCPManager(TIOCPServer? server = null) => _iocpServer = server ?? new TIOCPServer();
    public uint IOCPPortCount => _count;
    public TIOCPServer IOCPServer => _iocpServer;

    public TIOCPServer? InitServer(int port, TClientThread clientThread)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(clientThread);
        if (_count >= AcceptExSettings.MAX_SERVER_COUNT) return null;
        _iocpServer.AcceptExSocket.InitServer(port, new LoginGateClientServerAdapter(clientThread));
        _count++;
        return _iocpServer;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _iocpServer.Dispose();
    }

    public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
}
