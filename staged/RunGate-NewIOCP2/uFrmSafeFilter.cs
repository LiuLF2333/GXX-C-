using System.Drawing;
using System.Globalization;
using System.Net;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Windows Forms counterpart of the Delphi safe-filter dialog. The original
/// application stores the authoritative IP/MAC lists and server settings in
/// GateShare and operates live IOCP contexts. Those process-wide services are
/// not yet ported; inject a <see cref="ISafeFilterServices"/> implementation
/// from the migrated server before showing this form.
/// </summary>
public sealed class SafeFilterForm : Form
{
    private readonly ISafeFilterServices _services;
    private bool _loadingSnapshot;
    private readonly ListBox _active = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };
    private readonly ListBox _temporaryIps = new() { Dock = DockStyle.Fill, Sorted = true };
    private readonly ListBox _blockedIps = new() { Dock = DockStyle.Fill, Sorted = true };
    private readonly ListBox _ipRanges = new() { Dock = DockStyle.Fill, Sorted = true };
    private readonly ListBox _temporaryMacs = new() { Dock = DockStyle.Fill, Sorted = true };
    private readonly ListBox _blockedMacs = new() { Dock = DockStyle.Fill, Sorted = true };
    private readonly NumericUpDown _maxConnections = Number(0, int.MaxValue);
    private readonly NumericUpDown _keepAliveTimeout = Number(0, int.MaxValue);
    private readonly NumericUpDown _attackTick = Number(0, int.MaxValue);
    private readonly NumericUpDown _attackCount = Number(0, int.MaxValue);
    private readonly NumericUpDown _maxPacketSize = Number(0, int.MaxValue);
    private readonly NumericUpDown _maxPacketCount = Number(0, int.MaxValue);
    private readonly NumericUpDown _checkPacketCount = Number(0, int.MaxValue);
    private readonly NumericUpDown _ipCountLimit1 = Number(0, int.MaxValue);
    private readonly NumericUpDown _ipCountLimit2 = Number(0, int.MaxValue);
    private readonly NumericUpDown _ipCountTime1 = Number(0, int.MaxValue);
    private readonly NumericUpDown _ipCountTime2 = Number(0, int.MaxValue);
    private readonly NumericUpDown _sayMaxLength = Number(0, int.MaxValue);
    private readonly NumericUpDown _sayTime = Number(0, int.MaxValue);
    private readonly NumericUpDown _sayMaxCount = Number(0, int.MaxValue);
    private readonly NumericUpDown _sayDisableTime = Number(0, int.MaxValue);
    private readonly NumericUpDown _defenseToLevelOne = Number(0, int.MaxValue);
    private readonly NumericUpDown _restoreDefense = Number(0, int.MaxValue);
    private readonly NumericUpDown _autoClearTemporary = Number(0, int.MaxValue);
    private readonly NumericUpDown _addAllToTemporary = Number(0, int.MaxValue);
    private readonly TrackBar _defenseLevel = new() { Minimum = 0, Maximum = 10, TickFrequency = 1, Dock = DockStyle.Fill };
    private readonly RadioButton _disconnect = new() { Text = "断开连接", AutoSize = true };
    private readonly RadioButton _addTemporary = new() { Text = "加入动态过滤", AutoSize = true };
    private readonly RadioButton _addBlocked = new() { Text = "加入永久过滤", AutoSize = true };
    private readonly CheckBox _kickOversizedPacket = new() { Text = "超出最大包长度时断开", AutoSize = true };
    private readonly CheckBox _checkClientPacket = new() { Text = "检查客户端数据包合法性", AutoSize = true };
    private readonly CheckBox _sayControl = new() { Text = "开启发言控制", AutoSize = true };
    private readonly CheckBox _defenseToOne = new() { Text = "攻击时调为一级防御", AutoSize = true };
    private readonly CheckBox _restoreDefenseEnabled = new() { Text = "自动恢复防御等级", AutoSize = true };
    private readonly CheckBox _autoClearEnabled = new() { Text = "自动清除动态过滤", AutoSize = true };
    private readonly CheckBox _addAllEnabled = new() { Text = "连接过多时全部加入动态过滤", AutoSize = true };
    private readonly CheckBox _openClientCheck = new() { Text = "启用客户端检查", AutoSize = true };
    private readonly ComboBox _clientFailureMode = new() { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Top };

    public SafeFilterForm(ISafeFilterServices services)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        Text = "网络安全过滤";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(875, 620);
        MinimizeBox = false;
        MaximizeBox = false;
        BuildLayout();
        Load += (_, _) => LoadSnapshot();
        _sayControl.CheckedChanged += (_, _) =>
        {
            if (!_loadingSnapshot) _services.SetSayMessageControl(_sayControl.Checked);
            SetSayControlsEnabled();
        };
        _defenseLevel.ValueChanged += (_, _) => UpdateDefenseHints();
    }

    public static bool ShowFor(Form owner, ISafeFilterServices services)
    {
        ArgumentNullException.ThrowIfNull(owner);
        using var form = new SafeFilterForm(services) { StartPosition = FormStartPosition.Manual };
        form.Location = new Point(owner.Left + (owner.Width - form.Width) / 2, owner.Top + (owner.Height - form.Height) / 2);
        return form.ShowDialog(owner) == DialogResult.OK;
    }

    private void BuildLayout()
    {
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(8), ColumnCount = 3, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        left.Controls.Add(Group("当前连接", _active), 0, 0);
        left.Controls.Add(BuildSettingsPanel(), 0, 1);
        _active.ContextMenuStrip = ActiveMenu();
        root.Controls.Add(left, 0, 0);
        root.Controls.Add(BuildIpPanel(), 1, 0);
        root.Controls.Add(BuildMacPanel(), 2, 0);
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, AutoSize = true };
        ok.Click += (_, _) => SaveSettings();
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };
        buttons.Controls.Add(ok);
        buttons.Controls.Add(cancel);
        root.Controls.Add(buttons, 0, 1);
        root.SetColumnSpan(buttons, 3);
        Controls.Add(root);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private Control BuildSettingsPanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 2, Padding = new Padding(3) };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
        AddSetting(panel, "每 IP 最大连接", _maxConnections);
        AddSetting(panel, "保持连接超时", _keepAliveTimeout);
        AddSetting(panel, "攻击检测间隔", _attackTick);
        AddSetting(panel, "攻击次数阈值", _attackCount);
        AddSetting(panel, "最大客户端包大小", _maxPacketSize);
        AddSetting(panel, "最大客户端包数量", _maxPacketCount);
        panel.Controls.Add(_kickOversizedPacket); panel.SetColumnSpan(_kickOversizedPacket, 2);
        panel.Controls.Add(_checkClientPacket); panel.SetColumnSpan(_checkClientPacket, 2);
        AddSetting(panel, "合法包检查次数", _checkPacketCount);
        panel.Controls.Add(_sayControl); panel.SetColumnSpan(_sayControl, 2);
        AddSetting(panel, "发言最大长度", _sayMaxLength);
        AddSetting(panel, "发言时间间隔", _sayTime);
        AddSetting(panel, "发言次数", _sayMaxCount);
        AddSetting(panel, "禁言时间", _sayDisableTime);
        AddSetting(panel, "IP 次数上限 1", _ipCountLimit1);
        AddSetting(panel, "IP 次数窗口 1", _ipCountTime1);
        AddSetting(panel, "IP 次数上限 2", _ipCountLimit2);
        AddSetting(panel, "IP 次数窗口 2", _ipCountTime2);
        panel.Controls.Add(new Label { Text = "防御等级", AutoSize = true, Anchor = AnchorStyles.Left }); panel.Controls.Add(_defenseLevel);
        panel.Controls.Add(_defenseToOne); panel.SetColumnSpan(_defenseToOne, 2);
        AddSetting(panel, "调为一级的攻击次数", _defenseToLevelOne);
        panel.Controls.Add(_restoreDefenseEnabled); panel.SetColumnSpan(_restoreDefenseEnabled, 2);
        AddSetting(panel, "恢复防御秒数", _restoreDefense);
        panel.Controls.Add(_autoClearEnabled); panel.SetColumnSpan(_autoClearEnabled, 2);
        AddSetting(panel, "动态过滤清除秒数", _autoClearTemporary);
        panel.Controls.Add(_addAllEnabled); panel.SetColumnSpan(_addAllEnabled, 2);
        AddSetting(panel, "连接数阈值", _addAllToTemporary);
        panel.Controls.Add(_openClientCheck); panel.SetColumnSpan(_openClientCheck, 2);
        panel.Controls.Add(_clientFailureMode); panel.SetColumnSpan(_clientFailureMode, 2);
        _clientFailureMode.Items.AddRange(new object[] { "断开连接", "加入动态过滤", "加入永久过滤" });
        var mode = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        mode.Controls.AddRange(new Control[] { _disconnect, _addTemporary, _addBlocked });
        panel.Controls.Add(Group("封禁动作", mode)); panel.SetColumnSpan(panel.GetControlFromPosition(1, panel.RowCount - 1)!, 1);
        return Group("安全参数", panel);
    }

    private Control BuildIpPanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3 };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 43));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 14));
        panel.Controls.Add(BuildListGroup("动态 IP 过滤", _temporaryIps, IpMenu(_temporaryIps, false)), 0, 0);
        panel.Controls.Add(BuildListGroup("永久 IP 过滤", _blockedIps, IpMenu(_blockedIps, true)), 0, 1);
        var rangeButtons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true };
        rangeButtons.Controls.Add(Button("添加 IP 段", (_, _) => AddIpRange()));
        rangeButtons.Controls.Add(Button("删除选中", (_, _) => DeleteSelectedIpRange()));
        panel.Controls.Add(Group("过滤 IP 段", _ipRanges, rangeButtons), 0, 2);
        return panel;
    }

    private Control BuildMacPanel()
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2 };
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        panel.Controls.Add(BuildListGroup("动态 MAC 过滤", _temporaryMacs, MacMenu(_temporaryMacs, false)), 0, 0);
        panel.Controls.Add(BuildListGroup("永久 MAC 过滤", _blockedMacs, MacMenu(_blockedMacs, true)), 0, 1);
        return panel;
    }

    private ContextMenuStrip IpMenu(ListBox list, bool permanent)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("刷新", null, (_, _) => RefreshIpList(list, permanent));
        menu.Items.Add("排序", null, (_, _) => Sort(list));
        menu.Items.Add("添加", null, (_, _) => AddIp(list, permanent));
        menu.Items.Add("删除", null, (_, _) => DeleteIp(list, permanent));
        menu.Items.Add("清空", null, (_, _) => ClearIp(list, permanent));
        menu.Items.Add(permanent ? "移至动态过滤" : "移至永久过滤", null, (_, _) => MoveSelectedIp(list, permanent));
        menu.Items.Add(permanent ? "全部移至动态过滤" : "全部移至永久过滤", null, (_, _) => MoveAllIps(list, permanent));
        menu.Opening += (_, _) => UpdateListMenuState(menu, list);
        return menu;
    }

    private ContextMenuStrip MacMenu(ListBox list, bool permanent)
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("刷新", null, (_, _) => RefreshMacList(list, permanent));
        menu.Items.Add("排序", null, (_, _) => Sort(list));
        menu.Items.Add("添加", null, (_, _) => AddMac(list, permanent));
        menu.Items.Add("删除", null, (_, _) => DeleteMac(list, permanent));
        menu.Items.Add("清空", null, (_, _) => ClearMac(list, permanent));
        menu.Items.Add(permanent ? "移至动态过滤" : "移至永久过滤", null, (_, _) => MoveSelectedMac(list, permanent));
        menu.Items.Add(permanent ? "全部移至动态过滤" : "全部移至永久过滤", null, (_, _) => MoveAllMacs(list, permanent));
        menu.Opening += (_, _) => UpdateListMenuState(menu, list);
        return menu;
    }

    private static void UpdateListMenuState(ContextMenuStrip menu, ListBox list)
    {
        bool hasItems = list.Items.Count > 0;
        bool hasSelection = list.SelectedIndex >= 0 && list.SelectedIndex < list.Items.Count;

        // Both Delphi IP/MAC menus share this order: refresh, sort, add, delete,
        // clear, move selected, move all. The source enables selected-item
        // commands only for a valid current selection.
        menu.Items[1].Enabled = hasItems;
        menu.Items[3].Enabled = hasSelection;
        menu.Items[4].Enabled = hasItems;
        menu.Items[5].Enabled = hasSelection;
        menu.Items[6].Enabled = hasItems;
    }

    private ContextMenuStrip ActiveMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("刷新", null, (_, _) => LoadOnlineClients());
        menu.Items.Add("排序", null, (_, _) => Sort(_active));
        menu.Items.Add("加入动态 IP 过滤", null, (_, _) => BlockActive(false, false));
        menu.Items.Add("全部加入动态 IP 过滤", null, (_, _) => BlockActive(false, true));
        menu.Items.Add("无角色名连接加入动态过滤", null, (_, _) => BlockActive(false, true, true));
        menu.Items.Add("加入永久 IP 过滤", null, (_, _) => BlockActive(true, false));
        menu.Items.Add("全部加入永久 IP 过滤", null, (_, _) => BlockActive(true, true));
        menu.Items.Add("无角色名连接加入永久过滤", null, (_, _) => BlockActive(true, true, true));
        menu.Items.Add("断开连接", null, (_, _) => KickSelected());
        menu.Opening += (_, _) =>
        {
            var hasItems = _active.Items.Count > 0;
            foreach (ToolStripItem item in menu.Items)
            {
                var label = item.Text ?? string.Empty;
                item.Enabled = label == "刷新" || (hasItems && (label == "排序" || (_active.SelectedIndex >= 0 && !label.StartsWith("全部", StringComparison.Ordinal) && !label.StartsWith("无角色名", StringComparison.Ordinal)) || label.StartsWith("全部", StringComparison.Ordinal) || label.StartsWith("无角色名", StringComparison.Ordinal)));
            }
        };
        return menu;
    }

    private Control BuildListGroup(string title, ListBox list, ContextMenuStrip menu)
    {
        list.ContextMenuStrip = menu;
        list.KeyDown += (_, e) => { if (e.Control && e.KeyCode == Keys.F) SearchList(list); };
        return Group(title, list);
    }

    private void LoadSnapshot()
    {
        _loadingSnapshot = true;
        try
        {
            var state = _services.LoadState();
            Replace(_temporaryIps, state.TemporaryIps);
            Replace(_blockedIps, state.BlockedIps);
            Replace(_temporaryMacs, state.TemporaryMacs);
            Replace(_blockedMacs, state.BlockedMacs);
            LoadOnlineClients();
            _ipRanges.Items.Clear();
            foreach (var range in state.IpRanges)
                _ipRanges.Items.Add(new IpRangeItem(range));
            _disconnect.Checked = state.BlockMethod == BlockMethod.Disconnect;
            _addTemporary.Checked = state.BlockMethod == BlockMethod.Temporary;
            _addBlocked.Checked = state.BlockMethod == BlockMethod.Permanent;
            _maxConnections.Value = Clamp(state.MaxConnections, _maxConnections);
            _attackTick.Value = Clamp(state.AttackTick, _attackTick);
            _attackCount.Value = Clamp(state.AttackCount, _attackCount);
            _maxPacketSize.Value = Clamp(state.MaxClientPacketSize, _maxPacketSize);
            _maxPacketCount.Value = Clamp(state.MaxClientPacketCount, _maxPacketCount);
            _kickOversizedPacket.Checked = state.KickOversizedPacket;
            _keepAliveTimeout.Value = Clamp(state.KeepConnectTimeout, _keepAliveTimeout);
            _checkClientPacket.Checked = state.CheckClientPacketLegal;
            _checkPacketCount.Value = Clamp(state.CheckClientPacketCount, _checkPacketCount);
            _sayControl.Checked = state.SayMessageControl;
            _sayMaxLength.Value = Clamp(state.SayMaxLength, _sayMaxLength);
            _sayTime.Value = Clamp(state.SayTime, _sayTime);
            _sayMaxCount.Value = Clamp(state.SayMaxCount, _sayMaxCount);
            _sayDisableTime.Value = Clamp(state.SayDisableTime, _sayDisableTime);
            _ipCountLimit1.Value = Clamp(state.IpCountLimit1, _ipCountLimit1);
            _ipCountTime1.Value = Clamp(state.IpCountLimitTime1, _ipCountTime1);
            _ipCountLimit2.Value = Clamp(state.IpCountLimit2, _ipCountLimit2);
            _ipCountTime2.Value = Clamp(state.IpCountLimitTime2, _ipCountTime2);
            _defenseLevel.Value = Math.Clamp(state.DefenseLevel, _defenseLevel.Minimum, _defenseLevel.Maximum);
            _defenseToOne.Checked = state.DefenseToLevelOneEnabled;
            _defenseToLevelOne.Value = Clamp(state.DefenseToLevelOneCount, _defenseToLevelOne);
            _restoreDefenseEnabled.Checked = state.RestoreDefenseEnabled;
            _restoreDefense.Value = Clamp(state.RestoreDefenseSeconds, _restoreDefense);
            _autoClearEnabled.Checked = state.AutoClearTemporaryEnabled;
            _autoClearTemporary.Value = Clamp(state.AutoClearTemporarySeconds, _autoClearTemporary);
            _addAllEnabled.Checked = state.AddAllToTemporaryEnabled;
            _addAllToTemporary.Value = Clamp(state.AddAllToTemporaryThreshold, _addAllToTemporary);
            _openClientCheck.Checked = state.OpenClientCheck;
            _clientFailureMode.SelectedIndex = Math.Clamp(state.ClientCheckFailureMethod, 0, 2);
            SetSayControlsEnabled();
            UpdateDefenseHints();
        }
        finally
        {
            _loadingSnapshot = false;
        }
    }

    private void SaveSettings()
    {
        var state = _services.LoadState();
        state.BlockMethod = _disconnect.Checked ? BlockMethod.Disconnect : _addTemporary.Checked ? BlockMethod.Temporary : BlockMethod.Permanent;
        state.MaxConnections = (int)_maxConnections.Value;
        state.AttackTick = (int)_attackTick.Value;
        state.AttackCount = (int)_attackCount.Value;
        state.MaxClientPacketSize = (int)_maxPacketSize.Value;
        state.MaxClientPacketCount = (int)_maxPacketCount.Value;
        state.KickOversizedPacket = _kickOversizedPacket.Checked;
        state.KeepConnectTimeout = (int)_keepAliveTimeout.Value;
        state.CheckClientPacketLegal = _checkClientPacket.Checked;
        state.CheckClientPacketCount = (int)_checkPacketCount.Value;
        state.SayMessageControl = _sayControl.Checked;
        state.SayMaxLength = (int)_sayMaxLength.Value;
        state.SayTime = (int)_sayTime.Value;
        state.SayMaxCount = (int)_sayMaxCount.Value;
        state.SayDisableTime = (int)_sayDisableTime.Value;
        state.IpCountLimit1 = (int)_ipCountLimit1.Value;
        state.IpCountLimitTime1 = (int)_ipCountTime1.Value;
        state.IpCountLimit2 = (int)_ipCountLimit2.Value;
        state.IpCountLimitTime2 = (int)_ipCountTime2.Value;
        state.DefenseLevel = (int)_defenseLevel.Value;
        state.DefenseToLevelOneEnabled = _defenseToOne.Checked;
        state.DefenseToLevelOneCount = (int)_defenseToLevelOne.Value;
        state.RestoreDefenseEnabled = _restoreDefenseEnabled.Checked;
        state.RestoreDefenseSeconds = (int)_restoreDefense.Value;
        state.AutoClearTemporaryEnabled = _autoClearEnabled.Checked;
        state.AutoClearTemporarySeconds = (int)_autoClearTemporary.Value;
        state.AddAllToTemporaryEnabled = _addAllEnabled.Checked;
        state.AddAllToTemporaryThreshold = (int)_addAllToTemporary.Value;
        state.OpenClientCheck = _openClientCheck.Checked;
        state.ClientCheckFailureMethod = unchecked((byte)_clientFailureMode.SelectedIndex);
        _services.SaveState(state);
    }

    private void AddIp(ListBox target, bool permanent)
    {
        var value = Prompt("永久 IP 过滤", "请输入一个新的 IP 地址", "如：202.103.100.20");
        if (value is null) return;
        if (!IsDelphiIpv4Address(value))
        {
            MessageBox.Show(this, "输入的 IP 地址格式错误！", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        if (permanent) _services.AddBlockedIp(value); else _services.AddTemporaryIp(value);
        target.Items.Add(value);
        if (permanent) _services.SaveBlockedIps();
    }

    private void DeleteIp(ListBox list, bool permanent)
    {
        if (list.SelectedItem is not string value) return;
        list.Items.RemoveAt(list.SelectedIndex);
        if (permanent) _services.RemoveBlockedIp(value); else _services.RemoveTemporaryIp(value);
    }

    private void ClearIp(ListBox list, bool permanent)
    {
        if (permanent) _services.ClearBlockedIps(); else _services.ClearTemporaryIps();
        list.Items.Clear();
    }

    private void MoveAllIps(ListBox source, bool sourcePermanent)
    {
        if (sourcePermanent)
        {
            foreach (var item in source.Items.Cast<string>().ToArray()) { _services.RemoveBlockedIp(item); _services.AddTemporaryIp(item); _temporaryIps.Items.Add(item); }
            _services.ClearBlockedIps();
            _services.SaveBlockedIps();
        }
        else
        {
            foreach (var item in source.Items.Cast<string>().ToArray()) { _services.AddBlockedIp(item); _blockedIps.Items.Add(item); }
            _services.ClearTemporaryIps();
            _services.SaveBlockedIps();
        }
        source.Items.Clear();
    }

    private void MoveSelectedIp(ListBox source, bool sourcePermanent)
    {
        if (source.SelectedItem is not string address) return;
        if (sourcePermanent)
        {
            _services.RemoveBlockedIp(address);
            _services.AddTemporaryIp(address);
            _temporaryIps.Items.Add(address);
            _services.SaveBlockedIps();
        }
        else
        {
            _services.RemoveTemporaryIp(address);
            _services.AddBlockedIp(address);
            _blockedIps.Items.Add(address);
            _services.SaveBlockedIps();
        }
        source.Items.RemoveAt(source.SelectedIndex);
    }

    private void RefreshIpList(ListBox list, bool permanent)
    {
        list.Items.Clear();
        Replace(list, permanent ? _services.GetBlockedIps() : _services.GetTemporaryIps());
    }

    private void AddMac(ListBox target, bool permanent)
    {
        var value = Prompt(permanent ? "永久 MAC 过滤" : "动态 MAC 过滤", "请输入一个新的 MAC 地址", "");
        if (value is null) return;
        var list = permanent ? _services.GetBlockedMacs() : _services.GetTemporaryMacs();
        if (list.Contains(value, StringComparer.OrdinalIgnoreCase)) return;
        if (permanent) _services.AddBlockedMac(value); else _services.AddTemporaryMac(value);
        target.Items.Add(value);
        if (permanent) _services.SaveBlockedMacs();
    }

    private void DeleteMac(ListBox list, bool permanent)
    {
        if (list.SelectedItem is not string value) return;
        if (permanent) _services.RemoveBlockedMac(value); else _services.RemoveTemporaryMac(value);
        list.Items.RemoveAt(list.SelectedIndex);
        if (permanent) _services.SaveBlockedMacs();
    }

    private void ClearMac(ListBox list, bool permanent)
    {
        if (permanent) { _services.ClearBlockedMacs(); _services.SaveBlockedMacs(); }
        else _services.ClearTemporaryMacs();
        list.Items.Clear();
    }

    private void MoveAllMacs(ListBox source, bool sourcePermanent)
    {
        var destination = sourcePermanent ? _temporaryMacs : _blockedMacs;
        foreach (var item in source.Items.Cast<string>().ToArray())
        {
            if (sourcePermanent) { _services.RemoveBlockedMac(item); _services.AddTemporaryMac(item); }
            else { _services.AddBlockedMac(item); _services.RemoveTemporaryMac(item); }
            destination.Items.Add(item);
        }
        if (sourcePermanent) { _services.ClearBlockedMacs(); _services.SaveBlockedMacs(); }
        else { _services.ClearTemporaryMacs(); _services.SaveBlockedMacs(); }
        source.Items.Clear();
    }

    private void MoveSelectedMac(ListBox source, bool sourcePermanent)
    {
        if (source.SelectedItem is not string address) return;
        if (sourcePermanent)
        {
            _services.RemoveBlockedMac(address);
            _services.AddTemporaryMac(address);
            _temporaryMacs.Items.Add(address);
            _services.SaveBlockedMacs();
        }
        else
        {
            _services.RemoveTemporaryMac(address);
            _services.AddBlockedMac(address);
            _blockedMacs.Items.Add(address);
            _services.SaveBlockedMacs();
        }
        source.Items.RemoveAt(source.SelectedIndex);
    }

    private void RefreshMacList(ListBox list, bool permanent)
    {
        Replace(list, permanent ? _services.GetBlockedMacs() : _services.GetTemporaryMacs());
    }

    private void AddIpRange()
    {
        var first = Prompt("过滤 IP 段", "请输入起始 IP 地址", "如：202.103.100.1");
        if (first is null) return;
        var last = Prompt("过滤 IP 段", "请输入结束 IP 地址", "如：202.103.100.100");
        if (last is null) return;
        if (!IpRange.TryCreate(first, last, out var range))
        {
            MessageBox.Show(this, "IP 地址范围无效，结束地址不能小于开始地址。", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        _services.AddIpRange(range);
        _ipRanges.Items.Add(new IpRangeItem(range));
        _services.SaveIpRanges();
    }

    private void DeleteSelectedIpRange()
    {
        if (_ipRanges.SelectedItem is not IpRangeItem item) return;
        _services.RemoveIpRange(item.Range);
        _ipRanges.Items.Remove(item);
        _services.SaveIpRanges();
    }

    private void SearchList(ListBox list)
    {
        var mac = ReferenceEquals(list, _temporaryMacs) || ReferenceEquals(list, _blockedMacs);
        var query = Prompt(mac ? "输入 MAC" : "输入 IP", mac ? "请输入要查找的 MAC 地址" : "请输入要查找的 IP 地址", "");
        if (query is null) return;
        for (var i = 0; i < list.Items.Count; i++)
            if (string.Equals(query, list.Items[i]?.ToString(), StringComparison.OrdinalIgnoreCase)) { list.SelectedIndex = i; break; }
    }

    private void SetSayControlsEnabled()
    {
        var enabled = _sayControl.Checked;
        _sayMaxLength.Enabled = enabled; _sayTime.Enabled = enabled; _sayMaxCount.Enabled = enabled; _sayDisableTime.Enabled = enabled;
    }

    private static bool IsDelphiIpv4Address(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        string[] octets = value.Split('.');
        return octets.Length == 4 && octets.All(octet =>
            TryParseDelphiInteger(octet, out int parsed) && parsed is >= 0 and <= 255);
    }

    private static bool TryParseDelphiInteger(string value, out int parsed)
    {
        parsed = 0;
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

    private void UpdateDefenseHints()
    {
        _defenseLevel.Tag = $"调整范围在：1-10。分别是：严格-宽松。等级为0时关闭攻击防御！当前等级：{_defenseLevel.Value}";
        _defenseToOne.Tag = _defenseToLevelOne.Tag = $"被攻击{_defenseToLevelOne.Value}次后，如果防御等级不是1级，将自动调整为1级";
        _restoreDefenseEnabled.Tag = _restoreDefense.Tag = $"每隔{_restoreDefense.Value}秒自动清除动态过滤列表中的 IP";
        _autoClearEnabled.Tag = _autoClearTemporary.Tag = $"没有攻击后等待{_autoClearTemporary.Value}秒，还原最初防御等级";
        _addAllEnabled.Tag = _addAllToTemporary.Tag = $"连接数达到{_addAllToTemporary.Value}时，将当前连接列表中的所有 IP 加入动态过滤";
    }

    private void LoadOnlineClients()
    {
        _active.Items.Clear();
        foreach (var client in _services.GetOnlineClients().Reverse())
            if (!string.IsNullOrEmpty(client.RemoteAddress)) _active.Items.Add(new ActiveClientItem(client));
    }

    private void BlockActive(bool permanent, bool all, bool onlyWithoutCharacterName = false)
    {
        var clients = all ? _active.Items.Cast<ActiveClientItem>().ToArray() : _active.SelectedItem is ActiveClientItem selected ? new[] { selected } : Array.Empty<ActiveClientItem>();
        if (onlyWithoutCharacterName) clients = clients.Where(client => string.IsNullOrEmpty(client.Client.CharacterName)).ToArray();
        if (clients.Length == 0) return;
        var kind = permanent ? "永久" : "动态";
        var prompt = all
            ? $"全部加入到{kind}过滤列表后，所有 IP 建立的所有连接将被强行中断，是否继续？"
            : $"将此 IP 加入到{kind}过滤列表后，此 IP 建立的所有连接将被强行中断，是否继续？";
        var title = all ? "询问" : "确认信息 - " + clients[0].Client.RemoteAddress;
        if (MessageBox.Show(this, prompt, title, MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        foreach (var item in clients)
        {
            var ip = item.Client.RemoteAddress;
            if (permanent) { _services.AddBlockedIp(ip); _blockedIps.Items.Add(ip); }
            else { _services.AddTemporaryIp(ip); _temporaryIps.Items.Add(ip); }
            item.Client.Close();
        }
        if (permanent) _services.SaveBlockedIps();
        LoadOnlineClients();
    }

    private void KickSelected()
    {
        if (_active.SelectedItem is not ActiveClientItem item) return;
        if (MessageBox.Show(this, "是否确认将此连接断开？", $"确认信息 - {item.Client.RemoteAddress} [{item.Client.CharacterName}]", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        item.Client.Close();
        LoadOnlineClients();
    }

    private string? Prompt(string caption, string prompt, string hint)
    {
        using var dialog = new Form { Text = caption, FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent, ClientSize = new Size(390, 130), MinimizeBox = false, MaximizeBox = false };
        var label = new Label { Text = prompt, Left = 12, Top = 12, AutoSize = true };
        var edit = new TextBox { Left = 12, Top = 36, Width = 366, MaxLength = 255 };
        var help = new Label { Text = hint, Left = 12, Top = 64, AutoSize = true, ForeColor = Color.Blue };
        var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Left = 222, Top = 91, Width = 75 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 303, Top = 91, Width = 75 };
        dialog.Controls.AddRange(new Control[] { label, edit, help, ok, cancel }); dialog.AcceptButton = ok; dialog.CancelButton = cancel;
        return dialog.ShowDialog(this) == DialogResult.OK ? edit.Text : null;
    }

    private static NumericUpDown Number(decimal min, decimal max) => new() { Minimum = min, Maximum = max, Dock = DockStyle.Fill };
    private static decimal Clamp(int value, NumericUpDown control) => Math.Clamp((decimal)value, control.Minimum, control.Maximum);
    private static void Replace(ListBox list, IEnumerable<string> values) { list.BeginUpdate(); try { list.Items.Clear(); list.Items.AddRange(values.Cast<object>().ToArray()); } finally { list.EndUpdate(); } }
    private static Control Group(string title, Control content, Control? footer = null)
    {
        var box = new GroupBox { Text = title, Dock = DockStyle.Fill, Padding = new Padding(6) };
        content.Dock = DockStyle.Fill; box.Controls.Add(content);
        if (footer is not null) { var host = new Panel { Dock = DockStyle.Bottom, Height = footer.Height + 4 }; footer.Dock = DockStyle.Fill; host.Controls.Add(footer); box.Controls.Add(host); content.Dock = DockStyle.Fill; }
        return box;
    }
    private static void AddSetting(TableLayoutPanel panel, string text, Control value)
    {
        var row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left }, 0, row);
        panel.Controls.Add(value, 1, row);
    }
    private static Button Button(string text, EventHandler click) { var button = new Button { Text = text, AutoSize = true }; button.Click += click; return button; }
    private static void Sort(ListBox list) { var selected = list.SelectedItem; var values = list.Items.Cast<object>().OrderBy(x => x.ToString(), StringComparer.CurrentCulture).ToArray(); list.Items.Clear(); list.Items.AddRange(values); if (selected is not null) list.SelectedItem = selected; }

    private sealed record ActiveClientItem(IOnlineClient Client)
    {
        public override string ToString() => Client.RemoteAddress.PadRight(18) + Client.CharacterName;
    }
    private sealed record IpRangeItem(IpRange Range)
    {
        public override string ToString() => $"{Range.Start} - {Range.End}";
    }
}

public enum BlockMethod { Disconnect = 0, Temporary = 1, Permanent = 2 }

public sealed record IpRange(uint Start, uint End)
{
    public static bool TryCreate(string first, string last, out IpRange range)
    {
        range = new IpRange(0, 0);
        if (!IPAddress.TryParse(first, out var a) || !IPAddress.TryParse(last, out var b) || a.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || b.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork || a.Equals(IPAddress.Broadcast) || b.Equals(IPAddress.Broadcast)) return false;
        var start = ToNetworkOrder(a); var end = ToNetworkOrder(b);
        if (end < start) return false;
        range = new IpRange(start, end); return true;
    }
    private static uint ToNetworkOrder(IPAddress address) => BitConverter.ToUInt32(address.GetAddressBytes().Reverse().ToArray());
}

/// <summary>Snapshot of the values persisted in GateShare's server INI settings.</summary>
public sealed class SafeFilterState
{
    public List<string> TemporaryIps { get; set; } = new();
    public List<string> BlockedIps { get; set; } = new();
    public List<string> TemporaryMacs { get; set; } = new();
    public List<string> BlockedMacs { get; set; } = new();
    public List<IpRange> IpRanges { get; set; } = new();
    public BlockMethod BlockMethod { get; set; }
    public int MaxConnections { get; set; }
    public int AttackTick { get; set; }
    public int AttackCount { get; set; }
    public int MaxClientPacketSize { get; set; }
    public int MaxClientPacketCount { get; set; }
    public bool KickOversizedPacket { get; set; }
    public int KeepConnectTimeout { get; set; }
    public bool CheckClientPacketLegal { get; set; }
    public int CheckClientPacketCount { get; set; }
    public bool SayMessageControl { get; set; }
    public int SayMaxLength { get; set; }
    public int SayTime { get; set; }
    public int SayMaxCount { get; set; }
    public int SayDisableTime { get; set; }
    public int IpCountLimit1 { get; set; }
    public int IpCountLimitTime1 { get; set; }
    public int IpCountLimit2 { get; set; }
    public int IpCountLimitTime2 { get; set; }
    public int DefenseLevel { get; set; }
    public bool DefenseToLevelOneEnabled { get; set; }
    public int DefenseToLevelOneCount { get; set; }
    public bool RestoreDefenseEnabled { get; set; }
    public int RestoreDefenseSeconds { get; set; }
    public bool AutoClearTemporaryEnabled { get; set; }
    public int AutoClearTemporarySeconds { get; set; }
    public bool AddAllToTemporaryEnabled { get; set; }
    public int AddAllToTemporaryThreshold { get; set; }
    public bool OpenClientCheck { get; set; }
    public int ClientCheckFailureMethod { get; set; }
}

public sealed record OnlineClient(string RemoteAddress, string CharacterName, Action CloseAction) : IOnlineClient
{
    public void Close() => CloseAction();
}

public interface IOnlineClient
{
    string RemoteAddress { get; }
    string CharacterName { get; }
    void Close();
}

/// <summary>
/// Adapter boundary for GateShare global lists, IOCP context pool, IP/MAC
/// filters, and INI persistence. No production adapter exists until those
/// server services are migrated from Delphi.
/// </summary>
public interface ISafeFilterServices
{
    void SetSayMessageControl(bool enabled);
    SafeFilterState LoadState();
    void SaveState(SafeFilterState state);
    IReadOnlyList<IOnlineClient> GetOnlineClients();
    IReadOnlyList<string> GetTemporaryIps();
    IReadOnlyList<string> GetBlockedIps();
    IReadOnlyList<string> GetTemporaryMacs();
    IReadOnlyList<string> GetBlockedMacs();
    void AddTemporaryIp(string address);
    void RemoveTemporaryIp(string address);
    void ClearTemporaryIps();
    void AddBlockedIp(string address);
    void RemoveBlockedIp(string address);
    void ClearBlockedIps();
    void SaveBlockedIps();
    void AddTemporaryMac(string address);
    void RemoveTemporaryMac(string address);
    void ClearTemporaryMacs();
    void AddBlockedMac(string address);
    void RemoveBlockedMac(string address);
    void ClearBlockedMacs();
    void SaveBlockedMacs();
    void AddIpRange(IpRange range);
    void RemoveIpRange(IpRange range);
    void SaveIpRanges();
}
