using System.Text;
using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

DropItemEffectLayout.Validate();
var runtime = new TestRuntime();
using var manager = new TDropItemsMgr(runtime, new XorCoordinateCodec());
Check(manager.ActiveItemCount == 0 && manager.AvailableItemCount == 512, "initial pool");

using (var extensible = new CountingDropItemsMgr(runtime))
{
    extensible.AddDropItem(41, 7, 9, "virtual", 0, out _);
    Check(extensible.GetItemByID(41) is not null && extensible.GetItemByID(42) is null,
        "virtual ID search returns the matching item and insertion point for a miss");
    Check(extensible.GetItemListByPoint(7, 9) is not null && extensible.GetItemListIndexByY(9) == 1,
        "virtual point search returns the matching tile and Y insertion index");
    Check(extensible.IdCompareCalls > 0 && extensible.IdSearchCalls >= 3 &&
          extensible.PointCompareCalls > 0 && extensible.PointSearchCalls >= 3,
        "all four protected virtual Delphi extension hooks receive lookup dispatch");
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp936 = Encoding.GetEncoding(936);
string fiftyChinese = new('中', 50);
using (var shortStringManager = new TDropItemsMgr(runtime))
{
    DropItem shortStringItem = shortStringManager.AddDropItem(1, 0, 0, fiftyChinese, 0, out _);
    Check(cp936.GetByteCount(fiftyChinese) == 100, "fixture exceeds short-string capacity in CP936 bytes");
    Check(shortStringItem.DBName == new string('中', 30) && cp936.GetByteCount(shortStringItem.DBName) == 60,
        "initial database name is truncated to the 60-byte CP936 short-string limit");
}

DropItem a = manager.AddDropItem(30, 10, 20, "third", 0, out bool isNew);
Check(isNew && a.Visible && manager.Count == 1, "new item initialization");
DropItemEffect effect = new() { ItemEffectIndex = 7, FileIndex = 4, StartIndex = 11, Time = 90 };
runtime.Effects.Add(effect);
DropItem b = manager.AddDropItem(10, 10, 20, "effect", 7, out isNew);
Check(isNew && b.ItemEffectFrame == 11 && b.ItemEffect.FileIndex == 4, "effect metadata");
Check(ReferenceEquals(manager.GetItemListByPoint(10, 20)![0], b), "effect item is inserted first at occupied tile");
DropItem c = manager.AddDropItem(20, 5, 20, "middle", 0, out isNew);
Check(isNew && manager.GetItemByID(10) == b && manager.GetItemByID(20) == c && manager.GetItemByID(30) == a, "sorted ID lookup");
Check(manager.Count == 2 && manager[0]!.X == new XorCoordinateCodec().Encode(5), "point coordinate encoding and ordering");

DropItem sameId = manager.AddDropItem(10, 99, 99, "renamed", 99, out isNew);
Check(!isNew && ReferenceEquals(sameId, b) && sameId.DBName == "renamed" && sameId.X == new XorCoordinateCodec().Encode(10), "duplicate updates database name only");

// Draw lists prefer shown names, then fill remaining slots with visible items, never exceeding 3.
runtime.NameLookups["renamed"] = new DropItemDisplayInfo(true);
runtime.NameLookups["third"] = new DropItemDisplayInfo(true);
runtime.NameLookups["fourth"] = new DropItemDisplayInfo(true);
manager.AddDropItem(40, 10, 20, "fourth", 0, out _);
manager.AddDropItem(50, 10, 20, "fifth", 0, out _);
PointDropItemList point = manager.GetItemListByPoint(10, 20)!;
point.RefreshDrawList(resetShowItem: true);
Check(point.DrawCount == 3, "draw list cap");
Check(point.DrawItems[0].ID == 10 && point.DrawItems[1].ID == 30 && point.DrawItems[2].ID == 40, "shown names selected in item order and capped");
Check(point[3]!.NameImageInfo.Width == 0 && point[3]!.NameImageInfo.ImageIndices is null, "non-drawn image cache cleared");

DropItem? removed = manager.DelDropItem(20, out ushort oldX, out ushort oldY);
Check(ReferenceEquals(removed, c) && oldX == 5 && oldY == 20 && !c.Visible, "delete returns decoded coordinates and hides item");
Check(manager.GetItemByID(20) is null && manager.GetItemListByPoint(5, 20) is null, "delete removes ID and empty point indexes");

// Delphi removes from the point's backing FList but leaves its transient FDrawList
// untouched until the next RefreshDrawList call. The deleted record is made invisible
// before it is removed from FList, so the stale draw pointer is observable but hidden.
var transientA = manager.AddDropItem(61, 7, 8, "transient-a", 0, out _);
_ = manager.AddDropItem(62, 7, 8, "transient-b", 0, out _);
PointDropItemList transientPoint = manager.GetItemListByPoint(7, 8)!;
transientPoint.RefreshDrawList();
Check(transientPoint.DrawItems.Any(item => item.ID == 61), "precondition: first item is in the draw snapshot");
_ = manager.DelDropItem(61, out _, out _);
Check(transientPoint.Count == 1 && transientPoint.DrawItems.Any(item => ReferenceEquals(item, transientA) && !item.Visible),
    "delete leaves the invisible record in the draw snapshot until refresh");
transientPoint.RefreshDrawList();
Check(transientPoint.DrawItems.All(item => item.ID != 61), "refresh rebuilds draw snapshot after deletion");
int availableBeforeClear = manager.AvailableItemCount;
int activeBeforeClear = manager.ActiveItemCount;
manager.Clear();
Check(manager.ActiveItemCount == 0 && manager.Count == 0 && manager.AvailableItemCount == Math.Min(512, availableBeforeClear + activeBeforeClear), "clear returns active records to capped pool");

// Public Lock/UnLock is recursive and serializes callers, matching the explicit Delphi critical-section contract.
manager.Lock();
manager.Lock();
manager.AddDropItem(1, 1, 1, "locked", 0, out _);
manager.UnLock();
manager.UnLock();
Check(manager.GetItemByID(1) is not null, "recursive lock");

Console.WriteLine("DropItemsMgr behavior checks passed.");

sealed class TestRuntime : IDropItemsRuntime
{
    public uint TickCount { get; set; } = 1234;
    public bool PluginEnabled { get; set; } = true;
    public DropItemEffectList Effects { get; } = new();
    public Dictionary<string, DropItemDisplayInfo> NameLookups { get; } = new(StringComparer.Ordinal);
    public DropItemEffectList.Entry? GetEffect(int effectIndex) => Effects.Get(effectIndex);
    public DropItemDisplayInfo? FindShowItem(string databaseName) => NameLookups.GetValueOrDefault(databaseName);
}

sealed class XorCoordinateCodec : IDropCoordinateCodec
{
    private const ushort Mask = 0x5A3C;
    public ushort Encode(ushort coordinate) => unchecked((ushort)(coordinate ^ Mask));
    public ushort Decode(ushort coordinate) => unchecked((ushort)(coordinate ^ Mask));
}

sealed class CountingDropItemsMgr(IDropItemsRuntime runtime) : TDropItemsMgr(runtime)
{
    public int IdCompareCalls { get; private set; }
    public int IdSearchCalls { get; private set; }
    public int PointCompareCalls { get; private set; }
    public int PointSearchCalls { get; private set; }

    protected override int IDCompare(int id1, int id2)
    {
        IdCompareCalls++;
        return base.IDCompare(id1, id2);
    }

    protected override bool IDSearch(int id, out int index)
    {
        IdSearchCalls++;
        return base.IDSearch(id, out index);
    }

    protected override int PointCompare(ushort x1, ushort y1, ushort x2, ushort y2)
    {
        PointCompareCalls++;
        return base.PointCompare(x1, y1, x2, y2);
    }

    protected override bool PointSearch(ushort x, ushort y, out int index)
    {
        PointSearchCalls++;
        return base.PointSearch(x, y, out index);
    }
}
