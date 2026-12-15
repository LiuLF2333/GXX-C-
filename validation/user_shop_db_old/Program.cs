using System.Globalization;
using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

var path = Path.Combine(Path.GetTempPath(), "UserShopDBOld_" + Guid.NewGuid().ToString("N") + ".dat");
try
{
    using (var items = new UserShopItemFile(new TestCodec(), new EmptyShopLookup()))
    {
        items.LoadShopItemList(path);
        Check(items.Add(Item(2)), "add MakeIndex 2");
        Check(items.Add(Item(10)), "add MakeIndex 10");
        Check(items.Items.Select(item => item.UserItem.MakeIndex).SequenceEqual([10, 2]),
            "added shop items sort IntToStr(MakeIndex) keys lexically with Delphi CompareText");
    }

    using (var loadedItems = new UserShopItemFile(new TestCodec(), new EmptyShopLookup()))
    {
        loadedItems.LoadShopItemList(path);
        Check(loadedItems.Items.Select(item => item.UserItem.MakeIndex).SequenceEqual([10, 2]),
            "loaded shop items sort IntToStr(MakeIndex) keys lexically with Delphi CompareText");
    }

    Check(UserShopItemFile.CompareDelphiItemKeys("e\u0301clair", "éclair") < 0 &&
          UserShopItemFile.CompareDelphiItemKeys("ABC", "abc") == 0,
        "CompareText key ordering is ordinal, case-insensitive, and does not normalize Unicode");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
}

CultureInfo previousCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    var names = new QuickNameList<string>();
    names.AddRecord("éclair", "accented-first");
    names.AddRecord("Zed", "z");
    names.AddRecord("Bob", "b1");
    names.AddRecord("Alice", "a1");
    names.AddRecord("Bob", "b2");
    names.AddRecord("e\u0301clair", "canonical-equivalent");

    Check(names.Entries.Select(entry => entry.Key).SequenceEqual(["Alice", "Bob", "Zed", "e\u0301clair", "éclair"]),
        "indexes use Delphi CompareStr ordinal UTF-16 code-unit ordering");
    Check(names.GetIndex("Bob") == 1 && names.Get("Bob")!.SequenceEqual(["b1", "b2"]),
        "duplicate keys append to their source-style bucket");
    Check(names.GetIndex("bob") == -1, "CompareStr lookup remains case-sensitive");
    Check(names.GetIndex("e\u0301clair") == 3 && names.Get("e\u0301clair")!.SequenceEqual(["canonical-equivalent"])
          && names.GetIndex("éclair") == 4 && names.Get("éclair")!.SequenceEqual(["accented-first"]),
        "canonically equivalent but distinct spellings retain separate buckets");
}
finally
{
    CultureInfo.CurrentCulture = previousCulture;
}

Console.WriteLine("UserShopDB_Old name index checks passed.");

static LegacyUserShopItemRecord Item(int makeIndex) => new()
{
    UserItem = new ShopUserItem { MakeIndex = makeIndex }
};

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class EmptyShopLookup : IUserShopLookup
{
    public LegacyUserShopRecord? GetShop(string masterName) => null;
}

sealed class TestCodec : IUserShopBinaryCodec
{
    public int ShopRecordSize => 8;
    public int ShopItemRecordSize => 8;
    public LegacyUserShopRecord ReadShop(ReadOnlySpan<byte> data) => new();
    public void WriteShop(LegacyUserShopRecord record, Span<byte> destination) => destination.Clear();
    public LegacyUserShopItemRecord ReadShopItem(ReadOnlySpan<byte> data) => new()
    {
        UserItem = new ShopUserItem { MakeIndex = BinaryPrimitives.ReadInt32LittleEndian(data) }
    };
    public void WriteShopItem(LegacyUserShopItemRecord record, Span<byte> destination)
    {
        destination.Clear();
        BinaryPrimitives.WriteInt32LittleEndian(destination, record.UserItem.MakeIndex);
    }
}
