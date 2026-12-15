// C# port of RunGate-NewIOCP2/uFrmGameSpeed.pas.
//
// The Delphi form depended on VCL, VirtualTreeView, TSpinEditEx, ColorIndexEdit,
// GateShare globals, TRunGateManager, and uFrmInterval.  This port preserves the
// editable settings, validation, color palette, dirty/save state, and INI keys
// with WinForms and a local settings model.  The host should bind this model to
// its migrated GateShare configuration and handle IntervalSettingsRequested
// with the separately ported interval dialog.

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

public enum GameSpeedActionMode
{
    Hit, Spell, Walk, Run, Turn, CutMeat,
    WalkToHit, HitToWalk, RunToHit, HitToRun,
    WalkToSpell, SpellToWalk, RunToSpell, SpellToRun,
    TurnToHit, HitToTurn, TurnToSpell, SpellToTurn,
    CutMeatToHit, CutMeatToSpell, MoveToTurn, TurnToMove,
    MoveToCutMeat, CutMeatToMove,
    HitConcurrent, SpellConcurrent, MoveConcurrent
}

public enum GameSpeedProcessMode
{
    Delay, Rebound, Lost, Offline, FakeAttackPass, NoProcess
}

public enum GameSpeedSumProcessMode
{
    None, Offline, LockUser
}

public sealed class GameSpeedAction
{
    public bool Enabled { get; set; }
    public int Interval { get; set; }
    public GameSpeedProcessMode ProcessMode { get; set; }
    public bool ProcessScript { get; set; }
    public GameSpeedSumProcessMode SumProcessMode { get; set; }
    public bool ShowHint { get; set; }
    public string HintText { get; set; } = string.Empty;
    public int CompensationValue { get; set; }
    public bool Debug { get; set; }
}

/// <summary>Settings edited by the form, matching TAntiPlugConfig fields used by the Delphi unit.</summary>
public sealed class GameSpeedConfig
{
    public GameSpeedAction[] ActionList { get; } = CreateDefaultActions();
    public byte MessageType { get; set; }
    public byte MessageForeColor { get; set; } = 255;
    public byte MessageBackColor { get; set; } = 56;
    public int LockTime { get; set; } = 5;
    public bool SaveLockStatus { get; set; } = true;
    public bool ShowLockLog { get; set; }
    public string ShowLockMessage { get; set; } = "超速已经被锁定(原因：%s)，%d秒后自动解锁！";
    public bool SpeedClearData { get; set; }
    public int UserShopSearchInterval { get; set; } = 200;
    public bool UserShopSearchShowHint { get; set; } = true;
    public int UserShopBuyInterval { get; set; } = 200;
    public bool UserShopBuyShowHint { get; set; } = true;
    public int TakeOnItemInterval { get; set; } = 200;
    public bool TakeOnItemShowHint { get; set; } = true;
    public int DealTryAttackInterval { get; set; } = 1500;
    public bool DealTryAttackShowHint { get; set; } = true;
    public int BrutalAttackInterval { get; set; } = 700;
    public bool BrutalAttackShowHint { get; set; } = true;
    public bool ShowAttackLog { get; set; }
    public int ContinueSpeedPassIncTime { get; set; } = 30;
    public bool ContinueSpeedCloseSocket { get; set; }
    public int ContinueSpeedCount { get; set; } = 4;
    public int SumSpeedCheckTime { get; set; } = 20;
    public int SumSpeedMaxCount { get; set; } = 5;
    public int CollectCount { get; set; } = 15;
    public int SpeedValue { get; set; } = 9;
    public bool ZeroCompensationValueClearPool { get; set; }
    public int ClientUploadPickItemsTime { get; set; } = 30;

    private static GameSpeedAction[] CreateDefaultActions()
    {
        // Values copied from GateShare.pas's g_Config initializer.
        int[] intervals = { 0, 1200, 540, 540, 100, 620, 540, 600, 540, 600, 540, 1200, 540, 1200, 250, 250, 250, 250, 250, 250, 250, 250, 250, 250, 1, 1, 1 };
        GameSpeedProcessMode[] modes = {
            GameSpeedProcessMode.FakeAttackPass, GameSpeedProcessMode.FakeAttackPass,
            GameSpeedProcessMode.Rebound, GameSpeedProcessMode.Rebound,
            GameSpeedProcessMode.Rebound, GameSpeedProcessMode.Rebound,
            GameSpeedProcessMode.FakeAttackPass, GameSpeedProcessMode.Rebound,
            GameSpeedProcessMode.FakeAttackPass, GameSpeedProcessMode.Rebound,
            GameSpeedProcessMode.FakeAttackPass, GameSpeedProcessMode.Rebound,
            GameSpeedProcessMode.FakeAttackPass, GameSpeedProcessMode.Rebound,
            GameSpeedProcessMode.Offline, GameSpeedProcessMode.Offline,
            GameSpeedProcessMode.Offline, GameSpeedProcessMode.Offline,
            GameSpeedProcessMode.Offline, GameSpeedProcessMode.Offline,
            GameSpeedProcessMode.Offline, GameSpeedProcessMode.Offline,
            GameSpeedProcessMode.Offline, GameSpeedProcessMode.Offline,
            GameSpeedProcessMode.FakeAttackPass, GameSpeedProcessMode.FakeAttackPass,
            GameSpeedProcessMode.FakeAttackPass
        };
        var actions = new GameSpeedAction[intervals.Length];
        for (int i = 0; i < actions.Length; i++)
        {
            string hint = i < 24
                ? i switch
                {
                    0 => "[提示]: 您的【攻击】速度出现异常",
                    1 => "[提示]: 您的【魔法】速度出现异常",
                    2 => "[提示]: 您的【走路】速度出现异常",
                    3 => "[提示]: 您的【跑步】速度出现异常",
                    4 => "[提示]: 您的【转向】速度出现异常",
                    5 => "[提示]: 您的【挖肉】速度出现异常",
                    6 => "[提示]: 您的【走动攻击】速度出现异常",
                    7 => "[提示]: 您的【攻击走动】速度出现异常",
                    8 => "[提示]: 您的【跑动攻击】速度出现异常",
                    9 => "[提示]: 您的【攻击跑动】速度出现异常",
                    10 => "[提示]: 您的【走动魔法】速度出现异常",
                    11 => "[提示]: 您的【魔法走动】速度出现异常",
                    12 => "[提示]: 您的【跑动魔法】速度出现异常",
                    13 => "[提示]: 您的【魔法跑动】速度出现异常",
                    _ => "[提示]: 您的游戏速度出现异常"
                }
                : "[提示]: 请爱护游戏环境，关闭加速外挂重新登陆";
            actions[i] = new GameSpeedAction
            {
                Interval = intervals[i], ProcessMode = modes[i],
                SumProcessMode = GameSpeedSumProcessMode.None, HintText = hint
            };
        }
        return actions;
    }
}

