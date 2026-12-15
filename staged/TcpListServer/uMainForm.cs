using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

namespace GameOfGeeM2.CSharp.TcpListServer;

/// <summary>
/// Managed replacement for the recovered Delphi TfrmMain.  The VCL controls and
/// DIOCP server are represented by WinForms and <see cref="TcpListListener"/>;
/// the recovered wire contract is preserved (0x5676CF96, length, GBK file name,
/// then a little-endian payload length and payload, followed by disconnect).
/// </summary>
public sealed partial class TfrmMain : Form
{
    private const uint PacketMagic = 0x5676CF96;
    private const int MaxRequestName = 0x1ff;
    private const string AutoRunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
    private const string AutoRunValue = "GxxTcpListService";

    private readonly IPAddress listenAddress;
    private readonly List<ListDataInfo> rows = new();
    private readonly string setupPath = Path.Combine(AppContext.BaseDirectory, "Setup.ini");
    private ServerListData? listData;
    private TcpListListener? server;

    public TfrmMain() : this(IPAddress.Any) { }

    /// <summary>Explicit bind-address overload; the default preserves Delphi's all-interface binding.</summary>
    public TfrmMain(IPAddress listenAddress)
    {
        this.listenAddress = listenAddress ?? throw new ArgumentNullException(nameof(listenAddress));
        InitializeComponent();
        lvServerList.RetrieveVirtualItem += LvServerListData;
        lvServerList.DoubleClick += LvServerListDblClick;
        btnRunStop.Click += btnRunStopClick;
        btnReadList.Click += btnReadListClick;
        btnOpenDir.Click += btnOpenDirClick;
        chkShowLog.CheckedChanged += chkShowLogClick;
        chkAutoRun.CheckedChanged += chkAutoRunClick;
        chkAutoRead.CheckedChanged += chkAutoReadClick;
        seReadInterval.ValueChanged += seReadIntervalChange;
        edtServerPort.TextChanged += edtServerPortChange;
        edtMaxSilenceTime.TextChanged += edtMaxSilenceTimeChange;
        tmrAutoRead.Tick += tmrAutoReadTimer;
        Shown += (_, _) => FormCreate();
        FormClosing += (_, _) => FormDestroy();
    }

    public int LinkSilenceTime { get; private set; } = 5;
    public ushort ServerPort { get; private set; } = 1923;
    public int AutoReadFileTime { get; private set; } = 15;
    public bool AutoReadFile { get; private set; }
    public bool IsShowLog { get; private set; } = true;
    public string ListDirectory { get; private set; } = "列表目录";
    public bool IsRunning => server?.Active == true;

    private void FormCreate()
    {
        LoadConfig();
        InitListDir();
        chkAutoRun.Checked = IsAutoRunRegistered();
        listData = new ServerListData(ListDirectory, OnListUpdated);
        if (IsStartRequested(Environment.GetCommandLineArgs().Skip(1).ToArray()))
        {
            BeginInvoke((Action)btnRunStop.PerformClick);
        }
    }

    private void FormDestroy()
    {
        StopServer();
        listData?.Dispose();
        listData = null;
        SaveConfig();
    }

    private void LoadConfig()
    {
        var ini = IniFile.Load(setupPath);
        LinkSilenceTime = ini.GetInt("Setup", "LinkSilenceTime", 5);
        // Delphi stores the INI integer into a Word field (AX), so values are
        // narrowed with two's-complement wrap rather than clamped.
        ServerPort = unchecked((ushort)ini.GetInt("Setup", "ServerPort", 1923));
        AutoReadFileTime = Math.Max(1, ini.GetInt("Setup", "AutoReadFileTime", 15));
        AutoReadFile = ini.GetBool("Setup", "AutoReadFile", true);
        IsShowLog = ini.GetBool("Setup", "IsShowLog", true);
        PushConfigToControls();
    }

