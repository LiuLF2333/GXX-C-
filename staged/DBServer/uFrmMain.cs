// C# port of GameOfGeeM2/DBServer/uFrmMain.pas.
// The form owns the UI, TCP lifecycle, log pump, gate heartbeat and ranking schedule.
// Delphi-only database/protocol/configuration modules are represented by IDbServerRuntime.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Integration boundary for the database server's Delphi units.</summary>
public interface IDbServerRuntime
{
    string ExecutableDirectory { get; }
    string ProgramName { get; }
    string ProductName { get; }
    string ProgramDescription { get; }
    string Website { get; }
    ushort FormHandleMessageId { get; }
    ushort StartNowMessageId { get; }
    ushort StartOkMessageId { get; }
    ushort QuitMessageIdentifier { get; }
    int PacketBufferSize { get; }
    int ServerPort { get; }
    int GatePort { get; }
    bool ShowBlockedIpLog { get; }
    bool ShowLogMessages { get; set; }
    bool ShowCharacterQueryLog { get; set; }
    bool DataDatabaseReady { get; }
    bool HumanDatabaseReady { get; }
    string DataDatabaseFilePath { get; }
    RankingSchedule Ranking { get; }
    IReadOnlyList<GateRoute> Routes { get; }

    void LoadConfiguration();
    void LoadDataSaveDatabaseConfiguration();
    bool UsesSqliteDatabase { get; }
    void ExtractEmbeddedRoleDatabase(string destinationPath);
    void InitializeRoleDatabase();
    void RunRoleDatabase();
    void OpenGameCenterConnection();
    void CloseGameCenterConnection();
    bool IsAuthorizedServerAddress(IPAddress address);
    void ProcessServerPacket(TcpClient client, ReadOnlyMemory<byte> packet);
    void ProcessGateBuffer(TcpClient client, ReadOnlyMemory<byte> data);
    void RefreshRankings();
    void LoadGateIds();
    void LoadIpTable();
    void LoadCharacterFilter(string fileName);
    bool ShowGeneralSettings(IWin32Window owner);
    void ShowRouteManager(IWin32Window owner);
    void ShowRanking(IWin32Window owner, Point position);
    void ShowDataManager(IWin32Window owner);
    void ShowHumanExport(IWin32Window owner);
    void ShowSelectGateTest(IWin32Window owner);
    void SendGameCenterMessage(ushort identifier, string text);
    IReadOnlyList<ModuleRow> GetModules();
    int GetOnlineSelectCharacterCount();
    string CurrentWorkStatus { get; }
    ServerCounters Counters { get; }
    void Shutdown();
}

public sealed class RankingSchedule
{
    public bool CanRank { get; init; }
    public bool AutoRefresh { get; init; }
    /// <summary>0 = daily wall-clock time, 1 = elapsed interval.</summary>
    public int Type { get; init; }
    public int Hour { get; init; }
    public int Minute { get; init; }
    public TimeSpan Interval { get; init; } = TimeSpan.FromHours(1);
}

public sealed class GateRoute
{
    public int GateCount { get; init; }
    public IList<GateEndpoint> GameGates { get; init; } = new List<GateEndpoint>();
    public IList<GateEndpoint> RunGates { get; init; } = new List<GateEndpoint>();
}

public sealed class GateEndpoint
{
    public string Ip { get; init; } = "";
    public int DbPort { get; init; }
    public uint LastResponseTick { get; set; }
}

public sealed record ModuleRow(string Name, string Address, string Buffer);

public sealed class ServerCounters
{
    public long CreateCharacters { get; init; }
    public long DeleteCharacters { get; init; }
    public long LoadCharacters { get; init; }
    public long SaveCharacters { get; init; }
    public long CreateHeroes { get; init; }
    public long DeleteHeroes { get; init; }
    public long LoadHeroes { get; init; }
    public long SaveHeroes { get; init; }
}

