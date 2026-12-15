// First-party C# port of Client-HGE/Login.pas.
// The launcher reads/writes the same ServerList.ini and Config.ini values. Starting a
// server only populates ILoginRuntime; the HGE renderer, patch client, and game network
// startup remain the responsibility of the host launcher after this form closes.
// The old Win32 profile APIs are used deliberately to retain the system ANSI INI
// behavior of Delphi's TIniFile on Windows.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.ClientHge;

public sealed record GameZone
{
    public string GameName { get; set; } = "";
    public string GamePlanFile { get; set; } = "Newopui.pak";
    public string ResourceDir { get; set; } = "Resources";
    public string ServerIP { get; set; } = "";
    public string RunGatePassword { get; set; } = "GxxM2";
    public string MicroIP { get; set; } = "";
    public string MicroPassword { get; set; } = "GxxM2";
    public uint ServerPort { get; set; } = 7000;
    public uint MicroPort { get; set; }
    public bool MicroMode { get; set; }
    public bool ShowOpenDoor { get; set; } = true;
}

public sealed record ScreenMode(int Width, int Height)
{
    public override string ToString() => $"{Width}*{Height}";
}

/// <summary>Values consumed by the original game bootstrap after the login dialog returns.</summary>
public interface ILoginRuntime
{
    bool WindowMode { get; set; }
    int ScreenWidth { get; set; }
    int ScreenHeight { get; set; }
    int ClientVersion { get; set; }
    int ClientLoginMode { get; set; }
    bool VSync { get; set; }
    bool D3DFormat { get; set; }
    int BitCount { get; set; }
    string RunGatePassword { get; set; }
    bool DepthStencil { get; set; }
    bool Hardware { get; set; }
    string ServerAddress { get; set; }
    uint ServerPort { get; set; }
    string ResourceDirectory { get; set; }
    string SelfResourcePath { get; set; }
    bool AutoUpdate { get; set; }
    string UpdateAddress { get; set; }
    uint UpdatePort { get; set; }
    string UpdatePassword { get; set; }
    string GamePlanFile { get; set; }
    bool ShowOpenDoor { get; set; }
    bool UseCustomUi { get; set; }
    bool ShowPropertyGroupCaption { get; set; }
    bool Show1024Ui { get; set; }
    string DefaultAccount { get; set; }
    string DefaultAccountPassword { get; set; }
    bool StartRequested { get; set; }
}

/// <summary>Simple host implementation; production startup can provide its shared game globals.</summary>
public sealed class LoginRuntime : ILoginRuntime
{
    public bool WindowMode { get; set; } = true;
    public int ScreenWidth { get; set; } = 800;
    public int ScreenHeight { get; set; } = 600;
    public int ClientVersion { get; set; } = 6;
    public int ClientLoginMode { get; set; }
    public bool VSync { get; set; }
    public bool D3DFormat { get; set; }
    public int BitCount { get; set; } = 16;
    public string RunGatePassword { get; set; } = "GxxM2";
    public bool DepthStencil { get; set; } = true;
    public bool Hardware { get; set; } = true;
    public string ServerAddress { get; set; } = "";
    public uint ServerPort { get; set; }
    public string ResourceDirectory { get; set; } = "Resources";
    public string SelfResourcePath { get; set; } = AppContext.BaseDirectory;
    public bool AutoUpdate { get; set; }
    public string UpdateAddress { get; set; } = "";
    public uint UpdatePort { get; set; }
    public string UpdatePassword { get; set; } = "";
    public string GamePlanFile { get; set; } = "Newopui.pak";
    public bool ShowOpenDoor { get; set; } = true;
    public bool UseCustomUi { get; set; } = true;
    public bool ShowPropertyGroupCaption { get; set; } = true;
    public bool Show1024Ui { get; set; }
    public string DefaultAccount { get; set; } = "";
    public string DefaultAccountPassword { get; set; } = "";
    public bool StartRequested { get; set; }
}

