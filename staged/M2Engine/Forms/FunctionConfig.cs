using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.Forms;

/// <summary>
/// The original FunctionConfig unit is a very large server configuration window.
/// This port currently covers its password-lock page and the shared dirty/page-switch
/// behavior; the remaining tabs still require their own migration slices.
/// </summary>
public sealed class FunctionConfigPasswordLockForm : Form
{
    private readonly IFunctionConfigHost _host;
    private readonly TabControl _pages = new() { Dock = DockStyle.Fill };
    private readonly TabPage _passwordPage = new("密码锁");
    private readonly Dictionary<string, CheckBox> _checks = new(StringComparer.Ordinal);
    private readonly NumericUpDown _errorCount = new() { Minimum = 1, Maximum = 10, Width = 90 };
    private readonly Button _save = new() { Text = "保存(&S)", AutoSize = true, Enabled = false };
    private PasswordLockSettings _settings;
    private bool _opened;
    private bool _modified;
    private bool _sendServerConfig;
    private bool _suppressControlEvents;

    public FunctionConfigPasswordLockForm(IFunctionConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _settings = host.LoadPasswordLockSettings();

        Text = "功能设置";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(460, 390);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;

        BuildPasswordPage();
        _pages.TabPages.Add(_passwordPage);
        _pages.Selecting += OnPageSelecting;
        Controls.Add(_pages);

        LoadSettingsToControls();
        _opened = true;
        ResetModifiedState();
    }

    public bool IsModified => _modified;
    public bool IsOpened => _opened;
    public PasswordLockSettings CurrentSettings => _settings;
    public IReadOnlyDictionary<string, CheckBox> PasswordChecks => _checks;
    public NumericUpDown PasswordErrorCountControl => _errorCount;

    /// <summary>
    /// Mirrors TfrmFunctionConfig.FunctionConfigControlChanging. A rejected switch
    /// leaves the dirty state alone. Confirming discard only clears the dirty/save
    /// indicators; the Delphi unit has already written field edits into g_Config.
    /// </summary>
    public bool TrySwitchPage(bool confirmDiscard)
    {
        if (!_modified)
            return true;

        if (!confirmDiscard)
            return false;

        ResetModifiedState();
        return true;
    }

    public void SavePasswordLockSettings()
    {
        var writes = new (string Key, bool Value)[]
        {
            ("PasswordLockSystem", _settings.PasswordLockSystem),
            ("PasswordLockDealAction", _settings.LockDealAction),
            ("PasswordLockDropAction", _settings.LockDropAction),
            ("PasswordLockGetBackItemAction", _settings.LockGetBackItemAction),
            ("PasswordLockWalkAction", _settings.LockWalkAction),
            ("PasswordLockRunAction", _settings.LockRunAction),
            ("PasswordLockHitAction", _settings.LockHitAction),
            ("PasswordLockSpellAction", _settings.LockSpellAction),
            ("PasswordLockSendMsgAction", _settings.LockSendMsgAction),
            ("PasswordLockInObModeAction", _settings.LockInObModeAction),
            ("PasswordLockUserItemAction", _settings.LockUserItemAction),
            ("LockChallenge", _settings.LockChallenge),
            ("LockSummonHero", _settings.LockSummonHero),
            ("LockShop", _settings.LockShop),
            ("LockStall", _settings.LockStall),
            ("PasswordLockHumanLogin", _settings.LockHumanLogin)
        };

        foreach (var write in writes)
            _host.WriteBool("Setup", write.Key, write.Value);
        _host.WriteInteger("Setup", "PasswordErrorCountLock", _settings.PasswordErrorCountLock);

        if (_sendServerConfig)
            _host.SendServerConfig();

        ResetModifiedState();
    }

