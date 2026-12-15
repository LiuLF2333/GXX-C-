// First-party C# port of MircroServer/DelphiSource/uMirUpdateGate.pas.
// The original Delphi source is retained unchanged for byte/protocol comparison.
// JSocket and the binary QQWry reader are represented by .NET sockets and IGeoIpLookup.
// WinForms replaces the VCL/Raize controls; CP936 should be injected by the host when
// exact legacy text encoding is required (Encoding.Default is not guaranteed to be CP936).

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MircroServer;

public interface IGeoIpLookup
{
    void Initialize(string databasePath);
    string Lookup(string ipAddress);
}

public sealed class QqwryGeoIpLookup : IGeoIpLookup
{
    private string? _databasePath;
    public void Initialize(string databasePath)
    {
        if (!File.Exists(databasePath)) throw new FileNotFoundException("QQWry.Dat not found", databasePath);
        _databasePath = databasePath;
    }
    public string Lookup(string ipAddress)
    {
        string? path = _databasePath;
        return path is null ? string.Empty : QQWryLookup.LookupIP(ipAddress, path);
    }
}

public sealed class MirUpdateGateOptions
{
    public string AppPath { get; init; } = AppContext.BaseDirectory;
    public Encoding LegacyEncoding { get; init; } = Encoding.Default;
    public IGeoIpLookup GeoIpLookup { get; init; } = new QqwryGeoIpLookup();
    public Action<string>? LogSink { get; init; }
}

/// <summary>A managed representation of the Delphi 0x2C-byte TServerRec.</summary>
public sealed class MirUpdateServerRecord : IDisposable
{
    private readonly object _sync = new();
    private readonly Encoding _encoding;
    private readonly Action<MirUpdateServerRecord, bool>? _stateChanged;
    private TcpClient? _client;
    private CancellationTokenSource? _connectionLifetime;
    private bool _connecting;
    private bool _disposed;

    public MirUpdateServerRecord(string host, ushort port, int group, string keyword,
        Encoding encoding, Action<MirUpdateServerRecord, bool>? stateChanged = null)
    {
        Host = host;
        Port = port;
        Group = group;
        _encoding = encoding;
        _stateChanged = stateChanged;
        SetKeyword(keyword);
    }

    // Delphi ShortString[20]: first byte is the length, followed by at most 20 ACP bytes.
    public byte[] KeywordBytes { get; } = new byte[21];
    public string Keyword => _encoding.GetString(KeywordBytes, 1, KeywordBytes[0]);
    public string Host { get; private set; }
    public ushort Port { get; private set; }
    public int Group { get; private set; }
    public ushort AdvertisedPort { get; private set; }
    public uint LastHeartbeatTick { get; set; }
    public uint LastDisconnectTick { get; set; }
    public int Tag { get; private set; }
    public bool IsActive { get { lock (_sync) return _client?.Connected == true; } }
    public string Address => IsIpv4Literal(Host) ? Host : string.Empty;

    public event Action<MirUpdateServerRecord, ushort, ushort>? HeartbeatReceived;

    public void SetKeyword(string keyword)
    {
        Array.Clear(KeywordBytes);
        var bytes = _encoding.GetBytes(keyword);
        var length = Math.Min(bytes.Length, 20);
        KeywordBytes[0] = (byte)length;
        bytes.AsSpan(0, length).CopyTo(KeywordBytes.AsSpan(1));
    }

