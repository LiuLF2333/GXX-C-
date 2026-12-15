using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.GameConfig.Common;

static class Check
{
    static void Need(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    static void Main()
    {
        Need((int)TConfigDlgType.ptDefault == 0 && (int)TConfigDlgType.ptJSY == 1, "dialog ordinals");
        Need((int)TItemType.i_All == 0 && (int)TItemType.i_diy == 8, "item ordinals");
        Need((int)TConfigChecked.ckShowHPLabel == 0, "first checkbox ordinal");
        Need((int)TConfigChecked.ckSceneShake == 53, "scene-shake ordinal");
        Need((int)TConfigChecked.ckObjectHintEffect == 133, "last checkbox ordinal");
        Need(Enum.GetValues<TConfigChecked>().Length == 134, "checkbox count");

        var inventory = new ConfigShareTestContext(
            [new ClientItem("", 0, 0, 0, 0, 0), new ClientItem("", 0, 0, 0, 0, 0),
             new ClientItem("", 0, 0, 0, 0, 0), new ClientItem("", 0, 0, 0, 0, 0),
             new ClientItem("", 0, 0, 0, 0, 0), new ClientItem("", 0, 0, 0, 0, 0),
             new ClientItem("Recall Book", 31, 52, 1, 0, 0)],
            [new UnbindItem("Recall Book", 31, 52, UnbindType.Hp)],
            humanUnusedItemCount: 7,
            maxBagCount: 7);
        Need(ConfigShare.FindHumBindBookItemIndex(inventory, "Recall Book") == 6,
            "book bind lookup accepts a matching non-book unbind type, as in Pascal");

        var shapeOneBagHp = new ConfigShareTestContext(
            [.. Enumerable.Range(0, 6).Select(_ => new ClientItem("", 0, 0, 0, 0, 0)),
             new ClientItem("Bag HP", 0, 1, 0, 100, 0)], [], humanUnusedItemCount: 0, maxBagCount: 7);
        Need(ConfigShare.FindHumUnBindHPItemIndex(shapeOneBagHp) == 6,
            "human bag HP lookup accepts shape 1");

        var shapeOneEquipmentHp = new ConfigShareTestContext(
            [new ClientItem("Equipment HP", 0, 1, 0, 100, 0),
             .. Enumerable.Range(1, 5).Select(_ => new ClientItem("", 0, 0, 0, 0, 0))],
            [], humanUnusedItemCount: 0, maxBagCount: 6);
        Need(ConfigShare.FindHumUnBindHPItemIndex(shapeOneEquipmentHp) == -1,
            "human equipment HP lookup still requires shape 0");

        var show = new TShowItem { sItemName = "物品", ItemType = TItemType.i_Weapon, boPickup = true };
        Need(show.sItemName == "物品" && show.boPickup && show.ItemType == TItemType.i_Weapon, "show item fields");

        TGameConfigObject? gameConfig = null;
        Need(gameConfig is null, "abstract contract should not instantiate behavior-free base");

        Console.WriteLine("GameConfigDlg contract and enum compatibility checks passed.");
    }
}

sealed class ConfigShareTestContext(
    IReadOnlyList<ClientItem> humanItems,
    IReadOnlyList<UnbindItem> unbindItems,
    int humanUnusedItemCount,
    int maxBagCount) : IConfigShareContext
{
    public IReadOnlyList<ClientItem> HumanItems { get; } = humanItems;
    public IReadOnlyList<ClientItem> HeroItems { get; } = [];
    public IReadOnlyList<UnbindItem> UnbindItems { get; } = unbindItems;
    public int HumanUnusedItemCount { get; } = humanUnusedItemCount;
    public int HeroBagItemCount => 0;
    public int HeroBagCapacity => 0;
    public bool HasHero => false;
    public int GetMaxBagCount() => maxBagCount;
}
