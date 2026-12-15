using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.SelGate;

[System.ComponentModel.DesignerCategory("Form")]
internal sealed partial class GeneralOptionsDialog : Form
{
    private readonly TConfigMgr _config;
    private bool _loading;
    private int _loadedGateIndex;

    public GeneralOptionsDialog(TConfigMgr config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        InitializeComponent();
        Font = new System.Drawing.Font("宋体", 9f, System.Drawing.FontStyle.Regular,
            System.Drawing.GraphicsUnit.Point, 1);

        _count.ValueChanged += GateCountChanged;
        _index.ValueChanged += GateIndexChanged;
        _address.TextChanged += (_, _) => ApplyGate();
        _serverPort.TextChanged += (_, _) => ApplyGate();
        _gatePort.TextChanged += (_, _) => ApplyGate();
        _title.TextChanged += (_, _) =>
        {
            if (!_loading) _config.Title = _title.Text;
        };
        _logLevel.ValueChanged += (_, _) =>
        {
            _config.ShowLogLevel = _logLevel.Value;
            UpdateLogLevelCaption();
        };
        _save.Click += (_, _) => Save();

        _loading = true;
        _title.Text = config.Title;
        _count.Value = Math.Clamp(config.GateCount, 1, (int)_count.Maximum);
        _index.Maximum = _count.Value;
        _index.Value = 1;
        _logLevel.Value = Math.Clamp(config.ShowLogLevel, _logLevel.Minimum, _logLevel.Maximum);
        UpdateLogLevelCaption();
        _loading = false;
        LoadGate();
    }

    private void GateCountChanged(object? sender, EventArgs e)
    {
        if (_loading) return;
        _config.GateCount = (int)_count.Value;
        if (_index.Value > _count.Value) _index.Value = _count.Value;
        _index.Maximum = _count.Value;
    }

    private void GateIndexChanged(object? sender, EventArgs e)
    {
        if (_loading) return;
        ApplyGate();
        LoadGate();
    }

    private void LoadGate()
    {
        if (_loading) return;
        _loading = true;
        int index = (int)_index.Value;
        TGameGateList gate = _config.GetGameGate(index);
        _address.Text = gate.ServerAddress;
        _serverPort.Text = gate.ServerPort.ToString(CultureInfo.InvariantCulture);
        _gatePort.Text = gate.GatePort.ToString(CultureInfo.InvariantCulture);
        _loadedGateIndex = index;
        _loading = false;
    }

    private void ApplyGate()
    {
        if (_loading || _loadedGateIndex < 1) return;
        TGameGateList current = _config.GetGameGate(_loadedGateIndex);
        string address = current.ServerAddress;
        string candidateAddress = _address.Text.Trim();
        if (IPAddress.TryParse(candidateAddress, out IPAddress? ip) && ip.AddressFamily == AddressFamily.InterNetwork)
            address = candidateAddress;
        int serverPort = TryPort(_serverPort.Text, out int parsedServerPort) ? parsedServerPort : current.ServerPort;
        int gatePort = TryPort(_gatePort.Text, out int parsedGatePort) ? parsedGatePort : current.GatePort;
        _config.SetGameGate(_loadedGateIndex, new TGameGateList(address, serverPort, gatePort));
    }

    private static bool TryPort(string text, out int port) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out port) && port is > 0 and < 65536;

    private void UpdateLogLevelCaption() => _logLevelLabel.Text = $"显示日志等级: {_config.ShowLogLevel}";

    private void Save()
    {
        ApplyGate();
        _config.Title = _title.Text;
        _config.GateCount = (int)_count.Value;
        _config.SaveConfig(0);
    }
}
