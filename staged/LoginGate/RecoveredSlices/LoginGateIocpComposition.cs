namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Composes the two LoginGate server lists that were owned by the Delphi main form.
/// The adapter deliberately keeps socket callbacks as injected delegates: this lets
/// the WinForms host connect <see cref="AppMain"/> without duplicating the IOCP
/// ownership and without opening a listener during construction.
/// </summary>
public sealed class LoginGateIocpComposition : IDisposable
{
    private readonly TGameServerManager _gameServers;
    private readonly TIOCPManager _gateServers;
    private readonly List<GatewayBinding> _bindings = new();
    private readonly Action<int> _delay;
    private int _started;
    private int _disposed;

    public LoginGateIocpComposition(
        ILoginGateClientThreadHost clientHost,
        TIOCPManager? gateServers = null,
        Action<int>? delay = null)
    {
        ArgumentNullException.ThrowIfNull(clientHost);
        _delay = delay ?? Thread.Sleep;
        _gameServers = new TGameServerManager(() => new TClientThread(clientHost), _delay);
        _gateServers = gateServers ?? new TIOCPManager();
    }

    public TGameServerManager GameServers => _gameServers;
    public TIOCPManager GateServers => _gateServers;
    public int GatewayCount => _bindings.Count;
    public bool IsStarted => Volatile.Read(ref _started) != 0;

    /// <summary>Assigns the application callbacks before listeners are started.</summary>
    public void ConfigureReader(TOnReadEvent? read, TOnUserEvent? enter = null, TOnUserEvent? leave = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        _gateServers.IOCPServer.Reader.OnReadEvent = read;
        _gateServers.IOCPServer.UserManager.OnUserEnter = enter;
        _gateServers.IOCPServer.UserManager.OnUserLeave = leave;
    }

    /// <summary>
    /// Adds one Delphi <c>GameGateList</c> row.  The game connection is configured
    /// before the listening port is registered, matching InitIOCPServer's order.
    /// </summary>
    public TClientThread AddGateway(int gatePort, int serverPort, string serverAddress,
        Action<TClientThread, ReadOnlyMemory<byte>, int>? onRead = null,
        Action<TClientThread>? onClose = null,
        Action<TClientThread, bool>? onConnect = null)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (IsStarted) throw new InvalidOperationException("Cannot add a LoginGate listener after startup.");
        ArgumentException.ThrowIfNullOrEmpty(serverAddress);
        var client = _gameServers.InitGameServer(serverPort, serverAddress)
            ?? throw new InvalidOperationException("打开端口数目超过限制...");
        client.m_nPos = _bindings.Count + 1;
        client.OnReadEvent = onRead;
        client.OnCloseEvent = onClose;
        client.OnConnectEvent = onConnect;
        try
        {
            var server = _gateServers.InitServer(gatePort, client)
                ?? throw new InvalidOperationException("打开端口数目超过限制...");
            _bindings.Add(new GatewayBinding(gatePort, client));
            client.Active = true;
            return client;
        }
        catch
        {
            client.Active = false;
            throw;
        }
    }

    public void Start()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
        if (IsStarted) return;
        if (_bindings.Count == 0) throw new InvalidOperationException("监听端口数量不能少于1个");
        _gateServers.IOCPServer.StartService();
        Interlocked.Exchange(ref _started, 1);
    }

    public void Stop()
    {
        if (!IsStarted) return;
        _gameServers.CloseAllGameServer();
        // Delphi waits after disconnecting upstream game servers before tearing down the listener.
        _delay(80);
        _gateServers.IOCPServer.StopService();
        // Preserve the short grace period before the game-server list is released by Dispose.
        _delay(20);
        Interlocked.Exchange(ref _started, 0);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { Stop(); }
        finally
        {
            _gateServers.Dispose();
            _gameServers.Dispose();
            _bindings.Clear();
        }
    }

    private sealed record GatewayBinding(int GatePort, TClientThread Client);
}