    private void SaveConfig()
    {
        PullConfigFromControls();
        var ini = IniFile.Load(setupPath);
        ini.Set("Setup", "LinkSilenceTime", LinkSilenceTime.ToString(CultureInfo.InvariantCulture));
        ini.Set("Setup", "ServerPort", ServerPort.ToString(CultureInfo.InvariantCulture));
        ini.Set("Setup", "AutoReadFileTime", AutoReadFileTime.ToString(CultureInfo.InvariantCulture));
        ini.Set("Setup", "AutoReadFile", AutoReadFile ? "1" : "0");
        ini.Set("Setup", "IsShowLog", IsShowLog ? "1" : "0");
        ini.Save(setupPath);
    }

    private void PushConfigToControls()
    {
        edtServerPort.Text = ServerPort.ToString(CultureInfo.InvariantCulture);
        edtMaxSilenceTime.Text = LinkSilenceTime.ToString(CultureInfo.InvariantCulture);
        seReadInterval.Value = Math.Clamp(AutoReadFileTime, (int)seReadInterval.Minimum, (int)seReadInterval.Maximum);
        chkShowLog.Checked = IsShowLog;
        chkAutoRead.Checked = AutoReadFile;
        edtListDir.Text = ListDirectory;
        tmrAutoRead.Interval = Math.Max(1, AutoReadFileTime) * 1000;
        tmrAutoRead.Enabled = AutoReadFile;
    }

    private void PullConfigFromControls()
    {
        if (int.TryParse(edtServerPort.Text.Trim(), out var port)) ServerPort = unchecked((ushort)port);
        if (int.TryParse(edtMaxSilenceTime.Text.Trim(), out var silence)) LinkSilenceTime = silence;
        AutoReadFileTime = (int)seReadInterval.Value;
        AutoReadFile = chkAutoRead.Checked;
        IsShowLog = chkShowLog.Checked;
    }

