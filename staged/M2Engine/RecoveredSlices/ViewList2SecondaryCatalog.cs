using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host snapshot of the fields read from one source TGroupItem record.</summary>
public sealed record ViewList2GroupCatalogItem(
    int Index,
    string Description,
    int Count,
    IReadOnlyList<string> ItemNames,
    object Identity);

/// <summary>Read boundary for the global g_GroupItems collection; null means Delphi nil.</summary>
public interface IViewList2GroupCatalogSource
{
    IReadOnlyList<ViewList2GroupCatalogItem>? GroupItems { get; }
}

/// <summary>ListView boundary for BeginUpdate/Clear/Add/selection/EndUpdate behavior.</summary>
public interface IViewList2GroupCatalogView
{
    int SelectedIndex { get; }
    int ItemCount { get; }
    void BeginUpdate();
    void ClearItems();
    void AddGroupRow(string caption, string description, object groupIdentity,
        string count, string itemNames);
    void SetSelectedIndex(int index);
    void EndUpdate();
}

/// <summary>
/// Recovered behavior of TFrmViewList2.RefGroupItemList. It preserves collection order,
/// tags each row with its source group identity, joins item names with the source's trailing
/// pipe, and restores only the previous numeric selection when that index still exists.
/// </summary>
public sealed class ViewList2SecondaryCatalog
{
    private readonly IViewList2GroupCatalogSource _source;
    private readonly IViewList2GroupCatalogView _view;

    public ViewList2SecondaryCatalog(IViewList2GroupCatalogSource source,
        IViewList2GroupCatalogView view)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void RefGroupItemList()
    {
        _view.BeginUpdate();
        try
        {
            int selectedIndex = _view.SelectedIndex;
            _view.ClearItems();
            IReadOnlyList<ViewList2GroupCatalogItem>? items = _source.GroupItems;
            if (items is not null)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    ViewList2GroupCatalogItem item = items[i];
                    var itemNames = new System.Text.StringBuilder();
                    for (int j = 0; j < item.ItemNames.Count; j++)
                    {
                        itemNames.Append(item.ItemNames[j]);
                        itemNames.Append('|');
                    }

                    _view.AddGroupRow(
                        item.Index.ToString(CultureInfo.InvariantCulture),
                        item.Description,
                        item.Identity,
                        item.Count.ToString(CultureInfo.InvariantCulture),
                        itemNames.ToString());
                }
            }

            if (selectedIndex >= 0 && selectedIndex < _view.ItemCount)
                _view.SetSelectedIndex(selectedIndex);
        }
        finally
        {
            _view.EndUpdate();
        }
    }
}
