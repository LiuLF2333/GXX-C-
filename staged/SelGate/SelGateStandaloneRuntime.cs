using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

namespace GameOfGeeM2.CSharp.SelGate;

/// <summary>
/// Local, first-party SelGate host. It uses the staged managed listener, upstream reconnect
/// client, INI/profile adapter, IP policy, message codec and session forwarding path so a normal
/// Windows build can be launched and exercised without a deployment-only provider assembly.
/// GameCenter IPC remains optional: it is sent only when a real parent HWND was supplied.
/// </summary>
public sealed class SelGateStandaloneHost : IDisposable, ISelGateMiscRuntime
{
    private readonly SelGateConfigHost _config;
    private readonly StandaloneLog _log;
    private readonly ConcurrentDictionary<int, SelGateSessionAdapter> _liveSessions = new();
    private readonly string[] _arguments;
    private readonly object _loginDataLock = new();
    private SelGateRuntimeComposition? _runtime;
    private SelGateGameCenterIpcAdapter? _ipc;
    private System.Threading.Timer? _messageTimer;
    private string _dataLogPath = string.Empty;
    private int _gameCenterHandle;
    private int _networkCompatibility;
    private int _processorEnabled;
    private int _disposed;

    public SelGateStandaloneHost(string[]? arguments = null)
    {
        _arguments = arguments ?? [];
        string root = Environment.CurrentDirectory;
        _config = new SelGateConfigHost(new SelGateWindowsProfileIniFile(Path.Combine(root, "Config.ini")),
            blockIpFile: Path.Combine(root, "BlockIPList.txt"),
            blockIpAreaFile: Path.Combine(root, "BlockIPAreaList.txt"));
        _log = new StandaloneLog(_config.Config);
        var hooks = new SelGateRuntimeHooks
        {
            InitializeLoggingDirectory = InitializeLoggingDirectory,
            SetMainWindowHandle = hwnd => ProtocolGlobals.g_hMainWnd = hwnd,
            SetGameCenterHandle = handle => { _gameCenterHandle = handle; RebuildIpc(); },
            GetCommandLineInteger = GetCommandLineInteger,
            GetCommandLineString = GetCommandLineString,
            SetNetworkCompatibilityMode = enabled => { Interlocked.Exchange(ref _networkCompatibility, enabled ? 1 : 0); RebuildIpc(); },
            InitializeMessageProcessor = InitializeMessageProcessor,
            DestroyMessageProcessor = DestroyMessageProcessor,
            SetMessageProcessorEnabled = enabled => Interlocked.Exchange(ref _processorEnabled, enabled ? 1 : 0),
            LoadBlockedIpList = _config.Filter.LoadBlockIpList,
            LoadBlockedIpAreaList = _config.Filter.LoadBlockIpAreaList,
            SaveBlockedIpList = _config.Filter.SaveBlockIpList,
            SaveBlockedIpAreaList = _config.Filter.SaveBlockIpAreaList,
            ClearIpConnectionCounters = _config.Filter.ClearConnectOfIp,
            ShowGeneralOptions = ShowGeneralOptions,
            ShowPacketRules = ShowPacketRules,
            KickUser = KickUser,
            SendGameCenterMessage = (ident, text) => _ipc?.SendGameCenterMessage(checked((ushort)ident), text)
        };
        _runtime = new SelGateRuntimeComposition(_config.Config, _log, CreateSession, hooks,
            transportFactory: () => new ManagedSelGateServerComposition(addressFilter: _config.Filter));
        RebuildIpc();
    }

