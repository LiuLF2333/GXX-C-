using System.Drawing;
using System.Globalization;
using System.Net;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Mutable view of the M2Share settings edited by GeneralConfig.pas. The host should bind
/// this object to its application settings and implement the Config INI writer below.
/// </summary>
public sealed class GeneralConfigSettings
{
    public string GateAddress { get; set; } = "127.0.0.1";
    public int GatePort { get; set; } = 5000;
    public string IdsAddress { get; set; } = "127.0.0.1";
    public int IdsPort { get; set; } = 5600;
    public string DatabaseAddress { get; set; } = "127.0.0.1";
    public int DatabasePort { get; set; } = 6000;
    public string LogAddress { get; set; } = "127.0.0.1";
    public int LogPort { get; set; } = 10000;
    public string MessageServerAddress { get; set; } = "127.0.0.1";
    public int MessageServerPort { get; set; } = 4900;

    public string ServerName { get; set; } = "GeeM2";
    public int ServerNumber { get; set; }
    public bool ServiceMode { get; set; }
    public bool TestServer { get; set; }
    public int TestLevel { get; set; }
    public int TestGold { get; set; }
    public int TestUserLimit { get; set; }
    public int UserFull { get; set; } = 1000;
    public bool UseSqliteDatabase { get; set; }
    public string DatabaseName { get; set; } = "HeroDB";
    public string SqliteDatabaseName { get; set; } = @"D:\MirServer\Mud2\DB\GxxM2.db";
    public bool ShowBlockIpLog { get; set; }

    public string GuildDirectory { get; set; } = string.Empty;
    public string GuildFile { get; set; } = string.Empty;
    public string VentureDirectory { get; set; } = string.Empty;
    public string ConnectionLogDirectory { get; set; } = string.Empty;
    public string CastleDirectory { get; set; } = string.Empty;
    public string EnvironmentDirectory { get; set; } = string.Empty;
    public string MapDirectory { get; set; } = string.Empty;
    public string NoticeDirectory { get; set; } = string.Empty;
    public string PluginDirectory { get; set; } = string.Empty;
    public string BoxesDirectory { get; set; } = string.Empty;
}

/// <summary>Bridge to M2Share globals, HUtil32.IsIPaddr, the Config INI file, and VCL hint color.</summary>
public interface IGeneralConfigHost
{
    GeneralConfigSettings Settings { get; }

    /// <summary>The legacy nServerIndex global. The original save handler validates the edit
    /// field but leaves this value unchanged; the persisted ServerIndex therefore comes from here.</summary>
    int CurrentServerIndex { get; }

    Color HintColor { get; set; }
    bool IsIpAddress(string value);
    void WriteString(string section, string key, string value);
    void WriteInteger(string section, string key, int value);
    void WriteBoolean(string section, string key, bool value);
}

/// <summary>
/// WinForms port of the GeneralConfig VCL dialog. It keeps the original three independent
/// save actions and one shared dirty flag. Network/server/directory settings only become
/// effective after their corresponding Save button is used.
/// </summary>
public sealed class GeneralConfigForm : Form
{
    private readonly IGeneralConfigHost _host;
    private readonly TabControl _tabs = new() { Dock = DockStyle.Fill };
    private readonly Dictionary<string, TextBox> _text = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CheckBox> _checks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, RadioButton> _radios = new(StringComparer.Ordinal);
    private readonly Button _networkSave = new() { Text = "保存(&S)", AutoSize = true, Enabled = false };
    private readonly Button _serverSave = new() { Text = "保存(&S)", AutoSize = true, Enabled = false };
    private readonly Button _shareSave = new() { Text = "保存(&S)", AutoSize = true, Enabled = false };
    private readonly Button _hintColor = new() { Text = "选择颜色…", AutoSize = true };
    private readonly Label _hintColorPreview = new() { Text = "提示颜色", AutoSize = true, BorderStyle = BorderStyle.FixedSingle, Padding = new Padding(6) };
    private bool _opened;
    private bool _modified;
    private bool _loading;

    public GeneralConfigForm(IGeneralConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "基本设置";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(660, 440);

        BuildNetworkPage();
        BuildServerPage();
        BuildSharePage();
        BuildUiPage();

        var footer = new Label
        {
            Dock = DockStyle.Bottom,
            Height = 28,
            Text = "调整的参数在保存后生效，部分参数必须重启程序才会生效",
            ForeColor = Color.Red,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true
        };
        Controls.Add(_tabs);
        Controls.Add(footer);
        _tabs.Selecting += TabsSelecting;
        _networkSave.Click += (_, _) => SaveNetwork();
        _serverSave.Click += (_, _) => SaveServerInfo();
        _shareSave.Click += (_, _) => SaveDirectories();
        _hintColor.Click += ChooseHintColor;
        _hintColorPreview.BackColor = _host.HintColor;
    }

