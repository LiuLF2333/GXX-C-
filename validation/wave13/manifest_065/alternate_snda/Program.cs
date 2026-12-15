using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException("FAILED: alternate SndaShop candidate " + description);
}

var catalog = new Catalog();
using var list = new SndaShopList(catalog);
var first = Item(0, "Potion");
var second = Item(0, "Sword");
Check(list.Add(first) && list.Add(second), "accepts items in valid shop buckets");
Check(!list.Add(Item(6, "Invalid")), "rejects an invalid shop bucket");
Check(!list.Add(Item(2, "potion")), "rejects a duplicate name across buckets");
Check(list.RecordCount == 2 && ReferenceEquals(list.Get("POTION"), first), "record count and lookup follow bucket order");
list.Up(second);
Check(ReferenceEquals(list.Items(0)[0], second), "moves an existing item up within its bucket");
list.Down(second);
Check(ReferenceEquals(list.Items(0)[1], second), "moves an existing item down within its bucket");

first.StdItem.Price = 73;
list.UpdateStdItem(new SndaStandardItem { Name = "POTION", Looks = 42, Price = 900 });
Check(first.StdItem.Looks == 42 && first.StdItem.Price == 73, "updates catalog fields while preserving configured price");
Check(list.Delete(first) && list.RecordCount == 1 && !list.Delete(first), "deletes once and maintains the record count");

Console.WriteLine("Wave13 manifest 065 alternate SndaShop candidate checks passed.");

static SndaShopItem Item(int type, string name) => new()
{
    ShopType = type,
    StdItem = new SndaStandardItem { Name = name, Price = 10 }
};

sealed class Catalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) => new() { Name = name, Looks = 1, Price = 5 };
}