/// <summary>
/// WinForms implementation of the DBServer main form. Construct it with the adapter
/// that binds DBShare, RoleDB, socket packet handlers, route settings, and auxiliary dialogs.
/// </summary>
public sealed partial class DbServerMainForm : Form
{
    private const int WmSysCommand = 0x0112;
    private const int WmCopyData = 0x004A;
    private const int ScMinimize = 0xF020;
    private const int WmSetParentWindow = 0x0400 + 123;
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private readonly IDbServerRuntime _runtime;
    private readonly Dictionary<string, Label> _counterLabels = new();
    private readonly System.Windows.Forms.Timer _mainTimer = new() { Interval = 1 };
    private readonly System.Windows.Forms.Timer _startTimer = new() { Interval = 1 };
    private readonly System.Windows.Forms.Timer _closeTimer = new() { Interval = 1 };
    private readonly ConcurrentQueue<string> _pendingLogs = new();
    private readonly object _connectionsLock = new();
    private readonly List<LiveConnection> _connections = new();
    private readonly ConcurrentDictionary<string, TcpClient> _gateClients = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _rankingLock = new(1, 1);
    private TcpListener? _serverListener;
    private TcpListener? _selectListener;
    private CancellationTokenSource? _serviceCancellation;
    private CancellationTokenSource? _rankingCancellation;
    private DateTime _lastModuleRefresh = DateTime.MinValue;
    private DateTime _lastStatusRefresh = DateTime.MinValue;
    private DateTime _lastLogFlush = DateTime.MinValue;
    private DateTime _lastRankingRefresh = DateTime.UtcNow;
    private DateTime _lastGateCheck = DateTime.MinValue;
    private DateOnly _lastDailyRankingDate;
    private bool _serviceRunning;
    private bool _softClose;
    private bool _remoteClose;
    private bool _isEmbedded;
    private bool _allowFinalClose;
    private bool _useActiveGate;
    private string _logFileName = "";

    public DbServerMainForm(IDbServerRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _rankingCancellation = new CancellationTokenSource();
        InitializeComponent();
        _counterLabels.Add("CreateCharacters", LabelCreateHum);
        _counterLabels.Add("DeleteCharacters", LabelDeleteHum);
        _counterLabels.Add("LoadCharacters", LabelLoadHumRcd);
        _counterLabels.Add("SaveCharacters", LabelSaveHumRcd);
        _counterLabels.Add("CreateHeroes", LabelCreateHero);
        _counterLabels.Add("DeleteHeroes", LabelDeleteHero);
        _counterLabels.Add("LoadHeroes", LabelLoadHeroRcd);
        _counterLabels.Add("SaveHeroes", LabelSaveHeroRcd);
        WireEvents();
        _showLogItem.Checked = runtime.ShowLogMessages;
        _queryLogItem.Checked = runtime.ShowCharacterQueryLog;
        FormClosing += OnFormClosing;
        Shown += (_, _) =>
        {
            InitializeForm();
            _mainTimer.Start();
            _startTimer.Start();
        };
    }

    public void AppendMainLog(string message)
    {
        if (!_runtime.ShowLogMessages) return;
        _pendingLogs.Enqueue($"[{DateTime.Now}] {message}");
    }

    public int SelectConnectionCount
    {
        get => _runtime.GetOnlineSelectCharacterCount();
    }

