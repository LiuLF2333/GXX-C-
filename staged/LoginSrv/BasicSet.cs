// C# port of LoginSrv/BasicSet.pas.
// Delphi VCL controls are rebuilt with WinForms. LSShare's TConfig is used as the
// shared model; Config.ini persistence, the thread-safe control-IP list, and the
// deny-password file remain host services because the Delphi INI wrapper and
// ANSI file encoding are owned by LoginSrv.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.IO;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>Persistence boundary for LoginSrv settings and its legacy text files.</summary>
public interface IBasicSettingsHost
{
    LSShare.TConfig Config { get; }
    IReadOnlyList<string> GetControlIpList();
    /// <summary>
    /// Runs the callback synchronously while holding the exclusive lock for the live
    /// control-IP list. The list reference is valid only for the duration of the callback.
    /// </summary>
    void WithLockedControlIpList(Action<IList<string>> transaction);
    /// <summary>Persists the supplied list; this must also be callable from inside the lock callback.</summary>
    void SaveControlIpList(IReadOnlyList<string> addresses);
    IReadOnlyList<string> GetDisablePasswordList();
    void SaveDisablePasswordList(IReadOnlyList<string> passwords);
    void WriteConfig(LSShare.TConfig config);
}

/// <summary>
/// LoginSrv basic settings dialog. Changes are applied to the shared configuration
/// as controls change, matching the Delphi form; Save persists the INI and deny lists.
/// Delphi records/config are not serialized with Marshal here: their ANSI strings and
/// compiler packing are handled by the existing LSShare/config persistence adapter.
/// </summary>
public sealed class BasicSetForm : Form
{
    private const string ServerSection = "Server";
    private const string DbSection = "DB";
    private readonly IBasicSettingsHost _host;
    private readonly LSShare.TConfig _config;
    private readonly TabControl _pages = new() { Name = "PageControl1", Dock = DockStyle.Fill };
    private readonly Button _save = new() { Text = "保存", AutoSize = true };
    private readonly Button _close = new() { Text = "关闭", AutoSize = true };
    private readonly ListBox _controlIps = new() { Name = "lstControlIPs", Dock = DockStyle.Fill };
    private readonly TextBox _disablePasswords = new() { Name = "mmoDisablePassword", Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill };
    private readonly Dictionary<string, Control> _controls = new(StringComparer.Ordinal);
    private readonly Func<string?> _promptForIp;
    private bool _initializing;

    public BasicSetForm(IBasicSettingsHost host, Func<string?>? promptForIp = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _config = host.Config ?? throw new ArgumentException("Host configuration is required.", nameof(host));
        _promptForIp = promptForIp ?? PromptForIp;
        Text = "基本设置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        // Delphi BasicSet.dfm is a fixed 419x372 dialog; keep its geometry so the
        // page/control tree remains editable against the source form.
        ClientSize = new Size(419, 372);
        BuildUi();
        _save.Click += (_, _) => SaveSettings();
        _close.Click += (_, _) => Close();
        _disablePasswords.TextChanged += (_, _) => UnlockSave();
    }

    public bool SaveEnabled => _save.Enabled;

    /// <summary>Loads the shared model and opens the dialog modally.</summary>
    public DialogResult OpenBasicSet(IWin32Window? owner = null)
    {
        LoadFromModel();
        return owner is null ? ShowDialog() : ShowDialog(owner);
    }

    private void BuildUi()
    {
        var footer = new FlowLayoutPanel
        {
            Dock = DockStyle.None,
            Location = new Point(8, 337),
            Size = new Size(401, 27),
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8),
            WrapContents = false
        };
        footer.Controls.Add(_close);
        footer.Controls.Add(_save);
        _pages.Dock = DockStyle.None;
        _pages.Location = new Point(8, 8);
        _pages.Size = new Size(401, 329);
        Controls.Add(_pages);
        Controls.Add(footer);

