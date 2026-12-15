// First-party port of GameOfGeeM2/LogDataServer/uFrmRemoteQuerySetting.pas.
// Delphi globals, the synchronized address list, and TIniFile persistence are
// supplied by the LogDataServer host through IRemoteQuerySettingsHost.

using System.Drawing;
using System.Globalization;
using System.ComponentModel;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

namespace GameOfGeeM2.CSharp.LogDataServer;

/// <summary>
/// Adapts the Delphi globals and TSafeHashStringList used by the settings form.
/// LockAllowedControlIps must return a lease that releases the same lock on dispose.
/// </summary>
public interface IRemoteQuerySettingsHost
{
    int ControlPort { get; set; }
    string ControlPassword { get; set; }
    string ControlIpFile { get; }
    IList<string> ControlIpList { get; }

    IDisposable LockAllowedControlIps();
    void SaveAllowedControlIps(string path);
    void SaveSetupValues(string iniPath, int port, string password);
}

/// <summary>Remote-control listener settings and its permanent-IP allow list.</summary>
[DesignerCategory("Form")]
public sealed partial class RemoteQuerySettingsForm : Form
{
    private const string SettingsIniPath = @".\LogData.ini";
    private readonly IRemoteQuerySettingsHost _host;

    /// <summary>Design-time constructor. The settings host is supplied only at runtime.</summary>
    public RemoteQuerySettingsForm()
    {
        _host = null!;
        InitializeComponent();
        WireUiEvents();
    }

    public RemoteQuerySettingsForm(IRemoteQuerySettingsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeComponent();
        WireUiEvents();
        LoadSettings();
    }

    /// <summary>Equivalent to the Delphi ShowFrmRemoteQuerySetting procedure.</summary>
    public static DialogResult ShowFrmRemoteQuerySetting(IRemoteQuerySettingsHost host, IWin32Window? owner = null)
    {
        using var form = new RemoteQuerySettingsForm(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    /// <summary>Visible for a host shell that wires its own OK command.</summary>
    public NumericUpDown PortEditor => _port;
    public TextBox PasswordEditor => _password;
    public ListBox AllowedIpList => _allowedIps;

    private void WireUiEvents()
    {
        _addIpItem.Click += (_, _) => PromptAndAddAddress();
        _deleteIpItem.Click += (_, _) => DeleteSelectedAddress();
        _clearIpItem.Click += (_, _) => ClearAddresses();
        _okButton.Click += (_, _) => SaveSettings();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }

    private void LoadSettings()
    {
        _port.Value = Math.Clamp(_host.ControlPort, (int)_port.Minimum, (int)_port.Maximum);
        _password.Text = _host.ControlPassword ?? string.Empty;
        using (_host.LockAllowedControlIps())
        {
            foreach (var ip in _host.ControlIpList)
                _allowedIps.Items.Add(ip);
        }
    }

    private void SaveSettings()
    {
        var port = Decimal.ToInt32(_port.Value);
        var password = _password.Text;
        // The Delphi globals changed before TIniFile was opened; retain that order.
        _host.ControlPort = port;
        _host.ControlPassword = password;
        _host.SaveSetupValues(SettingsIniPath, port, password);
        DialogResult = DialogResult.OK;
        Close();
    }

    private void PromptAndAddAddress()
    {
        var value = string.Empty;
        if (!InputQueryEx("永久IP过滤", "请输入一个新的IP地址: ", "如：202.103.100.20", ref value))
            return;
        TryAddAddress(value);
    }

    /// <summary>Validates and adds an address; useful to host the same rule without a modal prompt.</summary>
    public bool TryAddAddress(string address)
    {
        if (!IsLegacyIpAddress(address))
        {
            ShowError("输入的地址格式错误！");
            return false;
        }

        var added = false;
        using (_host.LockAllowedControlIps())
        {
            if (FindControlIp(address) < 0)
            {
                _host.ControlIpList.Add(address);
                _allowedIps.Items.Add(address);
                // In the Delphi handler the add and list-file write are both under the lock.
                _host.SaveAllowedControlIps(_host.ControlIpFile);
                added = true;
            }
        }
        return added;
    }

    public bool DeleteSelectedAddress()
    {
        var adapter = new RemoteQueryDeleteHost(this);
        Wave9_027_RemoteQueryDeleteSelectionPolicy.Execute(adapter);
        return adapter.DidDelete;
    }

    private sealed class RemoteQueryDeleteHost(RemoteQuerySettingsForm form) : IWave9_027_RemoteQueryDeleteHost
    {
        public int ItemIndex => form._allowedIps.SelectedIndex;
        public int ItemCount => form._allowedIps.Items.Count;
        public bool DidDelete { get; private set; }

        public IDisposable LockControlIps() => form._host.LockAllowedControlIps();

        public void DeleteGlobalItem(int index)
        {
            form._host.ControlIpList.RemoveAt(index);
            DidDelete = true;
        }

        public void DeleteVisibleItem(int index) => form._allowedIps.Items.RemoveAt(index);

        public void SaveGlobalList() => form._host.SaveAllowedControlIps(form._host.ControlIpFile);
    }

    public void ClearAddresses()
    {
        using (_host.LockAllowedControlIps())
            _host.ControlIpList.Clear();
        _allowedIps.Items.Clear();
        _host.SaveAllowedControlIps(_host.ControlIpFile);
    }

    private int FindControlIp(string address)
    {
        // Delphi TStringList.IndexOf defaults to a case-insensitive string comparison.
        for (var i = 0; i < _host.ControlIpList.Count; i++)
            if (string.Equals(_host.ControlIpList[i], address, StringComparison.CurrentCultureIgnoreCase))
                return i;
        return -1;
    }

    private void ShowError(string message) => MessageBox.Show(this, message, "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);

    /// <summary>Mirrors HUtil32.IsIPaddr: four decimal integer components in the byte range.</summary>
    public static bool IsLegacyIpAddress(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        var pieces = value.Split('.');
        if (pieces.Length != 4) return false;
        foreach (var piece in pieces)
        {
            // Delphi TryStrToInt accepts its native "$" hexadecimal prefix as well as
            // decimal text; HUtil32.IsIPaddr then applies the same byte range check.
            var parsed = piece.StartsWith('$')
                ? int.TryParse(piece.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var part)
                : int.TryParse(piece, NumberStyles.Integer, CultureInfo.CurrentCulture, out part);
            if (!parsed || part is < 0 or > 255)
                return false;
        }
        return true;
    }

    private static bool InputQueryEx(string caption, string prompt, string hint, ref string value)
    {
        using var form = new Form
        {
            Text = caption,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(280, 105),
            MinimizeBox = false,
            MaximizeBox = false,
            ShowInTaskbar = false
        };
        var label = new Label { Text = prompt, AutoSize = true, Location = new Point(8, 8) };
        var edit = new TextBox { Text = value, MaxLength = 255, Location = new Point(8, 31), Width = 264 };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(166, 63), Size = new Size(50, 23) };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(222, 63), Size = new Size(50, 23) };
        var help = new Label { Text = hint, ForeColor = Color.Blue, AutoSize = true, Location = new Point(8, 68) };
        form.Controls.AddRange([label, edit, ok, cancel, help]);
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        form.Shown += (_, _) => { edit.Focus(); edit.SelectAll(); };
        if (form.ShowDialog() != DialogResult.OK) return false;
        value = edit.Text;
        return true;
    }
}
