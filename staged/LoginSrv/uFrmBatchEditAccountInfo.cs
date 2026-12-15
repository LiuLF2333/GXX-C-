using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using System.Windows.Forms.VisualStyles;
using GameOfGeeM2.CSharp.LoginSrv.RecoveredSlices;

namespace GameOfGeeM2.CSharp.LoginSrv;

public sealed record BatchAccountRecord(string AccountName, int EnabledFlag);

/// <summary>Mutable equivalent of one VirtualStringTree node's 14-byte short-string payload.</summary>
public sealed class BatchAccountNode
{
    internal BatchAccountNode(string name) => AccountName = name;
    public string AccountName { get; }
    public bool Checked { get; set; }
    public bool Visible { get; internal set; } = true;
    // Delphi's BeforeItemErase uses Node.Index, which is the node's position in
    // the underlying tree even when earlier nodes are filtered from view.
    internal int TreeIndex { get; set; }
}

/// <summary>Account database, old ANSI file reading, and VCL message boundary.</summary>
public interface IBatchEditAccountHost
{
    IReadOnlyList<BatchAccountRecord> GetAllAccounts();
    bool SetAccountsEnabled(IReadOnlyList<string> accountNames, bool enabled);
    IReadOnlyList<string> ReadAccountFile(string path);
    Encoding AccountNameEncoding => BatchAccountEncoding.Current;
    void ShowMessage(string message, IWin32Window owner);
}

internal static class BatchAccountEncoding
{
    static BatchAccountEncoding() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    public static Encoding Current => Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
}

/// <summary>WinForms port of LoginSrv/uFrmBatchEditAccountInfo.pas and its DFM.</summary>
public sealed class TFrmBatchEditAccountInfo : Form
{
    private readonly IBatchEditAccountHost _host;
    private readonly List<BatchAccountNode> _enabled = new();
    private readonly List<BatchAccountNode> _disabled = new();
    private readonly CheckedListBox _enabledTree = CreateAccountList();
    private readonly CheckedListBox _disabledTree = CreateAccountList();
    private readonly TextBox _enabledFilter = new() { Left = 68, Top = 3, Width = 130, Height = 21, TabIndex = 2 };
    private readonly TextBox _disabledFilter = new() { Left = 67, Top = 3, Width = 190, Height = 21, TabIndex = 1 };
    private readonly Button _disableButton = new() { Left = 255, Top = 2, Width = 51, Height = 24, Text = "禁用", TabIndex = 0 };
    private readonly Button _enableButton = new() { Left = 264, Top = 2, Width = 58, Height = 24, Text = "解禁", TabIndex = 0 };
    private readonly Button _importButton = new() { Left = 198, Top = 2, Width = 51, Height = 24, Text = "导入", TabIndex = 1 };
    private readonly OpenFileDialog _openDialog = new()
    {
        Filter = "文本文件(*.txt; *.ini)|*.txt;*.ini",
        Title = "导入待禁用的帐户文件"
    };
    public TFrmBatchEditAccountInfo(IBatchEditAccountHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeSourceLayout();
        LoadAccounts();

        _enabledFilter.TextChanged += (_, _) => ApplyFilter(_enabled, _enabledTree, _enabledFilter.Text);
        _disabledFilter.TextChanged += (_, _) => ApplyFilter(_disabled, _disabledTree, _disabledFilter.Text);
        _enabledTree.ItemCheck += (_, e) => UpdateCheckState(_enabledTree, e.Index, e.NewValue);
        _disabledTree.ItemCheck += (_, e) => UpdateCheckState(_disabledTree, e.Index, e.NewValue);
        _enabledTree.DrawItem += DrawAccountRow;
        _disabledTree.DrawItem += DrawAccountRow;
        _disableButton.Click += (_, _) => DisableCheckedAccounts();
        _enableButton.Click += (_, _) => EnableCheckedAccounts();
        _importButton.Click += (_, _) => ImportFromFile();
    }

    public IReadOnlyList<BatchAccountNode> EnabledNodes => _enabled;
    public IReadOnlyList<BatchAccountNode> DisabledNodes => _disabled;
    public CheckedListBox EnabledAccountList => _enabledTree;
    public CheckedListBox DisabledAccountList => _disabledTree;
    public TextBox EnabledAccountFilter => _enabledFilter;
    public TextBox DisabledAccountFilter => _disabledFilter;
    public Button DisableButton => _disableButton;
    public Button EnableButton => _enableButton;
    public Button ImportButton => _importButton;

