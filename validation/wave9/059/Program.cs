using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static SndaShopItem Item(int type, string name, int money) => new()
{
    ShopType = type,
    StdItem = new SndaStandardItem { Name = name },
    GameMoney = money
};

CultureInfo tr = CultureInfo.GetCultureInfo("tr-TR");
CultureInfo invariant = CultureInfo.InvariantCulture;
var first = Item(0, "ıPEK", 1);
var second = Item(4, "Ipek", 2);
IReadOnlyList<IReadOnlyList<SndaShopItem>> buckets = new IReadOnlyList<SndaShopItem>[]
{
    new[] { first }, Array.Empty<SndaShopItem>(), Array.Empty<SndaShopItem>(),
    Array.Empty<SndaShopItem>(), new[] { second }, Array.Empty<SndaShopItem>()
};

Check(Wave9_059_SndaShopNameSearchPolicy.SameText("iPeK", "Ipek"),
    "Delphi CompareText/SameText folds ordinary ASCII case");
Check(!Wave9_059_SndaShopNameSearchPolicy.SameText("ıPEK", "Ipek"),
    "ASCII I does not fold to Turkish dotless i");
Check(!Wave9_059_SndaShopNameSearchPolicy.SameText("é", "É"),
    "non-ASCII letters are not case-folded");
Check(ReferenceEquals(second, Wave9_059_SndaShopNameSearchPolicy.Find(buckets, "Ipek")),
    "Get returns the first ASCII-case-insensitive match in bucket/list order");
Check(ReferenceEquals(first, Wave9_059_SndaShopNameSearchPolicy.FindByMoneyType(buckets, "ıpek", 1)),
    "GetEx includes the requested currency and uses ASCII-only name comparison");
Check(Wave9_059_SndaShopNameSearchPolicy.HasDuplicateName(buckets, "iPEK"),
    "Add detects ASCII-case-insensitive duplicates across shop buckets");
Check(!Wave9_059_SndaShopNameSearchPolicy.HasDuplicateName(new IReadOnlyList<SndaShopItem>[]
    { new[] { first } }, "Ipek"),
    "dotless i is not treated as an ASCII I duplicate");

var production = new SndaShopList(new EmptyCatalog());
Check(production.Add(first), "seed production port with first item");
CultureInfo previousCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = tr;
    Check(production.Get("Ipek") is null,
        "production Get does not match ASCII I to dotless i under Turkish culture");
    Check(production.GetEx("Ipek", 1) is null,
        "production GetEx preserves ASCII-only name matching");
    var asciiItem = Item(2, "Ipek", 4);
    asciiItem.StdItem.Price = 17;
    Check(production.Add(asciiItem),
        "production Add allows a name differing only by dotless i versus ASCII I");
    Check(ReferenceEquals(asciiItem, production.Get("iPEK")),
        "production Get folds ordinary ASCII case under Turkish culture");
    Check(ReferenceEquals(asciiItem, production.GetEx("ipEk", 4)) && production.GetEx("IPEK", 1) is null,
        "production GetEx applies ASCII-insensitive name matching and currency filtering");
    Check(!production.Add(Item(3, "iPeK", 8)),
        "production Add rejects ordinary ASCII-case duplicates");
    production.UpdateStdItem(new SndaStandardItem { Name = "iPeK", Price = 99 });
    Check(ReferenceEquals(first, production.Get("ıpek")) && first.StdItem.Name == "ıPEK" &&
          asciiItem.StdItem.Name == "iPeK" && asciiItem.StdItem.Price == 17,
        "production UpdateStdItem folds ASCII case but leaves dotless-i names and configured price intact");
}
finally
{
    CultureInfo.CurrentCulture = previousCulture;
}
CultureInfo beforeInvariant = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = invariant;
    Check(ReferenceEquals(production.Get("IPEK"), production.Items(2)[0]) &&
          ReferenceEquals(first, production.Get("ıPEK")),
        "production name lookup stays ordinal ASCII-insensitive under invariant culture too");
}
finally
{
    CultureInfo.CurrentCulture = beforeInvariant;
}

Console.WriteLine("Wave9/059 SndaShop ASCII-only name search checks passed.");

sealed class EmptyCatalog : ISndaShopCatalog
{
    public SndaStandardItem? GetStdItem(string name) => null;
}
