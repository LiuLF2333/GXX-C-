// Port of the SynEdit SearchReplaceDemo dialog (dlgSearchText/dlgReplaceText.pas).
// Original source is MPL 1.1 / GPL-2.0-or-later; retain the original notice with this port.
using System.Drawing;
using System.Collections;
using System.Windows.Forms;

#pragma warning disable WFO1000 // Public properties expose the legacy dialog API, not designer-serialized control properties.
namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// WinForms replacement for TTextReplaceDialog. This unit defines dialog state and
/// recent-text behavior; the actual editor find/replace operation is performed by the caller.
/// </summary>
public sealed class TextReplaceDialog : Form
{
    private readonly ComboBox _searchText = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly ComboBox _replaceText = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly CheckBox _caseSensitive = new() { Text = "区分大小写", AutoSize = true };
    private readonly CheckBox _wholeWords = new() { Text = "全字符匹配", AutoSize = true };
    private readonly CheckBox _fromCursor = new() { Text = "从光标处开始搜索", AutoSize = true };
    private readonly CheckBox _selectedOnly = new() { Text = "在选中文本中搜索", AutoSize = true };
    private readonly CheckBox _regularExpression = new() { Text = "正则表达式", AutoSize = true };
    private readonly RadioButton _forward = new() { Text = "正向搜索", AutoSize = true, Checked = true };
    private readonly RadioButton _backward = new() { Text = "反向搜索", AutoSize = true };
    private readonly Button _ok = new() { Text = "确认", DialogResult = DialogResult.OK };
    private readonly Button _cancel = new() { Text = "取消", DialogResult = DialogResult.Cancel };

    public TextReplaceDialog()
    {
        Text = "替换文本";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(333, 212);
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        // dlgReplaceText.dfm overrides the inherited search-dialog positions.
        AddLabel("搜索目标文本：", 10, 17, 84, 12);
        _searchText.SetBounds(94, 13, 228, 20);
        Controls.Add(_searchText);
        AddLabel("替换为：", 46, 43, 48, 12);
        _replaceText.SetBounds(94, 39, 228, 20);
        Controls.Add(_replaceText);

        var options = new GroupBox { Text = "搜索选项", Bounds = new Rectangle(10, 72, 154, 127) };
        AddOption(options, _caseSensitive, 17);
        AddOption(options, _wholeWords, 39);
        AddOption(options, _fromCursor, 61);
        AddOption(options, _selectedOnly, 83);
        AddOption(options, _regularExpression, 104);
        Controls.Add(options);

        var direction = new GroupBox { Text = "搜索方向", Bounds = new Rectangle(171, 72, 151, 65) };
        _forward.Location = new Point(8, 19);
        _backward.Location = new Point(8, 40);
        direction.Controls.Add(_forward);
        direction.Controls.Add(_backward);
        Controls.Add(direction);

        _ok.SetBounds(174, 176, 70, 23);
        _ok.Enabled = true;
        _cancel.SetBounds(249, 176, 70, 23);
        Controls.Add(_ok);
        Controls.Add(_cancel);
        AcceptButton = _ok;
        CancelButton = _cancel;
        FormClosing += OnFormClosing;
    }

    public string SearchText
    {
        get => _searchText.Text;
        set => _searchText.Text = value ?? string.Empty;
    }

    public string ReplaceText
    {
        get => _replaceText.Text;
        set => _replaceText.Text = value ?? string.Empty;
    }

    public bool SearchBackwards
    {
        get => _backward.Checked;
        set { _backward.Checked = value; _forward.Checked = !value; }
    }

    public bool SearchCaseSensitive { get => _caseSensitive.Checked; set => _caseSensitive.Checked = value; }
    public bool SearchWholeWords { get => _wholeWords.Checked; set => _wholeWords.Checked = value; }
    public bool SearchFromCursor { get => _fromCursor.Checked; set => _fromCursor.Checked = value; }
    public bool SearchInSelectionOnly { get => _selectedOnly.Checked; set => _selectedOnly.Checked = value; }
    public bool SearchRegularExpression { get => _regularExpression.Checked; set => _regularExpression.Checked = value; }

    /// <summary>History joined by Delphi's TStrings.Text line delimiter, limited to first 10 entries.</summary>
    public string SearchTextHistory
    {
        get => GetHistoryText(_searchText.Items);
        set => SetHistoryText(_searchText.Items, value);
    }

    /// <summary>History joined by Delphi's TStrings.Text line delimiter, limited to first 10 entries.</summary>
    public string ReplaceTextHistory
    {
        get => GetHistoryText(_replaceText.Items);
        set => SetHistoryText(_replaceText.Items, value);
    }

    public ComboBox.ObjectCollection SearchHistoryItems => _searchText.Items;
    public ComboBox.ObjectCollection ReplaceHistoryItems => _replaceText.Items;

    /// <summary>Pure helper used by tests and callers that persist the combo history.</summary>
    public static string GetHistoryText(IList items)
    {
        ArgumentNullException.ThrowIfNull(items);
        int count = Math.Min(items.Count, 10);
        var lines = new string[count];
        for (int i = 0; i < count; i++) lines[i] = items[i]?.ToString() ?? string.Empty;
        return string.Join("\r\n", lines);
    }

    /// <summary>Matches Delphi TStrings.Text assignment: split CR/LF lines and ignore the final delimiter.</summary>
    public static void SetHistoryText(IList items, string? value)
    {
        ArgumentNullException.ThrowIfNull(items);
        items.Clear();
        if (string.IsNullOrEmpty(value)) return;

        int start = 0;
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] is not ('\r' or '\n')) continue;
            items.Add(value[start..i]);
            if (value[i] == '\r' && i + 1 < value.Length && value[i + 1] == '\n') i++;
            start = i + 1;
        }

        if (start < value.Length) items.Add(value[start..]);
    }

    /// <summary>Call this after a successful Replace All/Replace operation to record MRU values.</summary>
    public void RecordAcceptedValues()
    {
        if (DialogResult != DialogResult.OK) return;
        PromoteHistory(_searchText.Items, _searchText.Text);
        PromoteHistory(_replaceText.Items, _replaceText.Text);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK)
        {
            PromoteHistory(_searchText.Items, _searchText.Text);
            PromoteHistory(_replaceText.Items, _replaceText.Text);
        }
    }

    public static void PromoteHistory(IList items, string value)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (value.Length == 0) return;
        // Delphi Items.IndexOf is exact string matching; remove only its first matching item.
        int index = items.IndexOf(value);
        if (index >= 0) items.RemoveAt(index);
        items.Insert(0, value);
    }

    private void AddLabel(string text, int left, int top, int width, int height)
    {
        Controls.Add(new Label
        {
            Text = text,
            Left = left,
            Top = top,
            Width = width,
            Height = height,
            TextAlign = ContentAlignment.MiddleLeft
        });
    }

    private static void AddOption(Control parent, CheckBox check, int top)
    {
        check.Location = new Point(8, top);
        parent.Controls.Add(check);
    }
}