    public ISelGateRuntime Runtime => _runtime ?? throw new ObjectDisposedException(nameof(SelGateStandaloneHost));
    public bool ServiceStarted => _runtime?.ServiceStarted == true;
    public bool KickOverPacketSize => _config.Config.KickOverPacketSize;
    public BlockIpMethod BlockMethod => _config.Config.BlockMethod;
    public bool NetComGate => Volatile.Read(ref _networkCompatibility) != 0;
    public IReadOnlyList<ISelGateMiscSession?> Users => _liveSessions.Values.Cast<ISelGateMiscSession?>().ToArray();
    public Encoding LegacyEncoding => CreateLegacyEncoding();
    public nint GameCenterHandle => _gameCenterHandle;
    public void AddToTemporaryBlockList(int nativeIpAddress) => _config.Filter.AddToTempBlockIpList(nativeIpAddress);
    public void AddToPermanentBlockList(int nativeIpAddress) => _config.Filter.AddToBlockIpList(nativeIpAddress);
    public void FreeSendSocket(ISelGateMiscSession session) => session.CloseClientSocket();
    public void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload) =>
        SelGateMisc.Win32CopyDataAdapter.SendCopyData(targetHandle, wParam, payload.Span);

    private static Encoding CreateLegacyEncoding()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Default;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try
        {
            uint codePage = GetACP();
            return Encoding.GetEncoding(checked((int)codePage), EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException) { return Encoding.Default; }
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private void RebuildIpc()
    {
        _ipc = SelGateGameCenterIpcAdapter.CreateWin32(_gameCenterHandle,
            netComGate: Volatile.Read(ref _networkCompatibility) != 0);
    }

    private SelGateSessionAdapter CreateSession()
    {
        var session = new SelGateSessionAdapter(() => unchecked((uint)Environment.TickCount));
        session.ClientPacketHandler = (ReadOnlySpan<byte> packet, ref bool succeed) => ProcessClientPacket(session, packet, ref succeed);
        session.ServerPacketHandler = (server, packet) => ProcessServerPacket(session, server, packet);
        session.Entered += OnSessionEntered;
        session.Left += OnSessionLeft;
        return session;
    }

    private void OnSessionEntered(SelGateSessionAdapter session)
    {
        TUserObj user = session.User ?? throw new InvalidOperationException("SelGate session has no accepted user.");
        ISelGateGameServerConnection server = session.LastGameServer
            ?? throw new InvalidOperationException("No configured game server is attached to the accepted user.");
        _liveSessions[session.SessionId] = session;
        byte[] registration = Encoding.ASCII.GetBytes($"%O{session.SessionId}/{user.IPAddress}/{user.LocalIPAddress}$");
        server.SendBuffer(registration);
        session.State.ClientConnectTick = unchecked((uint)Environment.TickCount);
        session.State.HandleLogin = 0;
    }

    private void OnSessionLeft(SelGateSessionAdapter session)
    {
        try
        {
            if (session.LastGameServer is { Active: true } server)
                server.SendBuffer(Encoding.ASCII.GetBytes($"%X{session.SessionId}$"));
        }
        finally
        {
            if (session.User is { } user) _config.Filter.DeleteConnectOfIp(user.IPAddressValue);
            _liveSessions.TryRemove(new KeyValuePair<int, SelGateSessionAdapter>(session.SessionId, session));
        }
    }

    private void ProcessClientPacket(SelGateSessionAdapter session, ReadOnlySpan<byte> packet, ref bool succeed)
    {
        TUserObj? user = session.User;
        if (user is null || packet.Length == 0) { succeed = false; return; }

        if (session.State.KickFlag)
        {
            session.State.KickFlag = false;
            succeed = false;
            return;
        }

        var settings = _config.Config.PacketSettings;
        if (packet.Length > settings.NormalClientPacketSize)
        {
            if (_log.CheckLevel(4)) _log.Write($"数据包超长: {packet.Length}");
            SelGateMisc.KickUser(this, session.NativeIpAddress);
            succeed = false;
            return;
        }
        if (packet.Length >= 5 && settings.DefenceCcPacket && ContainsAscii(packet, "HTTP/"))
        {
            if (_log.CheckLevel(6)) _log.Write("CC Attack, Kick: " + session.IpAddress);
            SelGateMisc.KickUser(this, session.NativeIpAddress);
            succeed = false;
            return;
        }
        if (ContainsByte(packet, (byte)'$'))
        {
            if (_log.CheckLevel(6)) _log.Write("$ Attack, Kick: " + session.IpAddress);
            SelGateMisc.KickUser(this, session.NativeIpAddress);
            succeed = false;
            return;
        }
        if (packet.Length < 22)
        {
            if (_log.CheckLevel(6)) _log.Write("$ Attack2, Kick: " + session.IpAddress);
            SelGateMisc.KickUser(this, session.NativeIpAddress);
            succeed = false;
            return;
        }

        Span<byte> decodedHeader = stackalloc byte[16];
        if (EDcode.DecodeBuffer(packet[..22], decodedHeader) < decodedHeader.Length)
        {
            if (_log.CheckLevel(4)) _log.Write("无效的客户端数据包编码: " + session.IpAddress);
            succeed = false;
            return;
        }
        ushort command = BinaryPrimitives.ReadUInt16LittleEndian(decodedHeader[8..]);

        if (Runtime.LoginDataLogging) WriteLoginData(packet, command, session.IpAddress);
        if (session.State.HandleLogin != 0)
        {
            return;
        }

        if (command is not (100 or 101 or 102 or 103 or 105 or 106 or 3006))
        {
            if (_log.CheckLevel(4)) _log.Write($"错误的数据包命令: {command}");
            SelGateMisc.KickUser(this, session.NativeIpAddress);
            succeed = false;
            return;
        }

        session.State.ClientTimeoutTick = unchecked((uint)Environment.TickCount);
        ISelGateGameServerConnection? gameServer = session.LastGameServer;
        if (gameServer?.Active != true) { succeed = false; return; }
        byte[] prefix = Encoding.ASCII.GetBytes($"%A{session.SessionId}/#1");
        byte[] forwarding = new byte[prefix.Length + packet.Length + 2];
        prefix.CopyTo(forwarding, 0);
        packet.CopyTo(forwarding.AsSpan(prefix.Length));
        forwarding[^2] = (byte)'!';
        forwarding[^1] = (byte)'$';
        gameServer.SendBuffer(forwarding);
    }

    private void ProcessServerPacket(SelGateSessionAdapter session, ISelGateGameServerConnection server,
        ReadOnlySpan<byte> packet)
    {
        if (session.State.KickFlag)
        {
            session.State.KickFlag = false;
            session.CloseClientSocket();
            return;
        }
        if (!ReferenceEquals(session.LastGameServer, server)) return;
        TUserObj? user = session.User;
        if (user is null || session.Writer is null) return;
        if (!session.Writer.SendData(user, packet)) session.CloseClientSocket();
    }

    private void WriteLoginData(ReadOnlySpan<byte> packet, ushort command, string ip)
    {
        string day = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        int bucket = DateTime.Now.Hour * 100 + DateTime.Now.Minute / 10;
        string path = Path.Combine(_dataLogPath, day, $"{ip}_{bucket}.txt");
        lock (_loginDataLock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            string value = Encoding.Latin1.GetString(packet);
            int nul = value.IndexOf('\0');
            if (nul >= 0) value = value[..nul];
            File.AppendAllText(path, $"Ident:{command}; {value}{Environment.NewLine}", Encoding.Default);
        }
    }

    private static bool ContainsByte(ReadOnlySpan<byte> buffer, byte value) => buffer.IndexOf(value) >= 0;
    private static bool ContainsAscii(ReadOnlySpan<byte> buffer, string value) =>
        buffer.IndexOf(Encoding.ASCII.GetBytes(value)) >= 0;

    private void InitializeLoggingDirectory(string folderName)
    {
        _dataLogPath = Path.GetFullPath(folderName);
        Directory.CreateDirectory(_dataLogPath);
    }

    private int GetCommandLineInteger(int oneBasedIndex, int defaultValue) =>
        oneBasedIndex > 0 && oneBasedIndex <= _arguments.Length &&
        int.TryParse(_arguments[oneBasedIndex - 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int value)
            ? value : defaultValue;

    private string GetCommandLineString(int oneBasedIndex) =>
        oneBasedIndex > 0 && oneBasedIndex <= _arguments.Length ? _arguments[oneBasedIndex - 1] : string.Empty;

    private void InitializeMessageProcessor()
    {
        _messageTimer ??= new System.Threading.Timer(_ => RunSessionTimeouts(), null, Timeout.Infinite, Timeout.Infinite);
        _messageTimer.Change(1_000, 1_000);
    }

    private void DestroyMessageProcessor()
    {
        _messageTimer?.Dispose();
        _messageTimer = null;
        Interlocked.Exchange(ref _processorEnabled, 0);
    }

    private void RunSessionTimeouts()
    {
        if (Volatile.Read(ref _processorEnabled) == 0 || _runtime?.ServiceStarted != true) return;
        uint now = unchecked((uint)Environment.TickCount);
        uint timeout = unchecked((uint)_config.Config.ClientTimeoutMilliseconds);
        foreach (SelGateSessionAdapter session in _liveSessions.Values)
        {
            if (session.LastGameServer is null) continue;
            if (!session.State.KickFlag)
            {
                if (session.State.HandleLogin >= 3 || unchecked(now - session.State.ClientTimeoutTick) <= timeout) continue;
                session.State.ClientTimeoutTick = now;
                session.SendOutOfConnection(session.State.ServerObject);
                session.State.KickFlag = true;
                SelGateMisc.BlockUser(this, session);
                if (_log.CheckLevel(5)) _log.Write("Client Connect Time Out: " + session.IpAddress);
            }
            else if (unchecked(now - session.State.ClientTimeoutTick) > timeout)
            {
                session.State.ClientTimeoutTick = now;
                session.CloseClientSocket();
            }
        }
    }

    private void KickUser(TUserObj user)
    {
        if (!_config.Config.KickOverPacketSize) return;
        if (_config.Config.BlockMethod is BlockIpMethod.TemporaryBlock or BlockIpMethod.PermanentBlock)
        {
            int address = user.IPAddressValue;
            if (_config.Config.BlockMethod == BlockIpMethod.TemporaryBlock) _config.Filter.AddToTempBlockIpList(address);
            else _config.Filter.AddToBlockIpList(address);
            SelGateMisc.CloseIPConnect(this, address);
        }
        user.Writer?.DeleteSocket(user);
    }

    private void ShowGeneralOptions(IWin32Window owner)
    {
        using var dialog = new GeneralOptionsDialog(_config.Config);
        if (dialog.ShowDialog(owner) == DialogResult.OK) _log.Write("配置已保存。");
    }

    private void ShowPacketRules(IWin32Window owner)
    {
        var host = new StandalonePacketRuleHost(this, _config.Config, _config.Filter);
        var dialogHost = new SelGateDialogHostAdapter(host, generalFactory: _ => new GeneralOptionsDialog(_config.Config));
        dialogHost.ShowPacketRules(owner);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        DestroyMessageProcessor();
        _runtime?.Dispose();
        _runtime = null;
        _config.Dispose();
        _log.Dispose();
    }

    private sealed class StandaloneLog : ISelGateLog, IDisposable
    {
        private readonly object _sync = new();
        private readonly TConfigMgr _config;
        public StandaloneLog(TConfigMgr config) => _config = config;
        public event Action<string>? MessageWritten;
        public bool CheckLevel(int level) => _config.ShowLogLevel >= level;
        public void Write(string message)
        {
            ArgumentNullException.ThrowIfNull(message);
            lock (_sync)
            {
                string line = $"[{DateTime.Now:T}] {message}";
                MessageWritten?.Invoke(line);
                try { File.AppendAllText(Path.Combine(Environment.CurrentDirectory, "SelGate.log"), line + Environment.NewLine, Encoding.Default); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        public void Dispose() => MessageWritten = null;
    }

    private sealed class StandalonePacketRuleHost : IPacketRuleConfigHost
    {
        private readonly SelGateStandaloneHost _owner;
        private readonly TConfigMgr _config;
        private readonly IpAddrFilter _filter;
        private readonly List<PacketRuleEntry> _temporary;
        private readonly List<PacketRuleEntry> _permanent;
        private readonly List<IpAddressRange> _ranges;

        public StandalonePacketRuleHost(SelGateStandaloneHost owner, TConfigMgr config, IpAddrFilter filter)
        {
            _owner = owner; _config = config; _filter = filter;
            _temporary = ToEntries(filter.TemporaryBlockIpList);
            _permanent = ToEntries(filter.BlockIpList);
            _ranges = filter.BlockIpAreaList.Select(ParseRange).Where(x => x is not null).Cast<IpAddressRange>().ToList();
        }

        public PacketRuleSettings Settings => _config.PacketSettings;
        public bool ServiceStarted => _owner.Runtime.ServiceStarted;
        public IList<IPacketRuleSession?> Sessions => _owner._liveSessions.Values.Cast<IPacketRuleSession?>().ToArray();
        public IList<PacketRuleEntry> TemporaryBlockList => _temporary;
        public IList<PacketRuleEntry> PermanentBlockList => _permanent;
        public IList<IpAddressRange> BlockedIpRanges => _ranges;
        public void SaveConfig(int section) => _config.SaveConfig(section);
        public void SaveBlockIpList()
        {
            _filter.ReplaceTempBlockIpList(_temporary.Select(x => x.Address));
            _filter.ReplaceBlockIpList(_permanent.Select(x => x.Address));
            _filter.SaveBlockIpList();
        }
        public void SaveBlockIpAreaList()
        {
            _filter.ReplaceBlockIpAreaList(_ranges.Select(x => x.Text));
            _filter.SaveBlockIpAreaList();
        }
        public void CloseConnectionsFromIp(int nativeIpAddress)
            => SelGateMisc.CloseIPConnect(_owner, nativeIpAddress);
        public bool Confirm(string message, string caption) => MessageBox.Show(message, caption,
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        public void ShowMessage(string message, string caption, MessageBoxIcon icon) => MessageBox.Show(message, caption, MessageBoxButtons.OK, icon);
        public bool TryPrompt(string caption, string prompt, string initialValue, out string value)
        {
            using var dialog = new TextPromptDialog(caption, prompt, initialValue);
            bool accepted = dialog.ShowDialog() == DialogResult.OK;
            value = accepted ? dialog.Value : string.Empty;
            return accepted;
        }

        private static List<PacketRuleEntry> ToEntries(IEnumerable<string> addresses) => addresses
            .Select(address => IPAddress.TryParse(address, out var ip) && ip.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork
                ? new PacketRuleEntry(address, TIOCPAccepter.ToDelphiIPv4(ip)) : null)
            .Where(entry => entry is not null).Cast<PacketRuleEntry>().ToList();

        private static IpAddressRange? ParseRange(string text)
        {
            int separator = text.IndexOf('-');
            if (separator <= 0 || !IPAddress.TryParse(text[..separator], out var low) ||
                !IPAddress.TryParse(text[(separator + 1)..], out var high)) return null;
            uint lo = Reverse(TIOCPAccepter.ToDelphiIPv4(low));
            uint hi = Reverse(TIOCPAccepter.ToDelphiIPv4(high));
            return new IpAddressRange(text, Math.Min(lo, hi), Math.Max(lo, hi));
        }
        private static uint Reverse(int value) => IpAddrFilter.ReverseIp(unchecked((uint)value));
    }
}

internal sealed class TextPromptDialog : Form
{
    private readonly TextBox _text = new();
    public TextPromptDialog(string caption, string prompt, string initialValue)
    {
        Text = caption; Width = 430; Height = 145; StartPosition = FormStartPosition.CenterParent;
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, Padding = new Padding(8) };
        layout.Controls.Add(new Label { Text = prompt, AutoSize = true }, 0, 0);
        _text.Text = initialValue; _text.Dock = DockStyle.Fill; layout.Controls.Add(_text, 0, 1);
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK }; var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
        buttons.Controls.Add(ok); buttons.Controls.Add(cancel); layout.Controls.Add(buttons, 0, 2);
        Controls.Add(layout); AcceptButton = ok; CancelButton = cancel;
    }
    public string Value => _text.Text;
}
