namespace GameOfGeeM2.CSharp.SelGate;

public delegate void TNotifyEvent(object sender);

/// <summary>Failure raised by the gateway server lifecycle adapter.</summary>
public sealed class EIOCPServer : IOException
{
    public EIOCPServer(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Host boundary for the worker-count/system callback used while the acceptor
/// initializes its completion port. The socket implementation underneath
/// TIOCPAccepter is the managed Windows IOCP implementation.
/// </summary>
public interface IIOCPServerPlatform
{
    int ProcessorCount { get; }
    void CleanupDelay(int milliseconds);
}

/// <summary>Host-owned view of one IOCP dispatch worker.</summary>
public interface IIOCPWorkerHandle : IDisposable { }

/// <summary>Creates the dispatch-worker adapters for the host runtime.</summary>
public interface IIOCPWorkerFactory
{
    IIOCPWorkerHandle Create(TIOCPWriter writer, TIOCPReader reader, TIOCPAccepter accepter, IntPtr completionPort);
}

/// <summary>Default platform hooks used by the standalone SelGate port.</summary>
public sealed class ManagedIOCPServerPlatform : IIOCPServerPlatform
{
    public int ProcessorCount => Environment.ProcessorCount;
    public void CleanupDelay(int milliseconds) => Thread.Sleep(milliseconds);
}

/// <summary>SelGate's Delphi-matched IP limits used when a host does not inject its live config.</summary>
internal sealed class DefaultIpAddrFilterSettings : IIpAddrFilterSettings
{
    public bool CheckNullSession => true;
    public int MaxConnectOfIp => 20;
    public bool CheckNewIdOfIp => true;
    public int CheckNewIdOfIpThreshold => 5;
}

/// <summary>Retains the original handler facade; socket loops are owned by TIOCPAccepter.</summary>
public sealed class ManagedIOCPWorkerFactory : IIOCPWorkerFactory
{
    private sealed class WorkerHandle : IIOCPWorkerHandle
    {
        // Keep the handler alive for the same lifetime as the Delphi worker slot.
        private TAcceptExWorkedThread? _worker;
        public WorkerHandle(TAcceptExWorkedThread worker) => _worker = worker;
        public void Dispose() => Interlocked.Exchange(ref _worker, null);
    }

    public IIOCPWorkerHandle Create(TIOCPWriter writer, TIOCPReader reader, TIOCPAccepter accepter, IntPtr completionPort)
        => new WorkerHandle(new TAcceptExWorkedThread(writer, reader, accepter, completionPort));
}

/// <summary>
/// Coordinates the SelGate socket/user pipeline. Windows managed Socket async
/// operations use IOCP internally; the application sees stable Reader/Writer/
/// Accepter services while native handles and completion keys stay behind them.
/// </summary>
public sealed class TIOCPServer : IDisposable, IAsyncDisposable
{
    private readonly IIOCPServerPlatform _platform;
    private readonly IIOCPWorkerFactory _workerFactory;
    private readonly List<IIOCPWorkerHandle> _workers = new();
    private TUserManager? _userList;
    private TIOCPReader? _recvSocket;
    private TIOCPWriter? _sendSocket;
    private TIOCPAccepter? _acceptExSocket;
    private int _threadCount;
    private int _isStarted;
    private int _gameServerCount;
    private int _readBytes;
    private int _writeBytes;
    private int _disposed;
    private bool _loadDefaultAddressLists;

    public TIOCPServer(IIOCPServerPlatform? platform = null, IIOCPWorkerFactory? workerFactory = null,
        IpAddrFilter? addressFilter = null)
    {
        _platform = platform ?? new ManagedIOCPServerPlatform();
        _workerFactory = workerFactory ?? new ManagedIOCPWorkerFactory();
        _loadDefaultAddressLists = addressFilter is null;
        CreateComponents(addressFilter ?? new IpAddrFilter(new DefaultIpAddrFilterSettings()));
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
    public int ThreadCount => _threadCount;

    private void CreateComponents(IpAddrFilter addressFilter)
    {
        var users = new TUserManager(AcceptExConstants.MAX_GAME_USER);
        var writer = new TIOCPWriter(AcceptExConstants.MAX_GAME_USER, users);
        var reader = new TIOCPReader(AcceptExConstants.MAX_GAME_USER, writer, users);
        var accepter = new TIOCPAccepter(AcceptExConstants.MAX_LOGIN_USER, users, addressFilter);
        accepter.SendSocket = writer;
        accepter.RecvSocket = reader;
        _userList = users;
        _sendSocket = writer;
        _recvSocket = reader;
        _acceptExSocket = accepter;
    }

    private void CompPortInit(object sender, IntPtr completionPort)
    {
        var accepter = AcceptExSocket;
        _threadCount = Math.Min(unchecked(_platform.ProcessorCount * 2 + 2), AcceptExConstants.MAX_WORK_THREAD);
        accepter.ThreadCount = _threadCount;
        for (var i = 0; i < _threadCount; i++)
            _workers.Add(_workerFactory.Create(Writer, Reader, accepter, completionPort));
        accepter.SendSocket = Writer;
        accepter.RecvSocket = Reader;
    }

    private void CompPortCleanup(object sender, IntPtr completionPort) => _platform.CleanupDelay(1);

    public void StartService()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (IsStarted) return;
        if (_acceptExSocket is null) throw new ObjectDisposedException(nameof(TIOCPServer));
        try
        {
            if (_loadDefaultAddressLists)
            {
                _acceptExSocket.AddressFilter!.LoadBlockIpList();
                _acceptExSocket.AddressFilter.LoadBlockIpAreaList();
                _loadDefaultAddressLists = false;
            }
            // Set before activation: if the acceptor starts and then throws, the
            // caller can still call StopService/Dispose to reclaim its resources.
            Interlocked.Exchange(ref _isStarted, 1);
            _acceptExSocket.OnInitCompPortFinished += CompPortInit;
            _acceptExSocket.OnCleanupComPortEnd += CompPortCleanup;
            _acceptExSocket.Active = true;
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
            if (_acceptExSocket is not null)
            {
                _acceptExSocket.Active = false;
                _acceptExSocket.OnInitCompPortFinished -= CompPortInit;
                _acceptExSocket.OnCleanupComPortEnd -= CompPortCleanup;
            }

            DisposeWorkers();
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

    private void DisposeWorkers()
    {
        List<Exception>? errors = null;
        foreach (var worker in _workers)
        {
            try { worker.Dispose(); }
            catch (Exception ex) { (errors ??= new()).Add(ex); }
        }
        _workers.Clear();
        _threadCount = 0;
        if (errors is not null) throw new AggregateException(errors);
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
                DisposeWorkers();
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

/// <summary>Port record for one configured upstream gateway.</summary>
public sealed record TGameInfo(int Port, TClientThread ClientThread);

/// <summary>Owns up to 32 upstream gateway connection workers.</summary>
public sealed class TGameServerManager : IDisposable
{
    private readonly List<TGameInfo> _gameList = new(AcceptExConstants.MAX_SERVER_COUNT);
    private readonly Func<TClientThread> _clientThreadFactory;
    private readonly Action<int> _delay;
    private int _disposed;

    public TGameServerManager(Func<TClientThread>? clientThreadFactory = null, Action<int>? delay = null)
    {
        _clientThreadFactory = clientThreadFactory ?? (() => new TClientThread());
        _delay = delay ?? Thread.Sleep;
    }

    public int GameServerCount => _gameList.Count;
    public TClientThread this[int index] => _gameList[index].ClientThread;
    public IReadOnlyList<TGameInfo> GameList => _gameList.AsReadOnly();

    public TClientThread? InitGameServer(int port, string ip)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (_gameList.Count >= AcceptExConstants.MAX_SERVER_COUNT) return null;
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

    public TClientThread? FindGameServer(int port) => _gameList.FirstOrDefault(item => item.Port == port)?.ClientThread;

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

/// <summary>Owns the single listener server and tracks configured listener ports.</summary>
public sealed class TIOCPManager : IDisposable, IAsyncDisposable
{
    private sealed class GameServerConnectionAdapter : IGameServerConnection
    {
        private readonly TClientThread _clientThread;
        public GameServerConnectionAdapter(TClientThread clientThread) => _clientThread = clientThread;
        public bool Active => _clientThread.Active;
    }

    private readonly TIOCPServer _iocpServer;
    private uint _count;
    private int _disposed;

    public TIOCPManager(TIOCPServer? server = null, IpAddrFilter? addressFilter = null)
        => _iocpServer = server ?? new TIOCPServer(addressFilter: addressFilter);

    public uint IOCPPortCount => _count;
    public TIOCPServer IOCPServer => _iocpServer;

    public TIOCPServer? InitServer(int port, TClientThread clientThread)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(clientThread);
        if (_count >= AcceptExConstants.MAX_SERVER_COUNT) return null;
        _iocpServer.AcceptExSocket.InitServer(port, new GameServerConnectionAdapter(clientThread));
        _count++;
        return _iocpServer;
    }

    /// <summary>Adds a listener using the exact connection identity placed on accepted users.</summary>
    public TIOCPServer? InitServer(int port, IGameServerConnection gameServer)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        ArgumentNullException.ThrowIfNull(gameServer);
        if (_count >= AcceptExConstants.MAX_SERVER_COUNT) return null;
        _iocpServer.AcceptExSocket.InitServer(port, gameServer);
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
