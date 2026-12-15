namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Adapts the staged upstream client worker to the connection contract consumed by
/// <see cref="TFrmMain"/>. The event payload is valid for the duration of the read callback.
/// </summary>
public sealed class ManagedSelGateGameServerConnection : ISelGateGameServerConnection
{
    private readonly TClientThread _client;
    private Action<ISelGateGameServerConnection, bool>? _connectedChanged;
    private Action<ISelGateGameServerConnection, ReadOnlyMemory<byte>>? _dataReceived;
    private Action<ISelGateGameServerConnection>? _closed;

    public ManagedSelGateGameServerConnection(TClientThread client)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _client.OnConnectEvent = (_, connected) => _connectedChanged?.Invoke(this, connected);
        _client.OnReadEvent = (_, buffer, length) =>
        {
            int count = (int)Math.Min((uint)buffer.Length, length);
            _dataReceived?.Invoke(this, new ReadOnlyMemory<byte>(buffer, 0, count));
        };
        _client.OnCloseEvent = _ => _closed?.Invoke(this);
    }

    internal TClientThread ClientThread => _client;
    public bool Active { get => _client.Active; set => _client.Active = value; }
    bool IGameServerConnection.Active => Active;
    public int Position { get => _client.Position; set => _client.Position = value; }
    public string ServerIP => _client.ServerIP;
    public int ServerPort => _client.ServerPort;
    public SelGateConnectionStatus ConnectionStatus => _client.ThreadStatus switch
    {
        TSockThreadStutas.stConnected => SelGateConnectionStatus.Connected,
        TSockThreadStutas.stTimeOut => SelGateConnectionStatus.TimedOut,
        _ => SelGateConnectionStatus.Connecting
    };
    public uint KeepAliveTick { get => _client.m_dwKeepAliveTick; set => _client.m_dwKeepAliveTick = value; }

    public event Action<ISelGateGameServerConnection, bool>? ConnectedChanged
    {
        add => _connectedChanged += value;
        remove => _connectedChanged -= value;
    }

    public event Action<ISelGateGameServerConnection, ReadOnlyMemory<byte>>? DataReceived
    {
        add => _dataReceived += value;
        remove => _dataReceived -= value;
    }

    public event Action<ISelGateGameServerConnection>? Closed
    {
        add => _closed += value;
        remove => _closed -= value;
    }

    public void SendBuffer(ReadOnlySpan<byte> bytes) => _client.SendBuffer(bytes);
    public void ReaderDone(int consumedBytes)
    {
        if (consumedBytes < 0) throw new ArgumentOutOfRangeException(nameof(consumedBytes));
        _client.ReaderDone(checked((uint)consumedBytes));
    }

    public long TakeSentBytes()
    {
        // Delphi's timer reads each DWORD counter and then resets it for the next interval.
        uint value = _client.m_dwSendBytes;
        _client.m_dwSendBytes = 0;
        return value;
    }

    public long TakeReceivedBytes()
    {
        uint value = _client.m_dwRecvBytes;
        _client.m_dwRecvBytes = 0;
        return value;
    }
}

/// <summary>Maps the Delphi-shaped application manager contract to the staged client owner.</summary>
public sealed class ManagedSelGateGameServerManager : ISelGateGameServerManager, IDisposable
{
    private readonly TGameServerManager _manager;
    private readonly Dictionary<TClientThread, ManagedSelGateGameServerConnection> _connections = new();

    public ManagedSelGateGameServerManager(TGameServerManager? manager = null)
        => _manager = manager ?? new TGameServerManager();

    public ISelGateGameServerConnection InitGameServer(int port, string address)
    {
        TClientThread client = _manager.InitGameServer(port, address)
            ?? throw new InvalidOperationException("The configured game-server limit has been reached.");
        var connection = new ManagedSelGateGameServerConnection(client);
        _connections.Add(client, connection);
        return connection;
    }

    public void CloseAllGameServers() => _manager.CloseAllGameServer();

    public void Dispose()
    {
        _connections.Clear();
        _manager.Dispose();
    }
}

/// <summary>Exposes the staged IOCP components through the application stack contract.</summary>
public sealed class ManagedSelGateServerStack : ISelGateServerStack
{
    private readonly TIOCPServer _server;

    public ManagedSelGateServerStack(TIOCPServer server)
        => _server = server ?? throw new ArgumentNullException(nameof(server));

    public TUserManager UserManager => _server.UserManager;
    public TIOCPReader Reader => _server.Reader;
    public TIOCPWriter Writer => _server.Writer;
    public TIOCPAccepter Accepter => _server.AcceptExSocket;
}

/// <summary>Maps configured gateway listeners to the same TIOCPServer exposed by the stack.</summary>
public sealed class ManagedSelGateRunServerManager : ISelGateRunServerManager, IDisposable
{
    private readonly TIOCPManager _manager;

    public ManagedSelGateRunServerManager(TIOCPManager? manager = null)
        => _manager = manager ?? new TIOCPManager();

    public TIOCPManager Manager => _manager;
    public ManagedSelGateServerStack ServerStack => new(_manager.IOCPServer);

    public void InitServer(int gatePort, ISelGateGameServerConnection client)
    {
        if (client is not ManagedSelGateGameServerConnection managed)
            throw new ArgumentException("The listener manager requires a connection created by ManagedSelGateGameServerManager.", nameof(client));

        if (_manager.InitServer(gatePort, managed) is null)
            throw new InvalidOperationException("The configured listener limit has been reached.");
    }

    public void Dispose() => _manager.Dispose();
}

/// <summary>
/// A reusable transport-side composition for SelGate's main form. It supplies managers and
/// the server stack only; configuration, logging, session behavior, process messages, and
/// dialogs remain the responsibility of an application-specific <see cref="ISelGateRuntime"/>.
/// </summary>
public sealed class ManagedSelGateServerComposition : IDisposable
{
    private bool _disposed;

    public ManagedSelGateGameServerManager GameServerManager { get; }
    public ManagedSelGateRunServerManager RunServerManager { get; }
    public ManagedSelGateServerStack ServerStack => RunServerManager.ServerStack;

    public ManagedSelGateServerComposition(
        TGameServerManager? gameServerManager = null,
        TIOCPServer? server = null,
        IpAddrFilter? addressFilter = null)
    {
        GameServerManager = new ManagedSelGateGameServerManager(gameServerManager);
        RunServerManager = new ManagedSelGateRunServerManager(new TIOCPManager(server, addressFilter));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try { GameServerManager.CloseAllGameServers(); }
        finally
        {
            try { RunServerManager.Dispose(); }
            finally { GameServerManager.Dispose(); }
        }
    }
}
