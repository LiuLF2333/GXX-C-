using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>The action-speed fields stored in M2Share.g_Config.</summary>
public sealed class ActionSpeedSettings
{
    public uint ActionIntervalTime { get; set; } = 200;
    public uint RunLongHitIntervalTime { get; set; } = 200;
    public uint RunHitIntervalTime { get; set; } = 200;
    public uint WalkHitIntervalTime { get; set; } = 200;
    public uint RunMagicIntervalTime { get; set; } = 300;
    public bool ControlActionInterval { get; set; } = true;
    public bool ControlRunLongHit { get; set; } = true;
    public bool ControlRunHit { get; set; } = true;
    public bool ControlWalkHit { get; set; } = true;
    public bool ControlRunMagic { get; set; } = true;
}

/// <summary>INI persistence and confirmation prompts owned by the Delphi host.</summary>
public interface IActionSpeedConfigHost
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, uint value);
    bool Confirm(string message, string title);
}

/// <summary>
/// Behavior port of TfrmActionSpeed. Values are applied to the live config as
/// controls change; Save only persists the current live values and clears the
/// modified marker, matching the original form.
/// </summary>
public sealed class ActionSpeedConfigController
{
    public const string Section = "Setup";
    public const int Minimum = 10;
    public const int Maximum = 2000;

    private readonly ActionSpeedSettings _settings;
    private readonly IActionSpeedConfigHost _host;
    private bool _opened;

    public ActionSpeedConfigController(ActionSpeedSettings settings, IActionSpeedConfigHost host)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _host = host ?? throw new ArgumentNullException(nameof(host));
    }

    public bool IsModified { get; private set; }
    public bool IsOpened => _opened;
    public int Increment { get; private set; } = 10;

    public void Open()
    {
        _opened = false;
        IsModified = false;
        _opened = true;
    }

    public bool RequestClose()
    {
        if (!IsModified) return true;
        return _host.Confirm("设置已被修改是否不保存设置退出？", "确认信息");
    }

    public void RestoreDefaults()
    {
        if (!_host.Confirm("是否确认恢复默认设置？", "确认信息")) return;
        _opened = false;
        MarkModified();
        _settings.ActionIntervalTime = 400;
        _settings.RunLongHitIntervalTime = 800;
        _settings.RunHitIntervalTime = 800;
        _settings.WalkHitIntervalTime = 800;
        _settings.RunMagicIntervalTime = 900;
        _settings.ControlActionInterval = true;
        _settings.ControlRunLongHit = true;
        _settings.ControlRunHit = true;
        _settings.ControlWalkHit = true;
        _settings.ControlRunMagic = true;
        _opened = true;
    }

    public void Save()
    {
        _host.WriteBool(Section, "ControlActionInterval", _settings.ControlActionInterval);
        _host.WriteBool(Section, "ControlWalkHit", _settings.ControlWalkHit);
        _host.WriteBool(Section, "ControlRunLongHit", _settings.ControlRunLongHit);
        _host.WriteBool(Section, "ControlRunHit", _settings.ControlRunHit);
        _host.WriteBool(Section, "ControlRunMagic", _settings.ControlRunMagic);
        _host.WriteInteger(Section, "ActionIntervalTime", _settings.ActionIntervalTime);
        _host.WriteInteger(Section, "RunLongHitIntervalTime", _settings.RunLongHitIntervalTime);
        _host.WriteInteger(Section, "RunHitIntervalTime", _settings.RunHitIntervalTime);
        _host.WriteInteger(Section, "WalkHitIntervalTime", _settings.WalkHitIntervalTime);
        _host.WriteInteger(Section, "RunMagicIntervalTime", _settings.RunMagicIntervalTime);
        IsModified = false;
    }

    public void SetFineIncrement(bool fine) => Increment = fine ? 1 : 10;

    public void SetActionControl(bool enabled)
    {
        if (!_opened) return;
        _settings.ControlActionInterval = enabled;
        MarkModified();
    }

    public void SetRunLongHitControl(bool checkedValue) => SetChildControl(checkedValue, enabled => _settings.ControlRunLongHit = enabled, _settings.ControlActionInterval);
    public void SetRunHitControl(bool checkedValue) => SetChildControl(checkedValue, enabled => _settings.ControlRunHit = enabled, _settings.ControlActionInterval);
    public void SetWalkHitControl(bool checkedValue) => SetChildControl(checkedValue, enabled => _settings.ControlWalkHit = enabled, _settings.ControlActionInterval);
    public void SetRunMagicControl(bool checkedValue) => SetChildControl(checkedValue, enabled => _settings.ControlRunMagic = enabled, _settings.ControlActionInterval);

    public void SetActionInterval(int value) => SetInterval(value, v => _settings.ActionIntervalTime = v);
    public void SetRunLongHitInterval(int value) => SetInterval(value, v => _settings.RunLongHitIntervalTime = v);
    public void SetRunHitInterval(int value) => SetInterval(value, v => _settings.RunHitIntervalTime = v);
    public void SetWalkHitInterval(int value) => SetInterval(value, v => _settings.WalkHitIntervalTime = v);
    public void SetRunMagicInterval(int value) => SetInterval(value, v => _settings.RunMagicIntervalTime = v);

    public bool ActionIntervalEnabled => _settings.ControlActionInterval;
    public bool RunLongHitEnabled => _settings.ControlActionInterval && _settings.ControlRunLongHit;
    public bool RunHitEnabled => _settings.ControlActionInterval && _settings.ControlRunHit;
    public bool WalkHitEnabled => _settings.ControlActionInterval && _settings.ControlWalkHit;
    public bool RunMagicEnabled => _settings.ControlActionInterval && _settings.ControlRunMagic;

    private void SetChildControl(bool checkedValue, Action<bool> update, bool parentEnabled)
    {
        bool actualEnabled = checkedValue && parentEnabled;
        if (!_opened) return;
        update(actualEnabled);
        MarkModified();
    }

    private void SetInterval(int value, Action<uint> update)
    {
        if (!_opened) return;
        if (value is < Minimum or > Maximum) throw new ArgumentOutOfRangeException(nameof(value));
        update((uint)value);
        MarkModified();
    }

    private void MarkModified() => IsModified = true;
}