/// <summary>
/// Server selection/configuration form. A hand-built WinForms UI replaces the original
/// DFM while keeping the server/account editing and startup settings behavior.
/// </summary>
public sealed class LoginForm : Form
{
    private readonly ILoginRuntime _runtime;
    private readonly string _serverListPath;
    private readonly string _configPath;
    private readonly List<GameZone> _zones = new();
    private readonly Dictionary<string, string> _accounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ListView _servers = new() { View = View.Details, FullRowSelect = true, MultiSelect = false, Height = 130, Dock = DockStyle.Top };
    private readonly TextBox _name = new();
    private readonly TextBox _serverIp = new();
    private readonly TextBox _serverPort = new();
    private readonly TextBox _gatePassword = new();
    private readonly TextBox _resourceDir = new();
    private readonly TextBox _gamePlan = new();
    private readonly TextBox _microIp = new();
    private readonly TextBox _microPort = new();
    private readonly TextBox _microPassword = new();
    private readonly CheckBox _microMode = new() { Text = "启用微端更新" };
    private readonly CheckBox _showOpenDoor = new() { Text = "显示开门效果", Checked = true };
    private readonly CheckBox _windowMode = new() { Text = "窗口模式", Checked = true };
    private readonly CheckBox _vsync = new() { Text = "垂直同步" };
    private readonly CheckBox _d3dFormat = new() { Text = "D3D 格式" };
    private readonly CheckBox _depth = new() { Text = "深度模板", Checked = true };
    private readonly CheckBox _hardware = new() { Text = "硬件加速", Checked = true };
    private readonly CheckBox _customUi = new() { Text = "自定义界面", Checked = true };
    private readonly CheckBox _propertyCaption = new() { Text = "显示属性分组标题", Checked = true };
    private readonly CheckBox _show1024Ui = new() { Text = "显示 1024 界面" };
    private readonly ComboBox _screenMode = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _bitCount = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _version = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _clientMode = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox _account = new();
    private readonly TextBox _accountPassword = new() { UseSystemPasswordChar = true };
    private bool _loading;

    public LoginForm(ILoginRuntime runtime, string? executableDirectory = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        var baseDir = executableDirectory ?? AppContext.BaseDirectory;
        _serverListPath = System.IO.Path.Combine(baseDir, "ServerList.ini");
        _configPath = System.IO.Path.Combine(baseDir, "Config.ini");
        Text = "游戏服务器登录";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(760, 690);
        BuildUi();
        Load += (_, _) => LoadAll();
        FormClosing += (_, _) => { SaveConfig(); SaveGameList(); };
    }

