namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>One TBoxItem source record and its original pointer identity.</summary>
public sealed record ViewList2BoxCatalogItem(string ItemName, object Identity);

/// <summary>
/// Snapshot of the fields consumed by ViewList2.RefBoxList. The four item arrays
/// correspond to TBox.Give, Center, NoGive, and EndNoGive in source order.
/// </summary>
public sealed record ViewList2BoxCatalogData(
    bool Next,
    int Gold,
    int GameGold,
    int AddGold,
    int AddGameGold,
    int EndGold,
    int EndGameGold,
    int Count,
    IReadOnlyList<ViewList2BoxCatalogItem> Give,
    IReadOnlyList<ViewList2BoxCatalogItem> Center,
    IReadOnlyList<ViewList2BoxCatalogItem> NoGive,
    IReadOnlyList<ViewList2BoxCatalogItem> EndNoGive);

/// <summary>Boundary for g_BoxsList.Find(Source); null is Delphi's nil TBox pointer.</summary>
public interface IViewList2BoxCatalogSource
{
    ViewList2BoxCatalogData? FindBox(int source);
}

/// <summary>
/// Presentation calls for the four list boxes and eight TCheckBox/TSpinEdit values.
/// No BeginUpdate/EndUpdate or selection restoration is declared because RefBoxList
/// performs neither; clearing each TListBox.Items clears its previous selection.
/// </summary>
public interface IViewList2BoxCatalogView
{
    void ClearGiveItems();
    void ClearCenterItems();
    void ClearNoGiveItems();
    void ClearEndNoGiveItems();

    void SetNextChecked(bool value);
    void SetGold(int value);
    void SetGameGold(int value);
    void SetAddGold(int value);
    void SetAddGameGold(int value);
    void SetEndGold(int value);
    void SetEndGameGold(int value);
    void SetCount(int value);

    void AddGiveItem(string itemName, object sourceIdentity);
    void AddCenterItem(string itemName, object sourceIdentity);
    void AddNoGiveItem(string itemName, object sourceIdentity);
    void AddEndNoGiveItem(string itemName, object sourceIdentity);
}

/// <summary>
/// Exact behavior slice of TFrmViewList2.RefBoxList. It clears all four views before
/// lookup; if no box is found, it leaves the scalar controls untouched. For a found
/// box, it updates scalar controls first, then repopulates Give, Center, NoGive, and
/// EndNoGive in that order while retaining each source pointer identity as Item.Objects.
/// Exceptions propagate and leave the same partial mutations that the Pascal sequence
/// would have performed.
/// </summary>
public sealed class ViewList2BoxCatalog
{
    private readonly IViewList2BoxCatalogSource _source;
    private readonly IViewList2BoxCatalogView _view;

    public ViewList2BoxCatalog(IViewList2BoxCatalogSource source, IViewList2BoxCatalogView view)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void RefBoxList(int source)
    {
        // These TListBox.Items.Clear calls precede g_BoxsList.Find in the source.
        _view.ClearGiveItems();
        _view.ClearCenterItems();
        _view.ClearNoGiveItems();
        _view.ClearEndNoGiveItems();

        ViewList2BoxCatalogData? box = _source.FindBox(source);
        if (box is null) return;

        _view.SetNextChecked(box.Next);
        _view.SetGold(box.Gold);
        _view.SetGameGold(box.GameGold);
        _view.SetAddGold(box.AddGold);
        _view.SetAddGameGold(box.AddGameGold);
        _view.SetEndGold(box.EndGold);
        _view.SetEndGameGold(box.EndGameGold);
        _view.SetCount(box.Count);

        AddItems(box.Give, _view.AddGiveItem);
        AddItems(box.Center, _view.AddCenterItem);
        AddItems(box.NoGive, _view.AddNoGiveItem);
        AddItems(box.EndNoGive, _view.AddEndNoGiveItem);
    }

    private static void AddItems(IReadOnlyList<ViewList2BoxCatalogItem> items,
        Action<string, object> add)
    {
        for (int i = 0; i < items.Count; i++)
        {
            ViewList2BoxCatalogItem item = items[i];
            add(item.ItemName, item.Identity);
        }
    }
}