        var general = NewPage("普通设置");
        AddCheck(general, "测试服务器", () => _config.boTestServer, v => _config.boTestServer = v, "TestServer");
        AddCheck(general, "允许注册账号", () => _config.boEnableMakingID, v => _config.boEnableMakingID = v, "EnableMakingID");
        AddCheck(general, "允许找回密码", () => _config.boEnableGetbackPassword, v => _config.boEnableGetbackPassword = v, "GetbackPassword");
        AddCheck(general, "找回密码检查全部信息", () => _config.boGetbackPasswordCheckAll, v => _config.boGetbackPasswordCheckAll = v, "GetbackPasswordCheckAll");
        AddCheck(general, "禁止账号与密码相同", () => _config.boDisableIDSamePassword, v => _config.boDisableIDSamePassword = v, "DisableIDSamePassword");
        AddCheck(general, "禁止密保答案相同", () => _config.boDisableQuizSameAnswer, v => _config.boDisableQuizSameAnswer = v, "DisableQuizSameAnswer");
        AddCheck(general, "禁止账号与二级密码相同", () => _config.boDisableIDSameL2Password, v => _config.boDisableIDSameL2Password = v, "DisableIDSameL2Password");
        AddCheck(general, "禁止主密码与二级密码相同", () => _config.boDisableL2SamePassword, v => _config.boDisableL2SamePassword = v, "sIdentDisableL2SamePassword");
        AddCheck(general, "启用二级密码", () => _config.boEnabledL2Password, v => _config.boEnabledL2Password = v, "EnabledL2Password");
        AddCheck(general, "更换 MAC 时验证二级密码", () => _config.boChangedMACCheckL2, v => _config.boChangedMACCheckL2 = v, "ChangedMACCheckL2");
        AddCheck(general, "更换 IP 时验证二级密码", () => _config.boChangedIPCheckL2, v => _config.boChangedIPCheckL2 = v, "ChangedIPCheckL2");
        AddCheck(general, "每次登录验证二级密码", () => _config.boAlwaysCheckL2, v => _config.boAlwaysCheckL2 = v, "AlwaysCheckL2");
        AddCheck(general, "新版登录界面", () => _config.boNewLoginDlg, v => _config.boNewLoginDlg = v, "NewLoginDlg");
        AddCheck(general, "新登录入口", () => _config.boNewLoginInto, v => _config.boNewLoginInto = v, "NewLoginInto");
        AddCheck(general, "新登录手机号", () => _config.boNewLoginPhone, v => _config.boNewLoginPhone = v, "NewLoginPhone");
        AddCheck(general, "自动清理账号", () => _config.boAutoClearID, v => _config.boAutoClearID = v, "AutoClearID");
        AddNumber(general, "自动清理时间", () => _config.dwAutoClearTime, v => _config.dwAutoClearTime = v, "AutoClearTime", 0, int.MaxValue);
        AddCheck(general, "自动解锁账号", () => _config.boUnLockAccount, v => _config.boUnLockAccount = v, "UnLockAccount");
        AddNumber(general, "自动解锁时间", () => _config.dwUnLockAccountTime, v => _config.dwUnLockAccountTime = v, "UnLockAccountTime", 0, int.MaxValue);
        AddCheck(general, "显示封禁 IP 日志", () => _config.boShowBlockIPLog, v => _config.boShowBlockIPLog = v, "ShowBlockIPLog");
        AddButton(general, "恢复普通设置默认值", RestoreBasicDefaults);

        var network = NewPage("网络设置");
        AddText(network, "网关地址", () => _config.sGateAddr, v => _config.sGateAddr = v.Trim(), "GateAddr");
        AddNumber(network, "网关端口", () => _config.nGatePort, v => _config.nGatePort = v, "GatePort", 0, 65535);
        AddText(network, "监控地址", () => _config.sMonAddr, v => _config.sMonAddr = v.Trim(), "MonAddr");
        AddNumber(network, "监控端口", () => _config.nMonPort, v => _config.nMonPort = v, "MonPort", 0, 65535);
        AddText(network, "游戏服务器地址", () => _config.sServerAddr, v => _config.sServerAddr = v.Trim(), "ServerAddr");
        AddNumber(network, "游戏服务器端口", () => _config.nServerPort, v => _config.nServerPort = v, "ServerPort", 0, 65535);
        AddCheck(network, "动态 IP 模式", () => _config.boDynamicIPMode, v => _config.boDynamicIPMode = v, "DynamicIPMode");
        AddButton(network, "恢复网络默认值", RestoreNetworkDefaults);

