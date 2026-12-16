using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Host boundary for the M2Engine globals used by the original OnlineMsg form.</summary>
public interface IOnlineMessageHost
{
    OnlineMessageRestrictions Restrictions { get; }
    string SystemMessagePrefix { get; }
    Encoding MessageListEncoding { get; }
    void SendBroadcast(string message, OnlineMessageType type);
    void WriteConfigBoolean(string section, string key, bool value);
}

public enum OnlineMessageType { System }

/// <summary>Saved options and current restrictions corresponding to TOnlineMsgControl.</summary>
public sealed class OnlineMessageRestrictions
{
    public bool SaveDisableTrading { get; set; }
    public bool SaveDisableRepair { get; set; }
    public bool SaveDisableBuy { get; set; }
    public bool SaveDisableSell { get; set; }
    public bool SaveDisableSaveToStorage { get; set; }
    public bool SaveDisableGetFromStorage { get; set; }
    public bool SaveDisableDropItem { get; set; }
    public bool SaveDisableUseNpc { get; set; }
    public bool SaveDisableChallenge { get; set; }
    public bool SaveDisableShop { get; set; }

    public bool DisableTrading { get; set; }
    public bool DisableRepair { get; set; }
    public bool DisableBuy { get; set; }
    public bool DisableSell { get; set; }
    public bool DisableSaveToStorage { get; set; }
    public bool DisableGetFromStorage { get; set; }
    public bool DisableDropItem { get; set; }
    public bool DisableUseNpc { get; set; }
    public bool DisableChallenge { get; set; }
    // The Delphi record has no current DisableShop field; only the saved option exists.
}

/// <summary>
/// WinForms port of M2Engine.Forms.OnlineMsg. Save to MsgList.txt and broadcast/config
/// behavior are kept here; engine globals are supplied through <see cref="IOnlineMessageHost"/>.
/// </summary>
public sealed class OnlineMsgForm : Form
{
    private readonly IOnlineMessageHost _host;
    private readonly string _messageListPath;
    private readonly List<string> _messages = new();
    private readonly DataGridView _grid = new();
    private readonly ComboBox _message = new();
    private readonly RichTextBox _history = new();
    private readonly Button _add = new();
    private readonly Button _delete = new();
    private readonly Button _send = new();
    private readonly CheckBox[] _restrictionChecks = new CheckBox[10];
    private readonly CheckBox _autoSend = new();
    private readonly NumericUpDown _interval = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private string _sendMessage = string.Empty;

    private static readonly (string Caption, string Key)[] RestrictionOptions =
    {
        ("禁止交易", "DisableTrading"), ("禁止修理", "DisableRepair"),
        ("禁止购买", "DisableBuy"), ("禁止出售", "DisableSell"),
        ("禁止存入仓库", "DisableSaveToStorage"), ("禁止取出仓库", "DisableGetFromStorage"),
        ("禁止丢弃物品", "DisableDropItem"), ("禁止使用 NPC", "DisableUseNpc"),
        ("禁止挑战", "DisableChallenge"), ("禁止商店", "DisableShop")
    };

    public OnlineMsgForm(IOnlineMessageHost host, string? messageListPath = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _messageListPath = messageListPath ?? Path.Combine(Environment.CurrentDirectory, "MsgList.txt");
        Text = "在线发送消息";
        ClientSize = new System.Drawing.Size(575, 436);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        BuildControls();
        LoadMessageList();
        LoadSavedOptions();
        _history.Clear();
        _timer.Enabled = false;
    }

    /// <summary>Shows the dialog and clears current operation restrictions on every close, as Delphi did.</summary>
    public static DialogResult Show(IWin32Window? owner, IOnlineMessageHost host, string? messageListPath = null)
    {
        using var form = new OnlineMsgForm(host, messageListPath);
        form._timer.Enabled = false;
        try
        {
            return form.ShowDialog(owner);
        }
        finally
        {
            var state = host.Restrictions;
            state.DisableTrading = false;
            state.DisableRepair = false;
            state.DisableBuy = false;
            state.DisableSell = false;
            state.DisableSaveToStorage = false;
            state.DisableGetFromStorage = false;
            state.DisableDropItem = false;
            state.DisableUseNpc = false;
            state.DisableChallenge = false;
        }
    }