    private static bool IsIpv4Literal(string value)
    {
        var parts = value.Split('.');
        return parts.Length == 4 && parts.All(part =>
            part.Length > 0 && part.All(char.IsAsciiDigit) &&
            byte.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out _));
    }

    public void Reconfigure(string host, ushort port, int group, string keyword)
    {
        Host = host;
        Port = port;
        Group = group;
        SetKeyword(keyword);
        AdvertisedPort = 0;
    }

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        lock (_sync)
        {
            if (_disposed) return false;
            if (_client?.Connected == true) return true;
            if (_connecting) return false;
            _connecting = true;
        }

        var client = new TcpClient();
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await client.ConnectAsync(Host, Port, timeout.Token).ConfigureAwait(false);
            CancellationTokenSource lifetime;
            lock (_sync)
            {
                if (_disposed)
                {
                    client.Dispose();
                    _connecting = false;
                    return false;
                }
                _connectionLifetime?.Cancel();
                _connectionLifetime?.Dispose();
                _connectionLifetime = lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                _client?.Dispose();
                _client = client;
                Tag = 1;
                AdvertisedPort = 0;
                _connecting = false;
            }
            _stateChanged?.Invoke(this, true);
            _ = ReadLoopAsync(client, lifetime.Token);
            return true;
        }
        catch
        {
            client.Dispose();
            lock (_sync) _connecting = false;
            return false;
        }
    }

    public async Task<bool> SendHeartbeatAsync(CancellationToken cancellationToken = default)
    {
        TcpClient? client;
        lock (_sync) client = _client;
        if (client?.Connected != true) return false;

        // Exact Delphi packet: C3 C1 62 AD 64 00 00 00 00 00 00 00.
        ReadOnlyMemory<byte> packet = new byte[]
            { 0xC3, 0xC1, 0x62, 0xAD, 0x64, 0, 0, 0, 0, 0, 0, 0 };
        try
        {
            await client.GetStream().WriteAsync(packet, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch
        {
            MarkDisconnected(client);
            return false;
        }
    }

    public async Task SendAssignmentAndCloseAsync(NetworkStream clientStream, CancellationToken cancellationToken)
    {
        string target = Address.Length > 0 ? Address : Host;
        string line = target + "|" + AdvertisedPort.ToString(CultureInfo.InvariantCulture);
        await clientStream.WriteAsync(_encoding.GetBytes(line), cancellationToken).ConfigureAwait(false);
    }

    public void SetAdvertisedPort(ushort value) => AdvertisedPort = value;

    public void Disconnect()
    {
        TcpClient? client;
        lock (_sync)
        {
            client = _client;
            _client = null;
            _connecting = false;
            if (Tag == 1 && Group == 0) LastDisconnectTick = unchecked((uint)Environment.TickCount);
            Tag = 0;
            _connectionLifetime?.Cancel();
            _connectionLifetime?.Dispose();
            _connectionLifetime = null;
        }
        client?.Close();
        _stateChanged?.Invoke(this, false);
    }

    private async Task ReadLoopAsync(TcpClient client, CancellationToken cancellationToken)
    {
        var buffer = new byte[1029];
        ushort threadId = 0;
        ushort advertisedPort = 0;
        try
        {
            NetworkStream stream = client.GetStream();
            while (!cancellationToken.IsCancellationRequested)
            {
                int count = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (count <= 0) break;
                // The Delphi event accepts only a single ReceiveBuf result of exactly 12 bytes.
                // It ignores partial/coalesced chunks instead of retaining a framing buffer.
                if (count == 12 && BinaryPrimitivesReadUInt16(buffer, 4) == 500)
                {
                    threadId = BinaryPrimitivesReadUInt16(buffer, 6);
                    advertisedPort = BinaryPrimitivesReadUInt16(buffer, 8);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (IOException) { }
        finally
        {
            // Source performs the node update once after ReceiveBuf reaches zero/error;
            // valid frames overwrite these values and an empty/invalid stream leaves zeros.
            AdvertisedPort = advertisedPort;
            HeartbeatReceived?.Invoke(this, threadId, advertisedPort);
            MarkDisconnected(client);
        }
    }

    private static ushort BinaryPrimitivesReadUInt16(byte[] bytes, int offset) =>
        (ushort)(bytes[offset] | (bytes[offset + 1] << 8));

    private void MarkDisconnected(TcpClient client)
    {
        bool changed = false;
        lock (_sync)
        {
            if (ReferenceEquals(_client, client))
            {
                _client = null;
                if (Tag == 1 && Group == 0) LastDisconnectTick = unchecked((uint)Environment.TickCount);
                Tag = 0;
                AdvertisedPort = 0;
                changed = true;
            }
        }
        client.Dispose();
        if (changed) _stateChanged?.Invoke(this, false);
    }

    public void Dispose()
    {
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
        }
        Disconnect();
    }
}

public sealed class MirUpdateServerManager : IDisposable
{
    private readonly object _sync = new();
    private readonly List<MirUpdateServerRecord> _items = new();
    private readonly Encoding _encoding;
    private readonly Action<MirUpdateServerRecord, bool>? _stateChanged;
    private bool _disposed;

    public MirUpdateServerManager(Encoding encoding, Action<MirUpdateServerRecord, bool>? stateChanged = null)
    {
        _encoding = encoding;
        _stateChanged = stateChanged;
    }

    public int Count { get { lock (_sync) return _items.Count; } }
    public MirUpdateServerRecord? this[int index]
    {
        get { lock (_sync) return index >= 0 && index < _items.Count ? _items[index] : null; }
    }
    public IReadOnlyList<MirUpdateServerRecord> Snapshot()
    {
        lock (_sync) return _items.ToArray();
    }

    public MirUpdateServerRecord Add(string host, int port, int group, string keyword)
    {
        var record = new MirUpdateServerRecord(host, unchecked((ushort)port), group, keyword, _encoding, _stateChanged);
        lock (_sync)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _items.Add(record);
        }
        return record;
    }

    public bool Remove(MirUpdateServerRecord record)
    {
        bool removed;
        lock (_sync) removed = _items.Remove(record);
        if (removed) record.Dispose();
        return removed;
    }

    public void Clear()
    {
        MirUpdateServerRecord[] old;
        lock (_sync) { old = _items.ToArray(); _items.Clear(); }
        foreach (var item in old) item.Dispose();
    }

    public void Dispose()
    {
        lock (_sync) { if (_disposed) return; _disposed = true; }
        Clear();
    }
}

/// <summary>WinForms replacement for the recovered TfrmMain VCL form.</summary>
public sealed class TfrmMain : Form
{
    private const string ServerInfoName = "!serverinfo.txt";
    private readonly MirUpdateGateOptions _options;
    private readonly Encoding _encoding;
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly TreeView _serverTree = new() { Dock = DockStyle.Fill, HideSelection = false };
    private readonly TextBox _log = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox _gateAddress = new() { Text = "0.0.0.0" };
    private readonly NumericUpDown _gatePort = new() { Minimum = 0, Maximum = 65535, Value = 8000 };
    private readonly CheckBox _showLog = new() { Text = "显示日志", Checked = true, AutoSize = true };
    private readonly NumericUpDown _checkTime = new() { Minimum = 0, Maximum = int.MaxValue, Value = 3000, Increment = 500 };
    private readonly TextBox _serverAddress = new();
    private readonly NumericUpDown _serverPort = new() { Minimum = 0, Maximum = 65535 };
    private readonly TextBox _keyword = new();
    private readonly ComboBox _group = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ToolStripStatusLabel _statusState = new("未启动");
    private readonly ToolStripStatusLabel _statusPort = new("网关端口：8000");
    private TreeNode? _normalRoot;
    private TreeNode? _protectedRoot;
    private MirUpdateServerManager? _serverManager;
    private TcpListener? _listener;
    private CancellationTokenSource? _lifetime;
    private int _allocationFailureCount;
    private uint _allocationWindowTick;
    private bool _protectedOnly;
    private uint _protectedOnlyTick;
    private bool _started;

    public TfrmMain(MirUpdateGateOptions? options = null)
    {
        _options = options ?? new MirUpdateGateOptions();
        _encoding = CloneEncoding(_options.LegacyEncoding);
        Text = "GxxM2微端网关 1.0.0";
        Width = 980;
        Height = 650;
        StartPosition = FormStartPosition.CenterScreen;
        _group.Items.AddRange(new object[] { "普通组", "高防组" });
        _group.SelectedIndex = 0;
        BuildUi();
        WireEvents();
        _timer.Tick += async (_, _) => await OnTimerTickAsync();
        Shown += async (_, _) => await OnShownAsync();
        FormClosing += OnFormClosing;
        _log.DoubleClick += (_, _) => ClearLogWithConfirmation();
    }

    public MirUpdateServerManager? ServerManager => _serverManager;
    public string AppPath => Path.GetFullPath(_options.AppPath);

    private static Encoding CloneEncoding(Encoding encoding)
    {
        var clone = (Encoding)encoding.Clone();
        clone.EncoderFallback = EncoderFallback.ReplacementFallback;
        clone.DecoderFallback = DecoderFallback.ReplacementFallback;
        return clone;
    }

    private void BuildUi()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill };
        var logTab = new TabPage("日志");
        logTab.Controls.Add(_log);

        var configTab = new TabPage("配置");
        var split = new SplitContainer { Dock = DockStyle.Fill, SplitterDistance = 390 };
        split.Panel1.Controls.Add(_serverTree);
        var editor = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(12), AutoScroll = true };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(editor, "服务器地址", _serverAddress);
        AddRow(editor, "服务器端口", _serverPort);
        AddRow(editor, "关键字", _keyword);
        AddRow(editor, "服务器组", _group);
        AddRow(editor, "网关地址", _gateAddress);
        AddRow(editor, "网关端口", _gatePort);
        AddRow(editor, "检查间隔(ms)", _checkTime);
        editor.Controls.Add(_showLog, 1, editor.RowCount++);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true };
        actions.Controls.Add(MakeButton("添加", (_, _) => AddServerFromEditor()));
        actions.Controls.Add(MakeButton("修改", async (_, _) => await ModifyServerFromEditorAsync()));
        actions.Controls.Add(MakeButton("保存配置", (_, _) => SaveConfiguration()));
        actions.Controls.Add(MakeButton("启动/停止", async (_, _) => await ToggleGatewayAsync()));
        editor.Controls.Add(actions, 0, editor.RowCount);
        editor.SetColumnSpan(actions, 2);
        split.Panel2.Controls.Add(editor);
        configTab.Controls.Add(split);
        tabs.TabPages.Add(logTab);
        tabs.TabPages.Add(configTab);

        var status = new StatusStrip();
        status.Items.Add(_statusPort);
        status.Items.Add(new ToolStripStatusLabel { Spring = true });
        status.Items.Add(_statusState);
        Controls.Add(tabs);
        Controls.Add(status);
        status.Dock = DockStyle.Bottom;
    }

    private static Button MakeButton(string text, EventHandler click)
    {
        var button = new Button { Text = text, AutoSize = true };
        button.Click += click;
        return button;
    }

    private static void AddRow(TableLayoutPanel panel, string label, Control control)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 7, 0, 0) }, 0, row);
        control.Dock = DockStyle.Top;
        panel.Controls.Add(control, 1, row);
    }

    private void WireEvents()
    {
        _serverTree.AfterSelect += (_, e) => LoadSelectedRecord(e.Node?.Tag as MirUpdateServerRecord);
        _gateAddress.TextChanged += (_, _) => { };
        _gatePort.ValueChanged += (_, _) => _statusPort.Text = $"网关端口：{(int)_gatePort.Value}";
        _showLog.CheckedChanged += (_, _) => { };
        _checkTime.ValueChanged += (_, _) => { };
    }

    private async Task OnShownAsync()
    {
        _allocationWindowTick = unchecked((uint)Environment.TickCount);
        _protectedOnlyTick = _allocationWindowTick;
        LoadConfiguration();
        await StartGatewayAsync();
    }

    private void LoadConfiguration()
    {
        string path = Path.Combine(AppPath, "Config.ini");
        var ini = IniDocument.Load(path, _encoding);
        _gateAddress.Text = ini.ReadString("Setup", "GateAddr", "0.0.0.0");
        _gatePort.Value = Math.Clamp(ini.ReadInt32("Setup", "GatePort", 8000), 0, 65535);
        _showLog.Checked = ini.ReadBoolean("Setup", "ShowLog", true);
        _checkTime.Value = Math.Clamp(ini.ReadInt32("Setup", "CheckTime", 3000), 0, int.MaxValue);
        _timer.Interval = Math.Max(1, (int)_checkTime.Value);
        _statusPort.Text = $"网关端口：{(int)_gatePort.Value}";
    }

    private void SaveConfiguration()
    {
        string path = Path.Combine(AppPath, "Config.ini");
        var ini = IniDocument.Load(path, _encoding);
        ini.Write("Setup", "GateAddr", _gateAddress.Text.Trim());
        ini.Write("Setup", "GatePort", ((int)_gatePort.Value).ToString(CultureInfo.InvariantCulture));
        ini.Write("Setup", "ShowLog", _showLog.Checked ? "True" : "False");
        ini.Write("Setup", "CheckTime", ((int)_checkTime.Value).ToString(CultureInfo.InvariantCulture));
        ini.Save(path, _encoding);

        if (_started && _timer.Interval != (int)_checkTime.Value)
        {
            _timer.Stop();
            if (_checkTime.Value > 0)
            {
                _timer.Interval = (int)_checkTime.Value;
                _timer.Start();
            }
        }
        MessageBox.Show(this, "保存成功！", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private async Task ToggleGatewayAsync()
    {
        if (_started) StopGateway();
        else await StartGatewayAsync();
    }

    private Task StartGatewayAsync()
    {
        if (_started) return Task.CompletedTask;
        string geoPath = Path.Combine(AppPath, "QQWry.Dat");
        if (!File.Exists(geoPath))
        {
            Log("未找到 QQWry.Dat, 无法启动微端网关！");
            return Task.CompletedTask;
        }

        try
        {
            _options.GeoIpLookup.Initialize(geoPath);
            Log("正在启动微端网关...");
            IPAddress bindAddress = IPAddress.TryParse(_gateAddress.Text.Trim(), out var parsed)
                ? parsed
                : IPAddress.Any;
            var listener = new TcpListener(bindAddress, (int)_gatePort.Value);
            listener.Start();
            _listener = listener;
            _lifetime = new CancellationTokenSource();
            _serverManager = new MirUpdateServerManager(_encoding, OnServerStateChanged);
            LoadServerInfo();
            _started = true;
            _statusState.Text = "已启动→正常运行";
            Log("微端网关启动成功！");
            if (_checkTime.Value > 0)
            {
                _timer.Interval = (int)_checkTime.Value;
                _timer.Start();
            }
            _ = AcceptClientsAsync(_lifetime.Token);
            _ = MaintainServersAsync(_lifetime.Token);
            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            Log("微端网关启动失败！" + ex.Message);
            StopGateway();
            return Task.CompletedTask;
        }
    }

    private void StopGateway()
    {
        _timer.Stop();
        _started = false;
        _lifetime?.Cancel();
        _lifetime?.Dispose();
        _lifetime = null;
        _listener?.Stop();
        _listener = null;
        _serverManager?.Dispose();
        _serverManager = null;
        _statusState.Text = "未启动";
    }

    private async Task AcceptClientsAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _listener is { } listener)
        {
            TcpClient client;
            try { client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (SocketException) when (cancellationToken.IsCancellationRequested) { break; }
            catch (SocketException ex) { Log("客户端接入失败: " + ex.Message); continue; }
            _ = HandleClientAsync(client, cancellationToken);
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        using (client)
        {
            string ip = (client.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString() ?? string.Empty;
            string area;
            try { area = _options.GeoIpLookup.Lookup(ip); }
            catch (Exception ex) { area = string.Empty; Log("地区查询失败: " + ex.Message); }
            Log($"检测到客户端连接,IP地址:{ip}，地区:{area}");
            var record = FindServerByIp(ip, area);
            if (record is not null)
            {
                try
                {
                    await record.SendAssignmentAndCloseAsync(client.GetStream(), cancellationToken).ConfigureAwait(false);
                    Log(record.Address.Length > 0
                        ? "成功分配最佳微端IP地址:" + record.Address
                        : "成功分配最佳微端域名:" + record.Host);
                }
                catch (Exception ex) { Log("微端地址发送失败: " + ex.Message); }
            }
        }
    }

    private MirUpdateServerRecord? FindServerByIp(string ip, string area)
    {
        var manager = _serverManager;
        if (manager is null) return null;

        // Preserve the original high-defense pass, including its pre-lookup empty-area quirk.
        if (_protectedOnly)
        {
            var protectedCandidates = manager.Snapshot().Where(record => record.Group == 1 &&
                record.IsActive && record.Tag > 0 && area.Contains(record.Keyword, StringComparison.Ordinal) &&
                record.AdvertisedPort > 0).ToArray();
            if (protectedCandidates.Length > 0) return protectedCandidates[Random.Shared.Next(protectedCandidates.Length)];
        }

        var candidates = manager.Snapshot().Where(record => record.IsActive && record.Tag > 0 &&
            area.Contains(record.Keyword, StringComparison.Ordinal) && record.AdvertisedPort > 0).ToArray();
        if (candidates.Length == 0)
            candidates = manager.Snapshot().Where(record => record.IsActive && record.Tag > 0 &&
                "默认".Contains(record.Keyword, StringComparison.Ordinal) && record.AdvertisedPort > 0).ToArray();
        return candidates.Length == 0 ? null : candidates[Random.Shared.Next(candidates.Length)];
    }

    private Task OnTimerTickAsync()
    {
        if (!_started || _lifetime is null) return Task.CompletedTask;
        _ = MaintainServersAsync(_lifetime.Token);

        uint now = unchecked((uint)Environment.TickCount);
        if (TickElapsed(now, _allocationWindowTick, 600_000))
        {
            _allocationWindowTick = now;
            _allocationFailureCount = 0;
        }
        else if (_allocationFailureCount >= 2 && !_protectedOnly)
        {
            _protectedOnly = true;
            _protectedOnlyTick = now;
            Log("5分钟内只分配高防组服务器");
        }
        else
        {
            _allocationFailureCount = _serverManager?.Snapshot().Count(record => record.Tag == 0 &&
                record.LastDisconnectTick != 0 && TickElapsed(now, record.LastDisconnectTick, 5_000)) ?? 0;
        }

        if (_protectedOnly && TickElapsed(now, _protectedOnlyTick, 300_000))
        {
            _protectedOnly = false;
            _allocationWindowTick = now;
            _allocationFailureCount = 0;
            Log("分配普通组服务器");
        }
        return Task.CompletedTask;
    }

    private Task MaintainServersAsync(CancellationToken cancellationToken)
    {
        var manager = _serverManager;
        if (manager is null) return Task.CompletedTask;
        uint now = unchecked((uint)Environment.TickCount);
        foreach (var record in manager.Snapshot())
        {
            if (!record.IsActive)
            {
                record.LastHeartbeatTick = 0;
                if (record.Tag != 0) record.Disconnect();
                _ = record.ConnectAsync(cancellationToken);
            }
            else if (TickElapsed(now, record.LastHeartbeatTick, 30_000))
            {
                record.LastHeartbeatTick = now;
                _ = record.SendHeartbeatAsync(cancellationToken);
            }
        }
        return Task.CompletedTask;
    }

    private static bool TickElapsed(uint now, uint then, uint interval) => unchecked(now - then) >= interval;

    private void OnServerStateChanged(MirUpdateServerRecord record, bool connected)
    {
        if (IsDisposed || !IsHandleCreated) return;
        void Update() => RefreshNode(record, connected);
        if (InvokeRequired) BeginInvoke((Action)Update);
        else Update();
    }

    private void RefreshNode(MirUpdateServerRecord record, bool connected)
    {
        var node = FindNode(record);
        if (node is null) return;
        node.ImageIndex = node.SelectedImageIndex = connected ? 1 : 0;
        node.Text = connected
            ? $"{record.Keyword} 关键字：{record.Port}:{record.Address}"
            : $"{record.Keyword} 关键字：{record.Port}:{record.Address}";
        _serverTree.Invalidate();
    }

    private TreeNode? FindNode(MirUpdateServerRecord record)
    {
        foreach (TreeNode root in _serverTree.Nodes)
            foreach (TreeNode child in root.Nodes)
                if (ReferenceEquals(child.Tag, record)) return child;
        return null;
    }

    private void LoadServerInfo()
    {
        var manager = _serverManager;
        if (manager is null) return;
        string path = Path.Combine(AppPath, ServerInfoName);
        if (!File.Exists(path)) File.WriteAllText(path, ";微端IP:微端端口 关键字" + Environment.NewLine, _encoding);
        manager.Clear();
        _serverTree.Nodes.Clear();
        _normalRoot = _serverTree.Nodes.Add("普通组");
        _protectedRoot = _serverTree.Nodes.Add("高防组");
        _normalRoot.ImageIndex = _normalRoot.SelectedImageIndex = 2;
        _protectedRoot.ImageIndex = _protectedRoot.SelectedImageIndex = 2;
        foreach (string original in File.ReadLines(path, _encoding))
        {
            string line = original.Trim();
            if (line.Length == 0 || line[0] == ';') continue;
            string[] fields = line.Split(new[] { ':', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length is not (3 or 4)) continue;
            int port = int.TryParse(fields[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var p) ? p : 0;
            int group = fields.Length == 4 && int.TryParse(fields[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var g) ? g : 0;
            var record = manager.Add(fields[0], port, group, fields[2]);
            record.HeartbeatReceived += (server, thread, advertisedPort) => OnHeartbeat(server, thread, advertisedPort);
            TreeNode node = (group != 0 ? _protectedRoot! : _normalRoot!).Nodes.Add(line);
            node.Tag = record;
            node.ImageIndex = node.SelectedImageIndex = 0;
        }
        _serverTree.ExpandAll();
    }

    private void SaveServerInfo()
    {
        var manager = _serverManager;
        if (manager is null || manager.Count <= 0) return;
        string path = Path.Combine(AppPath, ServerInfoName);
        var lines = new List<string> { ";微端IP:微端端口 关键字" };
        foreach (var record in manager.Snapshot())
            // Delphi writes Socket.Address even when a domain was configured in Socket.Host.
            lines.Add($"{record.Address}:{record.Port} {record.Keyword}\t{record.Group}");
        File.WriteAllLines(path, lines, _encoding);
    }

    private void OnHeartbeat(MirUpdateServerRecord record, ushort thread, ushort advertisedPort)
    {
        record.SetAdvertisedPort(advertisedPort);
        void Update()
        {
            var node = FindNode(record);
            if (node is null) return;
            node.ImageIndex = node.SelectedImageIndex = 1;
            node.Text = $"{thread} 连接线程：{record.Keyword} 关键字：{advertisedPort}:{record.Port}:{record.Address}";
            _serverTree.Invalidate();
        }
        if (IsHandleCreated && InvokeRequired) BeginInvoke((Action)Update);
        else Update();
    }

    private void AddServerFromEditor()
    {
        if (_serverManager is null) return;
        string ip = _serverAddress.Text.Trim();
        ushort port = unchecked((ushort)(int)_serverPort.Value);
        string keyword = _keyword.Text.Trim();
        if (ip.Length == 0 || port == 0 || keyword.Length == 0) return;
        var record = _serverManager.Add(ip, port, _group.SelectedIndex, keyword);
        record.HeartbeatReceived += (server, thread, advertisedPort) => OnHeartbeat(server, thread, advertisedPort);
        _ = record.ConnectAsync(_lifetime?.Token ?? CancellationToken.None);
        SaveServerInfo();
        var node = (_group.SelectedIndex == 0 ? _normalRoot : _protectedRoot)?.Nodes.Add($"{ip}:{port} {keyword}");
        if (node is not null) { node.Tag = record; node.ImageIndex = node.SelectedImageIndex = 0; }
        Log("添加成功");
    }

    private async Task ModifyServerFromEditorAsync()
    {
        if (_serverManager is null || _serverTree.SelectedNode?.Tag is not MirUpdateServerRecord record) return;
        string ip = _serverAddress.Text.Trim();
        int portInt = decimal.ToInt32(_serverPort.Value);
        string keyword = _keyword.Text.Trim();
        record.Disconnect();
        record.Reconfigure(ip, unchecked((ushort)portInt), _group.SelectedIndex, keyword);
        var node = _serverTree.SelectedNode;
        node.Text = $"{ip}:{unchecked((ushort)portInt)} {keyword}";
        TreeNode? targetRoot = _group.SelectedIndex == 0 ? _normalRoot : _protectedRoot;
        if (targetRoot is not null && node.Parent != targetRoot)
        {
            node.Remove();
            targetRoot.Nodes.Add(node);
        }
        SaveServerInfo();
        await record.ConnectAsync(_lifetime?.Token ?? CancellationToken.None);
        Log("修改成功");
    }

    private void LoadSelectedRecord(MirUpdateServerRecord? record)
    {
        if (record is null) return;
        _serverAddress.Text = record.Address.Length > 0 ? record.Address : record.Host;
        _serverPort.Value = record.Port;
        _keyword.Text = record.Keyword;
        _group.SelectedIndex = record.Group == 0 ? 0 : 1;
    }

    private void ClearLogWithConfirmation()
    {
        if (MessageBox.Show(this, "是否确认清除显示的日志信息？", "确认信息",
                MessageBoxButtons.OKCancel, MessageBoxIcon.Question) == DialogResult.OK)
            _log.Clear();
    }

    private void Log(string message)
    {
        _options.LogSink?.Invoke(message);
        if (!_showLog.Checked || IsDisposed || !IsHandleCreated) return;
        string line = message + "[" + DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + "] ";
        if (InvokeRequired) BeginInvoke((Action)(() => _log.AppendText(line + Environment.NewLine)));
        else _log.AppendText(line + Environment.NewLine);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing &&
            MessageBox.Show(this, "确定要退出程序吗?", "提示", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
        {
            e.Cancel = true;
            return;
        }
        StopGateway();
    }
}

/// <summary>Small INI reader/writer preserving unrelated sections and keys.</summary>
internal sealed class IniDocument
{
    private readonly List<string> _lines;
    private IniDocument(List<string> lines) => _lines = lines;

    public static IniDocument Load(string path, Encoding encoding) =>
        new(File.Exists(path) ? File.ReadAllLines(path, encoding).ToList() : new List<string>());

    public string ReadString(string section, string key, string fallback)
    {
        bool inSection = false;
        foreach (string raw in _lines)
        {
            string line = raw.Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inSection = line[1..^1].Equals(section, StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (!inSection || line.Length == 0 || line.StartsWith(';')) continue;
            int equals = line.IndexOf('=');
            if (equals >= 0 && line[..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                return line[(equals + 1)..].Trim();
        }
        return fallback;
    }

    public int ReadInt32(string section, string key, int fallback) =>
        int.TryParse(ReadString(section, key, fallback.ToString(CultureInfo.InvariantCulture)), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int value) ? value : fallback;

    public bool ReadBoolean(string section, string key, bool fallback)
    {
        string value = ReadString(section, key, fallback ? "True" : "False");
        if (bool.TryParse(value, out bool result)) return result;
        if (value == "1") return true;
        if (value == "0") return false;
        return fallback;
    }

    public void Write(string section, string key, string value)
    {
        int start = -1, end = _lines.Count;
        for (int i = 0; i < _lines.Count; i++)
        {
            string line = _lines[i].Trim();
            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                if (start >= 0) { end = i; break; }
                if (line[1..^1].Equals(section, StringComparison.OrdinalIgnoreCase)) start = i;
            }
        }
        if (start < 0)
        {
            if (_lines.Count > 0 && _lines[^1].Length != 0) _lines.Add(string.Empty);
            _lines.Add($"[{section}]");
            _lines.Add($"{key}={value}");
            return;
        }
        for (int i = start + 1; i < end; i++)
        {
            int equals = _lines[i].IndexOf('=');
            if (equals >= 0 && _lines[i][..equals].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
            {
                _lines[i] = key + "=" + value;
                return;
            }
        }
        _lines.Insert(end, key + "=" + value);
    }

    public void Save(string path, Encoding encoding) => File.WriteAllLines(path, _lines, encoding);
}