    private void BuildUi()
    {
        _servers.Columns.Add("服务器", 200);
        _servers.Columns.Add("地址", 160);
        _servers.Columns.Add("端口", 75);
        _servers.Columns.Add("登录密码", 180);
        _servers.SelectedIndexChanged += (_, _) => ShowSelectedZone();
        Controls.Add(_servers);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(10), ColumnCount = 4, RowCount = 1, AutoScroll = true };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 90));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);
        root.BringToFront();

        AddRow(root, "服务器名称", _name, "服务器地址", _serverIp);
        AddRow(root, "服务器端口", _serverPort, "登录密码", _gatePassword);
        AddRow(root, "资源目录", _resourceDir, "必备补丁", _gamePlan);
        AddRow(root, "微端地址", _microIp, "微端端口", _microPort);
        AddRow(root, "微端密码", _microPassword, "", _microMode);
        AddRow(root, "", _showOpenDoor, "", new Label());

        var listButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        var add = MakeButton("添加", (_, _) => AddZone());
        var update = MakeButton("更新", (_, _) => UpdateZone());
        var delete = MakeButton("删除", (_, _) => DeleteZone());
        var save = MakeButton("保存列表", (_, _) => SaveGameList());
        listButtons.Controls.AddRange(new Control[] { add, update, delete, save });
        root.Controls.Add(listButtons, 0, root.RowCount); root.SetColumnSpan(listButtons, 4); root.RowCount++;

        _screenMode.Width = 120;
        _bitCount.Items.AddRange(new object[] { "32 位", "16 位" });
        for (int i = 0; i <= 12; i++) _version.Items.Add($"客户端版本 {i}");
        _clientMode.Items.AddRange(new object[] { "账号登录", "快速登录", "游客登录" });
        AddRow(root, "分辨率", _screenMode, "颜色位数", _bitCount);
        AddRow(root, "客户端版本", _version, "登录模式", _clientMode);
        AddRow(root, "", _windowMode, "", _vsync);
        AddRow(root, "", _d3dFormat, "", _depth);
        AddRow(root, "", _hardware, "", _show1024Ui);
        AddRow(root, "", _customUi, "", _propertyCaption);
        AddRow(root, "账号", _account, "账号密码", _accountPassword);
        _account.SelectedIndexChanged += (_, _) => SelectAccount();
        _account.TextChanged += (_, _) => SelectAccount();
        var acctButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        acctButtons.Controls.Add(MakeButton("保存账号", (_, _) => SaveAccount()));
        acctButtons.Controls.Add(MakeButton("删除账号", (_, _) => DeleteAccount()));
        root.Controls.Add(acctButtons, 0, root.RowCount); root.SetColumnSpan(acctButtons, 4); root.RowCount++;
        _windowMode.CheckedChanged += (_, _) => _runtime.WindowMode = _windowMode.Checked;
        _clientMode.SelectedIndexChanged += (_, _) => _runtime.ClientLoginMode = _clientMode.SelectedIndex;

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8), Height = 48 };
        footer.Controls.Add(MakeButton("开始游戏", (_, _) => StartGame()));
        footer.Controls.Add(MakeButton("关闭", (_, _) => { _runtime.StartRequested = false; DialogResult = DialogResult.Cancel; Close(); }));
        Controls.Add(footer);
    }

    private static void AddRow(TableLayoutPanel table, string l1, Control c1, string l2, Control c2)
    {
        int row = table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var label1 = new Label { Text = l1, TextAlign = ContentAlignment.MiddleLeft, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        var label2 = new Label { Text = l2, TextAlign = ContentAlignment.MiddleLeft, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
        c1.Dock = c2.Dock = DockStyle.Fill;
        c1.Margin = c2.Margin = new Padding(3, 3, 8, 3);
        table.Controls.Add(label1, 0, row); table.Controls.Add(c1, 1, row);
        table.Controls.Add(label2, 2, row); table.Controls.Add(c2, 3, row);
    }

    private static Button MakeButton(string text, EventHandler action)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(88, 28) };
        button.Click += action;
        return button;
    }

    private void LoadAll()
    {
        _loading = true;
        try
        {
            LoadConfig();
            LoadGameList();
            RefreshZones();
            LoadScreenModes();
            _windowMode.Checked = _runtime.WindowMode;
            _vsync.Checked = _runtime.VSync;
            _d3dFormat.Checked = _runtime.D3DFormat;
            _depth.Checked = _runtime.DepthStencil;
            _hardware.Checked = _runtime.Hardware;
            _bitCount.SelectedIndex = _runtime.BitCount == 32 ? 0 : 1;
            _version.SelectedIndex = Math.Clamp(_runtime.ClientVersion, 0, _version.Items.Count - 1);
            _clientMode.SelectedIndex = Math.Clamp(_runtime.ClientLoginMode, 0, 2);
            _customUi.Checked = _runtime.UseCustomUi;
            _propertyCaption.Checked = _runtime.ShowPropertyGroupCaption;
            _show1024Ui.Checked = _runtime.Show1024Ui;
            RefreshAccounts(ReadProfile("LastGameAccount", "Account", ""));
        }
        finally { _loading = false; }
        if (_servers.Items.Count > 0) _servers.Items[0].Selected = true;
        if (_account.Items.Count > 0 && _account.SelectedIndex < 0) _account.SelectedIndex = 0;
        SelectAccount();
    }

    private void LoadScreenModes()
    {
        _screenMode.Items.Clear();
        var modes = new List<ScreenMode> { new(900, 600) };
        for (int i = 0; EnumDisplaySettings(null, i, out var mode); i++)
        {
            var value = new ScreenMode((int)mode.PelsWidth, (int)mode.PelsHeight);
            if (value.Width > 0 && value.Height > 0 && !modes.Contains(value)) modes.Add(value);
        }
        foreach (var mode in modes) _screenMode.Items.Add(mode);
        int index = modes.FindIndex(m => m.Width == _runtime.ScreenWidth && m.Height == _runtime.ScreenHeight);
        if (index < 0) index = modes.FindIndex(m => m.Width == 800 && m.Height == 600);
        if (index < 0) index = modes.FindIndex(m => m.Width == 1024 && m.Height == 768);
        if (index < 0) index = 0;
        _screenMode.SelectedIndex = index;
    }

    private void LoadGameList()
    {
        _zones.Clear();
        foreach (string section in ProfileSections(_serverListPath))
        {
            var zone = new GameZone
            {
                GameName = ReadProfile(section, "ServerName", ""),
                GamePlanFile = ReadProfile(section, "GamePlanFile", "Newopui.pak"),
                ResourceDir = ReadProfile(section, "ResourceDir", "Resources"),
                ServerIP = ReadProfile(section, "ServerAddr", ""),
                RunGatePassword = ReadProfile(section, "RunGatePassword", "GxxM2"),
                ServerPort = ReadUInt(section, "ServerPort", 7000, _serverListPath),
                MicroIP = ReadProfile(section, "MicroAddr", ""),
                MicroPassword = ReadProfile(section, "MicroPassword", "GxxM2"),
                MicroPort = ReadUInt(section, "MicroPort", 0, _serverListPath),
                MicroMode = ReadBool(section, "MicroMode", false, _serverListPath),
                ShowOpenDoor = ReadBool(section, "ShowOpenDoor", true, _serverListPath)
            };
            if (!string.IsNullOrEmpty(zone.GameName) && !string.IsNullOrEmpty(zone.ServerIP) && zone.ServerPort != 0)
                _zones.Add(zone);
        }
        if (_zones.Count == 0)
            _zones.Add(new GameZone { GameName = "GxxM2", GamePlanFile = "Newopui.pak", ResourceDir = "Resources", ServerIP = "127.0.0.1", RunGatePassword = "GxxM2", ServerPort = 7000, MicroIP = "", MicroPassword = "GxxM2", MicroPort = 0, MicroMode = false, ShowOpenDoor = true });
    }

    private void RefreshZones(GameZone? select = null)
    {
        int old = _servers.SelectedIndices.Count > 0 ? _servers.SelectedIndices[0] : 0;
        _servers.BeginUpdate();
        try
        {
            _servers.Items.Clear();
            foreach (var zone in _zones)
                _servers.Items.Add(new ListViewItem(new[] { zone.GameName, zone.ServerIP, zone.ServerPort.ToString(CultureInfo.InvariantCulture), zone.RunGatePassword }) { Tag = zone });
            int idx = select is null ? Math.Clamp(old, 0, Math.Max(0, _servers.Items.Count - 1)) : _zones.IndexOf(select);
            if (_servers.Items.Count > 0) _servers.Items[idx].Selected = true;
        }
        finally { _servers.EndUpdate(); }
    }

    private void ShowSelectedZone()
    {
        if (_servers.SelectedItems.Count == 0 || _servers.SelectedItems[0].Tag is not GameZone z) return;
        _name.Text = z.GameName; _resourceDir.Text = z.ResourceDir; _serverIp.Text = z.ServerIP;
        _gatePassword.Text = z.RunGatePassword; _serverPort.Text = z.ServerPort.ToString(CultureInfo.InvariantCulture);
        _gamePlan.Text = z.GamePlanFile; _microIp.Text = z.MicroIP; _microPassword.Text = z.MicroPassword;
        _microPort.Text = z.MicroPort.ToString(CultureInfo.InvariantCulture); _microMode.Checked = z.MicroMode;
        _showOpenDoor.Checked = z.ShowOpenDoor;
    }

    private GameZone? SelectedZone => _servers.SelectedItems.Count > 0 ? _servers.SelectedItems[0].Tag as GameZone : null;

    private GameZone ReadZoneFromControls() => new()
    {
        GameName = _name.Text.Trim(), GamePlanFile = _gamePlan.Text.Trim(), ResourceDir = _resourceDir.Text.Trim(),
        ServerIP = _serverIp.Text.Trim(), RunGatePassword = _gatePassword.Text.Trim(),
        ServerPort = ParsePort(_serverPort.Text), MicroIP = _microIp.Text.Trim(),
        MicroPassword = _microPassword.Text.Trim(), MicroPort = ParsePort(_microPort.Text),
        MicroMode = _microMode.Checked, ShowOpenDoor = _showOpenDoor.Checked
    };

    private void AddZone()
    {
        var z = ReadZoneFromControls();
        if (!ValidateZone(z, adding: true)) return;
        if (_zones.Any(x => x.GameName == z.GameName && x.ServerIP == z.ServerIP)) { Warn("该服务器已经存在！", _name); return; }
        _zones.Add(z); RefreshZones(z); SaveGameList();
    }

    private void UpdateZone()
    {
        var current = SelectedZone;
        if (current is null) return;
        var edited = ReadZoneFromControls();
        if (!ValidateZone(edited, adding: false)) return;
        current.GameName = edited.GameName; current.GamePlanFile = edited.GamePlanFile; current.ResourceDir = edited.ResourceDir;
        current.ServerIP = edited.ServerIP; current.RunGatePassword = edited.RunGatePassword; current.ServerPort = edited.ServerPort;
        current.MicroIP = edited.MicroIP; current.MicroPassword = edited.MicroPassword; current.MicroPort = edited.MicroPort;
        current.MicroMode = edited.MicroMode; current.ShowOpenDoor = edited.ShowOpenDoor;
        RefreshZones(current); SaveGameList();
    }

    private bool ValidateZone(GameZone z, bool adding)
    {
        if (string.IsNullOrEmpty(z.GameName)) { Warn("服务器名称，输入不正确！", _name); return false; }
        if (adding && string.IsNullOrEmpty(z.GamePlanFile)) { Warn("必备补丁，输入不正确！", _gamePlan); return false; }
        if (string.IsNullOrEmpty(z.ServerIP)) { Warn("服务器地址，输入不正确！", _serverIp); return false; }
        if (string.IsNullOrEmpty(z.RunGatePassword)) { Warn("登录密码，输入不正确！", _gatePassword); return false; }
        if (z.ServerPort is 0 or > 65535) { Warn("服务器端口，输入不正确！", _serverPort); return false; }
        if (string.IsNullOrEmpty(z.GamePlanFile)) { Warn("必备补丁，输入不正确！", _gamePlan); return false; }
        if (z.MicroMode)
        {
            if (string.IsNullOrEmpty(z.MicroIP)) { Warn("微端地址，输入不正确！", _microIp); return false; }
            if (string.IsNullOrEmpty(z.MicroPassword)) { Warn("微端密码，输入不正确！", _microPassword); return false; }
            if (z.MicroPort == 0) { Warn("微端端口，输入不正确！", _microPort); return false; }
        }
        return true;
    }

    private static void Warn(string message, Control focus) { MessageBox.Show(message, "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information); focus.Focus(); }

    private void DeleteZone()
    {
        if (SelectedZone is { } z) { _zones.Remove(z); RefreshZones(); }
        SaveGameList();
    }

    private void SaveGameList()
    {
        foreach (var section in ProfileSections(_serverListPath)) WritePrivateProfileString(section, null, null, _serverListPath);
        for (int i = 0; i < _zones.Count; i++)
        {
            string s = i.ToString(CultureInfo.InvariantCulture); var z = _zones[i];
            Write(s, "ServerName", z.GameName); Write(s, "GamePlanFile", z.GamePlanFile); Write(s, "ResourceDir", z.ResourceDir);
            Write(s, "ServerAddr", z.ServerIP); Write(s, "RunGatePassword", z.RunGatePassword); Write(s, "ServerPort", z.ServerPort.ToString(CultureInfo.InvariantCulture));
            Write(s, "MicroAddr", z.MicroIP); Write(s, "MicroPassword", z.MicroPassword); Write(s, "MicroPort", z.MicroPort.ToString(CultureInfo.InvariantCulture));
            Write(s, "MicroMode", z.MicroMode ? "True" : "False"); Write(s, "ShowOpenDoor", z.ShowOpenDoor ? "True" : "False");
        }
    }

    private void LoadConfig()
    {
        _accounts.Clear();
        foreach (var entry in ProfileEntries("GameAccount", _configPath))
        {
            int equals = entry.IndexOf('='); if (equals < 0) continue;
            string account = entry[..equals]; _accounts[account] = ReadProfile("GameAccount", account, "", _configPath);
        }
        _runtime.WindowMode = ReadBool("Setup", "WindowMode", true, _configPath);
        _runtime.ScreenWidth = (int)ReadUInt("Setup", "ScreenWidth", (uint)_runtime.ScreenWidth, _configPath);
        _runtime.ScreenHeight = (int)ReadUInt("Setup", "ScreenHeight", (uint)_runtime.ScreenHeight, _configPath);
        _runtime.ClientVersion = (int)ReadUInt("Setup", "ClientVersion", (uint)_runtime.ClientVersion, _configPath);
        _runtime.ClientLoginMode = (int)ReadUInt("Setup", "ClientMode", (uint)_runtime.ClientLoginMode, _configPath);
        _runtime.VSync = ReadBool("Setup", "VSync", _runtime.VSync, _configPath);
        _runtime.D3DFormat = ReadBool("Setup", "D3DFormat", _runtime.D3DFormat, _configPath);
        _runtime.BitCount = (int)ReadUInt("Setup", "BitCount", (uint)_runtime.BitCount, _configPath);
        _runtime.RunGatePassword = ReadProfile("Setup", "RunGatePassword", _runtime.RunGatePassword, _configPath);
        _runtime.DepthStencil = ReadBool("Setup", "DepthStencil", _runtime.DepthStencil, _configPath);
        // The Pascal source reads Hardware from the DepthStencil key; retain that legacy behavior.
        _runtime.Hardware = ReadBool("Setup", "DepthStencil", _runtime.Hardware, _configPath);
        _runtime.UseCustomUi = ReadBool("Setup", "UseCustomUI", true, _configPath);
        _runtime.ShowPropertyGroupCaption = ReadBool("Setup", "ShowProperGroupCation", true, _configPath);
        _runtime.Show1024Ui = ReadBool("Setup", "Show1024UI", false, _configPath);
        _runtime.DefaultAccount = ReadProfile("LastGameAccount", "Account", "", _configPath);
        if (_accounts.Count > 0 && string.IsNullOrEmpty(_runtime.DefaultAccount))
        {
            var first = _accounts.First(); _runtime.DefaultAccount = first.Key; _runtime.DefaultAccountPassword = first.Value;
        }
        else _runtime.DefaultAccountPassword = _accounts.GetValueOrDefault(_runtime.DefaultAccount, "");
    }

    private void SaveConfig()
    {
        _runtime.WindowMode = _windowMode.Checked;
        _runtime.VSync = _vsync.Checked; _runtime.D3DFormat = _d3dFormat.Checked;
        _runtime.DepthStencil = _depth.Checked; _runtime.Hardware = _hardware.Checked;
        _runtime.ClientVersion = Math.Max(0, _version.SelectedIndex);
        _runtime.ClientLoginMode = _clientMode.SelectedIndex is >= 0 and <= 2 ? _clientMode.SelectedIndex : 0;
        _runtime.BitCount = _bitCount.SelectedIndex == 0 ? 32 : 16;
        if (_screenMode.SelectedItem is ScreenMode mode) { _runtime.ScreenWidth = mode.Width; _runtime.ScreenHeight = mode.Height; }
        _runtime.UseCustomUi = _customUi.Checked; _runtime.ShowPropertyGroupCaption = _propertyCaption.Checked; _runtime.Show1024Ui = _show1024Ui.Checked;
        Write("Setup", "WindowMode", _runtime.WindowMode ? "True" : "False", _configPath);
        Write("Setup", "ScreenWidth", _runtime.ScreenWidth.ToString(CultureInfo.InvariantCulture), _configPath);
        Write("Setup", "ScreenHeight", _runtime.ScreenHeight.ToString(CultureInfo.InvariantCulture), _configPath);
        Write("Setup", "ClientVersion", _runtime.ClientVersion.ToString(CultureInfo.InvariantCulture), _configPath);
        Write("Setup", "VSync", _runtime.VSync ? "True" : "False", _configPath);
        Write("Setup", "D3DFormat", _runtime.D3DFormat ? "True" : "False", _configPath);
        Write("Setup", "BitCount", _runtime.BitCount.ToString(CultureInfo.InvariantCulture), _configPath);
        Write("Setup", "RunGatePassword", _runtime.RunGatePassword, _configPath);
        Write("Setup", "Hardware", _runtime.Hardware ? "True" : "False", _configPath);
        Write("Setup", "DepthStencil", _runtime.DepthStencil ? "True" : "False", _configPath);
        Write("Setup", "ClientMode", _runtime.ClientLoginMode.ToString(CultureInfo.InvariantCulture), _configPath);
        Write("Setup", "UseCustomUI", _runtime.UseCustomUi ? "True" : "False", _configPath);
        Write("Setup", "ShowProperGroupCation", _runtime.ShowPropertyGroupCaption ? "True" : "False", _configPath);
        Write("Setup", "Show1024UI", _runtime.Show1024Ui ? "True" : "False", _configPath);
        WritePrivateProfileString("GameAccount", null, null, _configPath);
        foreach (var pair in _accounts) Write("GameAccount", pair.Key, pair.Value, _configPath);
        if (!string.IsNullOrWhiteSpace(_account.Text)) Write("LastGameAccount", "Account", _account.Text.Trim(), _configPath);
        else WritePrivateProfileString("LastGameAccount", null, null, _configPath);
    }

    private void RefreshAccounts(string selected = "")
    {
        _account.BeginUpdate(); _account.Items.Clear();
        foreach (string name in _accounts.Keys) _account.Items.Add(name);
        _account.EndUpdate();
        int index = string.IsNullOrEmpty(selected) ? 0 : _account.FindStringExact(selected);
        if (_account.Items.Count > 0) _account.SelectedIndex = Math.Max(index, 0);
    }

    private void SelectAccount()
    {
        if (!_loading && _account.Text.Length > 0) _accountPassword.Text = _accounts.GetValueOrDefault(_account.Text, "");
    }

    private void SaveAccount()
    {
        string account = _account.Text.Trim(); if (account.Length == 0) return;
        _accounts[account] = _accountPassword.Text.Trim(); RefreshAccounts(account);
    }

    private void DeleteAccount()
    {
        string account = _account.Text.Trim(); if (account.Length == 0) return;
        _accounts.Remove(account); RefreshAccounts();
    }

    private void StartGame()
    {
        var zone = SelectedZone;
        if (zone is null) { MessageBox.Show("请选择你要登陆的服务器！", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        _runtime.ResourceDirectory = zone.ResourceDir;
        _runtime.SelfResourcePath = System.IO.Path.GetFullPath(System.IO.Path.Combine(_runtime.SelfResourcePath, zone.ResourceDir));
        _runtime.ServerAddress = zone.ServerIP; _runtime.ServerPort = zone.ServerPort;
        _runtime.RunGatePassword = zone.RunGatePassword; _runtime.WindowMode = _windowMode.Checked;
        _runtime.GamePlanFile = zone.GamePlanFile; _runtime.ShowOpenDoor = zone.ShowOpenDoor;
        _runtime.AutoUpdate = zone.MicroMode;
        if (zone.MicroMode)
        {
            _runtime.UpdateAddress = zone.MicroIP; _runtime.UpdatePort = zone.MicroPort; _runtime.UpdatePassword = zone.MicroPassword;
        }
        _runtime.UseCustomUi = _customUi.Checked; _runtime.ShowPropertyGroupCaption = _propertyCaption.Checked; _runtime.Show1024Ui = _show1024Ui.Checked;
        _runtime.DefaultAccount = _account.Text; _runtime.DefaultAccountPassword = _accountPassword.Text;
        _runtime.ClientVersion = _version.SelectedIndex < 0 ? 6 : _version.SelectedIndex;
        _runtime.VSync = _vsync.Checked; _runtime.D3DFormat = _d3dFormat.Checked; _runtime.BitCount = _bitCount.SelectedIndex == 0 ? 32 : 16;
        _runtime.DepthStencil = _depth.Checked; _runtime.Hardware = _hardware.Checked;
        _runtime.ClientLoginMode = _clientMode.SelectedIndex is >= 0 and <= 2 ? _clientMode.SelectedIndex : 0;
        if (_screenMode.SelectedItem is ScreenMode mode) { _runtime.ScreenWidth = mode.Width; _runtime.ScreenHeight = mode.Height; }
        if (_screenMode.SelectedIndex == 5) _runtime.Show1024Ui = true;
        _runtime.StartRequested = true;
        DialogResult = DialogResult.OK; Close();
    }

    private static uint ParsePort(string value) => uint.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint port) ? port : 0;
    private uint ReadUInt(string section, string key, uint fallback, string path) => uint.TryParse(ReadProfile(section, key, fallback.ToString(CultureInfo.InvariantCulture), path), out uint value) ? value : fallback;
    private bool ReadBool(string section, string key, bool fallback, string path) => bool.TryParse(ReadProfile(section, key, fallback ? "True" : "False", path), out bool value) ? value : fallback;
    private string ReadProfile(string section, string key, string fallback) => ReadProfile(section, key, fallback, _serverListPath);
    private static string ReadProfile(string section, string key, string fallback, string path)
    {
        var buffer = new StringBuilder(4096);
        GetPrivateProfileString(section, key, fallback, buffer, buffer.Capacity, path);
        return buffer.ToString();
    }
    private void Write(string section, string key, string value, string? path = null) => WritePrivateProfileString(section, key, value, path ?? _serverListPath);

    private static IEnumerable<string> ProfileSections(string path) => ReadMultiString((char[] b, uint n) => GetPrivateProfileSectionNames(b, n, path));
    private static IEnumerable<string> ProfileEntries(string section, string path) => ReadMultiString((char[] b, uint n) => GetPrivateProfileSection(section, b, n, path));
    private delegate uint MultiStringReader(char[] buffer, uint capacity);
    private static IEnumerable<string> ReadMultiString(MultiStringReader reader)
    {
        var buffer = new char[32768]; uint length = reader(buffer, (uint)buffer.Length);
        int start = 0; int end = Math.Min((int)length, buffer.Length);
        for (int i = 0; i < end; i++) if (buffer[i] == '\0') { if (i > start) yield return new string(buffer, start, i - start); start = i + 1; }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        public ushort SpecVersion, DriverVersion, Size, DriverExtra;
        public uint Fields;
        public short Orientation, PaperSize, PaperLength, PaperWidth, Scale, Copies, DefaultSource, PrintQuality;
        public short Color, Duplex, YResolution, TTOption, Collate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
        public ushort LogPixels;
        public uint BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
        public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "EnumDisplaySettingsW")]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, out DevMode devMode);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileStringW", SetLastError = true)]
    private static extern uint GetPrivateProfileString(string section, string key, string defaultValue, StringBuilder returnedString, int size, string fileName);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileSectionNamesW", SetLastError = true)]
    private static extern uint GetPrivateProfileSectionNames([Out] char[] returnedString, uint size, string fileName);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileSectionW", SetLastError = true)]
    private static extern uint GetPrivateProfileSection(string section, [Out] char[] returnedString, uint size, string fileName);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "WritePrivateProfileStringW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool WritePrivateProfileString(string? section, string? key, string? value, string fileName);
}