    private void BuildControls()
    {
        var tabs = new TabControl { Left = 9, Top = 8, Width = 541, Height = 242, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
        var templatePage = new TabPage("消息模板");
        var historyPage = new TabPage("发送记录");
        _grid.Left = 4; _grid.Top = 5; _grid.Width = 524; _grid.Height = 178;
        _grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _grid.AllowUserToAddRows = false; _grid.AllowUserToDeleteRows = false; _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false; _grid.ColumnHeadersVisible = false; _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        _grid.Click += (_, _) => { if (_grid.CurrentCell is not null && _grid.CurrentCell.ColumnIndex >= 0) _delete.Enabled = true; };
        _grid.CellDoubleClick += (_, e) => SelectTemplate(e.RowIndex);
        var help = new Label { Left = 4, Top = 194, Width = 230, Text = "双击复制文本到发送框中" };
        _add.SetBounds(390, 187, 67, 25); _add.Text = "增加(&A)"; _add.Enabled = false; _add.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        _add.Click += (_, _) => AddTemplate();
        _delete.SetBounds(461, 187, 67, 25); _delete.Text = "删除(&D)"; _delete.Enabled = false; _delete.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        _delete.Click += (_, _) => DeleteTemplate();
        templatePage.Controls.AddRange(new Control[] { _grid, help, _add, _delete });
        _history.SetBounds(4, 5, 524, 205); _history.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
        _history.TextChanged += (_, _) => { if (_history.Lines.Length > 80) _history.Clear(); };
        historyPage.Controls.Add(_history);
        tabs.TabPages.Add(templatePage); tabs.TabPages.Add(historyPage);

        var restrictions = new GroupBox { Left = 8, Top = 259, Width = 568, Height = 63, Text = "操作限制" };
        int[] x = { 9, 125, 241, 357, 473 };
        for (int i = 0; i < RestrictionOptions.Length; i++)
        {
            var check = new CheckBox { Left = x[i / 2], Top = i % 2 == 0 ? 18 : 39, Width = i is 7 or 9 ? 90 : 100, Height = 18, Text = RestrictionOptions[i].Caption };
            _restrictionChecks[i] = check;
            restrictions.Controls.Add(check);
        }

        var control = new GroupBox { Left = 8, Top = 328, Width = 568, Height = 73, Text = "消息控制" };
        _autoSend.SetBounds(9, 20, 160, 20); _autoSend.Text = "开启自动持续发送"; _autoSend.Checked = true;
        var intervalLabel = new Label { Left = 200, Top = 22, Width = 60, Text = "发送间隔：" };
        _interval.SetBounds(256, 18, 73, 22); _interval.Minimum = 1; _interval.Maximum = 999999; _interval.Value = 3;
        var secondLabel = new Label { Left = 330, Top = 22, Width = 24, Text = "秒" };
        var stopLabel = new Label { Left = 363, Top = 22, Width = 196, Text = "自动发送在本窗体关闭后停止", ForeColor = System.Drawing.Color.Red };
        var messageLabel = new Label { Left = 9, Top = 49, Width = 60, Text = "发送消息：" };
        _message.SetBounds(67, 45, 492, 22); _message.DropDownStyle = ComboBoxStyle.Simple;
        _message.TextChanged += (_, _) => UpdateAddButton();
        _message.KeyPress += (_, e) => { if (e.KeyChar == '\r') { SendFromEnter(); e.Handled = true; } };
        control.Controls.AddRange(new Control[] { _autoSend, intervalLabel, _interval, secondLabel, stopLabel, messageLabel, _message });

        _send.SetBounds(501, 406, 75, 25); _send.Text = "发送(&S)"; _send.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
        _send.Click += (_, _) => SendFromButton();
        var footer = new Label { Left = 8, Top = 413, Width = 450, Height = 18, Text = "点击发送操作限制启用，关闭本窗口后以上操作限制将取消！", ForeColor = System.Drawing.Color.Blue };
        Controls.AddRange(new Control[] { tabs, restrictions, control, footer, _send });
        _timer.Enabled = false;
        _timer.Tick += (_, _) => Broadcast(_sendMessage);
    }

    private void LoadMessageList()
    {
        if (File.Exists(_messageListPath))
            _messages.AddRange(File.ReadAllLines(_messageListPath, _host.MessageListEncoding));
        else
            SaveMessageList();
        RefreshGrid();
    }

    private void LoadSavedOptions()
    {
        var state = _host.Restrictions;
        bool[] values = { state.SaveDisableTrading, state.SaveDisableRepair, state.SaveDisableBuy, state.SaveDisableSell,
            state.SaveDisableSaveToStorage, state.SaveDisableGetFromStorage, state.SaveDisableDropItem,
            state.SaveDisableUseNpc, state.SaveDisableChallenge, state.SaveDisableShop };
        for (int i = 0; i < values.Length; i++) _restrictionChecks[i].Checked = values[i];
    }

    private void RefreshGrid()
    {
        _grid.Rows.Clear();
        foreach (var item in _messages) _grid.Rows.Add(item);
    }

    private void SaveMessageList() => File.WriteAllLines(_messageListPath, _messages, _host.MessageListEncoding);

    private void UpdateAddButton()
    {
        if (_message.Items.Count > 20) _message.Items.RemoveAt(19);
        _add.Enabled = Wave9_053_OnlineMessageTrimPolicy.HasContent(_message.Text);
    }

    private void AddTemplate()
    {
        var value = Wave9_053_OnlineMessageTrimPolicy.Trim(_message.Text);
        if (value.Length != 0) _messages.Add(value);
        RefreshGrid();
        _add.Enabled = false;
        SaveMessageList();
    }

    private void DeleteTemplate()
    {
        if (_messages.Count == 1) { _delete.Enabled = false; return; }
        int row = _grid.CurrentCell?.RowIndex ?? _grid.CurrentRow?.Index ?? -1;
        if ((uint)row >= (uint)_messages.Count) return;
        _messages.RemoveAt(row);
        RefreshGrid();
        SaveMessageList();
    }

    private void SelectTemplate(int row)
    {
        if ((uint)row >= (uint)_messages.Count) return;
        _message.Text = _messages[row];
        _message.Focus();
    }

    private void SendFromEnter()
    {
        string text = _message.Text;
        if (Wave9_053_OnlineMessageTrimPolicy.HasContent(text))
        {
            if (_message.Items.Count == 0) _message.Items.Add(text);
            _message.Items.Insert(1, text);
            Broadcast(text);
        }
        if (_message.Items.Count > 0) _message.SelectedIndex = 0;
        _message.Text = string.Empty;
        _add.Enabled = false;
    }

    private void SendFromButton()
    {
        SaveOptions();
        string text = _message.Text;
        if (!Wave9_053_OnlineMessageTrimPolicy.HasContent(text)) return;

        int existing = FindMessageIndex(text);
        if (_message.Items.Count == 0) _message.Items.Add(text);
        else if (existing < 0) _message.Items.Insert(1, text);
        else _message.SelectedIndex = existing;

        var state = _host.Restrictions;
        state.DisableTrading = _restrictionChecks[0].Checked;
        state.DisableRepair = _restrictionChecks[1].Checked;
        state.DisableBuy = _restrictionChecks[2].Checked;
        state.DisableSell = _restrictionChecks[3].Checked;
        state.DisableSaveToStorage = _restrictionChecks[4].Checked;
        state.DisableGetFromStorage = _restrictionChecks[5].Checked;
        state.DisableDropItem = _restrictionChecks[6].Checked;
        state.DisableUseNpc = _restrictionChecks[7].Checked;
        state.DisableChallenge = _restrictionChecks[8].Checked;
        // The source saves DisableShop but has no active boDisableShop field.

        _sendMessage = text;
        Broadcast(_sendMessage);
        if (_autoSend.Checked && _interval.Value > 0)
        {
            _timer.Interval = checked((int)_interval.Value * 1000);
            _timer.Enabled = true;
        }
        else _timer.Enabled = false;
    }

    private void SaveOptions()
    {
        var state = _host.Restrictions;
        Action<bool>[] setters = {
            v => state.SaveDisableTrading = v, v => state.SaveDisableRepair = v,
            v => state.SaveDisableBuy = v, v => state.SaveDisableSell = v,
            v => state.SaveDisableSaveToStorage = v, v => state.SaveDisableGetFromStorage = v,
            v => state.SaveDisableDropItem = v, v => state.SaveDisableUseNpc = v,
            v => state.SaveDisableChallenge = v, v => state.SaveDisableShop = v
        };
        for (int i = 0; i < setters.Length; i++)
        {
            bool value = _restrictionChecks[i].Checked;
            setters[i](value);
            _host.WriteConfigBoolean("OnlineMsgControl", RestrictionOptions[i].Key, value);
        }
    }

    // Delphi's VCL combo-box Items.IndexOf delegates to the native exact-match
    // search, which is case-insensitive. WinForms ObjectCollection.IndexOf is
    // case-sensitive, so preserve the source behavior explicitly.
    private int FindMessageIndex(string text)
    {
        for (int i = 0; i < _message.Items.Count; i++)
        {
            if (_message.Items[i] is string item &&
                string.Equals(item, text, StringComparison.OrdinalIgnoreCase))
                return i;
        }
        return -1;
    }

    private void Broadcast(string message)
    {
        _host.SendBroadcast(message, OnlineMessageType.System);
        _history.AppendText(_host.SystemMessagePrefix + message + Environment.NewLine);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
