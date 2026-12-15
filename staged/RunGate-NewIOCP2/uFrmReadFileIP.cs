using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Values edited by the Delphi uFrmReadFileIP settings dialog.
/// </summary>
public sealed record ReadFileIpSettings(
    string ReadDenyIpFile,
    int ReadDenyIpTime,
    string DownloadDenyIpUrl,
    int DownloadDenyIpTime,
    string ReadPassIpFile,
    int ReadPassIpTime,
    string DownloadPassIpUrl,
    int DownloadPassIpTime,
    string ReadDenyMacFile,
    int ReadDenyMacTime,
    string DownloadDenyMacUrl,
    int DownloadDenyMacTime,
    bool OnlyWhiteListLink);

/// <summary>
/// Adapter for GateShare globals and the Config.ini writes performed by the original dialog.
/// The source unit edits scheduling/URL settings; it does not itself read IP/MAC files.
/// </summary>
public interface IReadFileIpHost
{
    Point MainFormLocation { get; }
    ReadFileIpSettings GetSettings();
    void SetSettings(ReadFileIpSettings settings);
    void WriteIniString(string section, string key, string value);
    void WriteIniInteger(string section, string key, int value);
    void WriteIniBoolean(string section, string key, bool value);
}

/// <summary>Windows Forms port of Delphi TFrmReadFileIP.</summary>
public sealed class ReadFileIpForm : Form
{
    private const string GateClass = "GameGate";
    private readonly IReadFileIpHost _host;

    private readonly TextBox _readDenyIpFile = new();
    private readonly NumericUpDown _readDenyIpTime = Seconds();
    private readonly TextBox _downloadDenyIpUrl = new();
    private readonly NumericUpDown _downloadDenyIpTime = Minutes();
    private readonly TextBox _readPassIpFile = new();
    private readonly NumericUpDown _readPassIpTime = Seconds();
    private readonly TextBox _downloadPassIpUrl = new();
    private readonly NumericUpDown _downloadPassIpTime = Minutes();
    private readonly TextBox _readDenyMacFile = new();
    private readonly NumericUpDown _readDenyMacTime = Seconds();
    private readonly TextBox _downloadDenyMacUrl = new();
    private readonly NumericUpDown _downloadDenyMacTime = Minutes();
    private readonly CheckBox _onlyWhiteListLink = new();

    public ReadFileIpForm(IReadFileIpHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "防御设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(554, 284);
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Location = new Point(_host.MainFormLocation.X, _host.MainFormLocation.Y + 20);

        BuildLayout();
        LoadSettings();
    }