/// <summary>
/// WinForms replacement for TFrmGameSpeed. Pass a settings instance shared with the
/// gateway configuration and the existing Config.ini path. The interval dialog is
/// supplied by the host through <see cref="IntervalSettingsRequested"/>.
/// </summary>
public sealed class GameSpeedForm : Form
{
    private const int VisibleActionCount = (int)GameSpeedActionMode.HitConcurrent;
    private static readonly string[] ActionNames = {
        "攻击间隔  ", "魔法间隔  ", "走路间隔  ", "跑步间隔  ", "转向间隔  ", "挖肉间隔  ",
        "走路→攻击", "攻击→走路", "跑步→攻击", "攻击→跑步", "走路→魔法", "魔法→走路",
        "跑步→魔法", "魔法→跑步", "转向→攻击", "攻击→转向", "转向→魔法", "魔法→转向",
        "挖肉→攻击", "挖肉→魔法", "移动→转向", "转向→移动", "移动→挖肉", "挖肉→移动",
        "攻击并发数", "魔法并发数", "移动并发数"
    };
    private static readonly string[] ActionSections = {
        "Hit", "Spell", "Walk", "Run", "Turn", "CutMeat", "WalkToHit", "HitToWalk",
        "RunToHit", "HitToRun", "WalkToSpell", "SpellToWalk", "RunToSpell", "SpellToRun",
        "TurnToHit", "HitToTurn", "TurnToSpell", "SpellToTurn", "CutMeatToHit", "CutMeatToSpell",
        "MoveToTurn", "TurnToMove", "MoveToCutMeat", "CutMeatToMove", "HitConcurrent",
        "SpellConcurrent", "MoveConcurrent"
    };
    private static readonly string[] ProcessModeNames = { "停顿操作", "反弹卡刀", "卡位操作", "掉线处理", "假刀放行", "不做处理" };
    private static readonly string[] ConcurrentProcessModeNames = { "停顿操作", "反弹卡刀", "卡位操作", "掉线处理", "丢弃封包", "不做处理" };
    private static readonly string[] SumProcessModeNames = { "不处理", "掉线操作", "锁定用户" };

    private readonly GameSpeedConfig _config;
    private readonly string _iniPath;
    private readonly DataGridView _actions = new();
    private readonly Button _save = new() { Text = "保存(&S)", Enabled = false };
    private readonly Button _close = new() { Text = "关闭(&E)" };
    private readonly NumericUpDown _lockTime = Number(0, int.MaxValue);
    private readonly CheckBox _saveLockStatus = new() { Text = "保存锁定状态" };
    private readonly CheckBox _showLockLog = new() { Text = "显示锁定日志" };
    private readonly TextBox _lockMessage = new();
    private readonly CheckBox _speedClear = new() { Text = "超速处理后清空所有未处理的数据包" };
    private readonly ComboBox _messageType = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _foreColor = Number(0, 255);
    private readonly NumericUpDown _backColor = Number(0, 255);
    private readonly TextBox _preview = new() { Text = "提示效果预览", ReadOnly = true };
    private readonly NumericUpDown _dealTry = Number(0, int.MaxValue);
    private readonly CheckBox _dealTryHint = new() { Text = "显示提示" };
    private readonly NumericUpDown _brutal = Number(0, int.MaxValue);
    private readonly CheckBox _brutalHint = new() { Text = "显示提示" };
    private readonly NumericUpDown _shopSearch = Number(0, int.MaxValue);
    private readonly CheckBox _shopSearchHint = new() { Text = "显示提示" };
    private readonly NumericUpDown _shopBuy = Number(0, int.MaxValue);
    private readonly CheckBox _shopBuyHint = new() { Text = "显示提示" };
    private readonly NumericUpDown _takeOn = Number(0, int.MaxValue);
    private readonly CheckBox _takeOnHint = new() { Text = "显示提示" };
    private readonly NumericUpDown _continuePass = Number(0, int.MaxValue);
    private readonly CheckBox _showAttackLog = new() { Text = "显示攻击日志" };
    private readonly TrackBar _collectCount = new() { Minimum = 5, Maximum = 20, TickFrequency = 1 };
    private readonly TrackBar _speedValue = new() { Minimum = 2, Maximum = 18, TickFrequency = 1 };
    private readonly Label _speedLabel = new();
    private readonly CheckBox _continueCloseSocket = new() { Text = "连续超速" };
    private readonly NumericUpDown _continueCount = Number(2, 8);
    private readonly NumericUpDown _sumCheckTime = Number(0, int.MaxValue);
    private readonly NumericUpDown _sumMaxCount = Number(0, int.MaxValue);
    private readonly CheckBox _zeroCompClear = new() { Text = "0 补偿时清补偿池" };
    private readonly NumericUpDown _clientUploadPickItemsTime = Number(10, 3000);