    private void WireEvents()
    {
        _exitItem.Click += (_, _) => Close();
        MenuReloadGate.Click += (_, _) => { _runtime.LoadGateIds(); _runtime.LoadIpTable(); AppendMainLog("网关设置加载完成"); };
        MenuReloadFilter.Click += (_, _) => { _runtime.LoadCharacterFilter("DenyChrName.txt"); AppendMainLog("角色过滤列表加载完成"); };
        MenuGeneralSettings.Click += (_, _) =>
        {
            var wasActive = GetActiveGateSetting();
            if (_runtime.ShowGeneralSettings(this) && wasActive != GetActiveGateSetting()) ReconnectToRunGate();
        };
        MenuGameGate.Click += (_, _) => _runtime.ShowRouteManager(this);
        _showLogItem.CheckOnClick = false;
        _showLogItem.Click += (_, _) => { _showLogItem.Checked = !_showLogItem.Checked; _runtime.ShowLogMessages = _showLogItem.Checked; };
        _queryLogItem.CheckOnClick = false;
        _queryLogItem.Click += (_, _) => { _queryLogItem.Checked = !_queryLogItem.Checked; _runtime.ShowCharacterQueryLog = _queryLogItem.Checked; };
        MenuDataManager.Click += (_, _) => _runtime.ShowDataManager(this);
        MenuHumanExport.Click += (_, _) => _runtime.ShowHumanExport(this);
        MenuRanking.Click += (_, _) => _runtime.ShowRanking(this, Location);
        MenuSelectGateTest.Click += (_, _) => _runtime.ShowSelectGateTest(this);
        MenuVersion.Click += (_, _) =>
        {
            AppendMainLog(_runtime.ProductName);
            AppendMainLog(_runtime.ProgramDescription);
            AppendMainLog(_runtime.Website);
        };
        _startItem.Click += async (_, _) => await StartServiceAsync();
        _stopItem.Click += async (_, _) => await StopServiceAsync();
        _mainTimer.Tick += (_, _) =>
        {
            try { MainTimerTick(); }
            catch (Exception ex) { AppendMainLog(ex.Message); }
        };
        _startTimer.Tick += async (_, _) => { _startTimer.Stop(); await StartServiceAsync(); };
        _closeTimer.Tick += async (_, _) => await CloseTimerTickAsync();
        _memoLog.DoubleClick += (_, _) =>
        {
            if (MessageBox.Show(this, "是否确定清除日志信息！！！", "提示信息", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                _memoLog.Clear();
        };
    }

    private void InitializeForm()
    {
        try
        {
            Directory.CreateDirectory(Path.Combine(_runtime.ExecutableDirectory, "Log"));
            _logFileName = Path.Combine(_runtime.ExecutableDirectory, "Log", DateTime.Now.ToString("yyyy-MM-dd.HH-mm", CultureInfo.InvariantCulture) + ".txt");
            var args = Environment.GetCommandLineArgs();
            var parent = args.Length > 1 && long.TryParse(args[1], out var h) ? new IntPtr(h) : IntPtr.Zero;
            var x = args.Length > 2 && int.TryParse(args[2], out var parsedX) ? parsedX : -1;
            var y = args.Length > 3 && int.TryParse(args[3], out var parsedY) ? parsedY : -1;
            if (x >= 0 || y >= 0) Location = new Point(x, y);
            if (parent != IntPtr.Zero)
            {
                SetParent(Handle, parent);
                SetWindowLong(Handle, GwlExStyle, GetWindowLong(Handle, GwlExStyle) | WsExToolWindow);
                _isEmbedded = true;
                Hide();
                Show();
            }
            _runtime.SendGameCenterMessage(_runtime.FormHandleMessageId, Handle.ToInt64().ToString(CultureInfo.InvariantCulture));
            _runtime.LoadDataSaveDatabaseConfiguration();
            _showLogItem.Checked = _runtime.ShowLogMessages;
            _queryLogItem.Checked = _runtime.ShowCharacterQueryLog;
            _useActiveGate = GetActiveGateSetting();
            AppendMainLog("正在启动数据库服务器...");
            _runtime.SendGameCenterMessage(_runtime.StartNowMessageId, "正在启动数据库服务器...");
            _ = Task.Run(RankingLoopAsync);
        }
        catch (Exception ex)
        {
            AppendMainLog(ex.Message);
        }
    }

    private async Task StartServiceAsync()
    {
        if (_serviceRunning || IsDisposed) return;
        try
        {
            AppendMainLog("正在启动服务器...");
            _runtime.LoadConfiguration();
            Text = $"{_runtime.ProgramName} - [{_runtime.ExecutableDirectory}]";
            _serviceCancellation = new CancellationTokenSource();
            _selectListener = new TcpListener(IPAddress.Any, _runtime.GatePort);
            _serverListener = new TcpListener(IPAddress.Any, _runtime.ServerPort);
            _selectListener.Start();
            _serverListener.Start();
            _ = AcceptLoopAsync(_selectListener, ConnectionKind.SelectGate, _serviceCancellation.Token);
            _ = AcceptLoopAsync(_serverListener, ConnectionKind.GameCenter, _serviceCancellation.Token);
            _runtime.OpenGameCenterConnection();
            _startItem.Enabled = false;
            _stopItem.Enabled = true;
            ReconnectToRunGate();
            if (_runtime.UsesSqliteDatabase)
            {
                var roleDatabasePath = Path.Combine(_runtime.DataDatabaseFilePath, "RoleData.db");
                if (!File.Exists(roleDatabasePath))
                    _runtime.ExtractEmbeddedRoleDatabase(roleDatabasePath);
            }
            _runtime.InitializeRoleDatabase();
            _serviceRunning = true;
            AppendMainLog("数据库服务器启动成功...");
            _runtime.SendGameCenterMessage(_runtime.StartOkMessageId, "数据库服务器启动完成...");
        }
        catch (Exception ex)
        {
            _serviceRunning = false;
            _startItem.Enabled = true;
            _stopItem.Enabled = false;
            _runtime.CloseGameCenterConnection();
            StopListeners();
            AppendMainLog(ex.Message);
        }
        await Task.CompletedTask;
    }

    private async Task StopServiceAsync()
    {
        if (!_serviceRunning) return;
        _serviceRunning = false;
        AppendMainLog("正在停止服务器...");
        _startItem.Enabled = true;
        _stopItem.Enabled = false;
        _runtime.CloseGameCenterConnection();
        _serviceCancellation?.Cancel();
        StopListeners();
        LiveConnection[] connections;
        lock (_connectionsLock) connections = _connections.ToArray();
        foreach (var connection in connections) connection.Client.Close();
        await Task.WhenAll(connections.Select(c => c.ReceiveTask ?? Task.CompletedTask));
        AppendMainLog("服务器已停止...");
    }

    private void StopListeners()
    {
        try { _serverListener?.Stop(); } catch { }
        try { _selectListener?.Stop(); } catch { }
        _serverListener = null;
        _selectListener = null;
        _serviceCancellation?.Dispose();
        _serviceCancellation = null;
    }

    private async Task AcceptLoopAsync(TcpListener listener, ConnectionKind kind, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException ex) { AppendMainLog(ex.Message); break; }

            var remote = (IPEndPoint?)client.Client.RemoteEndPoint;
            if (remote is null || !_runtime.IsAuthorizedServerAddress(remote.Address))
            {
                if (_runtime.ShowBlockedIpLog) AppendMainLog("拒绝未授权IP连接服务器：" + remote?.Address);
                client.Close();
                continue;
            }
            if (!_runtime.DataDatabaseReady || !_runtime.HumanDatabaseReady || !_serviceRunning)
            {
                client.Close();
                continue;
            }

            var name = kind == ConnectionKind.GameCenter ? "游戏中心" : "角色网关";
            var port = kind == ConnectionKind.GameCenter ? _runtime.ServerPort : _runtime.GatePort;
            var live = new LiveConnection(client, kind, new ModuleRow(name,
                $"{remote.Address}:{remote.Port} → {remote.Address}:{port}", "0/0"));
            lock (_connectionsLock) _connections.Add(live);
            live.ReceiveTask = ReceiveLoopAsync(live, cancellationToken);
        }
    }

