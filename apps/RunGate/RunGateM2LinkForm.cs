using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

namespace GameOfGeeM2.CSharp.RunGate.App;

/// <summary>A concrete, bounded runtime window. Client serving is explicitly unavailable.</summary>
internal sealed class RunGateM2LinkForm : Form
{
    private readonly ConcurrentQueue<string> _messages = new();
    private readonly TextBox _address = new() { Width = 160 };
    private readonly NumericUpDown _port = new() { Minimum = 1, Maximum = ushort.MaxValue, Width = 90 };
    private readonly Button _connect = new() { Text = "连接 M2", AutoSize = true };
    private readonly Button _stop = new() { Text = "停止", AutoSize = true, Enabled = false };
    private readonly Label _status = new() { AutoSize = true, Text = "尚未启动" };
    private readonly TextBox _log = new() { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both };
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 500 };
    private readonly int _timeout;
    private RunGateM2Link? _link;

    public RunGateM2LinkForm(string configPath)
    {
        var ini = new WindowsRunGateIni(configPath);
        var config = RunGateCoreConfigPolicy.Load(ini, new RunGateCoreConfig());
        _timeout = config.CheckServerTimeoutSeconds;
        Text = "RunGate - M2 连接测试（游戏网关未完成）";
        Width = 900;
        Height = 520;
        StartPosition = FormStartPosition.CenterScreen;
        _address.Text = config.ServerAddress;
        _port.Value = config.ServerPort == 0 ? 5000 : config.ServerPort;
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(6) };
        top.Controls.AddRange([new Label { Text = "M2 IPv4", AutoSize = true, Padding = new Padding(0, 6, 0, 0) }, _address, _port, _connect, _stop, _status]);
        var scope = new Label
        {
            Dock = DockStyle.Top,
            Height = 62,
            Padding = new Padding(6),
            Text = "可测试真实 M2 TCP 连接、版本握手、心跳、确认和 8 秒重连。\r\n游戏客户端监听、转发、反外挂、DB Socket 和下载服务尚未完成；收到业务包将明确报错并断开。"
        };
        Controls.Add(_log);
        Controls.Add(scope);
        Controls.Add(top);
        _connect.Click += (_, _) => StartLink();
        _stop.Click += (_, _) => StopLink();
        _timer.Tick += (_, _) => RefreshLink();
        _timer.Start();
        _messages.Enqueue($"配置路径：{Path.GetFullPath(configPath)}");
    }

    private void StartLink()
    {
        try
        {
            _link?.Dispose();
            _link = new RunGateM2Link(_address.Text.Trim(), checked((ushort)_port.Value), _timeout);
            _link.Log += message => _messages.Enqueue(message);
            _link.Start();
            _connect.Enabled = _address.Enabled = _port.Enabled = false;
            _stop.Enabled = true;
        }
        catch (Exception ex) { _messages.Enqueue("无法启动连接：" + ex.GetBaseException().Message); }
    }

    private void StopLink()
    {
        _link?.Stop();
        _connect.Enabled = _address.Enabled = _port.Enabled = true;
        _stop.Enabled = false;
    }

    private void RefreshLink()
    {
        _link?.Poll();
        if (_link is { } link)
            _status.Text = link.ProtocolFailed ? "业务包未迁入，已停止" :
                link.IsConnected ? $"M2 已连接，收 {link.ReceivedBytes} / 发 {link.SentBytes} 字节" :
                link.IsConnecting ? "正在连接 M2" : link.IsStarted ? "等待重连" : "已停止";
        while (_messages.TryDequeue(out string? line))
            _log.AppendText($"{DateTime.Now:HH:mm:ss} {line}{Environment.NewLine}");
        if (_log.TextLength > 200000) _log.Text = _log.Text[^100000..];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _timer.Dispose(); _link?.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>Concrete Windows profile API adapter for RunGate's existing Config.ini schema.</summary>
internal sealed class WindowsRunGateIni(string path) : IRunGateCoreConfigIni
{
    private readonly string _path = Path.GetFullPath(path);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileString(string section, string key, string fallback, StringBuilder value, uint size, string path);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileString(string section, string key, string value, string path);

    public string ReadString(string section, string key, string fallback)
    {
        var value = new StringBuilder(32768);
        GetPrivateProfileString(section, key, fallback, value, (uint)value.Capacity, _path);
        return value.ToString();
    }
    public int ReadInteger(string section, string key, int fallback)
    {
        string text = ReadString(section, key, fallback.ToString(CultureInfo.InvariantCulture)).Trim();
        if (text.StartsWith('$') && uint.TryParse(text.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint hex))
            return unchecked((int)hex);
        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : fallback;
    }
    public bool ReadBool(string section, string key, bool fallback) => ReadInteger(section, key, fallback ? 1 : 0) != 0;
    public void WriteString(string section, string key, string value)
    {
        if (!WritePrivateProfileString(section, key, value, _path))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
    }
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString(CultureInfo.InvariantCulture));
    public void WriteBool(string section, string key, bool value) => WriteInteger(section, key, value ? 1 : 0);
}
