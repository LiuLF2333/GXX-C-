using System.Buffers;
using System.Globalization;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.ComponentModel;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>Port of SelGate's main form and its startup, shutdown, UI, and protocol dispatch.</summary>
/// <remarks>
/// The original form coordinates IOCPManager, ClientThread, ClientSession, global IP policy,
/// packet-rule dialogs, logging, and WM_COPYDATA. Those services are supplied through
/// <see cref="ISelGateRuntime"/>. The framing, lifecycle ordering, grid/log behavior, and
/// embedding messages are implemented here; the host must bind the legacy service objects.
/// </remarks>
public sealed partial class TFrmMain : Form
{
    public const int WmSetParentWindow = 0x0400 + 123;
    public const int WmCopyData = 0x004A;
    public const int WmSysCommand = 0x0112;
    public const int WmUser = 0x0400;
    public const int ScMinimize = 0xF020;
    public const int GsQuit = 2000;

    private const int TimerStartService = 0x3001;
    private const int TimerThreadInfo = 0x3002;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private readonly ISelGateRuntime _runtime;
    private System.Windows.Forms.Timer _startTimer = null!;
    private System.Windows.Forms.Timer _infoTimer = null!;
    private IContainer? components;
    private MenuStrip _menu = null!;
    private ToolStripMenuItem _startItem = null!;
    private ToolStripMenuItem _stopItem = null!;
    private ToolStripMenuItem _clearLogItem = null!;
    private ToolStripMenuItem _reloadItem = null!;
    private ToolStripMenuItem _logDataItem = null!;
    private ToolStripMenuItem _exitItem = null!;
    private ToolStripMenuItem _generalOptionsItem = null!;
    private ToolStripMenuItem _ipFilterItem = null!;
    private ToolStripMenuItem _aboutItem = null!;
    private DataGridView _grid = null!;
    private TextBox _logBox = null!;
    private StatusStrip _status = null!;
    private bool _embeddedGameCenter;
    private bool _initialized;
    private bool _stopping;

