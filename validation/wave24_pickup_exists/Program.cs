using System;
using System.IO;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var index = new VisibleGroundItemIndex();
var runtime = new TestItemRuntime();
var item = new ItemObject(runtime) { MapX = 7, MapY = 9 };
Check(index.Add(item), "first identity registration succeeds");
Check(!index.Add(item), "TKeyItemList duplicate key is rejected");
Check(index.TryGetByIdentity(item, out var entry), "registered item resolves by identity");
Check(ReferenceEquals(entry.Item, item) && ReferenceEquals(entry.BaseObject, item), "default BaseObject is item identity");
Check(entry.X == 7 && entry.Y == 9, "default coordinates follow item");
Check(index.Snapshot().Count == 1, "snapshot preserves insertion count");
Check(index.Add(new ItemObject(runtime) { MapX = 10, MapY = 11 }), "second key registration succeeds");
Check(index.Snapshot()[0].Item == item && index.Snapshot()[1].X == 10, "snapshot retains registration order");
Check(index.Remove(item), "identity removal succeeds");
Check(!index.TryGetByIdentity(item, out _), "removed item no longer resolves");

var ghost = new ItemObject(runtime);
ghost.MakeGhost();
var ghostIndex = new VisibleGroundItemIndex();
ghostIndex.Add(ghost);
Check(ghostIndex.TryGetByIdentity(ghost, out _), "index preserves identity registration for the owner check");
Check(VisibleGroundItemExistencePolicy.Check(ghostIndex, ghost) is null, "owner check rejects ghost before visibility return");

var wrongBaseIndex = new VisibleGroundItemIndex();
wrongBaseIndex.Add(item, new object(), 7, 9);
Check(VisibleGroundItemExistencePolicy.Check(wrongBaseIndex, item) is null, "owner check rejects a mismatched BaseObject pointer");
var validIndex = new VisibleGroundItemIndex();
validIndex.Add(item);
Check(ReferenceEquals(VisibleGroundItemExistencePolicy.Check(validIndex, item), item), "owner check returns only the exact visible item");

var sourceRoot = new DirectoryInfo(AppContext.BaseDirectory);
while (sourceRoot is not null && !File.Exists(Path.Combine(sourceRoot.FullName, "M2Engine", "ObjDummy.pas")))
    sourceRoot = sourceRoot.Parent;
if (sourceRoot is null) throw new DirectoryNotFoundException("Could not locate GameOfGeeM2/M2Engine source files.");
var source = File.ReadAllText(Path.Combine(sourceRoot.FullName, "M2Engine", "ObjDummy.pas"));
Check(source.Contains("CheckItemExists(m_SelItemObject)", StringComparison.Ordinal), "Delphi CheckItemExists anchor");
Check(source.Contains("VisibleMapItem := m_VisibleItems.GetItemByKey", StringComparison.Ordinal) ||
      File.ReadAllText(Path.Combine(sourceRoot.FullName, "M2Engine", "ObjBase.pas"))
          .Contains("VisibleMapItem := m_VisibleItems.GetItemByKey", StringComparison.Ordinal), "Delphi visible-item key lookup anchor");
Console.WriteLine("Wave24 visible-item identity checks passed.");

sealed class TestItemRuntime : IItemEventRuntime
{
    public uint TickCount => 0;
    public uint ClearDropOnFloorItemTime => 60_000;
    public uint FloorItemCanPickUpTime => 0;
    public IItemStandardRecord? GetStandardItem(ushort itemIndex) => null;
    public void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description) { }
    public void ReportItemManagerException(Exception exception) => throw exception;
}
