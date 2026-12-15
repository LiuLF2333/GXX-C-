using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var effectA = new object();
var effectB = new object();
var effectC = new object();
var foundryA = new object();
var foundryB = new object();
var source = new CatalogSource
{
    Effects = [new(17, effectA), new(3, effectB), new(99, effectC)],
    FoundryItems = [new("铁矿", 2, 35, foundryA), new("木材", 4, 80, foundryB)]
};
var view = new CatalogView
{
    EffectListSelection = 1,
    ComboSelection = 2,
    EffectAuxiliaryCount = 2,
    FoundrySelection = 1
};
var catalog = new ViewList2EffectCatalog(source, view);

catalog.RefItemEffectList();
Check(view.EffectRows.Select(x => x.Text).SequenceEqual(["特效编号:17", "特效编号:3", "特效编号:99"]),
    "effect list preserves source order and Chinese display text");
Check(view.ComboRows.Select(x => x.Text).SequenceEqual(view.EffectRows.Select(x => x.Text)),
    "combo list mirrors effect list order");
Check(ReferenceEquals(view.EffectRows[1].Identity, effectB) && ReferenceEquals(view.ComboRows[2].Identity, effectC),
    "both effect controls retain source object identities");
Check(view.EffectListSelection == 1 && view.ComboSelection == 2,
    "source's separate auxiliary-list bound and combo restore behavior");

view.EffectListSelection = 2;
view.ComboSelection = 1;
view.EffectAuxiliaryCount = 1;
catalog.RefItemEffectList();
Check(view.EffectListSelection == -1, "effect list selection is not restored beyond auxiliary-list count");
Check(view.ComboSelection == 1, "combo restore guard uses prior effect-list index against rebuilt combo count");

catalog.RefFoundryItemList();
Check(view.FoundryRows.Select(x => x.Caption).SequenceEqual(["0", "1"]), "foundry captions are zero-based row order");
Check(view.FoundryRows.Select(x => x.Name).SequenceEqual(["铁矿", "木材"]), "foundry rows preserve source order");
Check(view.FoundryRows[0].Count == "2" && view.FoundryRows[0].Rate == "35", "foundry numeric subitems use invariant decimal formatting");
Check(ReferenceEquals(view.FoundryRows[0].Identity, foundryA) && ReferenceEquals(view.FoundryRows[0].SubItemIdentity, foundryA),
    "foundry row and name subitem retain original object identity");
Check(view.FoundrySelection == 1 && view.FoundryBeginCount == 1 && view.FoundryEndCount == 1,
    "foundry refresh restores valid selection and brackets updates");

source.FoundryItems = null;
view.FoundrySelection = 0;
catalog.RefFoundryItemList();
Check(view.FoundryRows.Count == 0 && view.FoundrySelection == -1, "nil global foundry list clears view without restoring stale selection");
Check(view.FoundryBeginCount == view.FoundryEndCount, "foundry EndUpdate runs when the source list is nil");

Console.WriteLine("ViewList2 slice 017 checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class CatalogSource : IViewList2EffectCatalogSource
{
    public IReadOnlyList<TViewList2EffectCatalogSourceItem> Effects { get; set; } = [];
    public IReadOnlyList<TViewList2FoundryCatalogSourceItem>? FoundryItems { get; set; } = [];
    public IReadOnlyList<TViewList2EffectCatalogSourceItem> GetItemEffects() => Effects;
    public IReadOnlyList<TViewList2FoundryCatalogSourceItem>? GetFoundryItems() => FoundryItems;
}

sealed class CatalogView : IViewList2EffectCatalogPresentation
{
    public sealed record EffectRow(string Text, object Identity);
    public sealed record FoundryRow(string Caption, object Identity, string Name,
        object SubItemIdentity, string Count, string Rate);

    public int EffectListSelection { get; set; } = -1;
    public int ComboSelection { get; set; } = -1;
    public int EffectAuxiliaryCount { get; set; }
    public int FoundrySelection { get; set; } = -1;
    public int EffectListSelectedIndex => EffectListSelection;
    public int EffectComboSelectedIndex => ComboSelection;
    public int EffectItemAuxiliaryListCount => EffectAuxiliaryCount;
    public int FoundrySelectedIndex => FoundrySelection;
    public List<EffectRow> EffectRows { get; } = [];
    public List<EffectRow> ComboRows { get; } = [];
    public List<FoundryRow> FoundryRows { get; } = [];
    public int FoundryBeginCount { get; private set; }
    public int FoundryEndCount { get; private set; }

    public void ClearEffectList() { EffectRows.Clear(); EffectListSelection = -1; }
    public void AddEffectListItem(string text, object sourceIdentity) => EffectRows.Add(new(text, sourceIdentity));
    public void SetEffectListSelectedIndex(int index) => EffectListSelection = index;
    public void ClearEffectCombo() { ComboRows.Clear(); ComboSelection = -1; }
    public void AddEffectComboItem(string text, object sourceIdentity) => ComboRows.Add(new(text, sourceIdentity));
    public void SetEffectComboSelectedIndex(int index) => ComboSelection = index;
    public void BeginFoundryUpdate() => FoundryBeginCount++;
    public void ClearFoundryItems() { FoundryRows.Clear(); FoundrySelection = -1; }
    public void AddFoundryRow(string caption, object rowIdentity, string itemName,
        object subItemIdentity, string itemCount, string itemRate)
        => FoundryRows.Add(new(caption, rowIdentity, itemName, subItemIdentity, itemCount, itemRate));
    public void SetFoundrySelectedIndex(int index) => FoundrySelection = index;
    public void EndFoundryUpdate() => FoundryEndCount++;
}