    private async Task ReceiveLoopAsync(LiveConnection connection, CancellationToken cancellationToken)
    {
        var buffer = new byte[Math.Max(1, _runtime.PacketBufferSize)];
        try
        {
            using var stream = connection.Client.GetStream();
            while (!cancellationToken.IsCancellationRequested)
            {
                var count = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (count == 0) break;
                var data = new byte[count];
                Buffer.BlockCopy(buffer, 0, data, 0, count);
                if (connection.Kind == ConnectionKind.GameCenter)
                    _runtime.ProcessServerPacket(connection.Client, data);
                else
                    _runtime.ProcessGateBuffer(connection.Client, data);
            }
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException) { }
        catch (Exception ex) { AppendMainLog(ex.Message); }
        finally
        {
            lock (_connectionsLock) _connections.Remove(connection);
            connection.Client.Close();
        }
    }

    private void MainTimerTick()
    {
        FlushMainLog();
        RefreshModules();
        RefreshCounters();
        _runtime.RunRoleDatabase();
        if (_useActiveGate && DateTime.UtcNow - _lastGateCheck >= TimeSpan.FromSeconds(1))
        {
            _lastGateCheck = DateTime.UtcNow;
            _ = MaintainGateConnectionsAsync();
        }
    }

    private void FlushMainLog()
    {
        if ((DateTime.UtcNow - _lastLogFlush).TotalMilliseconds <= 20) return;
        _lastLogFlush = DateTime.UtcNow;
        var lines = new List<string>();
        while (_pendingLogs.TryDequeue(out var line)) lines.Add(line);
        if (lines.Count == 0) return;
        // Delphi TextFile/Writeln uses the process Windows ANSI code page.  Do
        // not use Encoding.Default here: on modern .NET it is UTF-8 and would
        // corrupt legacy Chinese log entries when the machine ACP is 936.
        try { File.AppendAllLines(_logFileName, lines, DbServerAnsiEncoding()); }
        catch { _memoLog.AppendText("保存日志信息出错！！！" + Environment.NewLine); }
        if (_runtime.ShowLogMessages)
            foreach (var line in lines) _memoLog.AppendText(line + Environment.NewLine);
    }