    public static DialogResult ShowBatchEdit(IBatchEditAccountHost host, IWin32Window? owner = null)
    {
        using var form = new TFrmBatchEditAccountInfo(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    /// <summary>
    /// Matches btn2Click. Delphi's TStringList.IndexOf result is tested with &gt; 0, so a name
    /// present only on the first imported line is intentionally not selected. Matching follows
    /// TStringList's default case-insensitive comparison. All original nodes are made visible.
    /// </summary>
    public int ImportAccounts(IEnumerable<string> importedNames)
    {
        ArgumentNullException.ThrowIfNull(importedNames);
        string[] names = importedNames.ToArray();
        int selected = 0;
        foreach (BatchAccountNode node in _enabled)
        {
            node.Visible = true;
            int index = Wave9_036_BatchAccountImportIndexPolicy.IndexOf(
                names, node.AccountName, CultureInfo.CurrentCulture.CompareInfo);
            node.Checked = Wave9_036_BatchAccountImportIndexPolicy.ShouldSelectImportMatch(index);
            if (node.Checked) selected++;
        }
        RefreshList(_enabled, _enabledTree);
        _host.ShowMessage("已成功导入并选中" + selected + "个帐户", this);
        return selected;
    }

    /// <summary>Search is case-sensitive substring filtering, matching Delphi Pos().</summary>
    public void FilterEnabledAccounts(string? text)
    {
        _enabledFilter.Text = text ?? string.Empty;
        ApplyFilter(_enabled, _enabledTree, _enabledFilter.Text);
    }

    public void FilterDisabledAccounts(string? text)
    {
        _disabledFilter.Text = text ?? string.Empty;
        ApplyFilter(_disabled, _disabledTree, _disabledFilter.Text);
    }

    public bool DisableCheckedAccounts() => MoveCheckedAccounts(_enabled, _enabledTree, _disabled, _disabledTree, false);
    public bool EnableCheckedAccounts() => MoveCheckedAccounts(_disabled, _disabledTree, _enabled, _enabledTree, true);

    public static string TruncateShortString14(string accountName, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(accountName);
        ArgumentNullException.ThrowIfNull(encoding);
        int chars = 0;
        int bytes = 0;
        while (chars < accountName.Length)
        {
            int charsForRune = char.IsHighSurrogate(accountName[chars]) && chars + 1 < accountName.Length && char.IsLowSurrogate(accountName[chars + 1]) ? 2 : 1;
            int runeBytes = encoding.GetByteCount(accountName.AsSpan(chars, charsForRune));
            if (bytes + runeBytes > 14) break;
            chars += charsForRune;
            bytes += runeBytes;
        }
        return accountName[..chars];
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _openDialog.Dispose();
        base.Dispose(disposing);
    }

    private void LoadAccounts()
    {
        foreach (BatchAccountRecord account in _host.GetAllAccounts())
        {
            var node = new BatchAccountNode(TruncateShortString14(account.AccountName, _host.AccountNameEncoding));
            // AccountDB.GetAllAccount stores Integer(Enabled) in TStringList.Objects; zero means enabled.
            (account.EnabledFlag == 0 ? _enabled : _disabled).Add(node);
        }
        RefreshList(_enabled, _enabledTree);
        RefreshList(_disabled, _disabledTree);
    }

    private void ImportFromFile()
    {
        if (_openDialog.ShowDialog(this) != DialogResult.OK) return;
        ImportAccounts(_host.ReadAccountFile(_openDialog.FileName));
    }

    private bool MoveCheckedAccounts(List<BatchAccountNode> source, CheckedListBox sourceControl,
        List<BatchAccountNode> destination, CheckedListBox destinationControl, bool enabled)
    {
        // Snapshot nodes in underlying tree order, not merely the currently filtered view.
        BatchAccountNode[] selectedNodes = source.Where(node => node.Checked).ToArray();
        if (selectedNodes.Length == 0) return false;

        string[] names = selectedNodes.Select(node => node.AccountName).ToArray();
        if (!_host.SetAccountsEnabled(names, enabled)) return false;

        foreach (BatchAccountNode node in selectedNodes)
        {
            source.Remove(node);
            node.Checked = false;
            node.Visible = true;
            destination.Add(node);
        }
        RefreshList(source, sourceControl);
        RefreshList(destination, destinationControl);
        _host.ShowMessage((enabled ? "已成功解禁" : "已成功禁用") + selectedNodes.Length + "个帐户", this);
        return true;
    }

    private static void UpdateCheckState(CheckedListBox control, int index, CheckState state)
    {
        if (index < 0 || index >= control.Items.Count || control.Items[index] is not BatchAccountNode node) return;
        node.Checked = state != CheckState.Unchecked;
    }

    private static void ApplyFilter(List<BatchAccountNode> nodes, CheckedListBox control, string filter)
    {
        foreach (BatchAccountNode node in nodes)
            node.Visible = filter.Length == 0 || node.AccountName.IndexOf(filter, StringComparison.Ordinal) >= 0;
        RefreshList(nodes, control);
    }

    private static void RefreshList(List<BatchAccountNode> nodes, CheckedListBox control)
    {
        for (int index = 0; index < nodes.Count; index++)
            nodes[index].TreeIndex = index;

        bool redrawWasEnabled = control.IsHandleCreated;
        if (redrawWasEnabled) control.BeginUpdate();
        control.Items.Clear();
        foreach (BatchAccountNode node in nodes.Where(item => item.Visible))
        {
            int index = control.Items.Add(node);
            if (node.Checked) control.SetItemChecked(index, true);
        }
        if (redrawWasEnabled) control.EndUpdate();
        control.Invalidate();
    }

    private static CheckedListBox CreateAccountList() => new()
    {
        Left = 3, Top = 36, Width = 308, Height = 492,
        CheckOnClick = true, IntegralHeight = false,
        DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 22,
        HorizontalScrollbar = true
    };

    internal static bool UsesAlternateRowColor(BatchAccountNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return (node.TreeIndex & 1) != 0;
    }

    private static void DrawAccountRow(object? sender, DrawItemEventArgs e)
    {
        if (sender is not CheckedListBox list || e.Index < 0 || e.Index >= list.Items.Count) return;
        e.DrawBackground();
        if ((list.Items[e.Index] as BatchAccountNode)?.AccountName is string name)
        {
            Color background = UsesAlternateRowColor((BatchAccountNode)list.Items[e.Index])
                ? Color.FromArgb(255, 251, 247)
                : e.BackColor;
            using var brush = new SolidBrush(background);
            e.Graphics.FillRectangle(brush, e.Bounds);
            CheckBoxState state = list.GetItemCheckState(e.Index) == CheckState.Unchecked ? CheckBoxState.UncheckedNormal : CheckBoxState.CheckedNormal;
            var checkBounds = new Rectangle(e.Bounds.Left + 2, e.Bounds.Top + (e.Bounds.Height - 13) / 2, 13, 13);
            CheckBoxRenderer.DrawCheckBox(e.Graphics, checkBounds.Location, state);
            TextRenderer.DrawText(e.Graphics, name, list.Font,
                new Rectangle(e.Bounds.Left + 20, e.Bounds.Top, e.Bounds.Width - 20, e.Bounds.Height),
                e.ForeColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
        if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
    }

    private void InitializeSourceLayout()
    {
        SuspendLayout();
        Name = "FrmBatchEditAccountInfo";
        Text = "批量禁用帐户";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ClientSize = new Size(664, 531);
        MinimumSize = new Size(670, 576);
        MaximumSize = new Size(670, 2000);
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var leftPanel = new Panel { Left = 0, Top = 0, Width = 314, Height = 531, BorderStyle = BorderStyle.None, Padding = new Padding(3) };
        var enabledTitle = new Panel { Left = 3, Top = 3, Width = 308, Height = 33 };
        enabledTitle.Controls.Add(new Label { Left = 1, Top = 8, Width = 60, Height = 14, Text = "已启用帐户", ForeColor = Color.Blue });
        enabledTitle.Controls.Add(_enabledFilter);
        enabledTitle.Controls.Add(_importButton);
        enabledTitle.Controls.Add(_disableButton);
        leftPanel.Controls.Add(_enabledTree);
        leftPanel.Controls.Add(enabledTitle);

        var rightPanel = new Panel { Left = 316, Top = 0, Width = 332, Height = 531, BorderStyle = BorderStyle.None, Padding = new Padding(3) };
        var disabledTitle = new Panel { Left = 3, Top = 3, Width = 326, Height = 33 };
        disabledTitle.Controls.Add(new Label { Left = 1, Top = 8, Width = 60, Height = 14, Text = "已禁用帐户", ForeColor = Color.Red });
        disabledTitle.Controls.Add(_disabledFilter);
        disabledTitle.Controls.Add(_enableButton);
        rightPanel.Controls.Add(_disabledTree);
        rightPanel.Controls.Add(disabledTitle);
        Controls.Add(leftPanel);
        Controls.Add(rightPanel);
        ResumeLayout(false);
        PerformLayout();
    }
}
