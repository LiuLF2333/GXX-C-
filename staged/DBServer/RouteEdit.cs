// Port of GameOfGeeM2/DBServer/RouteEdit.pas.
// The original VCL form used VirtualTrees and SpinEditEx. This WinForms dialog preserves
// its route editing and validation rules while using the shared RouteInfo/RunGateInfo models
// from DBShare.cs. DBShare.SaveServerInfo remains the persistence boundary.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed class TfrmRouteEdit : Form
{
    private const int MaximumBackupGates = 100;
    private readonly RouteInfo _route;
    private readonly TextBox _selectGateIp = new() { MaxLength = 15, Width = 110 };
    private readonly TextBox[] _gameGateIps = new TextBox[8];
    private readonly TextBox[] _gameGatePorts = new TextBox[8];
    private readonly TextBox[] _gameGateDbPorts = new TextBox[8];
    private readonly CheckBox _enableBackupGates = new() { Text = "启用备用游戏网关", AutoSize = true };
    private readonly NumericUpDown _disconnectThreshold = new() { Minimum = 1, Maximum = 8, Value = 1, Width = 55 };
    private readonly ListView _backupGates = new() { View = View.Details, FullRowSelect = true, GridLines = true, CheckBoxes = true, MultiSelect = false, HideSelection = false };
    private readonly Button _addBackup = new() { Text = "新增", Width = 64 };
    private readonly Button _deleteBackup = new() { Text = "删除", Width = 64 };
    private bool _isChanged;

    private TfrmRouteEdit(RouteInfo route, bool isEdit)
    {
        _route = route ?? throw new ArgumentNullException(nameof(route));
        Text = isEdit ? "修改网关路由" : "增加网关路由";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(451, 461);
        Font = new Font("Microsoft YaHei UI", 9F);
        BuildControls();
        LoadRoute();
    }

    /// <summary>Shows the route editor and persists the shared DBServer configuration when it reports a change.</summary>
    public static bool ShowFrmRouteEdit(RouteInfo routeInfo, bool isEdit = false, IWin32Window? owner = null)
    {
        using var form = new TfrmRouteEdit(routeInfo, isEdit);
        bool changed = form.ShowDialog(owner) == DialogResult.OK && form._isChanged;
        if (changed)
            DBShare.SaveServerInfo();
        return changed;
    }

    private void BuildControls()
    {
        var primary = new GroupBox { Text = "角色网关与主游戏网关 (IP / 连接端口 / 检测端口)", Left = 8, Top = 8, Width = 435, Height = 141 };
        Controls.Add(primary);
        var selectLabel = new Label { Text = "角色网关:", Left = 12, Top = 22, AutoSize = true };
        _selectGateIp.Left = 88;
        _selectGateIp.Top = 18;
        Controls.Add(selectLabel);
        Controls.Add(_selectGateIp);
        _selectGateIp.TextChanged += (_, _) => _isChanged = true;

        string[] gateNames = { "一", "二", "三", "四", "五", "六", "七", "八" };
        for (int i = 0; i < 8; i++)
        {
            int x = i < 4 ? 8 : 224;
            int y = 28 + (i % 4) * 24;
            var label = new Label { Text = gateNames[i] + ":", Left = x, Top = y + 3, Width = 20 };
            var ip = new TextBox { Left = x + 22, Top = y, Width = 98, MaxLength = 15 };
            var port = new TextBox { Left = x + 123, Top = y, Width = 42 };
            var dbPort = new TextBox { Left = x + 166, Top = y, Width = 42 };
            ip.TextChanged += (_, _) => _isChanged = true;
            port.TextChanged += (_, _) => _isChanged = true;
            dbPort.TextChanged += (_, _) => _isChanged = true;
            _gameGateIps[i] = ip;
            _gameGatePorts[i] = port;
            _gameGateDbPorts[i] = dbPort;
            primary.Controls.Add(label);
            primary.Controls.Add(ip);
            primary.Controls.Add(port);
            primary.Controls.Add(dbPort);
        }

        var backup = new GroupBox { Left = 8, Top = 157, Width = 435, Height = 266 };
        Controls.Add(backup);
        _enableBackupGates.Left = 8;
        _enableBackupGates.Top = -2;
        _enableBackupGates.Click += (_, _) => UpdateBackupEnabledState();
        backup.Controls.Add(_enableBackupGates);
        backup.Controls.Add(new Label { Text = "当主游戏网关有", Left = 131, Top = 4, AutoSize = true });
        _disconnectThreshold.Left = 228;
        _disconnectThreshold.Top = 1;
        // Delphi reads this value on OK but wires no change event, so changing
        // only the threshold does not mark the route as modified.
        backup.Controls.Add(_disconnectThreshold);
        backup.Controls.Add(new Label { Text = "个不能连接时，不再分配主游戏网关", Left = 286, Top = 4, AutoSize = true });

        _backupGates.SetBounds(8, 28, 417, 204);
        _backupGates.Columns.Add("编号", 48);
        _backupGates.Columns.Add("网关 IP", 105);
        _backupGates.Columns.Add("连接端口", 77);
        _backupGates.Columns.Add("检测端口", 77);
        _backupGates.Columns.Add("优先级别", 80);
        _backupGates.ItemChecked += (_, _) => { /* Delphi had no OnChecked event; checkbox-only edits did not set FIsChanged. */ };
        _backupGates.DoubleClick += (_, _) => EditSelectedBackupGate();
        _backupGates.KeyDown += BackupGatesKeyDown;
        backup.Controls.Add(_backupGates);
        _addBackup.SetBounds(300, 238, 60, 22);
        _deleteBackup.SetBounds(365, 238, 60, 22);
        _addBackup.Click += (_, _) => AddBackupGate();
        _deleteBackup.Click += (_, _) => DeleteBackupGate();
        backup.Controls.Add(_addBackup);
        backup.Controls.Add(_deleteBackup);

        var cancel = new Button { Text = "取消(&C)", DialogResult = DialogResult.Cancel, Left = 369, Top = 430, Width = 73, Height = 25 };
        var ok = new Button { Text = "确定(&O)", Left = 289, Top = 430, Width = 73, Height = 25 };
        ok.Click += (_, _) => CommitRoute();
        Controls.Add(cancel);
        Controls.Add(ok);
        CancelButton = cancel;
        AcceptButton = ok;
        UpdateBackupEnabledState();
    }

    private void LoadRoute()
    {
        _selectGateIp.Text = _route.SelectGateIP;
        for (int i = 0; i < 8; i++)
        {
            _gameGateIps[i].Text = _route.GameGateIP[i] ?? string.Empty;
            _gameGatePorts[i].Text = _route.GameGatePort[i].ToString(CultureInfo.InvariantCulture);
            _gameGateDbPorts[i].Text = _route.GameGateDBPort[i].ToString(CultureInfo.InvariantCulture);
        }

        _enableBackupGates.Checked = _route.EnabledRunGate2List;
        _disconnectThreshold.Value = Math.Clamp(_route.GameGateDisconnectCount, 1, 8);
        _backupGates.BeginUpdate();
        try
        {
            _backupGates.Items.Clear();
            foreach (var source in _route.RunGate2List)
            {
                var gate = new RunGateInfo
                {
                    Enabled = source.Enabled,
                    IP = source.IP,
                    Port = source.Port,
                    DBPort = source.DBPort,
                    Level = source.Level,
                    LastResponseTick = source.LastResponseTick,
                    IsConnect = unchecked((uint)Environment.TickCount - source.LastResponseTick) <= 3000
                };
                AddListItem(gate);
            }
        }
        finally
        {
            _backupGates.EndUpdate();
        }

        UpdateBackupEnabledState();
        _isChanged = false;
    }

    private void AddListItem(RunGateInfo gate)
    {
        var item = new ListViewItem((_backupGates.Items.Count).ToString(CultureInfo.InvariantCulture)) { Checked = gate.Enabled, Tag = gate };
        item.SubItems.Add(gate.IP);
        item.SubItems.Add(gate.Port.ToString(CultureInfo.InvariantCulture));
        item.SubItems.Add(gate.DBPort.ToString(CultureInfo.InvariantCulture));
        item.SubItems.Add(gate.Level.ToString(CultureInfo.InvariantCulture));
        if (!gate.IsConnect)
            item.ForeColor = Color.Red;
        _backupGates.Items.Add(item);
    }

    private void UpdateBackupEnabledState()
    {
        _disconnectThreshold.Enabled = _enableBackupGates.Checked;
        _backupGates.Enabled = _enableBackupGates.Checked;
        _addBackup.Enabled = _enableBackupGates.Checked;
        _deleteBackup.Enabled = _enableBackupGates.Checked;
    }

    private void AddBackupGate()
    {
        if (_backupGates.Items.Count >= MaximumBackupGates)
        {
            MessageBox.Show(this, "备用网关已达到最大数量,不能再增加！", "提示信息", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        var gate = new RunGateInfo { Enabled = true, IP = string.Empty, Port = 7200, DBPort = 0, Level = 10, IsConnect = true, LastResponseTick = 0 };
        AddListItem(gate);
        var item = _backupGates.Items[^1];
        item.Selected = true;
        item.Focused = true;
        _isChanged = true;
        EditSelectedBackupGate();
    }

    private void DeleteBackupGate()
    {
        if (_backupGates.SelectedItems.Count == 0)
            return;
        int index = _backupGates.SelectedIndices[0];
        _backupGates.Items.RemoveAt(index);
        RenumberBackupGates();
        if (_backupGates.Items.Count > 0)
        {
            int next = Math.Min(index, _backupGates.Items.Count - 1);
            _backupGates.Items[next].Selected = true;
            _backupGates.Items[next].Focused = true;
        }
        _isChanged = true;
    }

    private void RenumberBackupGates()
    {
        for (int i = 0; i < _backupGates.Items.Count; i++)
            _backupGates.Items[i].Text = i.ToString(CultureInfo.InvariantCulture);
    }

    private void BackupGatesKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Control && e.KeyCode == Keys.Insert)
        {
            AddBackupGate();
            e.Handled = true;
        }
        else if (e.Control && e.KeyCode == Keys.Delete)
        {
            DeleteBackupGate();
            e.Handled = true;
        }
    }

    private void EditSelectedBackupGate()
    {
        if (_backupGates.SelectedItems.Count == 0)
            return;
        var item = _backupGates.SelectedItems[0];
        var current = (RunGateInfo)item.Tag!;
        using var editor = new BackupGateEditor(current);
        if (editor.ShowDialog(this) != DialogResult.OK)
            return;
        bool changed = !string.Equals(current.IP, editor.GateIP, StringComparison.OrdinalIgnoreCase)
            || current.Port != editor.GatePort || current.DBPort != editor.GateDbPort || current.Level != editor.GateLevel;
        current.IP = editor.GateIP;
        current.Port = editor.GatePort;
        current.DBPort = editor.GateDbPort;
        current.Level = editor.GateLevel;
        item.SubItems[1].Text = current.IP;
        item.SubItems[2].Text = current.Port.ToString(CultureInfo.InvariantCulture);
        item.SubItems[3].Text = current.DBPort.ToString(CultureInfo.InvariantCulture);
        item.SubItems[4].Text = current.Level.ToString(CultureInfo.InvariantCulture);
        _isChanged |= changed;
    }

    private void CommitRoute()
    {
        string selectIp = _selectGateIp.Text.Trim();
        if (!IsIpAddress(selectIp))
        {
            ShowValidationError("角色网关输入错误！！！", _selectGateIp);
            return;
        }

        string firstGameGateIp = _gameGateIps[0].Text.Trim();
        int firstGameGatePort = ParseInt(_gameGatePorts[0].Text);
        if (!IsIpAddress(firstGameGateIp))
        {
            ShowValidationError("游戏网关一输入错误！！！", _gameGateIps[0]);
            return;
        }
        if (firstGameGatePort <= 0)
        {
            ShowValidationError("游戏网关一输入错误！！！", _gameGatePorts[0]);
            return;
        }

        if (_enableBackupGates.Checked)
        {
            for (int i = 0; i < _backupGates.Items.Count; i++)
            {
                var left = (RunGateInfo)_backupGates.Items[i].Tag!;
                if (!IsIpAddress(left.IP.Trim()))
                {
                    MessageBox.Show(this, "IP输入错误！", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SelectBackupRow(i);
                    EditSelectedBackupGate();
                    return;
                }
                if (left.Port <= 0)
                {
                    MessageBox.Show(this, "端口输入错误！", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    SelectBackupRow(i);
                    EditSelectedBackupGate();
                    return;
                }

                for (int j = i + 1; j < _backupGates.Items.Count; j++)
                {
                    var right = (RunGateInfo)_backupGates.Items[j].Tag!;
                    if (string.Equals(right.IP.Trim(), left.IP.Trim(), StringComparison.OrdinalIgnoreCase)
                        && (right.Port == left.Port || right.DBPort == left.DBPort))
                    {
                        MessageBox.Show(this, $"IP端口输入重复[{i}]", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        SelectBackupRow(j);
                        return;
                    }
                }
            }
        }

        // Match Delphi's incremental writes: an incomplete optional gate ends validation successfully,
        // retaining the configured prefix and any previous values in later array slots.
        _route.SelectGateIP = selectIp;
        _route.GameGateIP[0] = firstGameGateIp;
        _route.GameGatePort[0] = firstGameGatePort;
        _route.GameGateDBPort[0] = ParseInt(_gameGateDbPorts[0].Text.Trim());
        _route.GateCount = 1;
        _route.EnabledRunGate2List = _enableBackupGates.Checked;
        _route.GameGateDisconnectCount = decimal.ToInt32(_disconnectThreshold.Value);

        if (_isChanged)
        {
            _route.RunGate2List.Clear();
            if (_enableBackupGates.Checked)
            {
                foreach (ListViewItem item in _backupGates.Items)
                {
                    var gate = (RunGateInfo)item.Tag!;
                    _route.RunGate2List.Add(new RunGateInfo
                    {
                        Enabled = item.Checked,
                        IP = gate.IP,
                        Port = gate.Port,
                        DBPort = gate.DBPort,
                        Level = gate.Level,
                        LastResponseTick = unchecked((uint)Environment.TickCount)
                    });
                }
            }
            _route.RunGate2List.Sort((a, b) => b.Level.CompareTo(a.Level));
        }

        for (int i = 1; i < 8; i++)
        {
            string ip = _gameGateIps[i].Text.Trim();
            int port = ParseInt(_gameGatePorts[i].Text);

            // The Delphi handler checks the old route IP in slots 6-8; retain that source behavior.
            string ipForValidation = i >= 5 ? _route.GameGateIP[i] : ip;
            if (!IsIpAddress(ipForValidation) || port <= 0)
            {
                DialogResult = DialogResult.OK;
                Close();
                return;
            }

            _route.GameGateIP[i] = ip;
            _route.GameGatePort[i] = port;
            _route.GameGateDBPort[i] = ParseInt(_gameGateDbPorts[i].Text.Trim());
            _route.GateCount = i + 1;
        }

        DialogResult = DialogResult.OK;
        Close();
    }

    private static int ParseInt(string value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : 0;
    /// <summary>Matches Common/HUtil32.IsIPaddr's four TryStrToInt octets and 0..255 bounds.</summary>
    private static bool IsIpAddress(string? value)
    {
        if (string.IsNullOrEmpty(value)) return false;
        string[] fields = value.Split('.');
        return fields.Length == 4 && fields.All(field => TryLegacyInteger(field, out int octet) && octet is >= 0 and <= 255);
    }

    private static bool TryLegacyInteger(string value, out int parsed)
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

    private void ShowValidationError(string message, Control control)
    {
        MessageBox.Show(this, message, "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);
        control.Focus();
    }

    private void SelectBackupRow(int index)
    {
        if (index < 0 || index >= _backupGates.Items.Count)
            return;
        _backupGates.Items[index].Selected = true;
        _backupGates.Items[index].Focused = true;
        _backupGates.EnsureVisible(index);
    }

    private sealed class BackupGateEditor : Form
    {
        private readonly TextBox _ip = new() { MaxLength = 15, Width = 150 };
        private readonly NumericUpDown _port = new() { Minimum = 0, Maximum = ushort.MaxValue, Width = 100 };
        private readonly NumericUpDown _dbPort = new() { Minimum = 0, Maximum = ushort.MaxValue, Width = 100 };
        private readonly NumericUpDown _level = new() { Minimum = 0, Maximum = ushort.MaxValue, Width = 100 };
        public string GateIP => _ip.Text;
        public ushort GatePort => decimal.ToUInt16(_port.Value);
        public ushort GateDbPort => decimal.ToUInt16(_dbPort.Value);
        public int GateLevel => decimal.ToInt32(_level.Value);

        public BackupGateEditor(RunGateInfo gate)
        {
            Text = "备用网关属性";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(300, 184);
            AddField("网关 IP", _ip, 12);
            AddField("连接端口", _port, 43);
            AddField("检测端口", _dbPort, 74);
            AddField("优先级别", _level, 105);
            _ip.Text = gate.IP;
            _port.Value = Math.Clamp(gate.Port, (ushort)0, ushort.MaxValue);
            _dbPort.Value = Math.Clamp(gate.DBPort, (ushort)0, ushort.MaxValue);
            _level.Value = Math.Clamp(gate.Level, 0, ushort.MaxValue);
            var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Left = 124, Top = 146, Width = 75 };
            var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Left = 207, Top = 146, Width = 75 };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void AddField(string label, Control control, int top)
        {
            Controls.Add(new Label { Text = label, Left = 12, Top = top + 4, Width = 84 });
            control.Left = 104;
            control.Top = top;
            Controls.Add(control);
        }
    }
}
