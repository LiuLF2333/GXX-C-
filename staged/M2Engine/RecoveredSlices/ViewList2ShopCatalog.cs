using System.Globalization;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Standard item data consumed by ViewList2's shop list renderer.</summary>
public sealed record TViewList2ShopStandardItem(string Name, int Price, object? HostRecord = null);

/// <summary>One source pTShopItem. The object itself is retained as the VCL ListItem.Data identity.</summary>
public sealed class TViewList2ShopItem
{
    public int ShopType { get; init; }
    public required TViewList2ShopStandardItem StdItem { get; init; }
    public int GameMoney { get; init; }
    public int ImageIndex { get; init; }
    public int ImageCount { get; init; }
    public string Memo1 { get; init; } = string.Empty;
    public string Memo2 { get; init; } = string.Empty;
    public int ItemCount { get; init; }
}

/// <summary>Read access to the six g_SndaShopList bucket lists and configured currency labels.</summary>
public interface IViewList2ShopCatalogSource
{
    IReadOnlyList<IReadOnlyList<TViewList2ShopItem>> ShopBuckets { get; }

    /// <summary>
    /// Exact labels returned by ViewList2.GetGameMoney: indices 0..4 map to game gold,
    /// gold, game points, game diamonds, and game gird. Invalid indices map to empty text.
    /// </summary>
    IReadOnlyList<string> GameMoneyNames { get; }
}

/// <summary>Presentation boundary for the six TListView controls in the shop page.</summary>
public interface IViewList2ShopCatalogView
{
    /// <summary>Equivalent to ListViewShopN.Items.Clear(); this clears selection as well.</summary>
    void ClearShopList(int listIndex);

    /// <summary>Append one row to a destination list view. Row and name-subitem identities are source pointer identities.</summary>
    void AddShopRow(int listIndex, TViewList2ShopCatalogRow row);
}

/// <summary>
/// Rendered VCL row. SubItems preserve the source order following Caption:
/// name, count, currency, price, image index, image count, Memo1, Memo2.
/// </summary>
public sealed record TViewList2ShopCatalogRow(
    string Caption,
    object DataIdentity,
    string ItemName,
    object NameSubItemIdentity,
    string ItemCount,
    string CurrencyName,
    string Price,
    string ImageIndex,
    string ImageCount,
    string Memo1,
    string Memo2);

/// <summary>
/// Exact behavior slice of TFrmViewList2.RefShopList. It clears the six views in order (so
/// their prior selection is discarded), scans source buckets and records in order, dispatches
/// each row by the item's ShopType, but captions it using the outer bucket index as the Delphi
/// implementation does. Rows keep pointer identity both in ListItem.Data and name subitem.
/// </summary>
public sealed class ViewList2ShopCatalog
{
    private static readonly string[] ShopTypeLabels = ["装饰", "补给", "强化", "好友", "限量", "奇珍"];
    private readonly IViewList2ShopCatalogSource _source;
    private readonly IViewList2ShopCatalogView _view;

    public ViewList2ShopCatalog(IViewList2ShopCatalogSource source, IViewList2ShopCatalogView view)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _view = view ?? throw new ArgumentNullException(nameof(view));
    }

    public void RefShopList()
    {
        IReadOnlyList<IReadOnlyList<TViewList2ShopItem>> buckets = _source.ShopBuckets;
        if (buckets.Count < 6)
            throw new InvalidOperationException("The Delphi shop list has exactly six source buckets.");

        // The Delphi routine explicitly clears ListViewShop1 through ListViewShop6 first.
        for (int i = 0; i < 6; i++) _view.ClearShopList(i);

        for (int bucketIndex = 0; bucketIndex < 6; bucketIndex++)
        {
            IReadOnlyList<TViewList2ShopItem> itemList = buckets[bucketIndex];
            for (int itemIndex = 0; itemIndex < itemList.Count; itemIndex++)
            {
                TViewList2ShopItem shopItem = itemList[itemIndex];
                int destination = shopItem.ShopType;
                if ((uint)destination >= 6u) continue; // The Pascal case statement yields nil.

                object identity = shopItem;
                _view.AddShopRow(destination, new TViewList2ShopCatalogRow(
                    ShopTypeLabels[bucketIndex],
                    identity,
                    shopItem.StdItem.Name,
                    identity,
                    shopItem.ItemCount.ToString(CultureInfo.InvariantCulture),
                    GetGameMoney(shopItem.GameMoney),
                    shopItem.StdItem.Price.ToString(CultureInfo.InvariantCulture),
                    shopItem.ImageIndex.ToString(CultureInfo.InvariantCulture),
                    shopItem.ImageCount.ToString(CultureInfo.InvariantCulture),
                    shopItem.Memo1,
                    shopItem.Memo2));
            }
        }
    }

    private string GetGameMoney(int index) =>
        (uint)index < (uint)_source.GameMoneyNames.Count ? _source.GameMoneyNames[index] : string.Empty;
}