/// <summary>WinForms counterpart of the fixed Delphi action-speed dialog.</summary>
public sealed class ActionSpeedConfigForm : Form
{
    private readonly ActionSpeedSettings _settings;
    private readonly ActionSpeedConfigController _controller;
    private readonly Dictionary<string, NumericUpDown> _spins = new();
    private readonly Dictionary<string, CheckBox> _checks = new();
    private bool _loading;

    public ActionSpeedConfigForm(ActionSpeedSettings settings, IActionSpeedConfigHost host)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _controller = new ActionSpeedConfigController(settings, host);
        Text = "组合操作速度设置";
        ClientSize = new Size(314, 256);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);

        var settingsGroup = new GroupBox { Left = 8, Top = 8, Width = 297, Height = 193 };
        Controls.Add(settingsGroup);
        BuildSpeedGroup(settingsGroup, 8, 16, "组合操作间隔", "ActionIntervalTime", "间隔时间:", _settings.ActionIntervalTime, "ControlActionInterval", "启用组合操作控制");
        BuildSpeedGroup(settingsGroup, 152, 16, "", "RunLongHitIntervalTime", "跑位间隔:", _settings.RunLongHitIntervalTime, "ControlRunLongHit", "启用跑位刺杀控制");
        BuildSpeedGroup(settingsGroup, 8, 72, "", "RunHitIntervalTime", "跑位间隔:", _settings.RunHitIntervalTime, "ControlRunHit", "启用跑位攻击控制");
        BuildSpeedGroup(settingsGroup, 152, 72, "", "WalkHitIntervalTime", "走位间隔:", _settings.WalkHitIntervalTime, "ControlWalkHit", "启用走位攻击控制");
        BuildSpeedGroup(settingsGroup, 8, 128, "", "RunMagicIntervalTime", "跑位间隔:", _settings.RunMagicIntervalTime, "ControlRunMagic", "启用跑位魔法控制");

        var fine = new CheckBox { Name = "CheckBoxIncremeng", Text = "微调参数", Left = 160, Top = 208, Width = 73, Height = 17 };
        fine.CheckedChanged += (_, _) =>
        {
            _controller.SetFineIncrement(fine.Checked);
            foreach (string name in new[] { "ActionIntervalTime", "RunLongHitIntervalTime", "RunHitIntervalTime", "WalkHitIntervalTime" })
                _spins[name].Increment = _controller.Increment;
        };
        Controls.Add(fine);

        var defaults = new Button { Text = "默认(&D)", Left = 8, Top = 205, Width = 65, Height = 25 };
        defaults.Click += (_, _) => { _controller.RestoreDefaults(); LoadValues(); SyncEnabled(); foreach (Control c in Controls) if (c is Button b && b.Text.StartsWith("保存", StringComparison.Ordinal)) b.Enabled = _controller.IsModified; };
        Controls.Add(defaults);
        var save = new Button { Text = "保存(&S)", Left = 80, Top = 205, Width = 65, Height = 25 };
        save.Enabled = false;
        save.Click += (_, _) => { _controller.Save(); save.Enabled = false; };
        Controls.Add(save);
        var close = new Button { Text = "关闭(&C)", Left = 240, Top = 204, Width = 65, Height = 25 };
        close.Click += (_, _) => { if (_controller.RequestClose()) Close(); };
        Controls.Add(close);
        ActiveControl = close;
        var note = new Label { Text = "参数调整后，在游戏中人物小退后生效，非立即生效。", Left = 8, Top = 240, Width = 300, Height = 12, ForeColor = Color.Red };
        Controls.Add(note);
        AcceptButton = save;
        CancelButton = close;

        _controller.Open();
        LoadValues();
        SyncEnabled();
    }

    public ActionSpeedConfigController Controller => _controller;

    private void BuildSpeedGroup(GroupBox parent, int x, int y, string caption, string intervalName, string label, uint value, string checkName, string checkCaption)
    {
        var group = new GroupBox { Left = x, Top = y, Width = 137, Height = 49, Text = caption };
        parent.Controls.Add(group);
        bool actionControl = intervalName == "ActionIntervalTime";
        var check = new CheckBox
        {
            Name = checkName,
            Text = checkCaption,
            Left = actionControl ? x : 8,
            Top = -1,
            Width = 121,
            Height = 17
        };
        _checks.Add(checkName, check);
        (actionControl ? parent.Controls : group.Controls).Add(check);
        var textLabel = new Label { Text = label, Left = 11, Top = 24, Width = 54, Height = 12 };
        group.Controls.Add(textLabel);
        var spin = new NumericUpDown { Name = intervalName, Left = 68, Top = 20, Width = 53, Height = 21, Minimum = ActionSpeedConfigController.Minimum, Maximum = ActionSpeedConfigController.Maximum, Increment = 10, Value = Math.Clamp((decimal)value, 10, 2000) };
        _spins.Add(intervalName, spin);
        group.Controls.Add(spin);
        check.CheckedChanged += (_, _) => { if (_loading) return; SetCheck(checkName, check.Checked); saveDirty(); };
        spin.ValueChanged += (_, _) => { if (_loading) return; SetSpin(intervalName, (int)spin.Value); saveDirty(); };
        void saveDirty()
        {
            foreach (Control c in Controls) if (c is Button b && b.Text.StartsWith("保存", StringComparison.Ordinal)) b.Enabled = _controller.IsModified;
            SyncEnabled();
        }
    }

    private void LoadValues()
    {
        _loading = true;
        try
        {
            foreach (var (name, spin) in _spins) spin.Value = name switch
            {
                "ActionIntervalTime" => Math.Clamp((decimal)_settings.ActionIntervalTime, 10, 2000),
                "RunLongHitIntervalTime" => Math.Clamp((decimal)_settings.RunLongHitIntervalTime, 10, 2000),
                "RunHitIntervalTime" => Math.Clamp((decimal)_settings.RunHitIntervalTime, 10, 2000),
                "WalkHitIntervalTime" => Math.Clamp((decimal)_settings.WalkHitIntervalTime, 10, 2000),
                _ => Math.Clamp((decimal)_settings.RunMagicIntervalTime, 10, 2000)
            };
            foreach (var (name, check) in _checks) check.Checked = name switch
            {
                "ControlActionInterval" => _settings.ControlActionInterval,
                "ControlRunLongHit" => _settings.ControlRunLongHit,
                "ControlRunHit" => _settings.ControlRunHit,
                "ControlWalkHit" => _settings.ControlWalkHit,
                _ => _settings.ControlRunMagic
            };
        }
        finally { _loading = false; }
    }

    private void SetCheck(string name, bool value)
    {
        switch (name)
        {
            case "ControlActionInterval":
                _controller.SetActionControl(value);
                _controller.SetRunLongHitControl(_checks["ControlRunLongHit"].Checked);
                _controller.SetRunHitControl(_checks["ControlRunHit"].Checked);
                _controller.SetWalkHitControl(_checks["ControlWalkHit"].Checked);
                _controller.SetRunMagicControl(_checks["ControlRunMagic"].Checked);
                break;
            case "ControlRunLongHit": _controller.SetRunLongHitControl(value); break;
            case "ControlRunHit": _controller.SetRunHitControl(value); break;
            case "ControlWalkHit": _controller.SetWalkHitControl(value); break;
            default: _controller.SetRunMagicControl(value); break;
        }
    }

    private void SetSpin(string name, int value)
    {
        switch (name)
        {
            case "ActionIntervalTime": _controller.SetActionInterval(value); break;
            case "RunLongHitIntervalTime": _controller.SetRunLongHitInterval(value); break;
            case "RunHitIntervalTime": _controller.SetRunHitInterval(value); break;
            case "WalkHitIntervalTime": _controller.SetWalkHitInterval(value); break;
            default: _controller.SetRunMagicInterval(value); break;
        }
    }

    private void SyncEnabled()
    {
        _spins["ActionIntervalTime"].Enabled = _controller.ActionIntervalEnabled;
        _checks["ControlRunLongHit"].Enabled = _controller.ActionIntervalEnabled;
        _checks["ControlRunHit"].Enabled = _controller.ActionIntervalEnabled;
        _checks["ControlWalkHit"].Enabled = _controller.ActionIntervalEnabled;
        _checks["ControlRunMagic"].Enabled = _controller.ActionIntervalEnabled;
        _spins["RunLongHitIntervalTime"].Enabled = _controller.RunLongHitEnabled;
        _spins["RunHitIntervalTime"].Enabled = _controller.RunHitEnabled;
        _spins["WalkHitIntervalTime"].Enabled = _controller.WalkHitEnabled;
        _spins["RunMagicIntervalTime"].Enabled = _controller.RunMagicEnabled;
    }
}