    private void BuildPasswordPage()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(12)
        };

        AddCheck(panel, nameof(PasswordLockSettings.PasswordLockSystem), "启用密码锁");
        AddCheck(panel, nameof(PasswordLockSettings.LockGetBackItemAction), "锁定取回物品");
        AddCheck(panel, nameof(PasswordLockSettings.LockHumanLogin), "锁定人物登录");
        AddCheck(panel, nameof(PasswordLockSettings.LockWalkAction), "锁定走路");
        AddCheck(panel, nameof(PasswordLockSettings.LockRunAction), "锁定跑步");
        AddCheck(panel, nameof(PasswordLockSettings.LockHitAction), "锁定攻击");
        AddCheck(panel, nameof(PasswordLockSettings.LockSpellAction), "锁定施法");
        AddCheck(panel, nameof(PasswordLockSettings.LockSendMsgAction), "锁定发送消息");
        AddCheck(panel, nameof(PasswordLockSettings.LockInObModeAction), "锁定进入观察模式");
        AddCheck(panel, nameof(PasswordLockSettings.LockUserItemAction), "锁定使用物品");
        AddCheck(panel, nameof(PasswordLockSettings.LockDropAction), "锁定丢弃物品");
        AddCheck(panel, nameof(PasswordLockSettings.LockDealAction), "锁定交易");
        AddCheck(panel, nameof(PasswordLockSettings.LockChallenge), "锁定挑战");
        AddCheck(panel, nameof(PasswordLockSettings.LockSummonHero), "锁定召唤英雄");
        AddCheck(panel, nameof(PasswordLockSettings.LockShop), "锁定商铺");
        AddCheck(panel, nameof(PasswordLockSettings.LockStall), "锁定摆摊");

        panel.Controls.Add(new Label { Text = "密码错误次数上限", AutoSize = true, Padding = new Padding(0, 7, 0, 0) });
        _errorCount.ValueChanged += (_, _) =>
        {
            if (!_opened) return;
            _settings = _settings with { PasswordErrorCountLock = decimal.ToInt32(_errorCount.Value) };
            _host.UpdatePasswordLockSettings(_settings);
            MarkModified();
        };
        panel.Controls.Add(_errorCount);

        var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(8) };
        _save.Click += (_, _) => SavePasswordLockSettings();
        footer.Controls.Add(_save);
        _passwordPage.Controls.Add(panel);
        _passwordPage.Controls.Add(footer);
    }

    private void AddCheck(Control parent, string key, string caption)
    {
        var check = new CheckBox { Text = caption, AutoSize = true, Tag = key };
        check.CheckedChanged += (_, _) =>
        {
            if (!_suppressControlEvents)
                OnCheckChanged(key, check.Checked);
        };
        _checks.Add(key, check);
        parent.Controls.Add(check);
    }

    private void LoadSettingsToControls()
    {
        foreach (var (key, check) in _checks)
            check.Checked = GetValue(_settings, key);
        _errorCount.Value = Math.Clamp(_settings.PasswordErrorCountLock, (int)_errorCount.Minimum, (int)_errorCount.Maximum);

        // These handlers run during the original DoOpen while boOpened is false.
        // They normalize only control state and must not mutate the global settings.
        ApplyMasterEnabledState();
        ApplyLoginEnabledState();
    }

    private void OnCheckChanged(string key, bool value)
    {
        if (key == nameof(PasswordLockSettings.PasswordLockSystem))
            ApplyMasterEnabledState();
        else if (key == nameof(PasswordLockSettings.LockHumanLogin))
            ApplyLoginEnabledState();

        if (!_opened)
            return;

        _settings = SetValue(_settings, key, value);
        _host.UpdatePasswordLockSettings(_settings);
        if (key is nameof(PasswordLockSettings.LockShop) or nameof(PasswordLockSettings.LockStall))
            _sendServerConfig = true;
        MarkModified();
    }

    private void ApplyMasterEnabledState()
    {
        var prior = _suppressControlEvents;
        _suppressControlEvents = true;
        try
        {
            var enabled = _checks[nameof(PasswordLockSettings.PasswordLockSystem)].Checked;
            var getBack = _checks[nameof(PasswordLockSettings.LockGetBackItemAction)];
            var login = _checks[nameof(PasswordLockSettings.LockHumanLogin)];
            if (!enabled)
            {
                getBack.Checked = false;
                login.Checked = false;
            }
            getBack.Enabled = enabled;
            login.Enabled = enabled;
        }
        finally { _suppressControlEvents = prior; }
    }

    private void ApplyLoginEnabledState()
    {
        var prior = _suppressControlEvents;
        _suppressControlEvents = true;
        try
        {
            var enabled = _checks[nameof(PasswordLockSettings.LockHumanLogin)].Checked;
            string[] subordinate =
            [
                nameof(PasswordLockSettings.LockWalkAction),
                nameof(PasswordLockSettings.LockRunAction),
                nameof(PasswordLockSettings.LockHitAction),
                nameof(PasswordLockSettings.LockSpellAction),
                nameof(PasswordLockSettings.LockSendMsgAction),
                nameof(PasswordLockSettings.LockInObModeAction),
                nameof(PasswordLockSettings.LockUserItemAction),
                nameof(PasswordLockSettings.LockDropAction),
                nameof(PasswordLockSettings.LockDealAction),
                nameof(PasswordLockSettings.LockChallenge),
                nameof(PasswordLockSettings.LockSummonHero),
                nameof(PasswordLockSettings.LockShop),
                nameof(PasswordLockSettings.LockStall)
            ];
            foreach (var key in subordinate)
            {
                var check = _checks[key];
                if (!enabled)
                    check.Checked = false;
                check.Enabled = enabled;
            }
        }
        finally { _suppressControlEvents = prior; }
    }

    private void OnPageSelecting(object? sender, TabControlCancelEventArgs e)
    {
        if (!_modified)
            return;

        if (_host.ConfirmDiscardChanges())
            ResetModifiedState();
        else
            e.Cancel = true;
    }

    private void MarkModified()
    {
        _modified = true;
        _save.Enabled = true;
    }

    private void ResetModifiedState()
    {
        _modified = false;
        _save.Enabled = false;
        _sendServerConfig = false;
    }

    private static bool GetValue(PasswordLockSettings s, string key) => key switch
    {
        nameof(s.PasswordLockSystem) => s.PasswordLockSystem,
        nameof(s.LockGetBackItemAction) => s.LockGetBackItemAction,
        nameof(s.LockDealAction) => s.LockDealAction,
        nameof(s.LockDropAction) => s.LockDropAction,
        nameof(s.LockWalkAction) => s.LockWalkAction,
        nameof(s.LockRunAction) => s.LockRunAction,
        nameof(s.LockHitAction) => s.LockHitAction,
        nameof(s.LockSpellAction) => s.LockSpellAction,
        nameof(s.LockSendMsgAction) => s.LockSendMsgAction,
        nameof(s.LockInObModeAction) => s.LockInObModeAction,
        nameof(s.LockUserItemAction) => s.LockUserItemAction,
        nameof(s.LockHumanLogin) => s.LockHumanLogin,
        nameof(s.LockChallenge) => s.LockChallenge,
        nameof(s.LockSummonHero) => s.LockSummonHero,
        nameof(s.LockShop) => s.LockShop,
        nameof(s.LockStall) => s.LockStall,
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown password-lock setting.")
    };

    private static PasswordLockSettings SetValue(PasswordLockSettings s, string key, bool value) => key switch
    {
        nameof(s.PasswordLockSystem) => s with { PasswordLockSystem = value },
        nameof(s.LockGetBackItemAction) => s with { LockGetBackItemAction = value },
        nameof(s.LockDealAction) => s with { LockDealAction = value },
        nameof(s.LockDropAction) => s with { LockDropAction = value },
        nameof(s.LockWalkAction) => s with { LockWalkAction = value },
        nameof(s.LockRunAction) => s with { LockRunAction = value },
        nameof(s.LockHitAction) => s with { LockHitAction = value },
        nameof(s.LockSpellAction) => s with { LockSpellAction = value },
        nameof(s.LockSendMsgAction) => s with { LockSendMsgAction = value },
        nameof(s.LockInObModeAction) => s with { LockInObModeAction = value },
        nameof(s.LockUserItemAction) => s with { LockUserItemAction = value },
        nameof(s.LockHumanLogin) => s with { LockHumanLogin = value },
        nameof(s.LockChallenge) => s with { LockChallenge = value },
        nameof(s.LockSummonHero) => s with { LockSummonHero = value },
        nameof(s.LockShop) => s with { LockShop = value },
        nameof(s.LockStall) => s with { LockStall = value },
        _ => throw new ArgumentOutOfRangeException(nameof(key), key, "Unknown password-lock setting.")
    };
}

public sealed record PasswordLockSettings(
    bool PasswordLockSystem = false,
    bool LockGetBackItemAction = false,
    bool LockDealAction = false,
    bool LockDropAction = false,
    bool LockWalkAction = false,
    bool LockRunAction = false,
    bool LockHitAction = false,
    bool LockSpellAction = false,
    bool LockSendMsgAction = false,
    bool LockInObModeAction = false,
    bool LockUserItemAction = false,
    bool LockHumanLogin = false,
    bool LockChallenge = false,
    bool LockSummonHero = false,
    bool LockShop = false,
    bool LockStall = false,
    int PasswordErrorCountLock = 0);

public interface IFunctionConfigHost
{
    PasswordLockSettings LoadPasswordLockSettings();
    void UpdatePasswordLockSettings(PasswordLockSettings settings);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    bool ConfirmDiscardChanges();
    void SendServerConfig();
}