    public event EventHandler<GameSpeedActionMode>? IntervalSettingsRequested;

    public GameSpeedForm(GameSpeedConfig config, string iniPath)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _iniPath = iniPath ?? throw new ArgumentNullException(nameof(iniPath));
        if (_config.ActionList.Length != Enum.GetValues<GameSpeedActionMode>().Length)
            throw new ArgumentException("ActionList must contain one entry for every game speed action.", nameof(config));

        Text = "外挂控制";
        ClientSize = new Size(761, 589);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;
        BuildControls();
        LoadConfig();
    }

    public static bool ShowFrmGameSpeed(IWin32Window? owner, GameSpeedConfig config, string iniPath)
    {
        using var form = new GameSpeedForm(config, iniPath);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    private static NumericUpDown Number(decimal min, decimal max) => new()
    {
        Minimum = min, Maximum = max, ThousandsSeparator = false, Width = 75
    };

    private void BuildControls()
    {
        var settingsGroup = new GroupBox { Text = "参数设置", Left = 8, Top = 8, Width = 744, Height = 383 };
        _actions.SetBounds(7, 18, 730, 358);
        _actions.AllowUserToAddRows = false;
        _actions.AllowUserToDeleteRows = false;
        _actions.RowHeadersVisible = false;
        _actions.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _actions.SelectionMode = DataGridViewSelectionMode.CellSelect;
        _actions.EditMode = DataGridViewEditMode.EditOnEnter;
        _actions.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Enabled", HeaderText = "是否控制", FillWeight = 60 });
        _actions.Columns.Add(new DataGridViewTextBoxColumn { Name = "Action", HeaderText = "动作", FillWeight = 78, ReadOnly = true });
        _actions.Columns.Add(new DataGridViewTextBoxColumn { Name = "Interval", HeaderText = "间隔", FillWeight = 45 });
        _actions.Columns.Add(new DataGridViewComboBoxColumn { Name = "Process", HeaderText = "超速处理方式", FillWeight = 70 });
        _actions.Columns.Add(new DataGridViewComboBoxColumn { Name = "SumProcess", HeaderText = "累计超速处理", FillWeight = 60 });
        _actions.Columns.Add(new DataGridViewTextBoxColumn { Name = "FloatingInterval", HeaderText = "浮动间隔", FillWeight = 45, ReadOnly = true });
        _actions.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ShowHint", HeaderText = "超速提示", FillWeight = 42 });
        _actions.Columns.Add(new DataGridViewTextBoxColumn { Name = "HintText", HeaderText = "超速提示信息", FillWeight = 120 });
        _actions.Columns.Add(new DataGridViewTextBoxColumn { Name = "Compensation", HeaderText = "补偿值", FillWeight = 44 });
        _actions.Columns.Add(new DataGridViewCheckBoxColumn { Name = "ProcessScript", HeaderText = "脚本", FillWeight = 34 });
        _actions.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Debug", HeaderText = "调试", FillWeight = 30 });
        var sumColumn = (DataGridViewComboBoxColumn)_actions.Columns["SumProcess"]!;
        sumColumn.Items.AddRange(SumProcessModeNames);
        settingsGroup.Controls.Add(_actions);

        var colors = new GroupBox { Text = "提示设置", Left = 8, Top = 396, Width = 252, Height = 65 };
        AddField(colors, "文字颜色:", _foreColor, 8, 15, 39, 60);
        AddField(colors, "背景颜色:", _backColor, 8, 38, 39, 60);
        _messageType.Items.AddRange(new object[] { "密传提示", "弹窗提示" });
        colors.Controls.Add(new Label { Text = "提示方式:", AutoSize = true, Left = 111, Top = 19 });
        _messageType.SetBounds(166, 15, 82, 21); colors.Controls.Add(_messageType);
        colors.Controls.Add(new Label { Text = "效果预览:", AutoSize = true, Left = 111, Top = 42 });
        _preview.SetBounds(166, 38, 82, 21); colors.Controls.Add(_preview);

        var security = new GroupBox { Text = "锁定设置", Left = 269, Top = 396, Width = 283, Height = 65 };
        AddField(security, "锁定时长:", _lockTime, 8, 15, 63, 50);
        security.Controls.Add(_saveLockStatus); _saveLockStatus.SetBounds(112, 15, 92, 22);
        security.Controls.Add(_showLockLog); _showLockLog.SetBounds(204, 15, 75, 22);
        AddField(security, "锁定提示:", _lockMessage, 8, 38, 63, 226);

        var other = new GroupBox { Text = "其它设置", Left = 8, Top = 464, Width = 252, Height = 85 };
        other.Controls.Add(new Label { Text = "连续超速放行时间增加", AutoSize = true, Left = 8, Top = 18 });
        _continuePass.SetBounds(151, 14, 83, 21); other.Controls.Add(_continuePass);
        other.Controls.Add(_speedClear); _speedClear.SetBounds(9, 38, 237, 19);
        other.Controls.Add(_showAttackLog); _showAttackLog.SetBounds(9, 60, 120, 19);
        other.Controls.Add(_zeroCompClear); _zeroCompClear.SetBounds(132, 60, 116, 19);

        var intervals = new GroupBox { Text = "间隔设置 [毫秒]", Left = 265, Top = 464, Width = 297, Height = 85 };
        AddIntervalSetting(intervals, "个人商店搜索:", _shopSearch, _shopSearchHint, 7, 14, 86, 44);
        AddIntervalSetting(intervals, "个人商店购买:", _shopBuy, _shopBuyHint, 7, 36, 86, 44);
        AddIntervalSetting(intervals, "角色穿戴装备:", _takeOn, _takeOnHint, 7, 58, 86, 44);
        AddIntervalSetting(intervals, "交易到挑战:", _dealTry, _dealTryHint, 166, 14, 232, 44);
        AddIntervalSetting(intervals, "野蛮后攻击:", _brutal, _brutalHint, 166, 36, 232, 44);

        var otherSettings = new GroupBox { Text = "加速规则控制", Left = 566, Top = 396, Width = 187, Height = 65 };
        AddField(otherSettings, "总记录数:", _collectCount, 8, 15, 64, 118);
        AddField(otherSettings, "超速次数:", _speedValue, 8, 37, 64, 118);
        otherSettings.Controls.Add(_speedLabel); _speedLabel.SetBounds(87, 0, 85, 15);

        var speed = new GroupBox { Text = "累计超速规则", Left = 566, Top = 464, Width = 187, Height = 60 };
        AddField(speed, "统计时间间隔:", _sumCheckTime, 8, 13, 87, 77);
        AddField(speed, "最大超速次数:", _sumMaxCount, 8, 35, 87, 93);

        Controls.AddRange(new Control[] { settingsGroup, colors, security, other, intervals, otherSettings, speed });

        _continueCloseSocket.SetBounds(568, 533, 70, 17);
        _continueCloseSocket.Text = "连续超速";
        _continueCount.SetBounds(637, 531, 47, 21);
        Controls.Add(_continueCloseSocket); Controls.Add(_continueCount);
        Controls.Add(new Label { Text = "次踢人下线", Left = 687, Top = 536, AutoSize = true });
        Controls.Add(new Label { Text = "客户端上传内挂物品间隔:", Left = 8, Top = 563, AutoSize = true });
        _clientUploadPickItemsTime.SetBounds(150, 555, 59, 21); Controls.Add(_clientUploadPickItemsTime);
        Controls.Add(new Label { Text = "秒", Left = 211, Top = 563, AutoSize = true });
        _save.SetBounds(607, 558, 70, 23);
        _close.SetBounds(682, 558, 70, 23);
        Controls.Add(_save); Controls.Add(_close);
        _save.Click += (_, _) => SaveConfig();
        _close.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        _actions.CellValueChanged += OnActionCellValueChanged;
        _actions.CurrentCellDirtyStateChanged += (_, _) => { if (_actions.IsCurrentCellDirty) _actions.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        _actions.CellClick += OnActionCellContentClick;
        _actions.CellBeginEdit += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _actions.Columns[e.ColumnIndex].Name == "Interval" && UsesIntervalDialog(e.RowIndex)) e.Cancel = true;
        };
        _speedValue.ValueChanged += (_, _) => { UpdateSpeedLabel(); MarkDirty(); };
        _collectCount.ValueChanged += (_, _) => { UpdateSpeedLabel(); MarkDirty(); };
        _foreColor.ValueChanged += (_, _) => { _config.MessageForeColor = (byte)_foreColor.Value; UpdatePreview(); MarkDirty(); };
        _backColor.ValueChanged += (_, _) => { _config.MessageBackColor = (byte)_backColor.Value; UpdatePreview(); MarkDirty(); };

        BindChanged(_lockTime, v => _config.LockTime = (int)v);
        BindChanged(_saveLockStatus, v => _config.SaveLockStatus = v);
        BindChanged(_showLockLog, v => _config.ShowLockLog = v);
        BindChanged(_lockMessage, v => _config.ShowLockMessage = v);
        BindChanged(_speedClear, v => _config.SpeedClearData = v);
        BindChanged(_messageType, v => _config.MessageType = (byte)v);
        BindChanged(_shopSearch, v => _config.UserShopSearchInterval = (int)v);
        BindChanged(_shopSearchHint, v => _config.UserShopSearchShowHint = v);
        BindChanged(_shopBuy, v => _config.UserShopBuyInterval = (int)v);
        BindChanged(_shopBuyHint, v => _config.UserShopBuyShowHint = v);
        BindChanged(_takeOn, v => _config.TakeOnItemInterval = (int)v);
        BindChanged(_takeOnHint, v => _config.TakeOnItemShowHint = v);
        BindChanged(_dealTry, v => _config.DealTryAttackInterval = (int)v);
        BindChanged(_dealTryHint, v => _config.DealTryAttackShowHint = v);
        BindChanged(_brutal, v => _config.BrutalAttackInterval = (int)v);
        BindChanged(_brutalHint, v => _config.BrutalAttackShowHint = v);
        BindChanged(_showAttackLog, v => _config.ShowAttackLog = v);
        BindChanged(_continuePass, v => _config.ContinueSpeedPassIncTime = (int)v);
        BindChanged(_continueCloseSocket, v => _config.ContinueSpeedCloseSocket = v);
        BindChanged(_continueCount, v => _config.ContinueSpeedCount = (int)v);
        BindChanged(_sumCheckTime, v => _config.SumSpeedCheckTime = (int)v);
        BindChanged(_sumMaxCount, v => _config.SumSpeedMaxCount = (int)v);
        BindChanged(_zeroCompClear, v => _config.ZeroCompensationValueClearPool = v);
        BindChanged(_clientUploadPickItemsTime, v => _config.ClientUploadPickItemsTime = (int)v);
    }

    private static void AddField(Control parent, string label, Control field, int x, int y, int fieldX, int fieldWidth)
    {
        parent.Controls.Add(new Label { Text = label, AutoSize = true, Left = x, Top = y + 4 });
        field.SetBounds(fieldX, y, fieldWidth, 21);
        parent.Controls.Add(field);
    }

    private static void AddIntervalSetting(Control parent, string label, NumericUpDown interval,
        CheckBox showHint, int x, int y, int fieldX, int fieldWidth)
    {
        parent.Controls.Add(new Label { Text = label, AutoSize = true, Left = x, Top = y + 4 });
        interval.SetBounds(fieldX, y, fieldWidth, 21); parent.Controls.Add(interval);
        showHint.Text = string.Empty; showHint.SetBounds(fieldX + fieldWidth + 2, y, 16, 18); parent.Controls.Add(showHint);
    }

    private static bool UsesRestrictedProcessModes(int mode) => mode is
        (int)GameSpeedActionMode.Hit or (int)GameSpeedActionMode.Spell or
        (int)GameSpeedActionMode.WalkToHit or (int)GameSpeedActionMode.RunToHit or
        (int)GameSpeedActionMode.WalkToSpell or (int)GameSpeedActionMode.RunToSpell or
        (int)GameSpeedActionMode.CutMeatToHit or (int)GameSpeedActionMode.CutMeatToSpell or
        (int)GameSpeedActionMode.MoveToTurn or (int)GameSpeedActionMode.TurnToMove or
        (int)GameSpeedActionMode.MoveToCutMeat or (int)GameSpeedActionMode.CutMeatToMove;

    private static bool UsesIntervalDialog(int mode) => mode is
        (int)GameSpeedActionMode.Hit or (int)GameSpeedActionMode.Spell or
        (int)GameSpeedActionMode.Walk or (int)GameSpeedActionMode.Run or
        (int)GameSpeedActionMode.WalkToHit or (int)GameSpeedActionMode.HitToWalk or
        (int)GameSpeedActionMode.RunToHit or (int)GameSpeedActionMode.HitToRun or
        (int)GameSpeedActionMode.WalkToSpell or (int)GameSpeedActionMode.SpellToWalk or
        (int)GameSpeedActionMode.RunToSpell or (int)GameSpeedActionMode.SpellToRun or
        (int)GameSpeedActionMode.TurnToHit or (int)GameSpeedActionMode.TurnToSpell or
        (int)GameSpeedActionMode.CutMeatToHit or (int)GameSpeedActionMode.CutMeatToSpell or
        (int)GameSpeedActionMode.TurnToMove or (int)GameSpeedActionMode.CutMeatToMove;

    private void BindChanged(NumericUpDown control, Action<decimal> set)
    {
        control.ValueChanged += (_, _) => { if (!LoadingConfig) { set(control.Value); MarkDirty(); } };
    }
    private void BindChanged(CheckBox control, Action<bool> set)
    {
        control.CheckedChanged += (_, _) => { if (!LoadingConfig) { set(control.Checked); MarkDirty(); } };
    }
    private void BindChanged(TextBox control, Action<string> set)
    {
        control.TextChanged += (_, _) => { if (!LoadingConfig) { set(control.Text); MarkDirty(); } };
    }
    private void BindChanged(ComboBox control, Action<int> set)
    {
        control.SelectedIndexChanged += (_, _) => { if (!LoadingConfig && control.SelectedIndex >= 0) { set(control.SelectedIndex); MarkDirty(); } };
    }

    private bool LoadingConfig { get; set; }

    private void LoadConfig()
    {
        LoadingConfig = true;
        try
        {
            for (int i = 0; i < VisibleActionCount; i++)
            {
                var action = _config.ActionList[i];
                int row = _actions.Rows.Add();
                _actions.Rows[row].Tag = (GameSpeedActionMode)i;
                _actions.Rows[row].Cells["Enabled"].Value = action.Enabled;
                _actions.Rows[row].Cells["Action"].Value = ActionNames[i] + (i < 24 ? " <" : " >");
                _actions.Rows[row].Cells["Interval"].Value = action.Interval.ToString(CultureInfo.InvariantCulture);
                _actions.Rows[row].Cells["SumProcess"].Value = SumProcessModeNames[(int)action.SumProcessMode];
                _actions.Rows[row].Cells["FloatingInterval"].Value = " "; // Delphi cell text and interval save logic are commented out.
                _actions.Rows[row].Cells["ShowHint"].Value = action.ShowHint;
                _actions.Rows[row].Cells["HintText"].Value = action.HintText;
                _actions.Rows[row].Cells["Compensation"].Value = action.CompensationValue;
                _actions.Rows[row].Cells["ProcessScript"].Value = action.ProcessScript;
                _actions.Rows[row].Cells["Debug"].Value = action.Debug;
                if (UsesIntervalDialog(i)) _actions.Rows[row].Cells["Interval"].Value = "设置";
                _actions.Rows[row].Cells["Interval"].ReadOnly = i >= (int)GameSpeedActionMode.HitConcurrent;
                _actions.Rows[row].Cells["Compensation"].ReadOnly = i is not (0 or 2 or 3);
                _actions.Rows[row].Cells["ProcessScript"].ReadOnly = i >= (int)GameSpeedActionMode.HitConcurrent;
                _actions.Rows[row].Cells["Enabled"].ReadOnly = i >= (int)GameSpeedActionMode.HitConcurrent;
                var processCell = (DataGridViewComboBoxCell)_actions.Rows[row].Cells["Process"];
                int[] choices = UsesRestrictedProcessModes(i) ? new[] { 1, 2, 3, 4, 5 } : new[] { 0, 1, 2, 3, 5 };
                foreach (int choice in choices) processCell.Items.Add(new ModeChoice(choice, ProcessModeNames[choice]));
                int currentMode = (int)action.ProcessMode;
                processCell.Items.Add(new ModeChoice(-1, string.Empty));
                processCell.Value = choices.Contains(currentMode)
                    ? new ModeChoice(currentMode, ProcessModeNames[currentMode])
                    : new ModeChoice(-1, string.Empty);
                _actions.Rows[row].Cells["Process"].ReadOnly = i >= (int)GameSpeedActionMode.HitConcurrent;
            }

            SetValue(_lockTime, _config.LockTime); _saveLockStatus.Checked = _config.SaveLockStatus;
            _showLockLog.Checked = _config.ShowLockLog; _lockMessage.Text = _config.ShowLockMessage;
            _speedClear.Checked = _config.SpeedClearData; _messageType.SelectedIndex = _config.MessageType;
            SetValue(_foreColor, _config.MessageForeColor); SetValue(_backColor, _config.MessageBackColor);
            SetValue(_shopSearch, _config.UserShopSearchInterval); _shopSearchHint.Checked = _config.UserShopSearchShowHint;
            SetValue(_shopBuy, _config.UserShopBuyInterval); _shopBuyHint.Checked = _config.UserShopBuyShowHint;
            SetValue(_takeOn, _config.TakeOnItemInterval); _takeOnHint.Checked = _config.TakeOnItemShowHint;
            SetValue(_dealTry, _config.DealTryAttackInterval); _dealTryHint.Checked = _config.DealTryAttackShowHint;
            SetValue(_brutal, _config.BrutalAttackInterval); _brutalHint.Checked = _config.BrutalAttackShowHint;
            _showAttackLog.Checked = _config.ShowAttackLog;
            SetValue(_collectCount, _config.CollectCount); SetValue(_speedValue, _config.SpeedValue);
            SetValue(_continuePass, _config.ContinueSpeedPassIncTime);
            _continueCloseSocket.Checked = _config.ContinueSpeedCloseSocket; SetValue(_continueCount, _config.ContinueSpeedCount);
            SetValue(_sumCheckTime, _config.SumSpeedCheckTime); SetValue(_sumMaxCount, _config.SumSpeedMaxCount);
            _zeroCompClear.Checked = _config.ZeroCompensationValueClearPool;
            SetValue(_clientUploadPickItemsTime, _config.ClientUploadPickItemsTime);
            UpdatePreview(); UpdateSpeedLabel(); _save.Enabled = false;
        }
        finally { LoadingConfig = false; }
    }

    private sealed record ModeChoice(int Value, string Name)
    {
        public override string ToString() => Name;
    }

    private static void SetValue(NumericUpDown control, int value) =>
        control.Value = Math.Clamp(value, (int)control.Minimum, (int)control.Maximum);
    private static void SetValue(TrackBar control, int value) =>
        control.Value = Math.Clamp(value, control.Minimum, control.Maximum);

    private void UpdatePreview()
    {
        _preview.BackColor = ColorIndexToColor((byte)_backColor.Value);
        _preview.ForeColor = ColorIndexToColor((byte)_foreColor.Value);
    }

    private static Color ColorIndexToColor(byte index)
    {
        // ColorIndexEdit.ColorIndexToTColor uses this fixed 256-entry Mir palette.
        // The palette is embedded below in source order; values are Delphi BGR colors.
        return Color.FromArgb((int)(ColorPalette[index] & 0xFF),
            (int)((ColorPalette[index] >> 8) & 0xFF), (int)((ColorPalette[index] >> 16) & 0xFF));
    }

    private static readonly uint[] ColorPalette = ParseColorPalette();
    private static uint[] ParseColorPalette() => new uint[]
    {
            0x000000u, 0x000080u, 0x008000u, 0x008080u, 0x800000u, 0x800080u, 0x808000u, 0xC0C0C0u,
            0x978055u, 0xC8B99Du, 0x73737Bu, 0x29292Du, 0x52525Au, 0x5A5A63u, 0x393942u, 0x18181Du,
            0x101018u, 0x181829u, 0x080810u, 0x7179F2u, 0x5F67E1u, 0x5A5AFFu, 0x3131FFu, 0x525AD6u,
            0x001094u, 0x182994u, 0x000839u, 0x001073u, 0x0018B5u, 0x5263BDu, 0x101842u, 0x99AAFFu,
            0x00105Au, 0x293973u, 0x314AA5u, 0x737B94u, 0x3152BDu, 0x102152u, 0x18317Bu, 0x10182Du,
            0x314A8Cu, 0x002994u, 0x0031BDu, 0x5273C6u, 0x18316Bu, 0x426BC6u, 0x004ACEu, 0x3963A5u,
            0x18315Au, 0x00102Au, 0x000815u, 0x00183Au, 0x000008u, 0x000029u, 0x00004Au, 0x00009Du,
            0x0000DCu, 0x0000DEu, 0x0000FBu, 0x52739Cu, 0x4A6B94u, 0x294A73u, 0x183152u, 0x184A8Cu,
            0x114488u, 0x00214Au, 0x101821u, 0x5A94D6u, 0x216BC6u, 0x006BEFu, 0x0077FFu, 0x8494A5u,
            0x213142u, 0x081018u, 0x081829u, 0x001021u, 0x182939u, 0x39638Cu, 0x102942u, 0x18426Bu,
            0x184A7Bu, 0x004A94u, 0x7B848Cu, 0x5A636Bu, 0x39424Au, 0x182129u, 0x293946u, 0x94A5B5u,
            0x5A6B7Bu, 0x94B1CEu, 0x738CA5u, 0x5A738Cu, 0x7394B5u, 0x73A5D6u, 0x4AA5EFu, 0x8CC6EFu,
            0x42637Bu, 0x39566Bu, 0x5A94BDu, 0x003963u, 0xADC6D6u, 0x294252u, 0x186394u, 0xADD6EFu,
            0x638CA5u, 0x4A5A63u, 0x7BA5BDu, 0x18425Au, 0x318CBDu, 0x293135u, 0x638494u, 0x4A6B7Bu,
            0x5A8CA5u, 0x294A5Au, 0x397B9Cu, 0x103142u, 0x21ADEFu, 0x001018u, 0x002129u, 0x006B9Cu,
            0x5A8494u, 0x184252u, 0x295A6Bu, 0x21637Bu, 0x217B9Cu, 0x00A5DEu, 0x39525Au, 0x102931u,
            0x7BBDCEu, 0x395A63u, 0x4A8494u, 0x29A5C6u, 0x189C10u, 0x4A8C42u, 0x428C31u, 0x299410u,
            0x101808u, 0x181808u, 0x102908u, 0x294218u, 0xADB5A5u, 0x73736Bu, 0x292918u, 0x4A4218u,
            0x4A4231u, 0xDEC663u, 0xFFDD44u, 0xEFD68Cu, 0x396B73u, 0x39DEF7u, 0x8CEFF7u, 0x00E7F7u,
            0x5A6B6Bu, 0xA58C5Au, 0xEFB539u, 0xCE9C4Au, 0xB58431u, 0x6B5231u, 0xD6DEDEu, 0xB5BDBDu,
            0x848C8Cu, 0xDEF7F7u, 0x180800u, 0x391808u, 0x291008u, 0x001808u, 0x002908u, 0xA55200u,
            0xDE7B00u, 0x4A2910u, 0x6B3910u, 0x8C5210u, 0xA55A21u, 0x5A3110u, 0x844210u, 0x845231u,
            0x312118u, 0x7B5A4Au, 0xA56B52u, 0x633929u, 0xDE4A10u, 0x212929u, 0x394A4Au, 0x182929u,
            0x294A4Au, 0x427B7Bu, 0x4A9C9Cu, 0x295A5Au, 0x144242u, 0x003939u, 0x005959u, 0x2C35CAu,
            0x21736Bu, 0x003129u, 0x103931u, 0x183931u, 0x004A42u, 0x186352u, 0x29735Au, 0x184A31u,
            0x002118u, 0x003118u, 0x103918u, 0x4A8463u, 0x4ABD6Bu, 0x4AB563u, 0x4ABD63u, 0x4A9C5Au,
            0x398C4Au, 0x4AC663u, 0x4AD663u, 0x4A8452u, 0x297331u, 0x5AC663u, 0x4ABD52u, 0x00FF10u,
            0x182918u, 0x4A884Au, 0x4AE74Au, 0x005A00u, 0x008800u, 0x009400u, 0x00DE00u, 0x00EE00u,
            0x00FB00u, 0x945A4Au, 0xB57363u, 0xD68C7Bu, 0xD67B6Bu, 0xFF8877u, 0xCEC6C6u, 0x9C9494u,
            0xC6949Cu, 0x393131u, 0x841829u, 0x840018u, 0x52424Au, 0x7B4252u, 0x735A63u, 0xF7B5CEu,
            0x9C7B8Cu, 0xCC2277u, 0xFFAADDu, 0x2AB4F0u, 0x9F00DFu, 0xB317E3u, 0xF0FBFFu, 0xA4A0A0u,
            0x808080u, 0x0000FFu, 0x00FF00u, 0x00FFFFu, 0xFF0000u, 0xFF00FFu, 0xFFFF00u, 0xFFFFFFu
    };
    private void UpdateSpeedLabel() => _speedLabel.Text = $"[{_speedValue.Value}/{_collectCount.Value}]";
    private void MarkDirty() { if (!LoadingConfig) _save.Enabled = true; }

    private void OnActionCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (LoadingConfig || e.RowIndex < 0 || e.RowIndex >= VisibleActionCount) return;
        var action = _config.ActionList[e.RowIndex];
        var cell = _actions.Rows[e.RowIndex].Cells[e.ColumnIndex];
        switch (_actions.Columns[e.ColumnIndex].Name)
        {
            case "Enabled": action.Enabled = Convert.ToBoolean(cell.Value, CultureInfo.InvariantCulture); break;
            case "Interval": if (int.TryParse(Convert.ToString(cell.Value, CultureInfo.InvariantCulture), out int interval)) action.Interval = interval; break;
            case "Process": if (cell.Value is ModeChoice choice && choice.Value >= 0) action.ProcessMode = (GameSpeedProcessMode)choice.Value; break;
            case "SumProcess": action.SumProcessMode = (GameSpeedSumProcessMode)Array.IndexOf(SumProcessModeNames, Convert.ToString(cell.Value, CultureInfo.InvariantCulture)); break;
            case "ShowHint": action.ShowHint = Convert.ToBoolean(cell.Value, CultureInfo.InvariantCulture); break;
            case "HintText": action.HintText = Convert.ToString(cell.Value, CultureInfo.InvariantCulture) ?? string.Empty; break;
            case "Compensation": if (int.TryParse(Convert.ToString(cell.Value, CultureInfo.InvariantCulture), out int compensation)) action.CompensationValue = compensation; break;
            case "ProcessScript": action.ProcessScript = Convert.ToBoolean(cell.Value, CultureInfo.InvariantCulture); break;
            case "Debug": action.Debug = Convert.ToBoolean(cell.Value, CultureInfo.InvariantCulture); break;
        }
        MarkDirty();
    }

    private void OnActionCellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex >= 0 && e.ColumnIndex >= 0 && _actions.Columns[e.ColumnIndex].Name == "Interval" && UsesIntervalDialog(e.RowIndex))
            IntervalSettingsRequested?.Invoke(this, (GameSpeedActionMode)e.RowIndex);
    }

    private void SaveConfig()
    {
        if (_actions.IsCurrentCellInEditMode) _actions.EndEdit();
        int collectCount = Math.Max(3, (int)_collectCount.Value);
        int speedValue = Math.Max(3, (int)_speedValue.Value);
        if (speedValue >= collectCount)
        {
            MessageBox.Show(this, "“超速次数”必须 < “总记录数”", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            _speedValue.Focus();
            return;
        }
        _config.SpeedValue = speedValue;
        _config.CollectCount = collectCount;
        _config.ClientUploadPickItemsTime = (int)_clientUploadPickItemsTime.Value;

        foreach (GameSpeedActionMode mode in Enum.GetValues<GameSpeedActionMode>())
        {
            var action = _config.ActionList[(int)mode];
            string section = ActionSections[(int)mode];
            WriteIni(section, "Enabled", action.Enabled);
            WriteIni(section, "Interval", action.Interval);
            WriteIni(section, "ProcessMode", (int)action.ProcessMode);
            WriteIni(section, "ProcessScript", action.ProcessScript);
            WriteIni(section, "SumProcessMode", (int)action.SumProcessMode);
            WriteIni(section, "ShowHint", action.ShowHint);
            WriteIni(section, "HintText", action.HintText);
            WriteIni(section, "CompensationValue", action.CompensationValue);
            WriteIni(section, "Debug", action.Debug);
        }
        WriteIni("Setup", "LockTime", _config.LockTime);
        WriteIni("Setup", "SaveLockStatus", _config.SaveLockStatus);
        WriteIni("Setup", "ShowLockLog", _config.ShowLockLog);
        WriteIni("Setup", "ShowLockMsg", _config.ShowLockMessage);
        WriteIni("Setup", "SpeedClearData", _config.SpeedClearData);
        WriteIni("Setup", "MsgType", _config.MessageType);
        WriteIni("Setup", "MsgFColor", _config.MessageForeColor);
        WriteIni("Setup", "MsgBColor", _config.MessageBackColor);
        WriteIni("Setup", "UserShopSearchInterval", _config.UserShopSearchInterval);
        WriteIni("Setup", "UserShopSearchShowHint", _config.UserShopSearchShowHint);
        WriteIni("Setup", "UserShopBuyInterval", _config.UserShopBuyInterval);
        WriteIni("Setup", "UserShopBuyShowHint", _config.UserShopBuyShowHint);
        WriteIni("Setup", "TakeOnItemInterval", _config.TakeOnItemInterval);
        WriteIni("Setup", "TakeOnItemShowHint", _config.TakeOnItemShowHint);
        WriteIni("Setup", "DealTryAttackInterval", _config.DealTryAttackInterval);
        WriteIni("Setup", "DealTryAttackShowHint", _config.DealTryAttackShowHint);
        WriteIni("Setup", "BrutalAttackInterval", _config.BrutalAttackInterval);
        WriteIni("Setup", "BrutalAttackShowHint", _config.BrutalAttackShowHint);
        WriteIni("Setup", "ShowAttackLog", _config.ShowAttackLog);
        WriteIni("Setup", "ContinueSpeedPassIncTime", _config.ContinueSpeedPassIncTime);
        WriteIni("Setup", "CollectCount", _config.CollectCount);
        WriteIni("Setup", "SpeedValue", _config.SpeedValue);
        WriteIni("Setup", "ContinueSpeedCloseSocket", _config.ContinueSpeedCloseSocket);
        WriteIni("Setup", "ContinueSpeedCount", _config.ContinueSpeedCount);
        WriteIni("Setup", "SumSpeedCheckTime", _config.SumSpeedCheckTime);
        WriteIni("Setup", "SumSpeedMaxCount", _config.SumSpeedMaxCount);
        WriteIni("Setup", "ZeroCompensationValueClearPool", _config.ZeroCompensationValueClearPool);
        WriteIni("Setup", "ClientUploadPickItemsTime", _config.ClientUploadPickItemsTime);
        _save.Enabled = false;
        // The Delphi save button persists settings without closing the dialog.
    }

    private void WriteIni(string section, string key, object value)
    {
        string text = value switch
        {
            bool boolean => boolean ? "True" : "False",
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
        if (WritePrivateProfileString(section, key, text, _iniPath) == 0)
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), $"Could not write [{section}] {key} to {_iniPath}");
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int WritePrivateProfileString(string section, string key, string value, string filePath);
}


