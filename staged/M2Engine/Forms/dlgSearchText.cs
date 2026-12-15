// C# migration of the SynEdit SearchReplaceDemo search dialog.
// Original source: dlgSearchText.pas (MPL 1.1 / GPL-2.0-or-later).
using System.Collections;
using System.Drawing;
using System.Windows.Forms;

#pragma warning disable WFO1000 // Public properties intentionally expose the legacy dialog API.
namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>State returned by the search dialog; the editor performs the actual search.</summary>
public sealed record TextSearchOptions(
    string SearchText,
    bool SearchBackwards,
    bool SearchCaseSensitive,
    bool SearchFromCursor,
    bool SearchInSelectionOnly,
    bool SearchWholeWords,
    bool SearchRegularExpression,
    string SearchTextHistory);

/// <summary>Modal UI boundary for editors that need to replace the WinForms host in tests.</summary>
public interface ITextSearchDialogHost
{
    /// <summary>Returns the chosen options, or null when the user cancels.</summary>
    TextSearchOptions? ShowModal(IWin32Window? owner, TextSearchOptions initialOptions, string history);
}

/// <summary>WinForms host for the legacy text-search dialog.</summary>
public sealed class WinFormsTextSearchDialogHost : ITextSearchDialogHost
{
    public TextSearchOptions? ShowModal(IWin32Window? owner, TextSearchOptions initialOptions, string history)
    {
        using var dialog = new TextSearchDialog
        {
            SearchText = initialOptions.SearchText,
            SearchBackwards = initialOptions.SearchBackwards,
            SearchCaseSensitive = initialOptions.SearchCaseSensitive,
            SearchFromCursor = initialOptions.SearchFromCursor,
            SearchInSelectionOnly = initialOptions.SearchInSelectionOnly,
            SearchWholeWords = initialOptions.SearchWholeWords,
            SearchRegularExpression = initialOptions.SearchRegularExpression,
            SearchTextHistory = history
        };

        DialogResult result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        return result == DialogResult.OK ? dialog.GetOptions() : null;
    }
}

/// <summary>
/// WinForms replacement for Delphi TTextSearchDialog. It stores search options and MRU
/// history only; the calling editor remains responsible for executing the search.
/// </summary>
public sealed class TextSearchDialog : Form
{
    private readonly ComboBox _searchText = new() { DropDownStyle = ComboBoxStyle.DropDown };
    private readonly CheckBox _caseSensitive = new() { Text = "区分大小写", AutoSize = false };
    private readonly CheckBox _wholeWords = new() { Text = "全字符匹配", AutoSize = false };
    private readonly CheckBox _fromCursor = new() { Text = "从光标处开始搜索", AutoSize = false };
    private readonly CheckBox _selectedOnly = new() { Text = "在选中文本中搜索", AutoSize = false };
    private readonly CheckBox _regularExpression = new() { Text = "正则表达式", AutoSize = false };
    private readonly RadioButton _forward = new() { Text = "正向搜索", AutoSize = false, Checked = true };
    private readonly RadioButton _backward = new() { Text = "反向搜索", AutoSize = false };
    private readonly Button _ok = new() { Text = "确认", DialogResult = DialogResult.OK };
    private readonly Button _cancel = new() { Text = "取消", DialogResult = DialogResult.Cancel };

    public TextSearchDialog()
    {
        Text = "搜索文本";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(333, 182);
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        AddLabel("搜索目标文本：", 10, 15, 84, 12);
        _searchText.SetBounds(94, 11, 228, 20);
        _searchText.TabIndex = 0;
        Controls.Add(_searchText);

        var options = new GroupBox { Text = "搜索选项", Bounds = new Rectangle(10, 43, 154, 127), TabIndex = 1 };
        AddOption(options, _caseSensitive, 17, 133, 17, 0);
        AddOption(options, _wholeWords, 39, 133, 17, 1);
        AddOption(options, _fromCursor, 61, 133, 17, 2);
        AddOption(options, _selectedOnly, 83, 133, 17, 3);
        AddOption(options, _regularExpression, 104, 133, 17, 4);
        Controls.Add(options);

        var direction = new GroupBox { Text = "搜索方向", Bounds = new Rectangle(171, 43, 151, 65), TabIndex = 2 };
        _forward.SetBounds(8, 19, 133, 17);
        _forward.TabIndex = 0;
        _backward.SetBounds(8, 40, 133, 17);
        _backward.TabIndex = 1;
        direction.Controls.Add(_forward);
        direction.Controls.Add(_backward);
        Controls.Add(direction);

        _ok.SetBounds(174, 147, 70, 23);
        _ok.TabIndex = 3;
        _cancel.SetBounds(249, 147, 70, 23);
        _cancel.TabIndex = 4;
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

    public bool SearchBackwards
    {
        get => _backward.Checked;
        set { _backward.Checked = value; _forward.Checked = !value; }
    }

    public bool SearchCaseSensitive { get => _caseSensitive.Checked; set => _caseSensitive.Checked = value; }
    public bool SearchFromCursor { get => _fromCursor.Checked; set => _fromCursor.Checked = value; }
    public bool SearchInSelectionOnly { get => _selectedOnly.Checked; set => _selectedOnly.Checked = value; }
    public bool SearchWholeWords { get => _wholeWords.Checked; set => _wholeWords.Checked = value; }
    public bool SearchRegularExpression { get => _regularExpression.Checked; set => _regularExpression.Checked = value; }

    /// <summary>Matches Delphi's getter: CRLF-join at most the first ten combo items.</summary>
    public string SearchTextHistory
    {
        get => GetHistoryText(_searchText.Items);
        set => SetHistoryText(_searchText.Items, value);
    }

    public ComboBox.ObjectCollection SearchHistoryItems => _searchText.Items;

    public TextSearchOptions GetOptions() => new(
        SearchText,
        SearchBackwards,
        SearchCaseSensitive,
        SearchFromCursor,
        SearchInSelectionOnly,
        SearchWholeWords,
        SearchRegularExpression,
        SearchTextHistory);

    /// <summary>Pure helper mirroring GetSearchTextHistory, including the ten-item limit.</summary>
    public static string GetHistoryText(IList items)
    {
        ArgumentNullException.ThrowIfNull(items);
        int count = Math.Min(items.Count, 10);
        var lines = new string[count];
        for (int i = 0; i < count; i++) lines[i] = items[i]?.ToString() ?? string.Empty;
        return string.Join("\r\n", lines);
    }

    /// <summary>Matches assigning TStrings.Text: split CR/LF and ignore a final delimiter.</summary>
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

    /// <summary>Matches FormCloseQuery: on mrOK move the first exact match to the front.</summary>
    public static void PromoteHistory(IList items, string? value)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (string.IsNullOrEmpty(value)) return;
        int index = items.IndexOf(value);
        if (index >= 0) items.RemoveAt(index);
        items.Insert(0, value);
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult == DialogResult.OK)
            PromoteHistory(_searchText.Items, _searchText.Text);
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
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        });
    }

    private static void AddOption(GroupBox parent, CheckBox check, int top, int width, int height, int tabIndex)
    {
        check.SetBounds(8, top, width, height);
        check.TabIndex = tabIndex;
        parent.Controls.Add(check);
    }
}
