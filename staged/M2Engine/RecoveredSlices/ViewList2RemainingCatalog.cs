namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Fields read from the selected g_BoxsList item row's pTBoxItem pointer.</summary>
public interface IViewList2BoxItemSelectionRecord
{
    string ItemName { get; }
    int ItemCount { get; }
}

/// <summary>VCL fields and events touched by TFrmViewList2.ListBoxGiveItemClick.</summary>
public interface IViewList2GiveItemSelectionView
{
    int GiveItemSelectedIndex { get; }
    object? GetGiveItemObject(int index);
    string GetBoxItemName(object item);
    int GetBoxItemCount(object item);

    void SetBoxItemNameText(string value);
    /// <summary>Equivalent to setting seBoxItemCount.OnChange to nil/non-nil.</summary>
    void SetBoxItemCountChangeHandlerEnabled(bool enabled);
    void SetBoxItemCountValue(int value);
    void SetBoxItemTypeSelectedIndex(int index);
    void SetDeleteBoxItemEnabled(bool enabled);
}

/// <summary>
/// Remaining unassigned ViewList2 slice: the Give-list item selection event. This is
/// deliberately separate from RefBoxList (already covered by ViewList2BoxCatalog).
/// It preserves the source's asymmetry: a missing selection only disables Delete and
/// leaves edit fields/type alone; a selected null row updates the type/delete controls
/// but leaves the existing name/count untouched.
/// </summary>
public sealed class ViewList2RemainingCatalog
{
    private readonly IViewList2GiveItemSelectionView _view;

    public ViewList2RemainingCatalog(IViewList2GiveItemSelectionView view) =>
        _view = view ?? throw new ArgumentNullException(nameof(view));

    public void ListBoxGiveItemClick()
    {
        if (_view.GiveItemSelectedIndex >= 0)
        {
            object? item = _view.GetGiveItemObject(_view.GiveItemSelectedIndex);
            if (item is not null)
            {
                string itemName = _view.GetBoxItemName(item);
                int itemCount = _view.GetBoxItemCount(item);
                _view.SetBoxItemNameText(itemName);
                _view.SetBoxItemCountChangeHandlerEnabled(false);
                _view.SetBoxItemCountValue(itemCount);
                _view.SetBoxItemCountChangeHandlerEnabled(true);
            }

            _view.SetBoxItemTypeSelectedIndex(0);
            _view.SetDeleteBoxItemEnabled(true);
        }
        else
        {
            _view.SetDeleteBoxItemEnabled(false);
        }
    }
}
