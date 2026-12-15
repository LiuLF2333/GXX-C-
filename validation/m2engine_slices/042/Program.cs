using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

TViewList2ShopItem Item(int type, string name, int money, int count, int price, int image, int images, string memo1, string memo2) =>
    new()
    {
        ShopType = type,
        StdItem = new TViewList2ShopStandardItem(name, price),
        GameMoney = money,
        ItemCount = count,
        ImageIndex = image,
        ImageCount = images,
        Memo1 = memo1,
        Memo2 = memo2
    };

var mismatch = Item(2, "bucket-zero/type-two", 0, 4, 123, 8, 9, "memo-a", "line1\r\nline2");
var typeZero = Item(0, "first-type-zero", 1, 1, 7, 0, 1, "m1", "m2");
var secondTypeZero = Item(0, "second-type-zero", 4, 22, 123456789, 777, 3, "long", "preserved");
var typeFive = Item(5, "type-five", 2, 5, 99, 65, 2, "x", "y");
var invalidType = Item(6, "not-rendered", 0, 1, 1, 1, 1, "bad", "bad");
var source = new ShopSource
{
    Buckets =
    [
        [mismatch, invalidType],
        [typeZero],
        [secondTypeZero],
        [],
        [],
        [typeFive]
    ],
    GameMoney = ["代金", "金币", "元宝", "钻石", "金砖"]
};
var view = new ShopView();
for (int i = 0; i < 6; i++) view.SelectedIndices[i] = i;
var catalog = new ViewList2ShopCatalog(source, view);
catalog.RefShopList();

Check(view.ClearOrder.SequenceEqual([0, 1, 2, 3, 4, 5]), "all six list views are cleared first in source order");
Check(view.RowsByList[0].Select(x => x.ItemName).SequenceEqual(["first-type-zero", "second-type-zero"]),
    "destination list rows preserve bucket-major/source order");
Check(view.RowsByList[2].Select(x => x.ItemName).SequenceEqual(["bucket-zero/type-two"]),
    "destination is selected from ShopItem.ShopType");
Check(view.RowsByList[5].Single().ItemName == "type-five", "sixth list gets type-five row");
Check(view.RowsByList.Sum(x => x.Count) == 4, "invalid ShopType is skipped and every valid item is rendered once");

TViewList2ShopCatalogRow row = view.RowsByList[2][0];
Check(row.Caption == "装饰", "caption comes from outer bucket I, even when ShopType differs");
Check(row.ItemName == "bucket-zero/type-two" && row.ItemCount == "4" && row.CurrencyName == "代金" &&
      row.Price == "123" && row.ImageIndex == "8" && row.ImageCount == "9" && row.Memo1 == "memo-a" &&
      row.Memo2 == "line1\r\nline2", "subitems retain source order, values, and memo text");
Check(ReferenceEquals(row.DataIdentity, mismatch) && ReferenceEquals(row.NameSubItemIdentity, mismatch),
    "ListItem.Data and first subitem object both point to original shop item");
Check(view.RowsByList[5][0].CurrencyName == "元宝" && view.RowsByList[0][1].CurrencyName == "金砖",
    "currency labels map through host configuration");
Check(view.SelectedIndices.All(x => x == -1), "Items.Clear discards prior selections; RefShopList restores none");
Check(view.EventOrder.Take(6).SequenceEqual(["clear:0", "clear:1", "clear:2", "clear:3", "clear:4", "clear:5"]),
    "row rendering starts only after all six lists have cleared");

source.Buckets = Enumerable.Range(0, 6).Select(_ => (IReadOnlyList<TViewList2ShopItem>)Array.Empty<TViewList2ShopItem>()).ToArray();
catalog.RefShopList();
Check(view.RowsByList.All(x => x.Count == 0) && view.SelectedIndices.All(x => x == -1),
    "empty refresh clears rows and leaves selection cleared");

Console.WriteLine("ViewList2 shop catalog slice 042 checks passed.");

sealed class ShopSource : IViewList2ShopCatalogSource
{
    public IReadOnlyList<IReadOnlyList<TViewList2ShopItem>> Buckets { get; set; } = [];
    public IReadOnlyList<string> GameMoney { get; set; } = [];
    public IReadOnlyList<IReadOnlyList<TViewList2ShopItem>> ShopBuckets => Buckets;
    public IReadOnlyList<string> GameMoneyNames => GameMoney;
}

sealed class ShopView : IViewList2ShopCatalogView
{
    public List<List<TViewList2ShopCatalogRow>> RowsByList { get; } = Enumerable.Range(0, 6).Select(_ => new List<TViewList2ShopCatalogRow>()).ToList();
    public List<int> SelectedIndices { get; } = Enumerable.Repeat(-1, 6).ToList();
    public List<int> ClearOrder { get; } = new();
    public List<string> EventOrder { get; } = new();

    public void ClearShopList(int listIndex)
    {
        RowsByList[listIndex].Clear();
        SelectedIndices[listIndex] = -1; // VCL TListView.Items.Clear drops the selected row.
        ClearOrder.Add(listIndex);
        EventOrder.Add($"clear:{listIndex}");
    }

    public void AddShopRow(int listIndex, TViewList2ShopCatalogRow row)
    {
        RowsByList[listIndex].Add(row);
        EventOrder.Add($"row:{listIndex}:{row.ItemName}");
    }
}
