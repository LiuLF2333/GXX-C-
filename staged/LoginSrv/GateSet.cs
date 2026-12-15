using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// WinForms migration of LoginSrv/GateSet.pas. The form edits the same LSShare route
/// records as the other LoginSrv ports. Persistence is injected so this dialog does not
/// assume the Delphi application's working directory or INI implementation.
/// </summary>
public sealed class GateSetForm : Form
{
    private readonly LSShare.TConfig _config;
    private readonly Action _saveGateConfig;
    private readonly ComboBox _serverList = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _gateList = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly TextBox _title = new();
    private readonly TextBox _privateAddress = new();
    private readonly TextBox _publicAddress = new();
    private readonly TextBox[] _gateAddresses = new TextBox[10];
    private readonly CheckBox[] _gateEnabled = new CheckBox[10];
    private readonly Button _changeTitle = new() { Text = "修改(&M)" };
    private readonly Button _ok = new() { Text = "保存(&S)", DialogResult = DialogResult.None };
    private readonly Button _close = new() { Text = "确定(&O)", DialogResult = DialogResult.OK };

    public GateSetForm(LSShare.TConfig config, Action saveGateConfig)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _saveGateConfig = saveGateConfig ?? throw new ArgumentNullException(nameof(saveGateConfig));
        Text = "网关线路设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        ClientSize = new Size(448, 348);
        BuildControls();
        _serverList.SelectedIndexChanged += CbServerListChange;
        _gateList.SelectedIndexChanged += CbGateListChange;
        _ok.Click += BtnOkClick;
        _close.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        _changeTitle.Click += BtnChangeTitleClick;
        // The Delphi DFM does not mark either TBitBtn as Default or Cancel. The
        // close button has ModalResult=mrOK, but Enter/Escape do not route to it.
    }

    /// <summary>Opens the modal route editor and returns true only when OK was accepted.</summary>
    public bool Open(IWin32Window? owner = null)
    {
        RefRouteList();
        return ShowDialog(owner) == DialogResult.OK;
    }

    /// <summary>
    /// Mirrors FormCreate/RefRouteList. Server names are deduplicated with Delphi's
    /// case-sensitive string equality; an empty route table leaves DFM control defaults intact.
    /// </summary>
    public void RefRouteList()
    {
        if (_config.nRouteCount <= 0) return;
        _serverList.Items.Clear();
        int routeCount = Math.Clamp(_config.nRouteCount, 0, _config.GateRoute.Length);
        for (int i = 0; i < routeCount; i++)
        {
            string server = _config.GateRoute[i].sServerName;
            if (!_serverList.Items.Cast<string>().Contains(server, StringComparer.Ordinal))
                _serverList.Items.Add(server);
        }
        if (_serverList.Items.Count > 0)
        {
            _serverList.SelectedIndex = 0;
            CbServerListChange(this, EventArgs.Empty);
        }
    }

    /// <summary>Loads a selected route, searching all 60 configured records by title as Pascal does.</summary>
    public void CbGateListChange(object? sender, EventArgs e)
    {
        int serverIndex = _serverList.SelectedIndex;
        if (serverIndex < 0) return;
        int titleIndex = _gateList.SelectedIndex;
        if (titleIndex < 0) return;
        string title = _gateList.Items[titleIndex]?.ToString() ?? string.Empty;
        _title.Text = title;
        int routeIndex = Array.FindIndex(_config.GateRoute, route => route.sTitle == title);
        if (routeIndex < 0) return;

        LSShare.TGateRoute selected = _config.GateRoute[routeIndex];
        _privateAddress.Text = selected.sRemoteAddr;
        _publicAddress.Text = selected.sPublicAddr;
        for (int i = 0; i < _gateAddresses.Length; i++)
        {
            LSShare.TGateNet gate = selected.Gate[i];
            _gateAddresses[i].Text = gate.sIPaddr.Length > 0
                ? gate.sIPaddr + ":" + gate.nPort.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
            _gateEnabled[i].Checked = gate.boEnable;
        }
    }

    /// <summary>Filters routes by server, retaining the first-item selection behavior.</summary>
    public void CbServerListChange(object? sender, EventArgs e)
    {
        int selectedServer = _serverList.SelectedIndex;
        if (selectedServer < 0) return;
        string serverName = _serverList.Items[selectedServer]?.ToString() ?? string.Empty;
        _gateList.Items.Clear();
        int routeCount = Math.Clamp(_config.nRouteCount, 0, _config.GateRoute.Length);
        for (int i = 0; i < routeCount; i++)
            if (_config.GateRoute[i].sServerName == serverName)
                _gateList.Items.Add(_config.GateRoute[i].sTitle);
        _gateList.SelectedIndex = _gateList.Items.Count > 0 ? 0 : -1;
        CbGateListChange(this, EventArgs.Empty);
    }

    /// <summary>
    /// Renames the currently displayed title. The Delphi source writes GateRoute[ComboIndex]
    /// rather than resolving the selected route; that observable indexing behavior is retained.
    /// </summary>
    public void BtnChangeTitleClick(object? sender, EventArgs e)
    {
        int titleIndex = _gateList.SelectedIndex;
        if (titleIndex < 0) return;
        string edited = GateSetTrimPolicy.Trim(_title.Text).Replace(' ', '_');
        _gateList.Items[titleIndex] = edited;
        if ((uint)titleIndex < (uint)_config.GateRoute.Length)
            _config.GateRoute[titleIndex].sTitle = edited;
        _gateList.SelectedIndex = titleIndex;
    }

    /// <summary>
    /// Validates all ten address fields and writes the selected route. This preserves the
    /// original title search's 0..58 boundary (slot 59 is not considered), GetValidStr3
    /// tokenization, and persistence call. Empty text after the first iteration reuses the
    /// previous validation tokens as in the source; the subsequent save loop still clears it.
    /// </summary>
    public bool TrySaveSelectedRoute(out string error)
    {
        error = string.Empty;
        int selectedTitleIndex = _gateList.SelectedIndex;
        if (selectedTitleIndex < 0) return false;

        string ipAddress = string.Empty;
        string portText = string.Empty;
        for (int i = 0; i < _gateAddresses.Length; i++)
        {
            string gateAddress = GateSetTrimPolicy.Trim(_gateAddresses[i].Text);
            if (gateAddress.Length > 0)
                portText = SplitFirst(gateAddress, ':', out ipAddress);

            int port = ParseDelphiInteger(portText, 0);
            if (ipAddress.Length == 0 || port == 0)
            {
                error = $"第 {i + 1} 个网关地址无效，请使用 IP:端口 格式。";
                return false;
            }
        }

        string title = _gateList.Items[selectedTitleIndex]?.ToString() ?? string.Empty;
        int routeIndex = -1;
        for (int i = 0; i < 59; i++)
        {
            if (_config.GateRoute[i].sTitle == title)
            {
                routeIndex = i;
                break;
            }
        }
        if (routeIndex < 0) return false;

        LSShare.TGateRoute route = _config.GateRoute[routeIndex];
        route.sRemoteAddr = _privateAddress.Text;
        route.sPublicAddr = _publicAddress.Text;
        for (int i = 0; i < route.Gate.Length; i++)
        {
            string port = SplitFirst(GateSetTrimPolicy.Trim(_gateAddresses[i].Text), ':', out ipAddress);
            if (ipAddress.Length > 0)
            {
                route.Gate[i].sIPaddr = ipAddress;
                route.Gate[i].nPort = ParseDelphiInteger(port, 0);
                route.Gate[i].boEnable = _gateEnabled[i].Checked;
            }
            else
            {
                route.Gate[i].sIPaddr = string.Empty;
                route.Gate[i].nPort = 0;
                route.Gate[i].boEnable = false;
            }
        }
        _saveGateConfig();
        return true;
    }

    private void BtnOkClick(object? sender, EventArgs e)
    {
        if (_gateList.SelectedIndex < 0) return;
        if (!TrySaveSelectedRoute(out _))
        {
            System.Media.SystemSounds.Beep.Play();
            return;
        }
        // The DFM's Save button has ModalResult=None; it validates and persists but keeps
        // the form open. The separate Close/OK button exits the modal dialog.
    }

    /// <summary>Delphi GetValidStr3 equivalent for one delimiter.</summary>
    private static string SplitFirst(string value, char delimiter, out string token)
    {
        int start = 0;
        while (start < value.Length && value[start] == delimiter) start++;
        if (start == value.Length)
        {
            token = value;
            return string.Empty;
        }
        int split = value.IndexOf(delimiter, start);
        if (split < 0)
        {
            token = value[start..];
            return string.Empty;
        }
        token = value[start..split];
        return split + 1 < value.Length ? value[(split + 1)..] : string.Empty;
    }

    private static int ParseDelphiInteger(string value, int fallback)
    {
        value = value.Trim();
        if (value.StartsWith('$'))
            return int.TryParse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hex) ? hex : fallback;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) ? number : fallback;
    }

    private void BuildControls()
    {
        var serverGroup = new GroupBox { Text = "线路选择", Left = 8, Top = 4, Width = 424, Height = 69 };
        serverGroup.Controls.Add(new Label { Text = "服务器:", Left = 8, Top = 22, Width = 54, Height = 20 });
        _serverList.SetBounds(72, 16, 120, 21);
        serverGroup.Controls.Add(_serverList);
        serverGroup.Controls.Add(new Label { Text = "线路:", Left = 205, Top = 22, Width = 42, Height = 20 });
        _gateList.SetBounds(248, 16, 120, 21);
        serverGroup.Controls.Add(_gateList);
        _title.SetBounds(248, 40, 120, 21);
        _changeTitle.SetBounds(370, 38, 48, 24);
        serverGroup.Controls.Add(_title);
        serverGroup.Controls.Add(_changeTitle);
        Controls.Add(serverGroup);

        var addressGroup = new GroupBox { Text = "内外网地址", Left = 8, Top = 77, Width = 424, Height = 57 };
        addressGroup.Controls.Add(new Label { Text = "内网:", Left = 8, Top = 22, Width = 42, Height = 20 });
        _privateAddress.SetBounds(48, 18, 145, 21);
        addressGroup.Controls.Add(_privateAddress);
        addressGroup.Controls.Add(new Label { Text = "公网:", Left = 211, Top = 22, Width = 42, Height = 20 });
        _publicAddress.SetBounds(253, 18, 165, 21);
        addressGroup.Controls.Add(_publicAddress);
        Controls.Add(addressGroup);

        var gateGroup = new GroupBox { Text = "网关地址（IP:端口）", Left = 8, Top = 138, Width = 424, Height = 164 };
        for (int i = 0; i < 10; i++)
        {
            int col = i < 5 ? 0 : 1;
            int row = i % 5;
            int x = 16 + col * 202;
            int y = 20 + row * 27;
            _gateEnabled[i] = new CheckBox { Text = $"{i + 1}", Checked = true, AutoSize = false };
            _gateEnabled[i].SetBounds(x, y + 1, 30, 20);
            _gateAddresses[i] = new TextBox();
            _gateAddresses[i].SetBounds(x + 30, y, 158, 21);
            gateGroup.Controls.Add(_gateEnabled[i]);
            gateGroup.Controls.Add(_gateAddresses[i]);
        }
        // Defaults from the original DFM are shown only when there is no route to load.
        _gateAddresses[0].Text = "210.121.143.202";
        for (int i = 1; i < 10; i++) _gateAddresses[i].Text = "210.121.143.203";
        _privateAddress.Text = "5.5.2.1";
        _publicAddress.Text = "210.121.143.202";
        Controls.Add(gateGroup);

        _ok.SetBounds(284, 312, 74, 25);
        _close.SetBounds(364, 312, 74, 25);
        Controls.Add(_ok);
        Controls.Add(_close);
    }
}
