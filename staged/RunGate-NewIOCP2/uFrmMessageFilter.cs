using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Values of GateShare.TFilterSayMsgMode; ordinals are persisted in the INI file.</summary>
public enum FilterSayMessageMode
{
    AllBlock = 0,
    SelfBlock = 1,
    CloseConnection = 2,
    DiscardMessage = 3,
    WarnAndDiscard = 4
}

/// <summary>
/// Host boundary for GateShare state. Word-list snapshots and replacement must use
/// the same lock as message filtering; SaveWordFilterList persists WordFilter.txt.
/// SaveSettings writes the four values under GateClass in the gateway INI.
/// </summary>
public interface IMessageFilterHost
{
    IReadOnlyList<string> GetWordFilterSnapshot();
    void ReplaceAndSaveWordFilterList(IReadOnlyList<string> words);

    bool FilterSayMessageEnabled { get; set; }
    FilterSayMessageMode FilterSayMessageMode { get; set; }
    string WarningMessage { get; set; }
    bool FilterSayTriggerScript { get; set; }
    void SaveSettings();
}

/// <summary>Pure helpers retaining the DFM Tag ordinals and list selection rules.</summary>
public static class MessageFilterRules
{
    public static bool TryGetMode(int tag, out FilterSayMessageMode mode)
    {
        if (Enum.IsDefined(typeof(FilterSayMessageMode), tag))
        {
            mode = (FilterSayMessageMode)tag;
            return true;
        }

        mode = default;
        return false;
    }

    public static int SelectionAfterDelete(int deletedIndex, int itemCountAfterDelete)
    {
        if (deletedIndex >= itemCountAfterDelete) return deletedIndex - 1;
        return deletedIndex;
    }

    public static bool IsValidWord(string? text) => !string.IsNullOrEmpty(text);
}

/// <summary>WinForms port of uFrmMessageFilter.pas and its 427x249 DFM dialog.</summary>
public sealed class TFrmMessageFilter : Form
{
    private readonly IMessageFilterHost _host;
    private readonly ListBox _filterWords;
    private readonly Button _add;
    private readonly Button _delete;
    private readonly Button _edit;
    private readonly Button _ok;
    private readonly CheckBox _filterEnabled;
    private readonly RadioButton[] _modes;
    private readonly CheckBox _triggerScript;
    private readonly TextBox _warningMessage;

    public TFrmMessageFilter(IMessageFilterHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "消息文字过滤设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ControlBox = true;
        MinimizeBox = true;
        MaximizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(427, 249);
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);
        StartPosition = FormStartPosition.CenterParent;

        Controls.Add(new Label { Text = "过滤文本:", Location = new Point(8, 8), AutoSize = true });
        _filterWords = new ListBox { Name = "lstFilterText", Location = new Point(8, 24), Size = new Size(153, 217), IntegralHeight = false };
        _filterWords.SelectedIndexChanged += (_, _) => OnWordSelectionChanged();
        _filterWords.DoubleClick += (_, _) => EditSelectedWord();
        Controls.Add(_filterWords);

        _add = AddButton("增加(&A)", "btnAdd", new Point(168, 216), AddWord);
        _delete = AddButton("删除(&D)", "btnDel", new Point(232, 216), DeleteSelectedWord);
        _ok = AddButton("确定(&O)", "btnOK", new Point(360, 216), SaveAndClose);
        _edit = AddButton("修改(&M)", "btnEdit", new Point(296, 216), EditSelectedWord);

        var options = new GroupBox { Text = "过滤选项", Location = new Point(168, 19), Size = new Size(251, 192) };
        _filterEnabled = new CheckBox { Name = "chkFilterSayMsg", Text = "开启文字过滤", Location = new Point(8, 17), Size = new Size(140, 17), AutoSize = false };
        _filterEnabled.CheckedChanged += (_, _) => OnFilterEnabledChanged();
        options.Controls.Add(_filterEnabled);

        string[] captions =
        {
            "整句使用警告文本替换",
            "特征字用警告文本替换",
            "发现过滤文字掉线处理",
            "发现过滤文字丢包处理",
            "发现过滤文字警告处理"
        };
        _modes = new RadioButton[captions.Length];
        int[] modeTop = { 37, 57, 78, 98, 118 };
        for (int i = 0; i < captions.Length; i++)
        {
            var radio = new RadioButton
            {
                Name = $"filterMode{i}",
                Text = captions[i],
                Tag = i,
                Location = new Point(16, modeTop[i]),
                Size = new Size(145, 17),
                AutoSize = false
            };
            radio.CheckedChanged += (_, _) =>
            {
                if (radio.Checked && MessageFilterRules.TryGetMode((int)radio.Tag!, out FilterSayMessageMode mode))
                    _host.FilterSayMessageMode = mode;
            };
            _modes[i] = radio;
            options.Controls.Add(radio);
        }

        _triggerScript = new CheckBox
        {
            Name = "chkFilterSayTriggerScript",
            Text = "触发脚本 [@RungateMsgFilter]",
            Location = new Point(17, 141),
            Size = new Size(220, 17),
            AutoSize = false
        };
        _triggerScript.CheckedChanged += (_, _) => _host.FilterSayTriggerScript = _triggerScript.Checked;
        options.Controls.Add(_triggerScript);

        options.Controls.Add(new Label { Text = "警告内容:", Location = new Point(18, 168), AutoSize = true });
        _warningMessage = new TextBox { Name = "edtWarnSayMsg", Location = new Point(72, 164), Size = new Size(171, 20) };
        _warningMessage.TextChanged += (_, _) => _host.WarningMessage = _warningMessage.Text;
        options.Controls.Add(_warningMessage);
        Controls.Add(options);

