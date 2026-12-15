using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Item-rule object associated with a visible name in ViewList2.</summary>
public sealed record ViewList2ItemRuleRow(string ItemName, object Rule)
{
    public override string ToString() => ItemName;
}

/// <summary>Supplies the live rule sequence owned by g_ItemRules.</summary>
public interface IViewList2ItemRuleRefreshHost
{
    IReadOnlyList<ViewList2ItemRuleRow> ItemRules { get; }
}

/// <summary>
/// Recovered behavior of TFrmViewList2.RefItemRuleList: clear the list box,
/// append each rule in source order while updates are suspended, retain the
/// source object alongside its displayed name, and leave selection cleared.
/// </summary>
public sealed class ViewList2ItemRuleRefreshView
{
    private readonly IViewList2ItemRuleRefreshHost _host;

    public ViewList2ItemRuleRefreshView(IViewList2ItemRuleRefreshHost host, ListBox itemRuleList)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        ItemRuleList = itemRuleList ?? throw new ArgumentNullException(nameof(itemRuleList));
    }

    public ListBox ItemRuleList { get; }

    public void RefItemRuleList()
    {
        ItemRuleList.BeginUpdate();
        try
        {
            ItemRuleList.Items.Clear();
            foreach (ViewList2ItemRuleRow itemRule in _host.ItemRules)
                ItemRuleList.Items.Add(itemRule);
        }
        finally
        {
            ItemRuleList.EndUpdate();
        }
    }

    public ViewList2ItemRuleRow? SelectedRule =>
        ItemRuleList.SelectedItem as ViewList2ItemRuleRow;
}