        var security = NewPage("远程管理设置");
        AddNumber(security, "管理端口", () => _config.nControlPort, v => _config.nControlPort = v, "ControlPort", 0, 65535);
        AddText(security, "管理密码", () => _config.sControlPassword, v => _config.sControlPassword = v.Trim(), "ControlPassword");
        AddCheck(security, "登录需要验证码", () => _config.boRandomCode[0], v => _config.boRandomCode[0] = v, "RandCodeLogin");
        AddCheck(security, "注册需要验证码", () => _config.boRandomCode[1], v => _config.boRandomCode[1] = v, "RandCodeLoginReg");
        AddCheck(security, "找回密码需要验证码", () => _config.boRandomCode[2], v => _config.boRandomCode[2] = v, "RandCodePwdGetback");
        AddCheck(security, "修改密码需要验证码", () => _config.boRandomCode[3], v => _config.boRandomCode[3] = v, "RandCodePwdChange");
        AddNumber(security, "验证码错误最大次数", () => _config.nRandomCodeErrorMaxCount, v => _config.nRandomCodeErrorMaxCount = v, "RandomCodeErrorMaxCount", 0, int.MaxValue);
        AddNumber(security, "验证码刷新最大次数", () => _config.nRandomCodeRefreshMaxCount, v => _config.nRandomCodeRefreshMaxCount = v, "RandomCodeRefreshMaxCount", 0, int.MaxValue);
        AddNumber(security, "登录波动值", () => _config.btLoginWaveValue, v => _config.btLoginWaveValue = checked((byte)v), "LoginWaveValue", 0, byte.MaxValue);
        AddNumber(security, "其他波动值", () => _config.btOtherWaveValue, v => _config.btOtherWaveValue = checked((byte)v), "OtherWaveValue", 0, byte.MaxValue);

        var restrictions = NewPage("密码扩展设置");
        AddCheck(restrictions, "禁止密码含连续重复字符", () => _config.boDisablePwdSameChr, v => _config.boDisablePwdSameChr = v, "DisablePasswordSameChr");
        AddCheck(restrictions, "禁止纯数字密码", () => _config.boDisablePwdAllNum, v => _config.boDisablePwdAllNum = v, "DisablePasswordAllNum");
        AddCheck(restrictions, "禁止纯字母密码", () => _config.boDisablePwdAllLetter, v => _config.boDisablePwdAllLetter = v, "DisablePasswordAllLetter");
        var restrictionLabel = new Label { Text = "每行一个禁止使用的密码", AutoSize = true, Dock = DockStyle.Top };
        foreach (string id in new[] { "DisablePasswordSameChr", "DisablePasswordAllNum", "DisablePasswordAllLetter" })
            if (_controls.TryGetValue(id, out Control? check)) check.Parent = restrictions;
        restrictions.Controls.Add(restrictionLabel);
        restrictions.Controls.Add(_disablePasswords);

        var ipMenu = new ContextMenuStrip();
        ipMenu.Items.Add("增加(&A)", null, (_, _) => AddControlIp());
        ipMenu.Items.Add("删除(&D)", null, (_, _) => DeleteControlIp());
        ipMenu.Items.Add("清空(&C)", null, (_, _) => ClearControlIps());
        _controlIps.ContextMenuStrip = ipMenu;
        security.Controls.Add(_controlIps);

