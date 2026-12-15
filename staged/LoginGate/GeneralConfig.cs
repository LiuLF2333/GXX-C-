using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>
/// Managed form port for LoginGate/GeneralConfig.pas. The application host owns the form
/// lifetime; this class owns only the source form's edit, validation, and save behavior.
/// </summary>
public sealed class GeneralConfigForm : Form
{
    private readonly TConfigMgr _config;
    private bool _disposed;

    public Button SaveButton { get; }
    public TextBox TitleEditor { get; }
    public TrackBar LogLevelTrackBar { get; }
    public Label LogLevelCaption { get; }
    public TextBox ServerAddressEditor { get; }
    public TextBox ServerPortEditor { get; }
    public TextBox GatePortEditor { get; }
    public NumericUpDown GateIndexEditor { get; }
    public NumericUpDown GateCountEditor { get; }
    public CheckBox CheckClientVersion { get; }
    public TextBox ClientVersionEditor { get; }

    /// <summary>Source field m_Showed; false while loading controls suppresses edit writes.</summary>
    public bool IsShowingConfiguration { get; private set; }

    public GeneralConfigForm(TConfigMgr config)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        Text = "基本参数 (网络设置需启动生成效)";
        StartPosition = FormStartPosition.Manual;
        ClientSize = new Size(400, 146);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Text = "网关数量：", Left = 8, Top = 8, Width = 205, Height = 129 };
        Controls.Add(group);

        SaveButton = new Button { Text = "确定(&O)", Left = 314, Top = 112, Width = 74, Height = 26 };
        SaveButton.Click += SaveClick;
        Controls.Add(SaveButton);

        Controls.Add(new Label { Text = "标题:", Left = 224, Top = 14, AutoSize = true });
        TitleEditor = new TextBox { Left = 256, Top = 10, Width = 131, Text = "LegendGame" };
        TitleEditor.TextChanged += TitleChanged;
        Controls.Add(TitleEditor);

        LogLevelCaption = new Label { Text = "显示日志等级: 0", Left = 224, Top = 42, Width = 90, AutoSize = false };
        Controls.Add(LogLevelCaption);
        LogLevelTrackBar = new TrackBar { Left = 219, Top = 56, Width = 175, Height = 25, Minimum = 0, Maximum = 10, TickStyle = TickStyle.BottomRight };
        LogLevelTrackBar.ValueChanged += LogLevelChanged;
        Controls.Add(LogLevelTrackBar);

        group.Controls.Add(new Label { Text = "选择编号：          编辑网关设置", Left = 7, Top = 19, Width = 186, AutoSize = false });
        group.Controls.Add(new Label { Text = "服务器地址:", Left = 7, Top = 50, Width = 66, AutoSize = false });
        group.Controls.Add(new Label { Text = "服务器端口:", Left = 7, Top = 74, Width = 66, AutoSize = false });
        group.Controls.Add(new Label { Text = "网关端口:", Left = 8, Top = 98, Width = 54, AutoSize = false });

        GateIndexEditor = new NumericUpDown { Minimum = 1, Maximum = 8, Left = 64, Top = 15, Width = 41 };
        GateIndexEditor.Value = 1;
        GateIndexEditor.ValueChanged += GateIndexChanged;
        group.Controls.Add(GateIndexEditor);

        ServerAddressEditor = new TextBox { Left = 64, Top = 38, Width = 121, MaxLength = 15, Text = "127.0.0.1" };
        ServerAddressEditor.TextChanged += ServerAddressChanged;
        group.Controls.Add(ServerAddressEditor);
        ServerPortEditor = new TextBox { Left = 64, Top = 62, Width = 33, MaxLength = 5, Text = "5000" };
        ServerPortEditor.TextChanged += ServerAddressChanged;
        group.Controls.Add(ServerPortEditor);
        GatePortEditor = new TextBox { Left = 64, Top = 86, Width = 33, MaxLength = 5, Text = "7200" };
        GatePortEditor.TextChanged += ServerAddressChanged;
        group.Controls.Add(GatePortEditor);

        GateCountEditor = new NumericUpDown { Minimum = 1, Maximum = 8, Left = 72, Top = 3, Width = 41 };
        GateCountEditor.ValueChanged += GateCountChanged;
        Controls.Add(GateCountEditor);
        Controls.Add(new Label { Text = "网关数量：", Left = 8, Top = 4, AutoSize = true });

        CheckClientVersion = new CheckBox { Text = "版本号验证：", Left = 224, Top = 84, Width = 87, Height = 17 };
        CheckClientVersion.CheckedChanged += CheckClientVersionChanged;
        Controls.Add(CheckClientVersion);
        ClientVersionEditor = new TextBox { Left = 315, Top = 83, Width = 73, Text = "2013-12-23" };
        ClientVersionEditor.TextChanged += ClientVersionChanged;
        Controls.Add(ClientVersionEditor);

        Load += (_, _) => IsShowingConfiguration = false;
    }

    /// <summary>Matches the caller's m_Showed=false, field copy, m_Showed=true sequence.</summary>
    public void LoadFromConfig()
    {
        ThrowIfDisposed();
        IsShowingConfiguration = false;
        TitleEditor.Text = _config.m_szTitle;
        LogLevelTrackBar.Value = Math.Clamp(_config.m_nShowLogLevel, LogLevelTrackBar.Minimum, LogLevelTrackBar.Maximum);
        CheckClientVersion.Checked = _config.m_boCheckVersion;
        ClientVersionEditor.Text = _config.m_sClientSoftVer;
        GateCountEditor.Value = Math.Clamp(_config.m_nGateCount, (int)GateCountEditor.Minimum, (int)GateCountEditor.Maximum);
        GateIndexEditor.Value = 1;
        SetGateControls(_config.GetGate(1));
        IsShowingConfiguration = true;
    }

    /// <summary>Explicit counterpart to btnSaveClick, useful to hosts with their own dialog shell.</summary>
    public void SaveCurrentConfig()
    {
        ThrowIfDisposed();
        _config.SaveConfig(0);
        Close();
    }

    public static DialogResult ShowForConfiguration(TConfigMgr config, IWin32Window? owner = null)
    {
        using var form = new GeneralConfigForm(config);
        form.LoadFromConfig();
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    private void SaveClick(object? sender, EventArgs e) => SaveCurrentConfig();

    private void TitleChanged(object? sender, EventArgs e)
    {
        if (!IsShowingConfiguration) return;
        _config.m_szTitle = TitleEditor.Text;
    }

    // The original TrackBar handler deliberately has no m_Showed guard.
    private void LogLevelChanged(object? sender, EventArgs e)
    {
        Interlocked.Exchange(ref _config.m_nShowLogLevel, LogLevelTrackBar.Value);
        LogLevelCaption.Text = string.Format("显示日志等级: {0}", _config.m_nShowLogLevel);
    }

    private void GateCountChanged(object? sender, EventArgs e)
    {
        if (!IsShowingConfiguration) return;
        int value = Decimal.ToInt32(GateCountEditor.Value);
        _config.m_nGateCount = value;
        if (GateIndexEditor.Value > value)
            GateIndexEditor.Value = value;
    }

    private void GateIndexChanged(object? sender, EventArgs e)
    {
        if (!IsShowingConfiguration) return;
        IsShowingConfiguration = false;
        try
        {
            if (GateIndexEditor.Value > GateCountEditor.Value)
                GateIndexEditor.Value = GateCountEditor.Value;
            int index = Decimal.ToInt32(GateIndexEditor.Value);
            if (index >= 1 && index <= TConfigMgr.MAX_SERVER_COUNT)
                SetGateControls(_config.GetGate(index));
        }
        finally
        {
            IsShowingConfiguration = true;
        }
    }

    private void SetGateControls(TGameGateList gate)
    {
        ServerAddressEditor.Text = gate.sServerAdress;
        ServerPortEditor.Text = gate.nServerPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
        GatePortEditor.Text = gate.nGatePort.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void ServerAddressChanged(object? sender, EventArgs e)
    {
        if (!IsShowingConfiguration) return;
        int index = Decimal.ToInt32(GateIndexEditor.Value);
        if (index < 1 || index > TConfigMgr.MAX_SERVER_COUNT) return;

        TGameGateList gate = _config.m_xGameGateList[index];
        string address = DelphiTrim(ServerAddressEditor.Text);
        if (WinSock2.inet_addr(address) != WinSock2.INADDR_NONE)
            gate.sServerAdress = address;

        int serverPort = HUtil32.Str_ToInt(DelphiTrim(ServerPortEditor.Text), -1);
        if (serverPort > 0 && serverPort < 65_536)
            gate.nServerPort = serverPort;

        int gatePort = HUtil32.Str_ToInt(DelphiTrim(GatePortEditor.Text), -1);
        if (gatePort > 0 && gatePort < 65_536)
            gate.nGatePort = gatePort;
        _config.m_xGameGateList[index] = gate;
    }

    private void CheckClientVersionChanged(object? sender, EventArgs e)
    {
        if (IsShowingConfiguration)
            _config.m_boCheckVersion = CheckClientVersion.Checked;
    }

    private void ClientVersionChanged(object? sender, EventArgs e)
    {
        if (IsShowingConfiguration)
            _config.m_sClientSoftVer = ClientVersionEditor.Text;
    }

    private static string DelphiTrim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        int start = 0, end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1 ? value : value.Substring(start, end - start + 1);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(GeneralConfigForm));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _disposed = true;
        base.Dispose(disposing);
    }
}