    public TFrmMain(ISelGateRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        InitializeComponent();
        _startItem = MENU_CONTROL_START;
        _stopItem = MENU_CONTROL_STOP;
        _clearLogItem = MENU_CONTROL_CLEAELOG;
        _reloadItem = MENU_CONTROL_RELOADCONFIG;
        _exitItem = MENU_CONTROL_EXIT;
        _generalOptionsItem = MENU_OPTION_GENERAL;
        _ipFilterItem = MENU_OPTION_IPFILTER;
        _aboutItem = MENU_VIEW_HELP_ABOUT;
        _startItem.Click += (_, _) => StartService();
        _stopItem.Click += (_, _) => StopService();
        _reloadItem.Click += (_, _) => ReloadConfig();
        _clearLogItem.Click += (_, _) => ClearVisibleLog();
        _exitItem.Click += (_, _) => Close();
        _generalOptionsItem.Click += (_, _) => _runtime.ShowGeneralOptions(this);
        _ipFilterItem.Click += (_, _) => _runtime.ShowPacketRules(this);
        _aboutItem.Click += (_, _) => { _runtime.Log.Write("更新日期: 2025/04/28"); _runtime.Log.Write("角色网关"); };
        _logDataItem.Click += (_, _) => ToggleLoginDataLog();

        _startTimer = new System.Windows.Forms.Timer { Interval = 100 };
        _startTimer.Tick += (_, _) =>
        {
            _startTimer.Stop();
            StartService();
        };
        _infoTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        _infoTimer.Tick += (_, _) => ShowThreadInfo();
        Load += (_, _) => InitializeForm();
        FormClosing += HandleFormClosing;
        FormClosed += (_, _) => DestroyForm();
        _logBox.DoubleClick += (_, _) => ClearVisibleLog();
        _runtime.Log.MessageWritten += OnLogMessage;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            components?.Dispose();
            _startTimer?.Dispose();
            _infoTimer?.Dispose();
        }
        base.Dispose(disposing);
    }

    public bool IsEmbeddedGameCenter => _embeddedGameCenter;
    public DataGridView SocketInfoGrid => _grid;
    public TextBox LogView => _logBox;

    private void InitializeForm()
    {
        if (_initialized) return;
        _initialized = true;
        _runtime.InitializeLoggingDirectory("DataLog");
        _runtime.InitializeGlobalLogLock();
        _runtime.EmbeddedModeChanged += SetModalEnabled;
        _runtime.SetMainWindowHandle(Handle);
        int parent = _runtime.GetCommandLineInteger(1, 0);
        int x = _runtime.GetCommandLineInteger(2, -1);
        int y = _runtime.GetCommandLineInteger(3, -1);
        if (x >= 0 || y >= 0)
        {
            Left = x;
            Top = y;
        }
        _runtime.SetGameCenterHandle(parent);
        _runtime.SetNetworkCompatibilityMode(_runtime.GetCommandLineString(4) == "1");
        _runtime.InitializeMessageProcessor();
        _runtime.CreateConfigAndLog(_logBox.Handle);
        _runtime.SendGameCenterMessage(_runtime.FormHandleMessageId, Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
        _runtime.LoadBlockedIpList();
        _runtime.LoadBlockedIpAreaList();
        _startTimer.Start();
    }

    private void DestroyForm()
    {
        if (!_initialized) return;
        _startTimer.Stop();
        _infoTimer.Stop();
        _runtime.EmbeddedModeChanged -= SetModalEnabled;
        _runtime.Log.MessageWritten -= OnLogMessage;
        _runtime.DestroyConfigAndLog();
        _runtime.DestroyMessageProcessor();
        _runtime.DeleteGlobalLogLock();
        _initialized = false;
    }

    private void HandleFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_runtime.CanClose) return;
        if (MessageBox.Show(this, "是否确认退出服务器？", "确认信息", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }

        if (_runtime.ServiceStarted)
        {
            StopService();
            Thread.Sleep(20);
            _runtime.CanClose = true;
        }
    }

    public void StartService()
    {
        if (_runtime.ServiceStarted || _stopping) return;
        _runtime.SetMessageProcessorEnabled(true);
        _runtime.Log.Write("正在启动服务 ...");
        _runtime.SendGameCenterMessage(_runtime.StartNowMessageId, _runtime.StartNowText);
        _runtime.Config.LoadConfig();
        _runtime.ClearIpConnectionCounters();
        Text = string.IsNullOrEmpty(_runtime.Config.Title) ? "SelGate" : $"SelGate - [{_runtime.Config.Title}]";
        _startItem.Enabled = false;
        _stopItem.Enabled = true;

        // Mark started immediately after allocating managers, matching the Delphi cleanup path
        // when IOCP initialization fails partway through.
        _runtime.ServiceStarted = true;
        try
        {
            _runtime.CreateServerManagers();
            InitIOCPServer();
            _runtime.Log.Write("服务已启动成功...");
            _infoTimer.Start();
            _runtime.SendGameCenterMessage(_runtime.StartedMessageId, _runtime.StartedText);
        }
        catch (Exception ex)
        {
            _runtime.Log.Write("启动服务失败: " + ex.Message);
        }
    }

    public void StopService()
    {
        if (_stopping) return;
        _stopping = true;
        try
        {
            // This is intentionally idempotent: service-start may have failed after allocating managers.
            _runtime.ServiceStarted = false;
            _infoTimer.Stop();
            foreach (DataGridViewRow row in _grid.Rows)
                foreach (DataGridViewCell cell in row.Cells) cell.Value = null;
            _startItem.Enabled = true;
            _stopItem.Enabled = false;
            _runtime.Log.Write("正在停止服务...");
            try
            {
                _runtime.GameServerManager?.CloseAllGameServers();
                Thread.Sleep(80);
                _runtime.DestroyRunServerManager();
                Thread.Sleep(20);
                _runtime.DestroyGameServerManager();
            }
            catch (Exception ex)
            {
                _runtime.Log.Write("停止服务时发生错误: " + ex.Message);
            }
            _runtime.ClearIpConnectionCounters();
            _runtime.SaveBlockedIpList();
            _runtime.SaveBlockedIpAreaList();
            _runtime.SetMessageProcessorEnabled(false);
            _runtime.Log.Write("服务停止成功...");
        }
        finally { _stopping = false; }
    }

    public void ReloadConfig()
    {
        _runtime.Config.LoadConfig();
        Text = string.IsNullOrEmpty(_runtime.Config.Title) ? "SelGate" : $"SelGate - [{_runtime.Config.Title}]";
        _runtime.LoadBlockedIpList();
        _runtime.LoadBlockedIpAreaList();
        _runtime.Log.Write("重新加载配置完成...");
    }

    private void ClearVisibleLog()
    {
        if (_logBox.Lines.Length == 0) return;
        if (MessageBox.Show(this, "是否确认清除显示的日志信息？", "确认信息", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question) == DialogResult.OK)
            _logBox.Clear();
    }

    private void ToggleLoginDataLog()
    {
        _runtime.LoginDataLogging = !_runtime.LoginDataLogging;
        _logDataItem.Checked = _runtime.LoginDataLogging;
    }

    public void InitIOCPServer()
    {
        var stack = _runtime.ServerStack ?? throw new InvalidOperationException("The IOCP server stack is not initialized.");
        stack.UserManager.OnUserEnter += UserEnterEvent;
        stack.UserManager.OnUserLeave += UserLeaveEvent;
        stack.Reader.OnReadEvent = UserReadBuffer;
        int gateCount = _runtime.Config.GateCount;
        if (gateCount <= 0)
        {
            MessageBox.Show(this, "监听端口数量不能少于1个", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        for (int i = 1; i <= gateCount; i++)
        {
            var gate = _runtime.Config.GetGate(i);
            var client = _runtime.GameServerManager!.InitGameServer(gate.ServerPort, gate.ServerAddress);
            client.Position = i;
            client.ConnectedChanged += CltConnect;
            client.DataReceived += (sender, data) => CltOnRead(sender, data.Span);
            client.Closed += CltOnClose;
            _runtime.RunServerManager!.InitServer(gate.GatePort, client);
            client.Active = true;
        }
        stack.Accepter.Start();
    }

    private void CltConnect(ISelGateGameServerConnection client, bool connected)
    {
        if (!connected) return;
        byte[] bytes = Encoding.ASCII.GetBytes("%S" + client.ServerIP + "$");
        client.SendBuffer(bytes);
    }

    /// <summary>Consumes complete %...$ game-server packets and preserves an incomplete suffix.</summary>
    public int CltOnRead(ISelGateGameServerConnection client, ReadOnlySpan<byte> buffer)
    {
        int pos = 0;
        while (pos < buffer.Length)
        {
            if (buffer[pos] != (byte)'%') { pos++; continue; }
            // Delphi checks that at least three bytes remain after the '%'
            // marker before searching for '$'.  A two-byte "%$" suffix is
            // therefore left in the receive buffer for the next read, even
            // though '$' is already present.
            if (buffer.Length - pos <= 2) break;
            int end = buffer[(pos + 1)..].IndexOf((byte)'$');
            if (end < 0) break;
            int packetStart = pos + 1;
            int packetLength = end;
            if (packetLength >= 2)
            {
                ReadOnlySpan<byte> payload = buffer.Slice(packetStart, packetLength);
                if (payload[0] == (byte)'+')
                {
                    if (payload.Length > 1 && payload[1] == (byte)'-')
                    {
                        int socketId = ParseLegacyInteger(payload[2..], out _);
                        _runtime.CloseSessionById(socketId);
                    }
                    else
                    {
                        client.KeepAliveTick = _runtime.TickCount;
                    }
                }
                else
                {
                    int socketId = ParseLegacyInteger(payload, out int consumed);
                    if (_runtime.TryGetSession(socketId, out var session) && session is not null &&
                        ReferenceEquals(session.LastGameServer, client))
                    {
                        int bodyOffset = Math.Min(payload.Length, consumed + 1);
                        session.ProcessServerData(client, payload[bodyOffset..]);
                    }
                }
            }
            pos = packetStart + packetLength + 1;
        }
        client.ReaderDone(pos);
        return pos;
    }

    private void CltOnClose(ISelGateGameServerConnection client)
    {
        if (_runtime.Log.CheckLevel(5))
            _runtime.Log.Write($"服务器连接已关闭: {client.ServerIP}:{client.ServerPort}");
        _runtime.BroadcastDeleteSocket(client, ClientClosed);
    }

    private void ClientClosed(ISelGateUserContext user, object? closedConnection)
    {
        if (ReferenceEquals(user.LastGameServer, closedConnection))
            _runtime.DeletePendingSend(user);
    }

    private void UserEnterEvent(TUserManager sender, TUserObj user)
    {
        var session = user.Data as ISelGateSession;
        if (session is null) session = _runtime.CreateSession();
        else session.Recreate();
        user.Data = session;
        session.Attach(user, user.Writer, user.UID);
        _runtime.RegisterSession(unchecked((int)user.UID), session);
        session.UserEnter();
    }

    private void UserLeaveEvent(TUserManager sender, TUserObj user)
    {
        if (user.Data is ISelGateSession session)
        {
            session.UserLeave();
            session.LastGameServer = null;
            _runtime.UnregisterSession(unchecked((int)user.UID), session);
        }
    }

    /// <summary>Consumes complete #...! client packets; packet/session processing stays host-owned.</summary>
    public bool UserReadBuffer(object? userData, byte[] rawBuffer, ref int consumedLength)
    {
        if (userData is not TUserObj user || consumedLength < 0 || consumedLength > rawBuffer.Length)
            return false;
        bool succeed = true;
        ReadOnlySpan<byte> buffer = rawBuffer.AsSpan(0, consumedLength);
        int pos = 0;
        int messageCount = 0;
        while (pos < buffer.Length)
        {
            if (buffer[pos] != (byte)'#') { pos++; continue; }
            if (buffer.Length - pos <= 2) break;
            int end = buffer[(pos + 2)..].IndexOf((byte)'!');
            if (end < 0) break;
            int packetStart = pos + 2;
            int packetLength = end;
            if (user.Data is not ISelGateSession session)
            {
                succeed = false;
                break;
            }
            session.ProcessClientData(buffer.Slice(packetStart, packetLength), ref succeed);
            if (!succeed) break;
            pos = packetStart + packetLength + 1;
            if (++messageCount >= _runtime.Config.MaxClientPacketCount)
            {
                _runtime.KickUser(user);
                break;
            }
        }
        consumedLength = pos;
        return succeed;
    }

    private void ShowThreadInfo()
    {
        if (!_runtime.ServiceStarted || _runtime.ServerStack is null) return;
        int rowIndex = 0;
        foreach (var server in _runtime.ServerStack.Accepter.ServerInfo)
        {
            var client = server.Client as ISelGateGameServerConnection;
            if (client is null || !client.Active) continue;
            if (rowIndex == _grid.Rows.Count) _grid.Rows.Add();
            var row = _grid.Rows[rowIndex++];
            row.Cells[0].Value = client.ServerIP;
            row.Cells[1].Value = server.Port.ToString(CultureInfo.InvariantCulture);
            row.Cells[2].Value = client.ConnectionStatus switch
            {
                SelGateConnectionStatus.Connecting => "连接中..",
                SelGateConnectionStatus.Connected => "已连接",
                SelGateConnectionStatus.TimedOut => "超时",
                _ => string.Empty
            };
            _connectionStatus.Text = $"连接: {_runtime.ServerStack.UserManager.InUseBlock}/{_runtime.ServerStack.UserManager.MaxInUseBlock}";
            row.Cells[3].Value = FormatTraffic(client.TakeSentBytes(), client.TakeReceivedBytes());
        }
        while (_grid.Rows.Count > rowIndex) _grid.Rows.RemoveAt(_grid.Rows.Count - 1);
    }

    private static string FormatTraffic(long sent, long received) => $"{FormatRate(sent, '↑')}  {FormatRate(received, '↓')}";
    private static string FormatRate(long bytes, char arrow) => bytes > 1_024_000
        ? $"{arrow}{bytes / 1024.0 / 1000.0:F6}M"
        : bytes > 1024 ? $"{arrow}{bytes / 1024.0:F6}K" : $"{arrow}{bytes}B";

    private void ReloadConfigFromOptions(object? sender, EventArgs e) => ReloadConfig();
    private void OnLogMessage(string message)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(new Action<string>(OnLogMessage), message); return; }
        _logBox.AppendText(message + Environment.NewLine);
    }
    private void SetModalEnabled(bool enabled) { if (!IsDisposed) Enabled = enabled; }

    private static int ParseLegacyInteger(ReadOnlySpan<byte> bytes, out int consumed)
        => RecoveredSlices.SelGateServerPacketPolicy.ParseLegacyInteger(bytes, out consumed);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmSetParentWindow)
        {
            SetEmbeddedParent(m.WParam != IntPtr.Zero, m.LParam);
            return;
        }
        if (m.Msg == WmSysCommand && _embeddedGameCenter && ((int)m.WParam & 0xFFF0) == ScMinimize)
        {
            base.WndProc(ref m);
            return;
        }
        if (m.Msg == WmCopyData)
        {
            int command = unchecked((int)((long)m.WParam >> 16) & 0xFFFF);
            if (command == GsQuit && _runtime.ServiceStarted)
            {
                StopService();
                _runtime.CanClose = true;
                Close();
            }
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    private void SetEmbeddedParent(bool embedded, IntPtr parent)
    {
        if (embedded)
        {
            NativeMethods.SetParent(Handle, parent);
            IntPtr appHandle = Application.OpenForms.Count > 0 && Application.OpenForms[0] is { } mainForm ? mainForm.Handle : Handle;
            IntPtr style = NativeMethods.GetWindowLongPtr(appHandle, GwlExStyle);
            NativeMethods.SetWindowLongPtr(appHandle, GwlExStyle, new IntPtr(style.ToInt64() | WsExToolWindow));
            _embeddedGameCenter = true;
            Hide();
            Show();
        }
        else
        {
            NativeMethods.SetParent(Handle, IntPtr.Zero);
            IntPtr appHandle = Application.OpenForms.Count > 0 && Application.OpenForms[0] is { } mainForm ? mainForm.Handle : Handle;
            IntPtr style = NativeMethods.GetWindowLongPtr(appHandle, GwlExStyle);
            NativeMethods.SetWindowLongPtr(appHandle, GwlExStyle, new IntPtr(style.ToInt64() & ~WsExToolWindow));
            _embeddedGameCenter = false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyDataStruct { public IntPtr DataId; public int ByteCount; public IntPtr Data; }

    private static class NativeMethods
    {
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetParent(IntPtr child, IntPtr newParent);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW", SetLastError = true)] public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)] public static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
    }
}

public enum SelGateConnectionStatus { None, Connecting, Connected, TimedOut }

public sealed record SelGateAddress(string ServerAddress, int ServerPort, int GatePort);

public interface ISelGateConfig
{
    string Title { get; }
    int GateCount { get; }
    int MaxClientPacketCount { get; }
    SelGateAddress GetGate(int oneBasedIndex);
    void LoadConfig();
}

public interface ISelGateLog
{
    event Action<string>? MessageWritten;
    bool CheckLevel(int level);
    void Write(string message);
}

public interface ISelGateGameServerConnection : IGameServerConnection
{
    new bool Active { get; set; }
    int Position { get; set; }
    string ServerIP { get; }
    int ServerPort { get; }
    SelGateConnectionStatus ConnectionStatus { get; }
    uint KeepAliveTick { get; set; }
    event Action<ISelGateGameServerConnection, bool>? ConnectedChanged;
    event Action<ISelGateGameServerConnection, ReadOnlyMemory<byte>>? DataReceived;
    event Action<ISelGateGameServerConnection>? Closed;
    void SendBuffer(ReadOnlySpan<byte> bytes);
    void ReaderDone(int consumedBytes);
    long TakeSentBytes();
    long TakeReceivedBytes();
}

public interface ISelGateGameServerManager
{
    ISelGateGameServerConnection InitGameServer(int port, string address);
    void CloseAllGameServers();
}

public interface ISelGateRunServerManager
{
    void InitServer(int gatePort, ISelGateGameServerConnection client);
}

public interface ISelGateServerStack
{
    TUserManager UserManager { get; }
    TIOCPReader Reader { get; }
    TIOCPWriter Writer { get; }
    TIOCPAccepter Accepter { get; }
}

public interface ISelGateUserContext
{
    int SessionId { get; }
    ISelGateGameServerConnection? LastGameServer { get; set; }
    void Attach(TUserObj user, TIOCPWriter? writer, uint sessionId);
    void Recreate();
    void UserEnter();
    void UserLeave();
    void ProcessServerData(ISelGateGameServerConnection server, ReadOnlySpan<byte> data);
    void ProcessClientData(ReadOnlySpan<byte> data, ref bool succeed);
}

public interface ISelGateSession : ISelGateUserContext { }

public interface ISelGateRuntime
{
    ISelGateConfig Config { get; }
    ISelGateLog Log { get; }
    ISelGateServerStack? ServerStack { get; }
    ISelGateGameServerManager? GameServerManager { get; }
    ISelGateRunServerManager? RunServerManager { get; }
    bool ServiceStarted { get; set; }
    bool CanClose { get; set; }
    bool LoginDataLogging { get; set; }
    uint TickCount { get; }
    int FormHandleMessageId { get; }
    int StartNowMessageId { get; }
    int StartedMessageId { get; }
    string StartNowText { get; }
    string StartedText { get; }
    event Action<bool>? EmbeddedModeChanged;
    void InitializeLoggingDirectory(string folderName);
    void InitializeGlobalLogLock();
    void DeleteGlobalLogLock();
    void SetMainWindowHandle(IntPtr hwnd);
    void SetGameCenterHandle(int hwnd);
    int GetCommandLineInteger(int oneBasedIndex, int defaultValue);
    string GetCommandLineString(int oneBasedIndex);
    void SetNetworkCompatibilityMode(bool enabled);
    void InitializeMessageProcessor();
    void DestroyMessageProcessor();
    void SetMessageProcessorEnabled(bool enabled);
    void CreateConfigAndLog(IntPtr memoHandle);
    void DestroyConfigAndLog();
    void SendGameCenterMessage(int ident, string text);
    void LoadBlockedIpList();
    void LoadBlockedIpAreaList();
    void SaveBlockedIpList();
    void SaveBlockedIpAreaList();
    void ClearIpConnectionCounters();
    void CreateServerManagers();
    void DestroyRunServerManager();
    void DestroyGameServerManager();
    void ShowGeneralOptions(IWin32Window owner);
    void ShowPacketRules(IWin32Window owner);
    ISelGateSession CreateSession();
    bool TryGetSession(int sessionId, out ISelGateUserContext? session);
    void RegisterSession(int sessionId, ISelGateSession session);
    void UnregisterSession(int sessionId, ISelGateSession session);
    void CloseSessionById(int sessionId);
    void BroadcastDeleteSocket(ISelGateGameServerConnection connection, Action<ISelGateUserContext, object?> completed);
    void DeletePendingSend(ISelGateUserContext session);
    void KickUser(TUserObj user);
}