        LayoutBasicPage(general);
        LayoutNetworkPage(network);
        LayoutRemotePage(security);
        LayoutPasswordPage(restrictions);
    }

    private TabPage NewPage(string title)
    {
        var page = new TabPage(title);
        var content = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = Padding.Empty
        };
        page.Controls.Add(content);
        _pages.TabPages.Add(page);
        _controls[title] = content;
        return page;
    }

    private Panel Content(Control page) => (Panel)_controls[page.Text];

    private void AddCheck(Control page, string caption, Func<bool> read, Action<bool> write, string id)
    {
        var content = Content(page);
        var control = new CheckBox
        {
            Name = id,
            Text = caption,
            AutoSize = false,
            Margin = Padding.Empty,
            Tag = id,
            Bounds = new Rectangle(4, 4 + content.Controls.Count * 25, 300, 20)
        };
        control.CheckedChanged += (_, _) => { if (!_initializing) { write(control.Checked); UnlockSave(); } };
        content.Controls.Add(control);
        _controls[id] = control;
    }

    private void AddNumber(Control page, string caption, Func<int> read, Action<int> write, string id, int min, int max)
    {
        var content = Content(page);
        var row = new Panel { Name = id + "Row", Bounds = new Rectangle(4, 4 + content.Controls.Count * 27, 370, 23), Margin = Padding.Empty };
        row.Controls.Add(new Label { Text = caption, AutoSize = false, Bounds = new Rectangle(0, 2, 190, 20), TextAlign = ContentAlignment.MiddleLeft });
        var control = new NumericUpDown { Name = id, Minimum = min, Maximum = max, Width = 150, Bounds = new Rectangle(195, 0, 150, 21), ThousandsSeparator = false, Tag = id };
        control.ValueChanged += (_, _) => { if (!_initializing) { write(Decimal.ToInt32(control.Value)); UnlockSave(); } };
        row.Controls.Add(control);
        content.Controls.Add(row);
        _controls[id] = control;
    }

    private void AddText(Control page, string caption, Func<string> read, Action<string> write, string id)
    {
        var content = Content(page);
        var row = new Panel { Name = id + "Row", Bounds = new Rectangle(4, 4 + content.Controls.Count * 27, 370, 23), Margin = Padding.Empty };
        row.Controls.Add(new Label { Text = caption, AutoSize = false, Bounds = new Rectangle(0, 2, 150, 20), TextAlign = ContentAlignment.MiddleLeft });
        var control = new TextBox { Name = id, Width = 210, Bounds = new Rectangle(155, 0, 210, 20), Tag = id };
        control.TextChanged += (_, _) => { if (!_initializing) { write(control.Text); UnlockSave(); } };
        row.Controls.Add(control);
        content.Controls.Add(row);
        _controls[id] = control;
    }

    private static void AddButton(Control parent, string caption, Action action)
    {
        var button = new Button { Text = caption, AutoSize = false, Size = new Size(120, 25), Margin = Padding.Empty };
        button.Click += (_, _) => action();
        if (parent is Panel panel)
        {
            button.Location = new Point(4, 4 + panel.Controls.Count * 27);
            panel.Controls.Add(button);
        }
        else if (parent is FlowLayoutPanel flow)
        {
            flow.Controls.Add(button);
        }
    }

    private void LayoutBasicPage(Control page)
    {
        // Preserve the source DFM's group-box hierarchy and absolute coordinates on
        // the first page. The underlying controls keep the same IDs and event handlers.
        var features = AddGroup(page, "功能设置", 6, 2, 167, 159);
        PlaceCheck("TestServer", features, 8, 15, 156, 17);
        PlaceCheck("EnableMakingID", features, 8, 32, 156, 17);
        PlaceCheck("GetbackPassword", features, 8, 50, 156, 17);
        PlaceCheck("DisableIDSamePassword", features, 8, 67, 156, 17);
        PlaceCheck("DisableQuizSameAnswer", features, 8, 84, 156, 17);
        PlaceCheck("GetbackPasswordCheckAll", features, 8, 101, 156, 17);
        PlaceCheck("DisableIDSameL2Password", features, 8, 119, 156, 17);
        PlaceCheck("sIdentDisableL2SamePassword", features, 8, 136, 156, 17);

        var clearAccount = AddGroup(page, "清理账号设置", 6, 162, 168, 37);
        PlaceCheck("AutoClearID", clearAccount, 8, 14, 73, 17);
        PlaceNumber("AutoClearTime", clearAccount, string.Empty, 106, 12, 43, 21, labelWidth: 0);
        clearAccount.Controls.Add(new Label { Text = "间隔", Bounds = new Rectangle(79, 13, 26, 17) });
        clearAccount.Controls.Add(new Label { Text = "秒", Bounds = new Rectangle(149, 13, 14, 17) });

        var captcha = AddGroup(page, "开启验证码", 179, 40, 210, 101);
        PlaceCheck("RandCodeLogin", captcha, 8, 16, 84, 17);
        PlaceCheck("RandCodeLoginReg", captcha, 120, 16, 84, 17);
        PlaceCheck("RandCodePwdGetback", captcha, 8, 34, 92, 17);
        PlaceCheck("RandCodePwdChange", captcha, 120, 34, 84, 17);
        captcha.Controls.Add(new Label { Text = "登录扭曲:", Bounds = new Rectangle(7, 55, 54, 17) });
        PlaceNumber("LoginWaveValue", captcha, string.Empty, 63, 51, 41, 21, 0);
        captcha.Controls.Add(new Label { Text = "其他扭曲:", Bounds = new Rectangle(108, 55, 54, 17) });
        PlaceNumber("OtherWaveValue", captcha, string.Empty, 164, 51, 41, 21, 0);
        captcha.Controls.Add(new Label { Text = "错误次数:", Bounds = new Rectangle(7, 78, 54, 17) });
        PlaceNumber("RandomCodeErrorMaxCount", captcha, string.Empty, 63, 74, 41, 21, 0);
        captcha.Controls.Add(new Label { Text = "更换次数:", Bounds = new Rectangle(108, 78, 54, 17) });
        PlaceNumber("RandomCodeRefreshMaxCount", captcha, string.Empty, 164, 74, 41, 21, 0);

        var unlock = AddGroup(page, "自动解除锁定账号", 179, 3, 210, 37);
        PlaceCheck("UnLockAccount", unlock, 8, 15, 49, 17);
        unlock.Controls.Add(new Label { Text = "等待时间", Bounds = new Rectangle(59, 14, 50, 17) });
        PlaceNumber("UnLockAccountTime", unlock, string.Empty, 110, 12, 55, 21, 0);
        unlock.Controls.Add(new Label { Text = "分", Bounds = new Rectangle(167, 14, 14, 17) });

        var secondFactor = AddGroup(page, "二级密码校验选项", 179, 144, 211, 73);
        PlaceCheck("EnabledL2Password", secondFactor, 8, 16, 139, 17);
        PlaceCheck("ChangedMACCheckL2", secondFactor, 8, 33, 95, 17);
        PlaceCheck("ChangedIPCheckL2", secondFactor, 112, 33, 88, 17);
        PlaceCheck("AlwaysCheckL2", secondFactor, 8, 51, 170, 17);

        var newLogin = AddGroup(page, "新版登陆", 8, 224, 169, 73);
        PlaceCheck("NewLoginDlg", newLogin, 8, 16, 97, 17);
        PlaceCheck("NewLoginInto", newLogin, 8, 32, 145, 17);
        PlaceCheck("NewLoginPhone", newLogin, 8, 48, 105, 17);
        if (Content(page).Controls.OfType<Button>().FirstOrDefault(button =>
                button.Text.StartsWith("恢复普通设置", StringComparison.Ordinal)) is { } restore)
        {
            restore.Parent = page;
            restore.SetBounds(6, 201, 91, 18);
        }
    }

    private void LayoutNetworkPage(Control page)
    {
        var gate = AddGroup(page, "网关设置", 8, 4, 185, 65);
        gate.Controls.Add(new Label { Text = "绑定地址:", Bounds = new Rectangle(8, 18, 60, 17) });
        PlaceText("GateAddr", gate, string.Empty, 72, 14, 105, 20, 0);
        gate.Controls.Add(new Label { Text = "网关端口:", Bounds = new Rectangle(8, 41, 60, 17) });
        PlaceNumber("GatePort", gate, string.Empty, 72, 37, 57, 20, 0);

        var monitor = AddGroup(page, "远程监控设置", 200, 4, 185, 65);
        monitor.Controls.Add(new Label { Text = "绑定地址:", Bounds = new Rectangle(8, 18, 60, 17) });
        PlaceText("MonAddr", monitor, string.Empty, 72, 14, 105, 20, 0);
        monitor.Controls.Add(new Label { Text = "网关端口:", Bounds = new Rectangle(8, 41, 60, 17) });
        PlaceNumber("MonPort", monitor, string.Empty, 72, 37, 57, 20, 0);

        var server = AddGroup(page, "服务器网络设置", 8, 75, 185, 65);
        server.Controls.Add(new Label { Text = "绑定地址:", Bounds = new Rectangle(8, 18, 60, 17) });
        PlaceText("ServerAddr", server, string.Empty, 72, 14, 105, 20, 0);
        server.Controls.Add(new Label { Text = "使用端口:", Bounds = new Rectangle(8, 41, 60, 17) });
        PlaceNumber("ServerPort", server, string.Empty, 72, 37, 57, 20, 0);

        if (_controls.TryGetValue("DynamicIPMode", out Control? dynamicIp))
        {
            dynamicIp.Parent = page;
            dynamicIp.SetBounds(201, 78, 97, 17);
        }
        if (_controls.TryGetValue("ShowBlockIPLog", out Control? blockLog))
        {
            blockLog.Parent = page;
            blockLog.SetBounds(8, 198, 169, 17);
        }
        if (Content(page).Controls.OfType<Button>().FirstOrDefault(button =>
                button.Text.StartsWith("恢复网络", StringComparison.Ordinal)) is { } restore)
        {
            restore.Parent = page;
            restore.SetBounds(318, 159, 67, 25);
        }
    }

    private void LayoutRemotePage(Control page)
    {
        var ipGroup = AddGroup(page, "允许连接IP", 6, 3, 195, 214);
        _controlIps.Dock = DockStyle.None;
        _controlIps.SetBounds(8, 16, 177, 191);
        ipGroup.Controls.Add(_controlIps);

        var remote = AddGroup(page, "远程管理设置", 210, 7, 177, 65);
        remote.Controls.Add(new Label { Text = "管理端口:", Bounds = new Rectangle(8, 18, 54, 17) });
        PlaceNumber("ControlPort", remote, string.Empty, 64, 14, 57, 20, 0);
        remote.Controls.Add(new Label { Text = "管理密码:", Bounds = new Rectangle(8, 42, 54, 17) });
        PlaceText("ControlPassword", remote, string.Empty, 64, 38, 105, 20, 0);
        page.Controls.Add(new Label { Text = "端口为0关闭远程管理功能", Bounds = new Rectangle(208, 79, 180, 17) });
        page.Controls.Add(new Label { Text = "未设置允许IP时，可以任意IP连接", Bounds = new Rectangle(208, 98, 180, 17) });
    }

    private void LayoutPasswordPage(Control page)
    {
        string[] ids = ["DisablePasswordSameChr", "DisablePasswordAllNum", "DisablePasswordAllLetter"];
        for (int index = 0; index < ids.Length; index++)
            PlaceCheck(ids[index], page, 8, 8 + index * 21, index == 0 ? 200 : 153, 17);
        if (page.Controls.OfType<Label>().FirstOrDefault(label => label.Text.StartsWith("每行一个", StringComparison.Ordinal)) is { } label)
        {
            label.AutoSize = false;
            label.SetBounds(8, 73, 220, 17);
        }
        _disablePasswords.Dock = DockStyle.None;
        _disablePasswords.SetBounds(8, 90, 233, 124);
    }

    private static GroupBox AddGroup(Control parent, string caption, int left, int top, int width, int height)
    {
        var group = new GroupBox { Name = string.Concat(caption.Where(char.IsLetterOrDigit)), Text = caption, Bounds = new Rectangle(left, top, width, height) };
        parent.Controls.Add(group);
        return group;
    }

    private void PlaceCheck(string id, Control parent, int left, int top, int width, int height)
    {
        if (!_controls.TryGetValue(id, out Control? control)) return;
        control.Parent = parent;
        control.SetBounds(left, top, width, height);
    }

    private void PlaceNumber(string id, Control parent, string caption, int left, int top,
        int width, int height, int labelWidth)
    {
        if (!_controls.TryGetValue(id, out Control? control) || control is not NumericUpDown number ||
            number.Parent is not Panel row) return;
        row.Parent = parent;
        row.SetBounds(left, top, width, height);
        if (row.Controls.OfType<Label>().FirstOrDefault() is { } label)
        {
            label.Text = caption;
            label.Visible = labelWidth > 0;
            label.SetBounds(0, 0, labelWidth, height);
        }
        number.SetBounds(labelWidth, 0, width - labelWidth, height);
    }

    private void PlaceText(string id, Control parent, string caption, int left, int top,
        int width, int height, int labelWidth)
    {
        if (!_controls.TryGetValue(id, out Control? control) || control is not TextBox textBox ||
            textBox.Parent is not Panel row) return;
        row.Parent = parent;
        row.SetBounds(left, top, width, height);
        if (row.Controls.OfType<Label>().FirstOrDefault() is { } label)
        {
            label.Text = caption;
            label.Visible = labelWidth > 0;
            label.SetBounds(0, 0, labelWidth, height);
        }
        textBox.SetBounds(labelWidth, 0, width - labelWidth, height);
    }

    private void LoadFromModel()
    {
        _initializing = true;
        try
        {
            foreach (var control in _controls.Values)
            {
                if (control is CheckBox check && check.Tag is string checkId)
                    check.Checked = ReadBoolean(checkId);
                else if (control is NumericUpDown number && number.Tag is string numberId)
                    number.Value = Math.Clamp(ReadInteger(numberId), Decimal.ToInt32(number.Minimum), Decimal.ToInt32(number.Maximum));
                else if (control is TextBox text && text.Tag is string textId)
                    text.Text = ReadText(textId);
            }
            _controlIps.Items.Clear();
            _host.WithLockedControlIpList(addresses =>
            {
                foreach (string ip in addresses) _controlIps.Items.Add(ip);
            });
            _disablePasswords.Text = String.Join(Environment.NewLine, _host.GetDisablePasswordList());
            _save.Enabled = false;
        }
        finally { _initializing = false; }
    }

    private bool ReadBoolean(string id) => id switch
    {
        "TestServer" => _config.boTestServer,
        "EnableMakingID" => _config.boEnableMakingID,
        "GetbackPassword" => _config.boEnableGetbackPassword,
        "GetbackPasswordCheckAll" => _config.boGetbackPasswordCheckAll,
        "DisableIDSamePassword" => _config.boDisableIDSamePassword,
        "DisableQuizSameAnswer" => _config.boDisableQuizSameAnswer,
        "AutoClearID" => _config.boAutoClearID,
        "UnLockAccount" => _config.boUnLockAccount,
        "DynamicIPMode" => _config.boDynamicIPMode,
        "ShowBlockIPLog" => _config.boShowBlockIPLog,
        "RandCodeLogin" => _config.boRandomCode[0],
        "RandCodeLoginReg" => _config.boRandomCode[1],
        "RandCodePwdGetback" => _config.boRandomCode[2],
        "RandCodePwdChange" => _config.boRandomCode[3],
        "EnabledL2Password" => _config.boEnabledL2Password,
        "ChangedMACCheckL2" => _config.boChangedMACCheckL2,
        "ChangedIPCheckL2" => _config.boChangedIPCheckL2,
        "AlwaysCheckL2" => _config.boAlwaysCheckL2,
        "DisableIDSameL2Password" => _config.boDisableIDSameL2Password,
        "sIdentDisableL2SamePassword" => _config.boDisableL2SamePassword,
        "DisablePasswordSameChr" => _config.boDisablePwdSameChr,
        "DisablePasswordAllNum" => _config.boDisablePwdAllNum,
        "DisablePasswordAllLetter" => _config.boDisablePwdAllLetter,
        "NewLoginDlg" => _config.boNewLoginDlg,
        "NewLoginInto" => _config.boNewLoginInto,
        "NewLoginPhone" => _config.boNewLoginPhone,
        _ => false
    };

    private int ReadInteger(string id) => id switch
    {
        "AutoClearTime" => _config.dwAutoClearTime,
        "UnLockAccountTime" => _config.dwUnLockAccountTime,
        "GatePort" => _config.nGatePort,
        "MonPort" => _config.nMonPort,
        "ServerPort" => _config.nServerPort,
        "ControlPort" => _config.nControlPort,
        "RandomCodeErrorMaxCount" => _config.nRandomCodeErrorMaxCount,
        "RandomCodeRefreshMaxCount" => _config.nRandomCodeRefreshMaxCount,
        "LoginWaveValue" => _config.btLoginWaveValue,
        "OtherWaveValue" => _config.btOtherWaveValue,
        _ => 0
    };

    private string ReadText(string id) => id switch
    {
        "GateAddr" => _config.sGateAddr,
        "MonAddr" => _config.sMonAddr,
        "ServerAddr" => _config.sServerAddr,
        "ControlPassword" => _config.sControlPassword,
        _ => String.Empty
    };

    private void UnlockSave() { if (!_initializing) _save.Enabled = true; }

    private void RestoreBasicDefaults()
    {
        SetChecked("TestServer", true);
        SetChecked("EnableMakingID", true);
        SetChecked("GetbackPassword", true);
        SetChecked("AutoClearID", true);
        SetNumber("AutoClearTime", 1);
        SetChecked("UnLockAccount", false);
        SetNumber("UnLockAccountTime", 10);
        SetChecked("RandCodeLogin", false);
        SetChecked("RandCodeLoginReg", false);
        SetChecked("RandCodePwdGetback", false);
        SetChecked("RandCodePwdChange", false);
        SetNumber("RandomCodeErrorMaxCount", 3);
    }

    private void RestoreNetworkDefaults()
    {
        SetText("GateAddr", "0.0.0.0");
        SetNumber("GatePort", 5500);
        SetText("ServerAddr", "0.0.0.0");
        SetNumber("ServerPort", 5600);
        SetText("MonAddr", "0.0.0.0");
        SetNumber("MonPort", 3000);
        SetChecked("DynamicIPMode", false);
    }

    private void SetChecked(string id, bool value) { if (_controls[id] is CheckBox check) check.Checked = value; }
    private void SetNumber(string id, int value) { if (_controls[id] is NumericUpDown number) number.Value = Math.Clamp(value, Decimal.ToInt32(number.Minimum), Decimal.ToInt32(number.Maximum)); }
    private void SetText(string id, string value) { if (_controls[id] is TextBox text) text.Text = value; }

    private void AddControlIp()
    {
        string? value = _promptForIp();
        if (value is null) return;
        value = value.Trim();
        if (!IsValidControlIpAddress(value))
        {
            MessageBox.Show(this, "输入的地址格式错误！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        AddControlIpTransaction(_host, value, ip => _controlIps.Items.Add(ip));
    }

    /// <summary>Uses the same four-octet validation as LoginSrv's Delphi IsIPaddr helper.</summary>
    internal static bool IsValidControlIpAddress(string address) => HUtil32.IsIPaddr(address);

    /// <summary>
    /// Performs the live-list duplicate check, mutation, visual update, and save
    /// inside one host lock callback, matching LoginSrv's Delphi handler.
    /// </summary>
    internal static bool AddControlIpTransaction(
        IBasicSettingsHost host, string address, Action<string>? addVisualAddress)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(address);
        bool added = false;
        host.WithLockedControlIpList(addresses =>
        {
            if (addresses.Contains(address, StringComparer.OrdinalIgnoreCase)) return;
            addresses.Add(address);
            addVisualAddress?.Invoke(address);
            host.SaveControlIpList(addresses.ToArray());
            added = true;
        });
        return added;
    }

    private void DeleteControlIp()
    {
        int index = _controlIps.SelectedIndex;
        if (index < 0 || index >= _controlIps.Items.Count) return;
        _host.WithLockedControlIpList(addresses =>
        {
            if (index < addresses.Count) addresses.RemoveAt(index);
        });
        _controlIps.Items.RemoveAt(index);
        _host.SaveControlIpList(_host.GetControlIpList());
    }

    private void ClearControlIps()
    {
        _host.WithLockedControlIpList(addresses => addresses.Clear());
        _controlIps.Items.Clear();
        _host.SaveControlIpList(_host.GetControlIpList());
    }

    private void SaveSettings()
    {
        _host.WriteConfig(_config);
        var denyList = new List<string>();
        using (var reader = new StringReader(_disablePasswords.Text))
        {
            while (reader.ReadLine() is { } line) denyList.Add(line);
        }
        _host.SaveDisablePasswordList(denyList);
        _save.Enabled = false;
    }

    private static string? PromptForIp()
    {
        using var prompt = new Form
        {
            Text = "永久IP过滤",
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(360, 112),
            MinimizeBox = false,
            MaximizeBox = false
        };
        var label = new Label { Text = "请输入一个新的IP地址（如：202.103.100.20）", AutoSize = true, Left = 12, Top = 12 };
        var edit = new TextBox { Left = 12, Top = 40, Width = 330 };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Left = 182, Top = 74, Width = 75 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 267, Top = 74, Width = 75 };
        prompt.Controls.AddRange(new Control[] { label, edit, ok, cancel });
        prompt.AcceptButton = ok;
        prompt.CancelButton = cancel;
        return prompt.ShowDialog() == DialogResult.OK ? edit.Text : null;
    }
}