        LoadInitialState();
        AcceptButton = _ok;
        CancelButton = null;
    }

    public static bool ShowMessageFilter(Form mainForm, IMessageFilterHost host)
    {
        ArgumentNullException.ThrowIfNull(mainForm);
        using var form = new TFrmMessageFilter(host);
        // The Delphi helper centers on the main form using outer window bounds.
        form.StartPosition = FormStartPosition.Manual;
        form.Left = mainForm.Left + (mainForm.Width - form.Width) / 2;
        form.Top = mainForm.Top + (mainForm.Height - form.Height) / 2;
        return form.ShowDialog(mainForm) == DialogResult.OK;
    }

    private Button AddButton(string text, string name, Point location, EventHandler click)
    {
        var button = new Button { Name = name, Text = text, Location = location, Size = new Size(59, 25) };
        button.Click += click;
        Controls.Add(button);
        return button;
    }

    private void LoadInitialState()
    {
        IReadOnlyList<string> snapshot = _host.GetWordFilterSnapshot();
        _filterWords.BeginUpdate();
        try
        {
            _filterWords.Items.Clear();
            foreach (string word in snapshot) _filterWords.Items.Add(word);
        }
        finally { _filterWords.EndUpdate(); }

        _delete.Enabled = false;
        _edit.Enabled = false;
        _filterEnabled.Checked = _host.FilterSayMessageEnabled;
        if (Enum.IsDefined(typeof(FilterSayMessageMode), _host.FilterSayMessageMode))
            _modes[(int)_host.FilterSayMessageMode].Checked = true;
        OnFilterEnabledChanged();
        _warningMessage.Text = _host.WarningMessage;
        _triggerScript.Checked = _host.FilterSayTriggerScript;
    }

    private void OnWordSelectionChanged()
    {
        int index = _filterWords.SelectedIndex;
        if (index >= 0 && index < _filterWords.Items.Count)
        {
            _delete.Enabled = true;
            _edit.Enabled = true;
        }
    }

    private void OnFilterEnabledChanged()
    {
        _host.FilterSayMessageEnabled = _filterEnabled.Checked;
        _edit.Enabled = false;
        _delete.Enabled = false;
        _ok.Enabled = true;
        _filterWords.Enabled = _filterEnabled.Checked;
        foreach (RadioButton mode in _modes) mode.Enabled = _filterEnabled.Checked;
        _warningMessage.Enabled = _filterEnabled.Checked;
        _add.Enabled = _filterEnabled.Checked;
    }

    private void AddWord(object? sender, EventArgs e)
    {
        if (!PromptForWord("", out string word)) return;
        if (!MessageFilterRules.IsValidWord(word))
        {
            ShowInvalidWordMessage();
            return;
        }
        _filterWords.Items.Add(word);
    }

    private void EditSelectedWord(object? sender = null, EventArgs? e = null)
    {
        int index = _filterWords.SelectedIndex;
        string word = string.Empty;
        if (index >= 0 && index < _filterWords.Items.Count)
        {
            word = Convert.ToString(_filterWords.Items[index]) ?? string.Empty;
            if (!PromptForWord(word, out word)) return;
        }

        // The Delphi local managed string defaults to empty when there is no selection.
        if (!MessageFilterRules.IsValidWord(word))
        {
            ShowInvalidWordMessage();
            return;
        }
        _filterWords.Items[index] = word;
    }

    private void DeleteSelectedWord(object? sender, EventArgs e)
    {
        int index = _filterWords.SelectedIndex;
        if (index >= 0 && index < _filterWords.Items.Count) _filterWords.Items.RemoveAt(index);
        int nextIndex = MessageFilterRules.SelectionAfterDelete(index, _filterWords.Items.Count);
        _filterWords.SelectedIndex = nextIndex >= 0 && nextIndex < _filterWords.Items.Count ? nextIndex : -1;
        if (_filterWords.SelectedIndex < 0)
        {
            _delete.Enabled = false;
            _edit.Enabled = false;
        }
    }

    private void SaveAndClose(object? sender, EventArgs e)
    {
        string[] words = _filterWords.Items.Cast<object>().Select(item => Convert.ToString(item) ?? string.Empty).ToArray();
        _host.ReplaceAndSaveWordFilterList(words);
        _host.SaveSettings();
        DialogResult = DialogResult.OK;
        Close();
    }

    private static void ShowInvalidWordMessage() => MessageBox.Show(
        "请输入正确的文本！！！", "错误信息", MessageBoxButtons.OK, MessageBoxIcon.Error);

    private bool PromptForWord(string initialValue, out string value)
    {
        using var prompt = new InputTextDialog("增加过滤文字", "请输入新的文字:", initialValue);
        if (prompt.ShowDialog(this) == DialogResult.OK)
        {
            value = prompt.Value;
            return true;
        }

        value = initialValue;
        return false;
    }

    private sealed class InputTextDialog : Form
    {
        private readonly TextBox _text;
        public string Value => _text.Text;

        public InputTextDialog(string caption, string prompt, string initialValue)
        {
            Text = caption;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(350, 94);
            Controls.Add(new Label { Text = prompt, Location = new Point(8, 10), AutoSize = true });
            _text = new TextBox { Text = initialValue, Location = new Point(8, 32), Width = 334 };
            Controls.Add(_text);
            var ok = new Button { Text = "确定", DialogResult = DialogResult.OK, Location = new Point(182, 62), Size = new Size(75, 25) };
            var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new Point(267, 62), Size = new Size(75, 25) };
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
            Shown += (_, _) => { _text.Focus(); _text.SelectAll(); };
        }
    }
}