    private static Encoding DbServerAnsiEncoding()
    {
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private void RefreshModules()
    {
        if ((DateTime.UtcNow - _lastModuleRefresh).TotalMilliseconds <= 2000) return;
        _lastModuleRefresh = DateTime.UtcNow;
        var rows = _runtime.GetModules();
        _moduleGrid.Rows.Clear();
        var visibleRows = Math.Max(rows.Count + 1, 5);
        for (var rowIndex = 0; rowIndex < visibleRows - 1; rowIndex++)
        {
            if (rowIndex == 0)
            {
                _moduleGrid.Rows.Add("模块名称", "连接地址", "数据通讯");
            }
            else if (rowIndex <= rows.Count)
            {
                var row = rows[rowIndex - 1];
                _moduleGrid.Rows.Add(row.Name, row.Address, row.Buffer);
            }
            else _moduleGrid.Rows.Add("", "", "");
        }
    }

    private void RefreshCounters()
    {
        if ((DateTime.UtcNow - _lastStatusRefresh).TotalMilliseconds <= 1000) return;
        _lastStatusRefresh = DateTime.UtcNow;
        var c = _runtime.Counters;
        SetCounter("创建人物", "CreateCharacters", c.CreateCharacters);
        SetCounter("删除人物", "DeleteCharacters", c.DeleteCharacters);
        SetCounter("读取人物数据", "LoadCharacters", c.LoadCharacters);
        SetCounter("保存人物数据", "SaveCharacters", c.SaveCharacters);
        SetCounter("创建英雄", "CreateHeroes", c.CreateHeroes);
        SetCounter("删除英雄", "DeleteHeroes", c.DeleteHeroes);
        SetCounter("读取英雄数据", "LoadHeroes", c.LoadHeroes);
        SetCounter("保存英雄数据", "SaveHeroes", c.SaveHeroes);
        _workStatus.Text = string.IsNullOrEmpty(_runtime.CurrentWorkStatus) ? "空闲" : _runtime.CurrentWorkStatus;
    }

    private void SetCounter(string caption, string key, long value) => _counterLabels[key].Text = $"{caption}:{value}";

    private async Task RankingLoopAsync()
    {
        var token = _rankingCancellation!.Token;
        while (!token.IsCancellationRequested)
        {
            try
            {
                var schedule = _runtime.Ranking;
                if (schedule.CanRank && schedule.AutoRefresh && _serviceRunning && !_remoteClose && !_softClose)
                {
                    var now = DateTime.Now;
                    var refresh = schedule.Type switch
                    {
                        0 => now.Date != _lastDailyRankingDate.ToDateTime(TimeOnly.MinValue).Date &&
                             now.Hour == schedule.Hour && now.Minute == schedule.Minute,
                        1 => (DateTime.UtcNow - _lastRankingRefresh) >= schedule.Interval,
                        _ => false
                    };
                    if (refresh && await _rankingLock.WaitAsync(0, token).ConfigureAwait(false))
                    {
                        try
                        {
                            if (schedule.Type == 0) _lastDailyRankingDate = DateOnly.FromDateTime(now);
                            _lastRankingRefresh = DateTime.UtcNow;
                            await Task.Run(_runtime.RefreshRankings, token).ConfigureAwait(false);
                        }
                        finally { _rankingLock.Release(); }
                    }
                }
                await Task.Delay(100, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch { AppendMainLog("[Exception] TRankingEngine::Execute"); await Task.Delay(1, token).ConfigureAwait(false); }
        }
    }

    private void ReconnectToRunGate()
    {
        _useActiveGate = GetActiveGateSetting();
        foreach (var client in _gateClients.Values) client.Close();
        _gateClients.Clear();
        if (!_useActiveGate) return;
        foreach (var endpoint in EnumerateGateEndpoints().Where(e => e.DbPort > 0))
            _ = ConnectGateAsync(endpoint);
    }

    // The setting is changed by the General Settings dialog in the original global state.
    // IDbServerRuntime exposes this through the adapter's active-gate setting.
    private bool GetActiveGateSetting() => _runtime is IDbServerGateSettings settings && settings.UseActiveRunGate;

    private IEnumerable<GateEndpoint> EnumerateGateEndpoints()
    {
        foreach (var route in _runtime.Routes)
        {
            if (route.GateCount == 0) yield break;
            foreach (var endpoint in route.GameGates.Take(route.GateCount)) yield return endpoint;
            foreach (var endpoint in route.RunGates) yield return endpoint;
        }
    }

    private async Task MaintainGateConnectionsAsync()
    {
        foreach (var endpoint in EnumerateGateEndpoints().Where(e => e.DbPort > 0))
        {
            var key = EndpointKey(endpoint);
            if (!_gateClients.TryGetValue(key, out var client) || !client.Connected)
            {
                if (_gateClients.TryRemove(key, out var old)) old.Close();
                await ConnectGateAsync(endpoint);
                continue;
            }
            try
            {
                await client.GetStream().WriteAsync(new byte[] { (byte)'*' });
            }
            catch { client.Close(); }
        }
    }

    private async Task ConnectGateAsync(GateEndpoint endpoint)
    {
        var key = EndpointKey(endpoint);
        if (_gateClients.ContainsKey(key)) return;
        var client = new TcpClient();
        if (!_gateClients.TryAdd(key, client))
        {
            client.Close();
            return;
        }
        try
        {
            AppendMainLog("连接网关检测端口: " + endpoint.Ip + ":" + endpoint.DbPort);
            await client.ConnectAsync(endpoint.Ip, endpoint.DbPort);
            UpdateGateResponse(client.Client.RemoteEndPoint as IPEndPoint);
            _ = ReadGateResponsesAsync(client);
        }
        catch
        {
            client.Close();
            if (_gateClients.TryRemove(key, out var failed)) failed.Close();
        }
    }

    private async Task ReadGateResponsesAsync(TcpClient client)
    {
        var buffer = new byte[1024];
        try
        {
            while (client.Connected)
            {
                var count = await client.GetStream().ReadAsync(buffer);
                if (count == 0) break;
                UpdateGateResponse(client.Client.RemoteEndPoint as IPEndPoint);
            }
        }
        catch { }
        finally
        {
            var pair = _gateClients.FirstOrDefault(p => ReferenceEquals(p.Value, client));
            if (pair.Key is not null) _gateClients.TryRemove(pair.Key, out _);
            client.Close();
        }
    }

    private void UpdateGateResponse(IPEndPoint? endpoint)
    {
        if (endpoint is null) return;
        var tick = unchecked((uint)Environment.TickCount);
        foreach (var gate in EnumerateGateEndpoints())
            if (gate.DbPort == endpoint.Port && string.Equals(gate.Ip, endpoint.Address.ToString(), StringComparison.OrdinalIgnoreCase))
                gate.LastResponseTick = tick;
    }

    private static string EndpointKey(GateEndpoint endpoint) => $"{endpoint.Ip}:{endpoint.DbPort}";

    private async Task CloseTimerTickAsync()
    {
        if (_serviceRunning) await StopServiceAsync();
        lock (_connectionsLock)
            if (_connections.Count != 0) return;
        _closeTimer.Stop();
        _allowFinalClose = true;
        Close();
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_allowFinalClose) return;
        if (_remoteClose || _softClose)
        {
            if (ConnectionCount() > 0)
            {
                e.Cancel = true;
                _closeTimer.Start();
            }
            return;
        }

        if (MessageBox.Show(this, "是否确定退出数据库服务器？", "确认信息", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        _softClose = true;
        if (ConnectionCount() > 0)
        {
            e.Cancel = true;
            _closeTimer.Start();
        }
    }

    private int ConnectionCount()
    {
        lock (_connectionsLock) return _connections.Count;
    }

    /// <summary>Receives the Delphi WM_COPYDATA application message; GS_QUIT requests shutdown.</summary>
    public void ReceiveGameCenterMessage(ushort identifier)
    {
        if (identifier == _runtime.QuitMessageIdentifier)
        {
            _remoteClose = true;
            Close();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmCopyData && m.LParam != IntPtr.Zero)
        {
            var copyData = Marshal.PtrToStructure<CopyDataStruct>(m.LParam);
            var senderHighWord = unchecked((ushort)((m.WParam.ToInt64() >> 16) & 0xFFFF));
            if (senderHighWord == _runtime.QuitMessageIdentifier)
            {
                _remoteClose = true;
                Close();
            }
            m.Result = new IntPtr(1);
            return;
        }
        if (m.Msg == WmSetParentWindow)
        {
            if (m.WParam == new IntPtr(1))
            {
                SetParent(Handle, m.LParam);
                SetWindowLong(Handle, GwlExStyle, GetWindowLong(Handle, GwlExStyle) | WsExToolWindow);
                _isEmbedded = true;
                Hide();
                Show();
            }
            else
            {
                SetParent(Handle, IntPtr.Zero);
                SetWindowLong(Handle, GwlExStyle, GetWindowLong(Handle, GwlExStyle) & ~WsExToolWindow);
                _isEmbedded = false;
            }
            return;
        }
        if (m.Msg == WmSysCommand && (m.WParam.ToInt32() & 0xFFF0) == ScMinimize && _isEmbedded)
        {
            base.WndProc(ref m);
            return;
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        _status.Text = "数据库服务器";
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _mainTimer.Stop();
        _startTimer.Stop();
        _closeTimer.Stop();
        _serviceCancellation?.Cancel();
        _rankingCancellation?.Cancel();
        StopListeners();
        foreach (var connection in _gateClients.Values) connection.Close();
        _gateClients.Clear();
        _rankingCancellation?.Dispose();
        _runtime.Shutdown();
        _rankingLock.Dispose();
        base.OnFormClosed(e);
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetParent(IntPtr child, IntPtr newParent);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr window, int index, int value);

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyDataStruct
    {
        public IntPtr DataIdentifier;
        public int ByteCount;
        public IntPtr Data;
    }

    private enum ConnectionKind { GameCenter, SelectGate }

    private sealed class LiveConnection
    {
        public LiveConnection(TcpClient client, ConnectionKind kind, ModuleRow module)
        { Client = client; Kind = kind; Module = module; }
        public TcpClient Client { get; }
        public ConnectionKind Kind { get; }
        public ModuleRow Module { get; }
        public Task? ReceiveTask { get; set; }
    }
}

/// <summary>Optional adapter capability corresponding to g_boUseActiveRunGage.</summary>
public interface IDbServerGateSettings
{
    bool UseActiveRunGate { get; }
}