    private void InitListDir()
    {
        if (string.IsNullOrWhiteSpace(ListDirectory)) ListDirectory = edtListDir.Text.Trim();
        Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, ListDirectory));
        edtListDir.Text = ListDirectory;
    }

    private void OnListUpdated(IReadOnlyList<ListDataInfo> values)
    {
        void Update()
        {
            rows.Clear(); rows.AddRange(values);
            lvServerList.VirtualListSize = rows.Count;
            lvServerList.Invalidate();
        }
        if (IsDisposed) return;
        if (InvokeRequired) BeginInvoke(Update); else Update();
    }

    private void AddLog(string message)
    {
        if (!IsShowLog) return;
        void Write() { if (ShouldClearLog(mmoLog.Lines.Length)) mmoLog.Clear(); mmoLog.AppendText($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}"); }
        if (InvokeRequired) BeginInvoke(Write); else Write();
    }

    internal static bool ShouldClearLog(int lineCount) => lineCount > 500;

    internal static bool TryGetDoubleClickRow(int hitItemIndex, int rowCount, out int rowIndex)
    {
        rowIndex = hitItemIndex;
        return hitItemIndex >= 0 && hitItemIndex < rowCount;
    }

    internal static bool IsStartRequested(IReadOnlyList<string> arguments) =>
        arguments.Count == 1 && string.Equals(arguments[0], "-Start", StringComparison.OrdinalIgnoreCase);

    private void StartServer()
    {
        if (server?.Active == true) return;
        PullConfigFromControls();
        server = new TcpListListener(ServerPort, () => listData, AddLog, listenAddress) { MaxSilenceTime = Math.Max(LinkSilenceTime, 5000) };
        if (server.Start()) { btnRunStop.Text = "停止"; AddLog($"监听 {ServerPort}"); }
        else { server.Dispose(); server = null; }
    }

    private void StopServer()
    {
        server?.Dispose(); server = null; btnRunStop.Text = "运行";
    }

    private void btnRunStopClick(object? sender, EventArgs e)
    {
        if (IsRunning) StopServer(); else { StartServer(); if (IsRunning) tmrAutoReadTimer(null, EventArgs.Empty); }
    }

    private void btnReadListClick(object? sender, EventArgs e) { listData?.ReloadListData(); }
    private void chkShowLogClick(object? sender, EventArgs e) => IsShowLog = chkShowLog.Checked;
    private void chkAutoReadClick(object? sender, EventArgs e) { AutoReadFile = chkAutoRead.Checked; tmrAutoRead.Interval = Math.Max(1, AutoReadFileTime) * 1000; tmrAutoRead.Enabled = AutoReadFile; }
    private void seReadIntervalChange(object? sender, EventArgs e) => AutoReadFileTime = (int)seReadInterval.Value;
    private void edtServerPortChange(object? sender, EventArgs e) =>
        ServerPort = Wave7ServerPortChangePolicy.Apply(() => edtServerPort.Text);
    private void edtMaxSilenceTimeChange(object? sender, EventArgs e) { if (int.TryParse(edtMaxSilenceTime.Text, out var v)) LinkSilenceTime = v; }
    private void tmrAutoReadTimer(object? sender, EventArgs e) { if (IsRunning) _ = Task.Run(() => listData?.ReloadListData()); }

    private void btnOpenDirClick(object? sender, EventArgs e)
    {
        var path = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, ListDirectory));
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    private void chkAutoRunClick(object? sender, EventArgs e)
    {
        if (IsAutoRunRegistered() == chkAutoRun.Checked) return;
        // The Delphi implementation writes HKCU Run. Keep this behavior behind a
        // best-effort managed registry adapter so non-Windows hosts can still load.
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AutoRunKey);
            if (key is null) return;
            if (chkAutoRun.Checked) key.SetValue(AutoRunValue, $"{Application.ExecutablePath} -start");
            else key.DeleteValue(AutoRunValue, false);
        }
        catch (Exception ex) { AddLog($"自启动设置失败: {ex.Message}"); }
    }

    private bool IsAutoRunRegistered()
    {
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(AutoRunKey);
            var value = key?.GetValue(AutoRunValue) as string ?? string.Empty;
            var match = Regex.Match(value, @"^\s*(\S+)\s+(-start)\s*$", RegexOptions.IgnoreCase);
            return match.Success && string.Equals(match.Groups[1].Value.Trim('"'), Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)
                && string.Equals(match.Groups[2].Value, "-start", StringComparison.OrdinalIgnoreCase);
        }
        catch { return false; }
    }

    private void LvServerListData(object? sender, RetrieveVirtualItemEventArgs e)
    {
        if (e.ItemIndex < 0 || e.ItemIndex >= rows.Count) { e.Item = new ListViewItem(); return; }
        var row = rows[e.ItemIndex];
        e.Item = new ListViewItem(e.ItemIndex.ToString("D6", CultureInfo.InvariantCulture)) { SubItems = { row.Name, row.CreatedAt.ToString("yyyy-MM-dd HH:mm:ss"), row.Md5 } };
    }

    private void LvServerListDblClick(object? sender, EventArgs e)
    {
        var hit = lvServerList.HitTest(lvServerList.PointToClient(Cursor.Position));
        if (!TryGetDoubleClickRow(hit.Item?.Index ?? -1, rows.Count, out var index)) return;
        var path = Path.Combine(AppContext.BaseDirectory, ListDirectory, rows[index].Name);
        if (File.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}

internal sealed class TcpListListener : IDisposable
{
    private static readonly Encoding Gbk = CreateGbkEncoding();
    private readonly int port;
    private readonly Func<ServerListData?> source;
    private readonly Action<string> log;
    private readonly IPAddress listenAddress;
    private TcpListener? listener;
    private CancellationTokenSource? cancel;
    public TcpListListener(int port, Func<ServerListData?> source, Action<string> log, IPAddress? listenAddress = null)
    { this.port = port; this.source = source; this.log = log; this.listenAddress = listenAddress ?? IPAddress.Any; }
    public int MaxSilenceTime { get; set; } = 5000;
    public bool Active => listener is not null;
    internal int BoundPort => (listener?.LocalEndpoint as IPEndPoint)?.Port ?? 0;
    public bool Start()
    {
        try { listener = new TcpListener(listenAddress, port); listener.Start(); cancel = new CancellationTokenSource(); _ = AcceptLoop(cancel.Token); return true; }
        catch (SocketException ex) { log($"监听失败: {ex.Message}"); return false; }
    }
    private async Task AcceptLoop(CancellationToken token)
    {
        while (!token.IsCancellationRequested && listener is not null)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(token);
                log($"{client.Client.RemoteEndPoint} 登录");
                _ = Handle(client, token);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch (Exception ex) { log($"接收连接失败: {ex.Message}"); }
        }
    }
    private async Task Handle(TcpClient client, CancellationToken token)
    {
        using (client)
        using (var stream = client.GetStream())
        {
            client.ReceiveTimeout = MaxSilenceTime; client.SendTimeout = MaxSilenceTime;
            try
            {
                while (!token.IsCancellationRequested)
                {
                    using var idleTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                    idleTimeout.CancelAfter(MaxSilenceTime);
                    var receiveToken = idleTimeout.Token;
                    var head = new byte[8];
                    if (!await ReadExact(stream, head, receiveToken)) return;
                    if (BitConverter.ToUInt32(head, 0) != 0x5676CF96) return;
                    int length = BitConverter.ToInt32(head, 4);
                    if (length <= 0 || length > 0x1ff) return;
                    var name = new byte[length];
                    if (!await ReadExact(stream, name, receiveToken)) return;
                    var data = source()?.GetListFileData(Gbk.GetString(name));
                    // Delphi sends no bytes and leaves the socket open when the requested
                    // list is missing or empty, so the client may ask again on this connection.
                    if (data is null || data.Length == 0) continue;
                    await stream.WriteAsync(BitConverter.GetBytes(data.Length), token);
                    await stream.WriteAsync(data, token);
                    return;
                }
            }
            catch (OperationCanceledException) { }
        }
    }
    private static async Task<bool> ReadExact(NetworkStream stream, byte[] buffer, CancellationToken token)
    {
        var read = 0; while (read < buffer.Length) { var n = await stream.ReadAsync(buffer.AsMemory(read), token); if (n == 0) return false; read += n; } return true;
    }
    private static Encoding CreateGbkEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(936);
    }
    public void Dispose() { cancel?.Cancel(); listener?.Stop(); listener = null; cancel?.Dispose(); cancel = null; }
}

