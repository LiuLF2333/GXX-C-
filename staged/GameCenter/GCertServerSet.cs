using System.Drawing;
using System.Globalization;
using System.Net;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Registration-server values read/written by the original GShare globals.</summary>
public sealed record CertificateServerEndpoints(
    string RunGateAddress,
    int RunGatePort,
    string DbServerAddress,
    int DbServerPort,
    string M2ServerAddress,
    int M2ServerPort)
{
    // The captured DFM's edit defaults are shown before RefInfo loads GShare globals.
    public static CertificateServerEndpoints DesignerDefaults { get; } =
        new("000.000.000.000", 88888, "000.000.000.000", 88888, "000.000.000.000", 88888);
}

/// <summary>
/// Host contract for the missing GShare globals. The source form only mutates
/// these six process-wide settings; it does not persist them itself.
/// </summary>
public interface ICertificateServerSettingsHost
{
    CertificateServerEndpoints ReadEndpoints();
    void WriteEndpoints(CertificateServerEndpoints endpoints);
}

public enum CertificateServerField
{
    None,
    RunGateAddress,
    RunGatePort,
    DbServerAddress,
    DbServerPort
}

/// <summary>Pure validation helpers mirroring HUtil32.IsIPaddr and Str_ToInt.</summary>
public static class CertificateServerValidation
{
    /// <summary>
    /// IsIPaddr parses exactly four dot-separated SysUtils.TryStrToInt values
    /// and bounds each to 0..255. It accepts Delphi's dollar-prefixed hex form,
    /// signed values and leading ordinary spaces, but not trailing whitespace.
    /// </summary>
    public static bool IsLegacyIpv4(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        string[] fields = value.Split('.');
        if (fields.Length != 4) return false;
        foreach (string field in fields)
        {
            if (!TryParseLegacyInteger(field, out int octet) ||
                octet is < 0 or > 255)
                return false;
        }
        return true;
    }

    private static bool TryParseLegacyInteger(string? value, out int parsed)
    {
        parsed = 0;
        if (value is null) return false;

        // SysUtils.TryStrToInt accepts leading ordinary spaces, but rejects
        // trailing spaces and tabs. Strip only the leading U+0020 characters
        // before parsing so Int32.TryParse cannot broaden that behavior.
        ReadOnlySpan<char> input = value.AsSpan();
        while (!input.IsEmpty && input[0] == ' ') input = input[1..];
        if (input.IsEmpty) return false;

        bool negative = false;
        if (input[0] is '+' or '-')
        {
            negative = input[0] == '-';
            input = input[1..];
            if (input.IsEmpty || input[0] is '+' or '-') return false;
        }

        if (input[0] == '$')
        {
            input = input[1..];
            if (input.IsEmpty || !uint.TryParse(input, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                return false;
            int signed = unchecked((int)raw);
            parsed = negative ? unchecked(-signed) : signed;
            return true;
        }

        return int.TryParse(input, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out parsed);
    }

    /// <summary>HUtil32.Str_ToInt requires the first character to be a digit or sign.</summary>
    public static int StrToIntOrDefault(string? value, int defaultValue)
    {
        if (string.IsNullOrEmpty(value)) return defaultValue;
        char first = value[0];
        if (!(first is >= '0' and <= '9' or '+' or '-')) return defaultValue;
        // HUtil32.Str_ToInt parses as Int64 and assigns to Delphi LongInt with
        // range checking disabled by GameCenter.cfg, so Int32 overflow wraps.
        return long.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out long parsed)
            ? unchecked((int)parsed)
            : defaultValue;
    }

    /// <summary>
    /// Preserves the original ButtonOKClick sequence. Notably, after validating
    /// RunGate and DBServer it repeats RunGate validation instead of validating
    /// M2Server; therefore the M2 address/port are committed unvalidated.
    /// </summary>
    public static bool TryValidateSourceBehavior(
        CertificateServerEndpoints entered,
        out CertificateServerField invalidField)
    {
        invalidField = CertificateServerField.None;
        if (!IsLegacyIpv4(entered.RunGateAddress)) { invalidField = CertificateServerField.RunGateAddress; return false; }
        if (entered.RunGatePort is < 0 or > 65535) { invalidField = CertificateServerField.RunGatePort; return false; }
        if (!IsLegacyIpv4(entered.DbServerAddress)) { invalidField = CertificateServerField.DbServerAddress; return false; }
        if (entered.DbServerPort is < 0 or > 65535) { invalidField = CertificateServerField.DbServerPort; return false; }

        // Source quirk: this second pair repeats RunGate validation. M2 values
        // are intentionally not checked because the original source doesn't.
        if (!IsLegacyIpv4(entered.RunGateAddress)) { invalidField = CertificateServerField.RunGateAddress; return false; }
        if (entered.RunGatePort is < 0 or > 65535) { invalidField = CertificateServerField.RunGatePort; return false; }
        return true;
    }
}

/// <summary>
/// WinForms replacement for the VCL GCertServerSet dialog. Clicking OK validates
/// and commits values but leaves the modal dialog open, matching the source form
/// (the DFM does not set a ModalResult).
/// </summary>
public sealed class GCertServerSetForm : Form
{
    private readonly ICertificateServerSettingsHost _host;
    private readonly TextBox _runAddress = new();
    private readonly TextBox _runPort = new();
    private readonly TextBox _dbAddress = new();
    private readonly TextBox _dbPort = new();
    private readonly TextBox _m2Address = new();
    private readonly TextBox _m2Port = new();
    private readonly Button _ok = new();
    private bool _opened;
    private bool _modified;