    public static bool ShowFor(Form owner, IReadFileIpHost host)
    {
        ArgumentNullException.ThrowIfNull(owner);
        using var form = new ReadFileIpForm(host)
        {
            StartPosition = FormStartPosition.Manual,
            Location = new Point(owner.Left, owner.Top + 20)
        };
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    /// <summary>Copies the current GateShare values into the controls.</summary>
    public void LoadSettings()
    {
        var settings = _host.GetSettings();
        _readDenyIpFile.Text = settings.ReadDenyIpFile;
        _readDenyIpTime.Value = Clamp(_readDenyIpTime, settings.ReadDenyIpTime);
        _downloadDenyIpUrl.Text = settings.DownloadDenyIpUrl;
        _downloadDenyIpTime.Value = Clamp(_downloadDenyIpTime, settings.DownloadDenyIpTime);
        _readPassIpFile.Text = settings.ReadPassIpFile;
        _readPassIpTime.Value = Clamp(_readPassIpTime, settings.ReadPassIpTime);
        _downloadPassIpUrl.Text = settings.DownloadPassIpUrl;
        _downloadPassIpTime.Value = Clamp(_downloadPassIpTime, settings.DownloadPassIpTime);
        _readDenyMacFile.Text = settings.ReadDenyMacFile;
        _readDenyMacTime.Value = Clamp(_readDenyMacTime, settings.ReadDenyMacTime);
        _downloadDenyMacUrl.Text = settings.DownloadDenyMacUrl;
        _downloadDenyMacTime.Value = Clamp(_downloadDenyMacTime, settings.DownloadDenyMacTime);
        _onlyWhiteListLink.Checked = settings.OnlyWhiteListLink;
    }

    /// <summary>
    /// Applies settings to GateShare first, then persists keys in the source order.
    /// A host write failure therefore leaves the same partial-update shape as Delphi.
    /// </summary>
    public void SaveSettings()
    {
        var settings = new ReadFileIpSettings(
            Wave8_077_DelphiSysUtilsTrimPolicy.Trim(_readDenyIpFile.Text), (int)_readDenyIpTime.Value,
            Wave8_077_DelphiSysUtilsTrimPolicy.Trim(_downloadDenyIpUrl.Text), (int)_downloadDenyIpTime.Value,
            Wave8_077_DelphiSysUtilsTrimPolicy.Trim(_readPassIpFile.Text), (int)_readPassIpTime.Value,
            Wave8_077_DelphiSysUtilsTrimPolicy.Trim(_downloadPassIpUrl.Text), (int)_downloadPassIpTime.Value,
            Wave8_077_DelphiSysUtilsTrimPolicy.Trim(_readDenyMacFile.Text), (int)_readDenyMacTime.Value,
            Wave8_077_DelphiSysUtilsTrimPolicy.Trim(_downloadDenyMacUrl.Text), (int)_downloadDenyMacTime.Value,
            _onlyWhiteListLink.Checked);

        _host.SetSettings(settings);
        _host.WriteIniString(GateClass, "FYReadDenyIPFile", settings.ReadDenyIpFile);
        _host.WriteIniInteger(GateClass, "FYReadDenyIPTime", settings.ReadDenyIpTime);
        _host.WriteIniString(GateClass, "FYDownDenyIPUrl", settings.DownloadDenyIpUrl);
        _host.WriteIniInteger(GateClass, "FYDownDenyIPTime", settings.DownloadDenyIpTime);
        _host.WriteIniString(GateClass, "FYReadPassIPFile", settings.ReadPassIpFile);
        _host.WriteIniInteger(GateClass, "FYReadPassIPTime", settings.ReadPassIpTime);
        _host.WriteIniString(GateClass, "FYDownPassIPUrl", settings.DownloadPassIpUrl);
        _host.WriteIniInteger(GateClass, "FYDownPassIPTime", settings.DownloadPassIpTime);
        _host.WriteIniString(GateClass, "FYReadDenyMACFile", settings.ReadDenyMacFile);
        _host.WriteIniInteger(GateClass, "FYReadDenyMACTime", settings.ReadDenyMacTime);
        _host.WriteIniString(GateClass, "FYDownDenyMACUrl", settings.DownloadDenyMacUrl);
        _host.WriteIniInteger(GateClass, "FYDownDenyMACTime", settings.DownloadDenyMacTime);
        _host.WriteIniBoolean(GateClass, "OnlyWhiteListLink", settings.OnlyWhiteListLink);
        DialogResult = DialogResult.OK;
    }

    private void BuildLayout()
    {
        var deny = BuildSection("过滤列表", "读取本地IP列表:", "下载远程IP地址:", 7,
            _readDenyIpFile, _readDenyIpTime, _downloadDenyIpUrl, _downloadDenyIpTime);
        var pass = BuildSection("绿色通道", "读取本地IP列表:", "下载远程IP地址:", 92,
            _readPassIpFile, _readPassIpTime, _downloadPassIpUrl, _downloadPassIpTime);
        var mac = BuildSection("机器码过滤列表（引擎配置）", "本地机器码列表:", "下载远程机器码:", 175,
            _readDenyMacFile, _readDenyMacTime, _downloadDenyMacUrl, _downloadDenyMacTime);
        Controls.Add(deny);
        Controls.Add(pass);
        Controls.Add(mac);

        _onlyWhiteListLink.Text = "只允许绿色通道（白名单）连接";
        _onlyWhiteListLink.Location = new Point(8, 258);
        _onlyWhiteListLink.Size = new Size(260, 20);
        Controls.Add(_onlyWhiteListLink);

        var ok = new Button { Text = "确定(&O)", Location = new Point(469, 254), Size = new Size(75, 25) };
        ok.Click += (_, _) => SaveSettings();
        Controls.Add(ok);
        AcceptButton = ok;
    }

    private static GroupBox BuildSection(string title, string localCaption, string remoteCaption, int top,
        TextBox localPath, NumericUpDown localTime, TextBox remoteUrl, NumericUpDown downloadTime)
    {
        var group = new GroupBox
        {
            Text = title,
            Location = new Point(7, top),
            Size = new Size(538, 74)
        };
        AddRow(group, localCaption, "读取间隔:", "秒", 17, localPath, localTime);
        AddRow(group, remoteCaption, "下载间隔:", "分", 44, remoteUrl, downloadTime);
        return group;
    }

    private static void AddRow(Control parent, string pathCaption, string timeCaption, string unit, int top,
        TextBox path, NumericUpDown time)
    {
        parent.Controls.Add(new Label { Text = pathCaption, Location = new Point(8, top + 4), Size = new Size(92, 18) });
        path.Location = new Point(100, top);
        path.Size = new Size(280, 20);
        parent.Controls.Add(path);
        parent.Controls.Add(new Label { Text = timeCaption, Location = new Point(386, top + 4), Size = new Size(56, 18) });
        time.Location = new Point(442, top - 1);
        time.Size = new Size(72, 21);
        parent.Controls.Add(time);
        parent.Controls.Add(new Label { Text = unit, Location = new Point(516, top + 4), Size = new Size(18, 18) });
    }

    private static NumericUpDown Seconds() => Number(60, 600_000_000, 60, 10);
    private static NumericUpDown Minutes() => Number(2, 120, 60, 10);

    private static NumericUpDown Number(int min, int max, int value, int increment) => new()
    {
        Minimum = min,
        Maximum = max,
        Value = value,
        Increment = increment
    };

    private static decimal Clamp(NumericUpDown control, int value) =>
        Math.Clamp((decimal)value, control.Minimum, control.Maximum);
}