    /// <summary>Populate from current host settings and show the modal dialog.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        LoadSettings();
        _tabs.SelectedIndex = 0; // The Delphi Open() selected page index zero (network page).
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    public bool IsModified => _modified;

    private TabPage AddPage(string name)
    {
        var page = new TabPage(name) { AutoScroll = true };
        _tabs.TabPages.Add(page);
        return page;
    }

    private static TableLayoutPanel CreateRows(int columns = 2)
    {
        return new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = columns,
            Padding = new Padding(8),
            Margin = new Padding(4)
        };
    }

    private GroupBox AddGroup(TabPage page, string title, int left, int top, int width, int height)
    {
        var group = new GroupBox
        {
            Text = title,
            Left = left,
            Top = top,
            Width = width,
            Height = height,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        page.Controls.Add(group);
        return group;
    }

    private TextBox AddTextRow(Control parent, string key, string label, string initial = "", int width = 210)
    {
        var row = new Panel { Dock = DockStyle.Top, Height = 34, Padding = new Padding(6, 5, 6, 3) };
        var caption = new Label { Text = label, AutoSize = false, Width = 155, Dock = DockStyle.Left, TextAlign = ContentAlignment.MiddleLeft };
        var box = new TextBox { Text = initial, Width = width, Dock = DockStyle.Left };
        box.TextChanged += (_, _) => MarkModified();
        row.Controls.Add(box);
        row.Controls.Add(caption);
        parent.Controls.Add(row);
        parent.Controls.SetChildIndex(row, 0);
        _text.Add(key, box);
        return box;
    }

    private TextBox AddTextAt(Control parent, string key, string label, int x, int y, int width, string initial = "")
    {
        var caption = new Label
        {
            Text = label,
            Left = x,
            Top = y + 3,
            Width = 120,
            Height = 22,
            TextAlign = ContentAlignment.MiddleLeft
        };
        var box = new TextBox { Left = x + 120, Top = y, Width = width, Text = initial };
        box.TextChanged += (_, _) => MarkModified();
        parent.Controls.Add(caption);
        parent.Controls.Add(box);
        _text.Add(key, box);
        return box;
    }

    private CheckBox AddCheck(Control parent, string key, string caption, bool visible = true)
    {
        var check = new CheckBox { Text = caption, AutoSize = true, Visible = visible, Margin = new Padding(8, 6, 8, 6) };
        check.CheckedChanged += (_, _) => MarkModified();
        parent.Controls.Add(check);
        _checks.Add(key, check);
        return check;
    }

    private RadioButton AddRadio(Control parent, string key, string caption)
    {
        var radio = new RadioButton { Text = caption, AutoSize = true, Margin = new Padding(8, 5, 8, 5) };
        parent.Controls.Add(radio);
        _radios.Add(key, radio);
        return radio;
    }

    private void BuildNetworkPage()
    {
        var page = AddPage("网络设置");
        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, AutoScroll = true };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        page.Controls.Add(layout);

        AddEndpoint(layout, 0, 0, "网络接口", "GateAddr", "绑定地址", "127.0.0.1", "GatePort", "网关端口", "5000");
        AddEndpoint(layout, 1, 0, "登录服务器", "IDSAddr", "服务器地址", "127.0.0.1", "IDSPort", "服务器端口", "5600");
        AddEndpoint(layout, 0, 1, "数据库服务器", "DBAddr", "服务器地址", "127.0.0.1", "DBPort", "服务器端口", "6000");
        AddEndpoint(layout, 1, 1, "日志服务器", "LogServerAddr", "服务器地址", "127.0.0.1", "LogServerPort", "服务器端口", "10000");
        AddEndpoint(layout, 0, 2, "游戏主服务器", "MsgSrvAddr", "服务器地址", "127.0.0.1", "MsgSrvPort", "服务器端口", "4900");
        _networkSave.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        layout.Controls.Add(_networkSave, 1, 2);
    }

    private void AddEndpoint(TableLayoutPanel layout, int column, int rowIndex, string title,
        string addressKey, string addressLabel, string addressDefault,
        string portKey, string portLabel, string portDefault)
    {
        var group = new GroupBox { Text = title, Dock = DockStyle.Fill, Height = 105, Margin = new Padding(5) };
        var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(5, 8, 5, 3) };
        AddTextRow(body, addressKey, addressLabel, addressDefault, 150);
        AddTextRow(body, portKey, portLabel, portDefault, 150);
        group.Controls.Add(body);
        layout.Controls.Add(group, column, rowIndex);
    }

    private void BuildServerPage()
    {
        var page = AddPage("游戏设置");
        var info = AddGroup(page, "基本参数", 8, 8, 290, 112);
        AddTextAt(info, "ServerName", "游戏名称", 8, 20, 135, "GeeM2");
        AddTextAt(info, "ServerIndex", "服务器号", 8, 48, 35, "0");
        AddTextAt(info, "ServerNumber", "服务器数", 145, 48, 35, "0");
        AddCheck(info, "ServiceMode", "免费模式", visible: false);

        var database = AddGroup(page, "游戏数据源", 8, 124, 620, 105);
        var bde = AddRadio(database, "BDE", "BDE 数据库");
        var sqlite = AddRadio(database, "Sqlite", "Sqlite 数据库");
        bde.Location = new Point(10, 22);
        sqlite.Location = new Point(10, 53);
        AddTextAt(database, "DBName", "BDE 名称", 160, 17, 390, "HeroDB");
        AddTextAt(database, "SqliteDBName", "SQLite 文件", 160, 50, 390, @"D:\MirServer\Mud2\DB\GxxM2.db");

        var test = AddGroup(page, "测试服务器参数", 315, 8, 313, 112);
        test.Visible = false; // GroupBox5.Visible is False in GeneralConfig.dfm.
        var testCheck = AddCheck(test, "TestServer", "测试模式");
        testCheck.Location = new Point(10, 18);
        AddTextAt(test, "TestLevel", "开始等级", 145, 13, 90, "0");
        AddTextAt(test, "TestGold", "开始金币", 145, 43, 90, "0");
        AddTextAt(test, "TestUserLimit", "测试人数", 145, 73, 90, "0");

        var userFull = AddGroup(page, "最高上网人数", 8, 238, 290, 68);
        userFull.Visible = false; // GroupBox6.Visible is False in GeneralConfig.dfm.
        AddTextAt(userFull, "UserFull", "上限人数", 8, 20, 100, "1000");
        var ipLog = AddCheck(page, "ShowBlockIPLog", "显示非法请求内部端口日志");
        ipLog.Location = new Point(20, 317);
        _serverSave.Location = new Point(540, 316);
        page.Controls.Add(_serverSave);

        bde.CheckedChanged += (_, _) => UpdateDatabaseControls();
        sqlite.CheckedChanged += (_, _) => UpdateDatabaseControls();
        testCheck.CheckedChanged += (_, _) => UpdateTestControls();
    }

    private void BuildSharePage()
    {
        var page = AddPage("目录设置");
        var fields = new[]
        {
            ("GuildDir", "行会目录"), ("GuildFile", "行会文件"),
            ("ConLogDir", "登录日志"), ("CastleDir", "城堡目录"),
            ("EnvirDir", "配置目录"), ("MapDir", "地图目录"),
            ("NoticeDir", "公告目录"), ("PlugDir", "功能插件"),
            ("VentureDir", "Venture"), ("BoxsDir", "宝箱目录")
        };
        int y = 8;
        foreach (var (key, label) in fields)
        {
            var box = AddTextAt(page, key, label + ":", 8, y, 450);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            y += 28;
        }
        _shareSave.Location = new Point(540, y + 3);
        page.Controls.Add(_shareSave);
    }

    private void BuildUiPage()
    {
        var page = AddPage("操作界面");
        var group = new GroupBox { Text = "弹出说明颜色", Left = 8, Top = 8, Width = 300, Height = 95 };
        _hintColorPreview.Left = 12;
        _hintColorPreview.Top = 32;
        _hintColor.Left = 145;
        _hintColor.Top = 29;
        group.Controls.Add(_hintColorPreview);
        group.Controls.Add(_hintColor);
        page.Controls.Add(group);
    }

    private void LoadSettings()
    {
        _loading = true;
        _opened = false;
        SetClean();
        var s = _host.Settings;
        Set("GateAddr", s.GateAddress); Set("GatePort", s.GatePort.ToString(CultureInfo.InvariantCulture));
        Set("IDSAddr", s.IdsAddress); Set("IDSPort", s.IdsPort.ToString(CultureInfo.InvariantCulture));
        Set("DBAddr", s.DatabaseAddress); Set("DBPort", s.DatabasePort.ToString(CultureInfo.InvariantCulture));
        Set("LogServerAddr", s.LogAddress); Set("LogServerPort", s.LogPort.ToString(CultureInfo.InvariantCulture));
        // The Delphi Open() never assigned the MsgSrv controls; retain their DFM defaults/current values.

        Set("ServerName", s.ServerName);
        Set("ServerIndex", _host.CurrentServerIndex.ToString(CultureInfo.InvariantCulture));
        Set("ServerNumber", s.ServerNumber.ToString(CultureInfo.InvariantCulture));
        Check("ServiceMode", s.ServiceMode);
        Check("TestServer", s.TestServer);
        Set("TestLevel", s.TestLevel.ToString(CultureInfo.InvariantCulture));
        Set("TestGold", s.TestGold.ToString(CultureInfo.InvariantCulture));
        Set("TestUserLimit", s.TestUserLimit.ToString(CultureInfo.InvariantCulture));
        Set("UserFull", s.UserFull.ToString(CultureInfo.InvariantCulture));
        Set("DBName", s.DatabaseName);
        Set("SqliteDBName", s.SqliteDatabaseName);
        Check("ShowBlockIPLog", s.ShowBlockIpLog);
        Check("BDE", !s.UseSqliteDatabase);
        Check("Sqlite", s.UseSqliteDatabase);
        // Source quirk: SQLite choice is disabled while BDE is selected.
        _radios["Sqlite"].Enabled = s.UseSqliteDatabase;
        _radios["BDE"].Enabled = true;

        Set("GuildDir", s.GuildDirectory); Set("GuildFile", s.GuildFile);
        Set("VentureDir", s.VentureDirectory); Set("ConLogDir", s.ConnectionLogDirectory);
        Set("CastleDir", s.CastleDirectory); Set("EnvirDir", s.EnvironmentDirectory);
        Set("MapDir", s.MapDirectory); Set("NoticeDir", s.NoticeDirectory);
        Set("PlugDir", s.PluginDirectory); Set("BoxsDir", s.BoxesDirectory);
        _hintColorPreview.BackColor = _host.HintColor;
        UpdateDatabaseControls();
        UpdateTestControls();
        _opened = true;
        _loading = false;
        SetClean();
    }

    private void Set(string key, string value) => _text[key].Text = value;
    private void Check(string key, bool value)
    {
        if (_checks.TryGetValue(key, out var check)) check.Checked = value;
        else if (_radios.TryGetValue(key, out var radio)) radio.Checked = value;
    }
    private string Value(string key) => TrimEditValue(_text[key].Text);
    internal static string TrimEditValue(string? value) => Wave9_081_GeneralConfigTrimPolicy.Trim(value);
    private bool IsChecked(string key) => _checks.TryGetValue(key, out var check) ? check.Checked : _radios[key].Checked;
    private int Integer(string key) => int.TryParse(Value(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : -1;

    private void MarkModified()
    {
        if (!_opened || _loading) return;
        _modified = true;
        _networkSave.Enabled = _serverSave.Enabled = _shareSave.Enabled = true;
    }

    private void SetClean()
    {
        _modified = false;
        _networkSave.Enabled = _serverSave.Enabled = _shareSave.Enabled = false;
    }

    private void TabsSelecting(object? sender, TabControlCancelEventArgs e)
    {
        if (!_modified) return;
        var result = MessageBox.Show(this,
            "参数设置已经被修改，是否确认不保存修改的设置？", "确认信息",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result == DialogResult.Yes)
            SetClean(); // The Delphi dialog resets only the dirty flag; edited text stays visible.
        else
            e.Cancel = true;
    }

    private void UpdateTestControls()
    {
        bool enabled = IsChecked("TestServer");
        _text["TestLevel"].Enabled = enabled;
        _text["TestGold"].Enabled = enabled;
        _text["TestUserLimit"].Enabled = enabled;
    }

    private void UpdateDatabaseControls()
    {
        if (!_radios.ContainsKey("BDE")) return;
        bool bde = IsChecked("BDE");
        _text["DBName"].Enabled = bde;
        _text["SqliteDBName"].Enabled = !bde;
    }

    private void ChooseHintColor(object? sender, EventArgs e)
    {
        using var dialog = new ColorDialog { Color = _host.HintColor, FullOpen = true };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        _host.HintColor = dialog.Color;
        _hintColorPreview.BackColor = dialog.Color;
    }

    private bool Fail(string message, string field)
    {
        MessageBox.Show(this, message, "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
        if (_text.TryGetValue(field, out var box)) box.Focus();
        else if (_checks.TryGetValue(field, out var check)) check.Focus();
        return false;
    }

    public bool SaveNetwork()
    {
        string gate = Value("GateAddr"), ids = Value("IDSAddr"), db = Value("DBAddr");
        string log = Value("LogServerAddr"), msg = Value("MsgSrvAddr");
        int gatePort = Integer("GatePort"), idsPort = Integer("IDSPort"), dbPort = Integer("DBPort");
        int logPort = Integer("LogServerPort"), msgPort = Integer("MsgSrvPort");
        if (!ValidIp(gate)) return Fail("网关地址设置错误！", "GateAddr");
        if (!ValidPort(gatePort)) return Fail("网关端口设置错误！", "GatePort");
        if (!ValidIp(ids)) return Fail("管理服务器地址设置错误！", "IDSAddr");
        if (!ValidPort(idsPort)) return Fail("管理服务器端口设置错误！", "IDSPort");
        if (!ValidIp(db)) return Fail("数据库服务器地址设置错误！", "DBAddr");
        if (!ValidPort(dbPort)) return Fail("数据库服务器端口设置错误！", "DBPort");
        if (!ValidIp(log)) return Fail("日志服务器地址设置错误！", "LogServerAddr");
        if (!ValidPort(logPort)) return Fail("日志服务器端口设置错误！", "LogServerPort");
        if (!ValidIp(msg)) return Fail("游戏主服务器地址设置错误！", "MsgSrvAddr");
        if (!ValidPort(msgPort)) return Fail("游戏主服务器端口设置错误！", "MsgSrvPort");

        var s = _host.Settings;
        s.GateAddress = gate; s.GatePort = gatePort;
        s.IdsAddress = ids; s.IdsPort = idsPort;
        s.DatabaseAddress = db; s.DatabasePort = dbPort;
        s.LogAddress = log; s.LogPort = logPort;
        s.MessageServerAddress = msg; s.MessageServerPort = msgPort;
        WriteString("Server", "GateAddr", gate); WriteInteger("Server", "GatePort", gatePort);
        WriteString("Server", "IDSAddr", ids); WriteInteger("Server", "IDSPort", idsPort);
        WriteString("Server", "DBAddr", db); WriteInteger("Server", "DBPort", dbPort);
        WriteString("Server", "LogServerAddr", log); WriteInteger("Server", "LogServerPort", logPort);
        WriteString("Server", "MsgSrvAddr", msg); WriteInteger("Server", "MsgSrvPort", msgPort);
        SetClean();
        return true;
    }

    public bool SaveServerInfo()
    {
        string name = Value("ServerName");
        int serverIndex = Integer("ServerIndex"), serverNumber = Integer("ServerNumber");
        int testLevel = Integer("TestLevel"), testGold = Integer("TestGold");
        int testLimit = Integer("TestUserLimit"), userFull = Integer("UserFull");
        string dbName = Value("DBName"), sqliteName = Value("SqliteDBName");
        bool test = IsChecked("TestServer"), service = IsChecked("ServiceMode");

        if (name.Length == 0) return Fail("游戏名称设置错误！", "ServerName");
        if (serverIndex is < 0 or > 255) return Fail("服务器号设置错误！", "ServerIndex");
        if (serverNumber is < 0 or > 255) return Fail("服务器数设置错误！", "ServerNumber");
        if (testLevel is < 0 or > 65535) return Fail("开始等级设置错误！", "TestLevel");
        if (testGold < 0 || testGold > int.MaxValue / 2) return Fail("开始金币设置错误！", "TestGold");
        if (testLimit is < 0 or > 10000) return Fail("测试人数设置错误！", "TestUserLimit");
        if (userFull is < 0 or > 10000) return Fail("上限人数设置错误！", "UserFull");
        bool useSqlite = IsChecked("Sqlite");
        if (!useSqlite && dbName.Length == 0) return Fail("数据库名称设置错误！", "DBName");
        if (useSqlite && !File.Exists(sqliteName)) return Fail("数据库文件设置错误！", "SqliteDBName");

        var s = _host.Settings;
        s.ServerName = name;
        // The Delphi assignment nServerIndex := ServerIndex is commented out. Keep current global.
        s.ServerNumber = serverNumber;
        s.ServiceMode = service;
        s.TestServer = test; s.TestLevel = testLevel; s.TestGold = testGold;
        s.TestUserLimit = testLimit; s.UserFull = userFull;
        s.UseSqliteDatabase = useSqlite; s.DatabaseName = dbName; s.SqliteDatabaseName = sqliteName;
        s.ShowBlockIpLog = IsChecked("ShowBlockIPLog");

        WriteString("Server", "ServerName", s.ServerName);
        WriteInteger("Server", "ServerIndex", _host.CurrentServerIndex);
        WriteInteger("Server", "ServerNumber", s.ServerNumber);
        WriteString("Server", "TestServer", test ? "-1" : "0");
        WriteInteger("Server", "TestLevel", s.TestLevel);
        WriteInteger("Server", "TestGold", s.TestGold);
        WriteInteger("Server", "TestServerUserLimit", s.TestUserLimit);
        WriteInteger("Server", "UserFull", s.UserFull);
        WriteBoolean("Setup", "UseSqliteDB", useSqlite);
        WriteString("Server", "DBName", dbName);
        WriteString("Server", "SqliteDBName", sqliteName);
        WriteBoolean("Server", "ShowBlockIPLog", s.ShowBlockIpLog);
        // ServiceMode is updated in memory but this handler does not write it to Config.
        _ = serverIndex;
        SetClean();
        return true;
    }

    public bool SaveDirectories()
    {
        string guild = Value("GuildDir"), guildFile = Value("GuildFile"), venture = Value("VentureDir");
        string conlog = Value("ConLogDir"), castle = Value("CastleDir"), envir = Value("EnvirDir");
        string map = Value("MapDir"), notice = Value("NoticeDir"), plug = Value("PlugDir"), boxes = Value("BoxsDir");
        if (!ValidDirectory(guild)) return Fail("行会目录设置错误！", "GuildDir");
        if (!File.Exists(guildFile)) return Fail("行会文件设置错误！", "GuildFile");
        if (!ValidDirectory(venture)) return Fail("Venture目录设置错误！", "VentureDir");
        if (!ValidDirectory(conlog)) return Fail("登录日志目录设置错误！", "ConLogDir");
        if (!ValidDirectory(castle)) return Fail("城堡目录设置错误！", "CastleDir");
        if (!ValidDirectory(envir)) return Fail("配置目录设置错误！", "EnvirDir");
        if (!ValidDirectory(map)) return Fail("地图目录设置错误！", "MapDir");
        if (!ValidDirectory(notice)) return Fail("公告目录设置错误！", "NoticeDir");
        if (!ValidDirectory(plug)) return Fail("插件目录设置错误！", "PlugDir");
        if (!ValidDirectory(boxes)) return Fail("宝箱目录设置错误！", "BoxsDir");

        var s = _host.Settings;
        s.GuildDirectory = guild; s.GuildFile = guildFile; s.VentureDirectory = venture;
        s.ConnectionLogDirectory = conlog; s.CastleDirectory = castle; s.EnvironmentDirectory = envir;
        s.MapDirectory = map; s.NoticeDirectory = notice; s.PluginDirectory = plug; s.BoxesDirectory = boxes;
        WriteString("Share", "GuildDir", guild); WriteString("Share", "GuildFile", guildFile);
        WriteString("Share", "VentureDir", venture); WriteString("Share", "ConLogDir", conlog);
        WriteString("Share", "CastleDir", castle); WriteString("Share", "EnvirDir", envir);
        WriteString("Share", "MapDir", map); WriteString("Share", "NoticeDir", notice);
        WriteString("Share", "PlugDir", plug); WriteString("Share", "BoxsDir", boxes);
        SetClean();
        return true;
    }

    private bool ValidIp(string value) => _host.IsIpAddress(value);
    private static bool ValidPort(int value) => value is >= 0 and <= 65535;
    private static bool ValidDirectory(string value) => value.Length > 0 && Directory.Exists(value) && value[^1] == '\\';
    private void WriteString(string section, string key, string value) => _host.WriteString(section, key, value);
    private void WriteInteger(string section, string key, int value) => _host.WriteInteger(section, key, value);
    private void WriteBoolean(string section, string key, bool value) => _host.WriteBoolean(section, key, value);
}