    public GCertServerSetForm(ICertificateServerSettingsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "验证服务器地址设置";
        ClientSize = new Size(418, 170);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterParent;
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        AddEndpointGroup("游戏网关验证服务器", 8, 8, _runAddress, _runPort);
        AddEndpointGroup("数据库验证服务器", 8, 88, _dbAddress, _dbPort);
        AddEndpointGroup("游戏引擎验证服务器", 208, 8, _m2Address, _m2Port);

        _ok.Text = "确定(&O)";
        _ok.SetBounds(336, 128, 65, 25);
        _ok.Enabled = false;
        _ok.Click += (_, _) => Commit();
        Controls.Add(_ok);

        foreach (TextBox box in new[] { _runAddress, _runPort, _dbAddress, _dbPort, _m2Address, _m2Port })
            box.TextChanged += (_, _) => { if (_opened) SetModified(true); };

        Load += (_, _) => RefreshFromHost();
    }

    public bool IsModified => _modified;
    public TextBox RunGateAddressEditor => _runAddress;
    public TextBox RunGatePortEditor => _runPort;
    public TextBox DbServerAddressEditor => _dbAddress;
    public TextBox DbServerPortEditor => _dbPort;
    public TextBox M2ServerAddressEditor => _m2Address;
    public TextBox M2ServerPortEditor => _m2Port;

    /// <summary>Equivalent to Open(): refresh current globals then show modally.</summary>
    public DialogResult OpenSettings(IWin32Window? owner = null)
    {
        RefreshFromHost();
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    private void AddEndpointGroup(string caption, int x, int y, TextBox address, TextBox port)
    {
        var group = new GroupBox { Text = caption, Left = x, Top = y, Width = 193, Height = 73 };
        group.Controls.Add(new Label { Text = "服务器地址:", Left = 8, Top = 18, Width = 66, Height = 18 });
        group.Controls.Add(new Label { Text = "服务器地址:", Left = 8, Top = 42, Width = 66, Height = 18 });
        address.SetBounds(80, 16, 97, 20);
        port.SetBounds(80, 40, 65, 20);
        address.Text = "000.000.000.000";
        port.Text = "88888";
        group.Controls.Add(address);
        group.Controls.Add(port);
        Controls.Add(group);
    }

    private void RefreshFromHost()
    {
        _opened = false;
        CertificateServerEndpoints values = _host.ReadEndpoints();
        _runAddress.Text = values.RunGateAddress;
        _runPort.Text = values.RunGatePort.ToString(CultureInfo.InvariantCulture);
        _dbAddress.Text = values.DbServerAddress;
        _dbPort.Text = values.DbServerPort.ToString(CultureInfo.InvariantCulture);
        _m2Address.Text = values.M2ServerAddress;
        _m2Port.Text = values.M2ServerPort.ToString(CultureInfo.InvariantCulture);
        SetModified(false);
        _opened = true;
    }

    private void SetModified(bool value)
    {
        _modified = value;
        _ok.Enabled = value;
    }

    private void Commit()
    {
        var entered = new CertificateServerEndpoints(
            Wave9_014_CertServerAddressTrimPolicy.TrimDelphi(_runAddress.Text),
            CertificateServerValidation.StrToIntOrDefault(_runPort.Text, -1),
            Wave9_014_CertServerAddressTrimPolicy.TrimDelphi(_dbAddress.Text),
            CertificateServerValidation.StrToIntOrDefault(_dbPort.Text, -1),
            Wave9_014_CertServerAddressTrimPolicy.TrimDelphi(_m2Address.Text),
            CertificateServerValidation.StrToIntOrDefault(_m2Port.Text, -1));

        if (!CertificateServerValidation.TryValidateSourceBehavior(entered, out var invalidField))
        {
            string message = invalidField switch
            {
                CertificateServerField.RunGateAddress => "游戏网关验证服务器地址设置错误！！！",
                CertificateServerField.RunGatePort => "游戏网关验证服务器端口设置错误！！！",
                CertificateServerField.DbServerAddress => "数据库验证服务器地址设置错误！！！",
                CertificateServerField.DbServerPort => "数据库验证服务器端口设置错误！！！",
                _ => string.Empty
            };
            MessageBox.Show(this, message, "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
            (invalidField switch
            {
                CertificateServerField.RunGateAddress => _runAddress,
                CertificateServerField.RunGatePort => _runPort,
                CertificateServerField.DbServerAddress => _dbAddress,
                CertificateServerField.DbServerPort => _dbPort,
                _ => _runAddress
            }).Focus();
            return;
        }

        _host.WriteEndpoints(entered);
        SetModified(false);
    }
}