internal sealed class IniFile
{
    // Delphi's TIniFile is backed by the Windows profile API.  Its file
    // representation follows the process ANSI code page, whereas
    // File.ReadLines/StreamWriter use UTF-8 on modern .NET.  Keep the
    // persisted Setup.ini bytes compatible with the original service.
    private static readonly Encoding LegacyEncoding = CreateLegacyEncoding();
    private readonly Dictionary<string, Dictionary<string, string>> values = new(StringComparer.OrdinalIgnoreCase);
    public static IniFile Load(string path)
    {
        var ini = new IniFile(); if (!File.Exists(path)) return ini;
        string section = string.Empty;
        foreach (var raw in File.ReadLines(path, LegacyEncoding)) { var line = raw.Trim(); if (line.StartsWith("[") && line.EndsWith("]")) { section = line[1..^1]; continue; } var p = line.IndexOf('='); if (p > 0) ini.Set(section, line[..p].Trim(), line[(p + 1)..].Trim()); }
        return ini;
    }
    public string Get(string section, string key, string fallback) => values.TryGetValue(section, out var map) && map.TryGetValue(key, out var v) ? v : fallback;
    public int GetInt(string s, string k, int d) => int.TryParse(Get(s, k, d.ToString(CultureInfo.InvariantCulture)), out var v) ? v : d;
    public bool GetBool(string s, string k, bool d) { var v = Get(s, k, d ? "1" : "0").Trim(); return v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase); }
    public void Set(string section, string key, string value) { if (!values.TryGetValue(section, out var map)) values[section] = map = new(StringComparer.OrdinalIgnoreCase); map[key] = value; }
    public void Save(string path) { Directory.CreateDirectory(Path.GetDirectoryName(path)!); using var w = new StreamWriter(path, false, LegacyEncoding); foreach (var section in values) { w.WriteLine($"[{section.Key}]"); foreach (var item in section.Value) w.WriteLine($"{item.Key}={item.Value}"); w.WriteLine(); } }

    internal static Encoding GetLegacyEncoding() => LegacyEncoding;

    private static Encoding CreateLegacyEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 936;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
