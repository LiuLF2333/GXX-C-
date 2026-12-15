using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.LoginGate;

namespace GameOfGeeM2.CSharp.LoginGate.App;

/// <summary>
/// In-process LoginGate composition for local operation and integration testing.
/// It uses the migrated INI, filter, session, framing, IOCP and upstream socket
/// implementations; configuration and protocol keys are read from the user's files.
/// </summary>
public sealed class LocalLoginGateHost : ILoginGateHost, ILoginGateSessionHost,
    ILoginGateClientThreadHost, ILoginGateCommHost, ILoginGateLogger
{
    private readonly LoginGateConfigurationHostAdapter _configurationHost;
    private readonly ConcurrentDictionary<int, LoginGateSessionAdapter> _sessions = new();
    private readonly ConcurrentDictionary<TClientThread, LoginGateClientServerAdapter> _servers = new();
    private readonly System.Windows.Forms.Timer _startTimer = new();
    private readonly System.Windows.Forms.Timer _statusTimer = new();
    private readonly System.Windows.Forms.Timer _keepAliveTimer = new();
    private AppMain? _form;
    private ILoginGateCallbacks? _callbacks;
    private TProcMsgThread? _sessionTimer;
    private TGameServerManager? _gameServers;
    private TIOCPManager? _runServers;
    private TLogMgr? _logManager;
    private int _disposed;

    public LocalLoginGateHost(string configFile)
    {
        ArgumentException.ThrowIfNullOrEmpty(configFile);
        _configurationHost = LoginGateConfigurationHostAdapter.OpenDefault(configFile,
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configFile))!, "BlockIPList.txt"),
            Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configFile))!, "BlockIPAreaList.txt"));
        _startTimer.Tick += (_, _) =>
        {
            _startTimer.Stop();
            try { StartService(); }
            catch (Exception ex) { Log("服务启动失败: " + ex.GetBaseException().Message); StopService(); }
        };
        _statusTimer.Tick += (_, _) => FuncForComm.ShowThreadInfo(this);
        _keepAliveTimer.Tick += (_, _) => FuncForComm.KeepAlive(this);
    }

    private TConfigMgr Config => _configurationHost.Configuration;
    private TProcMsgThread Proc => _sessionTimer ?? throw new InvalidOperationException("LoginGate session timer is not initialized.");
    private TIOCPServer? Iocp => _runServers?.IOCPServer;

    public IReadOnlyList<string> StartupArguments { get; set; } = Array.Empty<string>();
    public long GameCenterWindowHandle { get; set; }
    public bool CanClose { get; private set; }
    public bool ServiceStarted { get; set; }
    public string ConfigurationTitle => Config.m_szTitle;
    public string ProgramName => "GameOfGeeM2 LoginGate";
    public string ProgramVersion => typeof(LocalLoginGateHost).Assembly.GetName().Version?.ToString() ?? "1.0";
    public string RegistrationText => "";
    public int DefBlockSize => 22;
    public int MaximumClientPacketCount => Config.m_nMaxClientPacketCount;
    public LoginGateText Text
    {
        get
        {
            var gate = Config.GetGate(1);
            string status = _servers.Values.FirstOrDefault()?.ClientThread.m_tSockThreadStutas switch
            {
                ClientSocketThreadStatus.Connecting => "连接中..",
                ClientSocketThreadStatus.Connected => "已连接",
                ClientSocketThreadStatus.TimedOut => "超时",
                _ => "未启动"
            };
            return new LoginGateText(gate.sServerAdress, gate.nGatePort.ToString(CultureInfo.InvariantCulture),
                status, $"{Iocp?.UserManager.InUseBlock ?? 0} 在线");
        }
    }
    public ILoginGateProtocol Protocol { get; } = new LoginGateProtocol();
    public int MaxClientPacketSize => Math.Max(1, Config.m_nNomClientPacketSize);
    public bool DefenceAgainstHttpPackets => Config.m_fDefenceCCPacket;
    public bool DenyAllClients => false;
    public bool CheckClientVersion => Config.m_boCheckVersion;
    public string ClientSoftVersion => Config.m_sClientSoftVer;
    public uint ProtocolKey1 => 0x801B0D01u;
    public uint ProtocolKey2 => 0x5DAE409Fu;
    public uint ProtocolKey3 => 0;
    public bool IsVersionOneBuild => false;
    public ILoginGateLogger Logger => this;
    public Encoding LegacyEncoding
    {
        get
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252,
                EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
    }

    bool ILoginGateCommHost.RunServerListAvailable => _runServers is not null;
    int ILoginGateCommHost.ClientTimeoutMilliseconds => Math.Max(10_000, Config.m_nClientTimeOutTime);
    string ILoginGateCommHost.ConfiguredTitle => Config.m_szTitle;
    IReadOnlyList<ILoginGateKeepAliveServer> ILoginGateCommHost.GameServers =>
        _servers.Values.Cast<ILoginGateKeepAliveServer>().ToArray();
    bool ILoginGateCommHost.AccepterActive => Iocp?.AcceptExSocket.Active == true;
    int ILoginGateCommHost.InUseBlock => Iocp?.UserManager.InUseBlock ?? 0;
    int ILoginGateCommHost.MaxInUseBlock => Iocp?.UserManager.MaxInUseBlock ?? 0;
    IReadOnlyList<TClientThread> ILoginGateCommHost.SocketClients => _gameServers?.GameList.Select(x => x.ClientThread).ToArray() ?? Array.Empty<TClientThread>();

    public void Initialize(ILoginGateCallbacks callbacks, IntPtr windowHandle)
    {
        ThrowIfDisposed();
        _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
        _form = callbacks as AppMain ?? throw new ArgumentException("The local host requires the staged LoginGate main form.", nameof(callbacks));
        TSessionObj.mainhwnd = windowHandle;
        _sessionTimer?.Dispose();
        _sessionTimer = new TProcMsgThread(this) { Enabled = false };
        FuncForComm.g_ProcMsgThread = _sessionTimer;
        FuncForComm.g_CurrIPaddrList ??= new TAddressListEx();
        var logControl = _form.Controls.OfType<RichTextBox>().FirstOrDefault();
        _logManager = logControl is null ? null : new TLogMgr(new UiLogHost(_form, logControl, () => Config.m_nShowLogLevel));
    }

    public void InitializeIocp(ILoginGateCallbacks callbacks)
    {
        ThrowIfDisposed();
        if (!ReferenceEquals(callbacks, _callbacks)) throw new InvalidOperationException("LoginGate callback owner changed after initialization.");
        if (Config.m_nGateCount <= 0) throw new InvalidDataException("LoginGate configuration must contain at least one gateway.");

        _runServers ??= new TIOCPManager(new TIOCPServer(addressFilter: _configurationHost.AddressFilter, logger: this));
        _gameServers ??= new TGameServerManager(() => new TClientThread(this));
        _servers.Clear();
        var server = _runServers.IOCPServer;
        server.Reader.OnReadEvent = ReadClient;
        server.UserManager.OnUserEnter = (_, user) => callbacks.UserEnterEvent(GetOrCreateSession(user));
        server.UserManager.OnUserLeave = (_, user) => callbacks.UserLeaveEvent(GetOrCreateSession(user));

        for (int i = 1; i <= Config.m_nGateCount; i++)
        {
            TGameGateList gate = Config.GetGate(i);
            TClientThread client = _gameServers.InitGameServer(gate.nServerPort, gate.sServerAdress)
                ?? throw new InvalidOperationException("LoginGate upstream server count exceeds the source limit.");
            client.m_nPos = i;
            client.OnReadEvent = (source, buffer, _) => callbacks.CltOnRead(GetServer(source), buffer);
            client.OnCloseEvent = source => callbacks.CltOnClose(GetServer(source));
            client.OnConnectEvent = (source, connected) => ClientConnected(source, connected);
            _ = _runServers.InitServer(gate.nGatePort, client)
                ?? throw new InvalidOperationException("LoginGate listener count exceeds the source limit.");
            var route = server.AcceptExSocket.ServerInfo.Single(entry => entry.Port == gate.nGatePort).Client
                as LoginGateClientServerAdapter
                ?? throw new InvalidOperationException("LoginGate listener did not retain its configured upstream server.");
            _servers[client] = route;
            client.Active = true;
        }

        server.StartService();
    }

    private bool ReadClient(TUserObj user, ReadOnlyMemory<byte> buffer, ref int consumed)
    {
        var callbacks = _callbacks ?? throw new InvalidOperationException("LoginGate callbacks are not initialized.");
        ILoginGateSession session = GetOrCreateSession(user);
        int length = buffer.Length;
        bool succeed = true;
        callbacks.UserReadBuffer(session, buffer, ref length, ref succeed);
        consumed = length;
        return succeed;
    }

    private LoginGateSessionAdapter GetOrCreateSession(TUserObj user)
    {
        if (user.tData is LoginGateSessionAdapter existing) return existing;
        var gate = user.GameServ as LoginGateClientServerAdapter
            ?? throw new InvalidOperationException("Accepted LoginGate user has no upstream game-server binding.");
        var session = new LoginGateSessionAdapter(new TSessionObj(this, user, user.UserManager?.Writer), user)
        {
            GameServer = gate
        };
        user.tData = session;
        _sessions[unchecked((int)user.Socket.Handle.ToInt64())] = session;
        return session;
    }

    private LoginGateClientServerAdapter GetServer(TClientThread client) =>
        _servers.TryGetValue(client, out var server) ? server :
            throw new InvalidOperationException("LoginGate upstream connection is not registered.");

    public void NotifyGameCenterFormHandle(IntPtr windowHandle)
    {
        if (GameCenterWindowHandle == 0) return;
        Misc.SendGameCenterMsg(new GameCenterRuntime(this), 1000, windowHandle.ToInt64().ToString(CultureInfo.InvariantCulture));
    }

    public void ScheduleStartServiceTimer(int intervalMilliseconds)
    {
        _startTimer.Interval = Math.Max(1, intervalMilliseconds);
        _startTimer.Start();
    }

    public void LoadBlockedIpList() => _configurationHost.LoadBlockedIpList();
    public void LoadBlockedIpAreaList() => _configurationHost.LoadBlockedIpAreaList();
    public void ReloadConfiguration() => _configurationHost.LoadConfiguration();
    public void StartService() => FuncForComm.StartService(this);
    public void StopService() => FuncForComm.StopService(this);
    public void ShowConfigurationDialog(bool ipFilter, IWin32Window owner) => _configurationHost.ShowConfigurationDialog(ipFilter, owner);

    public void Log(string message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (_logManager is null || _form is null) return;
        try
        {
            if (_form.IsDisposed) return;
            if (_form.InvokeRequired) _form.BeginInvoke(new Action(() => _logManager?.Add(message)));
            else _logManager.Add(message);
        }
        catch (InvalidOperationException) { }
    }

    public bool CheckLevel(int level) => Config.m_nShowLogLevel >= level;
    public void Add(string message) => Log(message);
    public void LogVerbose(string message) => Log(8, message);
    public bool IsLogEnabled(int level) => CheckLevel(level);
    public void Log(int level, string message) { if (CheckLevel(level)) Log(message); }
    public void ClientConnected(TClientThread client, bool connected)
    {
        var route = GetServer(client);
        if (connected) route.KeepAliveTick = unchecked((uint)Environment.TickCount);
        Log(3, $"({client.m_nPos}) {(connected ? "已连接" : "连接断开")}: {client.ServerIP}:{client.ServerPort}");
    }
    public void ClientClosed(TClientThread client) { }
    public void SetSocketStatus(TClientThread client, ClientSocketThreadStatus status) => Log(7, $"{client.ServerIP}:{client.ServerPort}: {status}");

    public ILoginGateSession? GetSession(int socketId) => _sessions.TryGetValue(socketId, out var session) ? session : null;
    public ILoginGateSession GetOrCreateSession(ILoginGateUser user) => user is LoginGateSessionAdapter adapter
        ? adapter : throw new ArgumentException("LoginGate user must be the staged session adapter.", nameof(user));
    public void DisconnectClient(ILoginGateSession session)
    {
        if (session is LoginGateSessionAdapter adapter) adapter.User.UserManager?.Writer?.DeleteSocket(adapter.User);
    }
    public void ServerReaderDone(IGameServerConnection connection, int consumedBytes)
    {
        if (connection is not LoginGateClientServerAdapter adapter) throw new ArgumentException("Unknown upstream socket.", nameof(connection));
        adapter.ClientThread.ReaderDone(unchecked((uint)Math.Max(0, consumedBytes)));
    }
    public void BroadcastClientClosed(IGameServerConnection connection, Action<ILoginGateSession, IGameServerConnection> callback)
    {
        foreach (LoginGateSessionAdapter session in _sessions.Values)
            if (ReferenceEquals(session.GameServer, connection)) callback(session, connection);
    }
    public void KickUser(string ipAddress)
    {
        if (!IPAddress.TryParse(ipAddress, out var address)) return;
        foreach (TUserObj user in Iocp?.UserManager.Users ?? Array.Empty<TUserObj>())
            if (IPAddress.TryParse(user.pszIPAddr, out var remote) && remote.Equals(address))
                user.UserManager?.Writer?.DeleteSocket(user);
    }
    public void OnVerifyTimer() { }
    public void HandleGameCenterCopyData(IntPtr wParam, IntPtr lParam)
    {
        int identifier = unchecked((int)((wParam.ToInt64() >> 16) & 0xFFFF));
        if (identifier == 2000 && ServiceStarted)
        {
            StopService();
            CanClose = true;
            if (_form is { IsDisposed: false }) _form.BeginInvoke(new Action(_form.Close));
        }
    }

    public void KickUser(int address) => KickUser(FormatNativeIpv4(address));
    public void DeleteConnectOfIP(int address) => _configurationHost.AddressFilter.DeleteConnectOfIP(IPAddress.Parse(FormatNativeIpv4(address)));
    public byte[] DecryptClientBody(ReadOnlySpan<byte> ciphertext, string password) => UnitDes.DecryptDes(ciphertext, password);
    public void AddSession(TSessionObj session) => Proc.AddSession(session);
    public void DeleteSession(TSessionObj session)
    {
        Proc.DelSession(session);
        if (session.m_pUserOBJ is { } user) _sessions.TryRemove(unchecked((int)user.Socket.Handle.ToInt64()), out _);
    }
    public void ClearPendingSends(TSessionObj session)
    {
        if (session.m_pUserOBJ is { } user) user.UserManager?.Writer?.DeleteLoginUser(user);
    }
    public void DelayClose(TSessionObj session, uint delayMilliseconds) { _ = session; _ = delayMilliseconds; }

    public void SendStartNowMessage() => SendGameCenter(1001, "正在启动服务器...");
    public void SendStartSuccessMessage() => SendGameCenter(1002, "服务器启动完成...");
    public void LoadConfig() => _configurationHost.LoadConfiguration();
    public void ClearConnectOfIp() => _configurationHost.AddressFilter.ClearConnectOfIp();
    public void SetWindowCaption(string caption) { if (_form is { IsDisposed: false }) _form.Text = caption; }
    public void SetServiceControls(bool started) { _ = started; }
    public void CreateRunServerList() => _runServers = new TIOCPManager(new TIOCPServer(addressFilter: _configurationHost.AddressFilter, logger: this));
    public void CreateGameServerList() => _gameServers = new TGameServerManager(() => new TClientThread(this));
    public void InitIocpServer() => (_callbacks ?? throw new InvalidOperationException("LoginGate callbacks are not initialized.")).InitIOCPServer();
    public void StartThreadInfoTimer(int intervalMilliseconds) { _statusTimer.Interval = Math.Max(1, intervalMilliseconds); _statusTimer.Start(); }
    public void KillThreadInfoTimer() { Trace("stopping status timer"); _statusTimer.Stop(); Trace("status timer stopped"); }
    public void ShowAbout() { }
    public void ClearSocketInfoRows() { }
    public void CloseAllGameServers() { Trace("closing upstream sockets"); _gameServers?.CloseAllGameServer(); Trace("upstream sockets closed"); }
    public void WaitMilliseconds(int milliseconds) { if (milliseconds > 0) Thread.Sleep(milliseconds); }
    public void DisposeRunServerList() { Trace("disposing IOCP"); _runServers?.Dispose(); _runServers = null; _servers.Clear(); Trace("IOCP disposed"); }
    public void DisposeGameServerList() { Trace("disposing upstream manager"); _gameServers?.Dispose(); _gameServers = null; Trace("upstream manager disposed"); }
    public void SaveBlockIpList() => _configurationHost.SaveBlockedIpList();
    public void SaveBlockIpAreaList() => _configurationHost.SaveBlockedIpAreaList();
    public void SetSocketInfoRow(int row, string ip, int port, string? status, string rateText)
    {
        if (_form is null || _form.IsDisposed) return;
        void Update()
        {
            if (_form.Controls.OfType<DataGridView>().FirstOrDefault() is not { } grid || row >= grid.Rows.Count) return;
            grid.Rows[row].Cells[0].Value = ip;
            grid.Rows[row].Cells[1].Value = port;
            grid.Rows[row].Cells[2].Value = status;
            grid.Rows[row].Cells[3].Value = rateText;
        }
        try { if (_form.InvokeRequired) _form.BeginInvoke((Action)Update); else Update(); }
        catch (InvalidOperationException) { }
    }
    public void SetConnectionStatusText(string text)
    {
        if (_form is null || _form.IsDisposed) return;
        void Update() { if (_form.Controls.OfType<StatusStrip>().FirstOrDefault()?.Items.OfType<ToolStripStatusLabel>().FirstOrDefault() is { } label) label.Text = text; }
        try { if (_form.InvokeRequired) _form.BeginInvoke((Action)Update); else Update(); }
        catch (InvalidOperationException) { }
    }
    public void BlockUser(TSessionObj session) { if (session.m_pUserOBJ is { } user) user.UserManager?.Writer?.DeleteSocket(user); }
    public void FreeSocket(TUserObj? user) { if (user is not null) user.UserManager?.Writer?.DeleteSocket(user); }
    public void KillTimer(nuint timerId)
    {
        if (timerId == FuncForComm.IDM_TIMER_STARTSERVICE) _startTimer.Stop();
        else if (timerId == FuncForComm.IDM_TIMER_KEEP_ALIVE) _keepAliveTimer.Stop();
        else if (timerId == FuncForComm.IDM_TIMER_THREAD_INFO) _statusTimer.Stop();
    }
    public void StartServiceTimerCallback() => StartService();
    public void StopServiceTimerCallback() => StopService();

    private void SendGameCenter(ushort id, string message)
    {
        if (GameCenterWindowHandle == 0) return;
        Misc.SendGameCenterMsg(new GameCenterRuntime(this), id, message);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

    private static void Trace(string message)
    {
        if (string.Equals(Environment.GetEnvironmentVariable("GAMEOFGEE_LOGIN_GATE_DEBUG"), "1", StringComparison.Ordinal))
            Console.WriteLine("LoginGate host: " + message);
    }

    private static string FormatNativeIpv4(int nativeAddress) => new IPAddress(BitConverter.GetBytes(nativeAddress)).ToString();

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        try { if (ServiceStarted || _runServers is not null || _gameServers is not null) StopService(); }
        finally
        {
            _startTimer.Dispose(); _statusTimer.Dispose(); _keepAliveTimer.Dispose();
            _sessionTimer?.Dispose();
            if (ReferenceEquals(FuncForComm.g_ProcMsgThread, _sessionTimer)) FuncForComm.g_ProcMsgThread = null;
            _configurationHost.Dispose();
        }
    }

    private sealed class GameCenterRuntime(LocalLoginGateHost owner) : ILoginGateGameCenterRuntime
    {
        public Encoding LegacyEncoding => owner.LegacyEncoding;
        public nint GameCenterHandle => unchecked((nint)owner.GameCenterWindowHandle);
        public void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload)
        {
            if (targetHandle == 0 || !OperatingSystem.IsWindows()) return;
            var data = payload.ToArray();
            nint memory = Marshal.AllocHGlobal(data.Length);
            nint structure = Marshal.AllocHGlobal(Marshal.SizeOf<CopyDataStruct>());
            try
            {
                Marshal.Copy(data, 0, memory, data.Length);
                Marshal.StructureToPtr(new CopyDataStruct { Data = 0, ByteCount = data.Length, Pointer = memory }, structure, false);
                _ = SendMessageW(targetHandle, 0x004A, (nint)wParam, structure);
            }
            finally { Marshal.FreeHGlobal(structure); Marshal.FreeHGlobal(memory); }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyDataStruct { public nint Data; public int ByteCount; public nint Pointer; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern nint SendMessageW(nint hwnd, uint message, nint wParam, nint lParam);
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)] private static extern uint GetACP();

    private sealed class UiLogHost(AppMain form, RichTextBox control, Func<int> showLogLevel) : ILoginGateLogHost
    {
        public int ShowLogLevel => showLogLevel();
        public void AppendRichEditText(string text)
        {
            if (form.IsDisposed) return;
            if (form.InvokeRequired) form.BeginInvoke(new Action(() => Append(text)));
            else Append(text);
        }
        private void Append(string text) { if (!control.IsDisposed) { control.AppendText(text); control.SelectionStart = control.TextLength; control.ScrollToCaret(); } }
    }
}
