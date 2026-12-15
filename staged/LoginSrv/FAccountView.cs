using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

/// <summary>
/// Host boundary for the account-cost and IP-cost lists owned by LoginSrv. The Delphi caller
/// copied both shared lists while holding CS_DB; implementations should return stable snapshots.
/// </summary>
public interface IAccountViewHost
{
    IReadOnlyList<string> GetAccountCostList();
    IReadOnlyList<string> GetIpAddressCostList();
}

/// <summary>Managed port of LoginSrv/FAccountView.pas.</summary>
public sealed class AccountViewForm : Form
{
    private readonly IAccountViewHost _host;

    public TextBox EdFindID { get; }
    public TextBox EdFindIP { get; }
    public ListBox ListBox1 { get; }
    public ListBox ListBox2 { get; }

    public AccountViewForm(IAccountViewHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));

        Name = "FrmAccountView";
        Text = "EQ<P";
        StartPosition = FormStartPosition.Manual;
        Location = new Point(377, 120);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MinimizeBox = true;
        MaximizeBox = false;
        ShowInTaskbar = true;
        ClientSize = new Size(402, 456);
        // The DFM stores Font.Name = 宋体 and TextHeight = 12 at 96 PPI (9 pt).
        // Assign before constructing children so they inherit the Delphi font.
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        AutoScaleMode = AutoScaleMode.Font;

        ListBox1 = new ListBox
        {
            Name = "ListBox1",
            Left = 8,
            Top = 8,
            Width = 193,
            Height = 393,
            IntegralHeight = false,
            TabIndex = 2
        };
        ListBox2 = new ListBox
        {
            Name = "ListBox2",
            Left = 208,
            Top = 8,
            Width = 193,
            Height = 393,
            IntegralHeight = false,
            TabIndex = 3
        };

        EdFindID = new TextBox
        {
            Name = "EdFindID",
            Left = 8,
            Top = 408,
            Width = 193,
            Height = 20,
            TabIndex = 0
        };
        EdFindIP = new TextBox
        {
            Name = "EdFindIP",
            Left = 208,
            Top = 408,
            Width = 185,
            Height = 20,
            TabIndex = 1
        };

        EdFindID.KeyPress += EdFindIDKeyPress;
        EdFindIP.KeyPress += EdFindIPKeyPress;
        Controls.AddRange([ListBox1, ListBox2, EdFindID, EdFindIP]);
    }

    /// <summary>
    /// Refreshes the two list boxes from host snapshots. The original main form populated them
    /// under the database critical section immediately before showing this modal form.
    /// </summary>
    public void LoadAccountLists()
    {
        ReplaceItems(ListBox1, _host.GetAccountCostList());
        ReplaceItems(ListBox2, _host.GetIpAddressCostList());
    }

    /// <summary>Source behavior: only Enter searches; exact ordinal match; the last duplicate wins.</summary>
    public void EdFindIDKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (e.KeyChar != '\r') return;
        SelectLastExact(ListBox1, EdFindID.Text);
        // The Delphi handler did not clear Key, so do not mark Enter as handled.
    }

    /// <summary>Source behavior: only Enter searches; exact ordinal match; the last duplicate wins.</summary>
    public void EdFindIPKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (e.KeyChar != '\r') return;
        SelectLastExact(ListBox2, EdFindIP.Text);
    }

    /// <summary>
    /// Returns the final exact match index, matching the loop that overwrote ItemIndex for every
    /// duplicate. Comparison is case-sensitive and does not trim the edit text.
    /// </summary>
    public static int FindLastExactIndex(IReadOnlyList<string> rows, string searchText)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(searchText);
        int found = -1;
        for (int i = 0; i < rows.Count; i++)
            if (string.Equals(searchText, rows[i], StringComparison.Ordinal)) found = i;
        return found;
    }

    private static void SelectLastExact(ListBox list, string searchText)
    {
        int found = FindLastExactIndex(list.Items.Cast<object>().Select(item => item.ToString() ?? "").ToArray(), searchText);
        // No match leaves the current selection intact, just as the Delphi loop does.
        if (found >= 0) list.SelectedIndex = found;
    }

    private static void ReplaceItems(ListBox list, IReadOnlyList<string> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        list.BeginUpdate();
        try
        {
            list.Items.Clear();
            foreach (string row in rows) list.Items.Add(row);
            list.SelectedIndex = -1;
        }
        finally { list.EndUpdate(); }
    }
}
