using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>One grouped row returned by UserShopDB.GetSelledAndNoGetMoneyTotal.</summary>
public sealed record UserShopUnclaimedMoney(string MasterName, byte MoneyType, long SumPrice);

/// <summary>One rendered player row, with amounts ordered by Delphi money type 0 through 4.</summary>
public sealed record UserShopMoneyTotalRow(string MasterName, IReadOnlyList<long> Amounts);

/// <summary>Result of the source form's stable, case-insensitive adjacent-row aggregation.</summary>
public sealed record UserShopMoneyTotalReport(
    IReadOnlyList<UserShopMoneyTotalRow> Rows,
    IReadOnlyList<long> Totals);

/// <summary>
/// Boundary for the M2 database and global currency labels used by uFrmUserShopGetMoneyTotal.
/// Returned entries must keep the database's original order; the Delphi form groups adjacent
/// equal names rather than sorting them itself.
/// </summary>
public interface IUserShopGetMoneyTotalHost
{
    IReadOnlyList<UserShopUnclaimedMoney> GetSoldAndUnclaimedMoneyTotals();
    IReadOnlyList<string> GetCurrencyNames();
}

/// <summary>
/// Behavior port of uFrmUserShopGetMoneyTotal.pas. Its aggregation deliberately preserves the
/// source's adjacent-row grouping, case-insensitive name comparison, omission of all-zero player
/// rows, ignored money types above 4, and signed 64-bit arithmetic.
/// </summary>
public static class UserShopMoneyTotalAggregator
{
    public static UserShopMoneyTotalReport Aggregate(IEnumerable<UserShopUnclaimedMoney> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        var rows = new List<UserShopMoneyTotalRow>();
        var totals = new long[5];
        var current = new long[5];
        string lastName = string.Empty;

        foreach (UserShopUnclaimedMoney entry in entries)
        {
            string name = entry.MasterName ?? string.Empty;
            if (!Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(name, lastName))
            {
                // Delphi suppresses the previous group at a boundary when its name is empty.
                AddRowIfNonZero(rows, lastName, current, requireName: true);
                Array.Clear(current);
                lastName = name;
            }

            if (entry.MoneyType <= 4)
            {
                int type = entry.MoneyType;
                current[type] = unchecked(current[type] + entry.SumPrice);
                totals[type] = unchecked(totals[type] + entry.SumPrice);
            }
        }

        // The final Delphi flush checks only whether any amount is nonzero; it can emit
        // a row with an empty name, unlike the intermediate group-boundary flush above.
        AddRowIfNonZero(rows, lastName, current, requireName: false);
        return new UserShopMoneyTotalReport(rows, totals);
    }

    private static void AddRowIfNonZero(List<UserShopMoneyTotalRow> rows, string name, long[] values, bool requireName)
    {
        if ((requireName && name.Length == 0) || values.All(static value => value == 0)) return;
        rows.Add(new UserShopMoneyTotalRow(name, Array.AsReadOnly((long[])values.Clone())));
    }
}

/// <summary>WinForms port of the Delphi report form and its Refresh Data context-menu command.</summary>
public sealed class TFrmUserShopGetMoneyTotal : Form
{
    private static readonly string[] DefaultCurrencyNames = ["元宝", "游戏点", "金币", "金刚石", "灵符"];
    private readonly IUserShopGetMoneyTotalHost _host;
    private readonly ListView _money = new();
    private readonly TextBox[] _totals = new TextBox[5];
    private readonly Label[] _currencyLabels = new Label[5];
    private readonly Label _summaryLabel = new();

    public TFrmUserShopGetMoneyTotal(IUserShopGetMoneyTotalHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeSourceLayout();
        InitializeCurrencyCaptions();
        RefreshData();
    }

    public ListView MoneyItems => _money;
    public IReadOnlyList<TextBox> TotalFields => _totals;

    public static void Show(IUserShopGetMoneyTotalHost host, IWin32Window? owner = null)
    {
        using var form = new TFrmUserShopGetMoneyTotal(host);
        if (owner is null) form.ShowDialog();
        else form.ShowDialog(owner);
    }

    /// <summary>Requeries and rebuilds the list and five totals, as the popup refresh command does.</summary>
    public void RefreshData()
    {
        _money.Items.Clear();
        UserShopMoneyTotalReport report = UserShopMoneyTotalAggregator.Aggregate(
            _host.GetSoldAndUnclaimedMoneyTotals() ?? Array.Empty<UserShopUnclaimedMoney>());

        foreach (UserShopMoneyTotalRow row in report.Rows)
        {
            var item = new ListViewItem(row.MasterName);
            foreach (long amount in row.Amounts)
                item.SubItems.Add(amount.ToString(CultureInfo.InvariantCulture));
            _money.Items.Add(item);
        }

        for (int index = 0; index < _totals.Length; index++)
            _totals[index].Text = report.Totals[index].ToString(CultureInfo.InvariantCulture);
    }

    private void InitializeCurrencyCaptions()
    {
        IReadOnlyList<string> names = _host.GetCurrencyNames() ?? DefaultCurrencyNames;
        for (int index = 0; index < 5; index++)
        {
            string name = index < names.Count && names[index] is not null ? names[index] : DefaultCurrencyNames[index];
            _money.Columns[index + 1].Text = name;
            _currencyLabels[index].Text = name + ":";
            // VCL positions each label by Canvas.TextWidth; approximate the same right-aligned layout.
            int available = Math.Max(28, name.Length * 8 + 8);
            _currencyLabels[index].Width = available;
            _currencyLabels[index].Left = _totals[index].Left - available - 2;
        }
    }

    private void InitializeSourceLayout()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(862, 479);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "个人商店待取回货币统计";
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        _money.SetBounds(0, 0, 862, 450);
        _money.View = View.Details;
        _money.FullRowSelect = true;
        _money.MultiSelect = false;
        _money.Columns.Add("名称", 215);
        for (int index = 0; index < 5; index++) _money.Columns.Add(string.Empty, 129);
        var menu = new ContextMenuStrip();
        menu.Items.Add("刷新数据", null, (_, _) => RefreshData());
        _money.ContextMenuStrip = menu;

        var panel = new Panel { Left = 0, Top = 450, Width = 862, Height = 29, TabStop = false };
        _summaryLabel.SetBounds(9, 9, 90, 13);
        _summaryLabel.Text = "统计数据";
        panel.Controls.Add(_summaryLabel);
        int[] fieldLeft = [138, 296, 454, 613, 771];
        int[] fieldWidth = [90, 91, 91, 90, 91];
        int[] labelLeft = [105, 254, 421, 569, 740];
        for (int index = 0; index < 5; index++)
        {
            _currencyLabels[index] = new Label
            {
                Left = labelLeft[index],
                Top = 9,
                Height = 13,
                TextAlign = ContentAlignment.MiddleRight
            };
            _totals[index] = new TextBox
            {
                Left = fieldLeft[index],
                Top = 4,
                Width = fieldWidth[index],
                Height = 21,
                ReadOnly = true,
                TabIndex = index
            };
            panel.Controls.Add(_currencyLabels[index]);
            panel.Controls.Add(_totals[index]);
        }

        Controls.Add(_money);
        Controls.Add(panel);
        ResumeLayout(false);
        PerformLayout();
    }
}
