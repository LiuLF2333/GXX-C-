using System;
using System.IO;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

var host = new PickupHost();
var player = new TPlayObject { DummyPickupRuntime = host, m_nViewRange = 12, m_nCurrX = 10, m_nCurrY = 10 };
player.Runtime.TickCount = 500;

var farther = new ItemObject { CanPickUpTick = 0 };
var nearer = new ItemObject { CanPickUpTick = 0 };
player.VisibleGroundItems.Add(farther, farther, 16, 10);
player.VisibleGroundItems.Add(nearer, nearer, 12, 10);
host.PriorityAllowed.Add(farther);
host.PriorityAllowed.Add(nearer);
Check(ReferenceEquals(player.FindPriorityPickUpItem(false, false, 10), nearer),
    "selects the eligible item with the nearest Manhattan distance");

var tieFirst = new ItemObject { CanPickUpTick = 0 };
var tieSecond = new ItemObject { CanPickUpTick = 0 };
player.VisibleGroundItems = new VisibleGroundItemIndex();
player.VisibleGroundItems.Add(tieFirst, tieFirst, 9, 11);
player.VisibleGroundItems.Add(tieSecond, tieSecond, 11, 9);
host.PriorityAllowed.Clear();
host.PriorityAllowed.Add(tieFirst);
host.PriorityAllowed.Add(tieSecond);
Check(ReferenceEquals(player.FindPriorityPickUpItem(false, false, 10), tieFirst),
    "strict distance comparison keeps the first visible item on ties");

var wrappedEligible = new ItemObject { CanPickUpTick = uint.MaxValue - 2 };
var stillCooling = new ItemObject { CanPickUpTick = 498 };
player.VisibleGroundItems = new VisibleGroundItemIndex();
player.VisibleGroundItems.Add(wrappedEligible, wrappedEligible, 10, 10);
player.VisibleGroundItems.Add(stillCooling, stillCooling, 10, 10);
host.PriorityAllowed.Clear();
host.PriorityAllowed.Add(wrappedEligible);
host.PriorityAllowed.Add(stillCooling);
player.Runtime.TickCount = 3;
Check(ReferenceEquals(player.FindPriorityPickUpItem(false, false, 5), wrappedEligible),
    "uses modulo DWORD cooldown subtraction across tick wrap");

var playerDrop = new ItemObject { CanPickUpTick = 0, DroppedBy = new TBaseObject { m_btRaceServer = TBaseObject.RacePlayer } };
var deathDrop = new ItemObject { CanPickUpTick = 0, DroppedBy = new TBaseObject { m_btRaceServer = TBaseObject.RaceHero }, IsDeathDrop = true };
player.VisibleGroundItems = new VisibleGroundItemIndex();
player.VisibleGroundItems.Add(playerDrop, playerDrop, 10, 10);
player.VisibleGroundItems.Add(deathDrop, deathDrop, 10, 10);
host.PriorityAllowed.Clear();
host.PriorityAllowed.Add(playerDrop);
host.PriorityAllowed.Add(deathDrop);
Check(player.FindPriorityPickUpItem(false, false, 0) is null, "honors human-drop and death-drop toggles");
Check(ReferenceEquals(player.FindPriorityPickUpItem(true, false, 0), playerDrop), "allows configured player drops");
Check(ReferenceEquals(player.FindPriorityPickUpItem(false, true, 0), deathDrop), "allows configured death drops");

var outsideView = new ItemObject { CanPickUpTick = 0 };
player.VisibleGroundItems = new VisibleGroundItemIndex();
player.VisibleGroundItems.Add(outsideView, outsideView, 23, 10);
host.PriorityAllowed.Clear();
host.PriorityAllowed.Add(outsideView);
Check(player.FindPriorityPickUpItem(false, false, 0) is null, "uses configured view range on both axes");

host.MapAvailable = false;
Check(player.FindPriorityPickUpItem(false, false, 0) is null, "nil environment returns nil before scanning");
host.MapAvailable = true;
host.ThrowOnMapAvailability = true;
Check(player.FindPriorityPickUpItem(false, false, 0) is null, "map runtime exception is contained by the Delphi exception boundary");
Check(host.LastReportedOperation == nameof(TPlayObject.FindPriorityPickUpItem) && host.LastReportedStage == 1,
    "map runtime exception is reported at the environment-check stage");
host.ThrowOnMapAvailability = false;
var invalidBaseKey = new ItemObject { CanPickUpTick = 0 };
player.VisibleGroundItems = new VisibleGroundItemIndex();
player.VisibleGroundItems.Add(invalidBaseKey, new object(), 10, 10);
Check(player.FindPriorityPickUpItem(false, false, 0) is null, "invalid BaseObject cast is contained instead of silently treated as a non-item");
Check(host.LastReportedOperation == nameof(TPlayObject.FindPriorityPickUpItem) && host.LastReportedStage == 5,
    "invalid BaseObject cast preserves the Delphi cast failure stage");
player.VisibleGroundItems = new VisibleGroundItemIndex();
var priorityFailureItem = new ItemObject { CanPickUpTick = 0 };
player.VisibleGroundItems.Add(priorityFailureItem, priorityFailureItem, 10, 10);
host.ThrowOnPriority = true;
Check(player.FindPriorityPickUpItem(false, false, 0) is null, "Delphi exception boundary returns nil");
Check(host.LastReportedOperation == nameof(TPlayObject.FindPriorityPickUpItem) && host.LastReportedStage == 7,
    "reports the current Delphi error stage");

string? objBase = FindSourceFile("GameOfGeeM2", "M2Engine", "ObjBase.pas");
Check(objBase is not null, "find ObjBase.pas source anchor");
string source = File.ReadAllText(objBase!);
Check(source.Contains("function TAnimalObject.FindPriorityPickUpItem", StringComparison.Ordinal), "Delphi function anchor");
Check(source.Contains("MyGetTickCount - ItemObject.m_dwCanPickUpTick < PickScatterToPickTime", StringComparison.Ordinal), "Delphi tick grace anchor");
Check(source.Contains("if n02 < n01", StringComparison.Ordinal), "Delphi strict-distance tie anchor");
Check(source.Contains("Abs(VisibleMapItem.nX - m_nCurrX) <= m_nViewRange", StringComparison.Ordinal), "Delphi view-range anchor");
Console.WriteLine("Wave24 priority pickup checks passed.");

static string? FindSourceFile(params string[] segments)
{
    foreach (string start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
    {
        DirectoryInfo? current = new(start);
        while (current is not null)
        {
            string path = Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            if (File.Exists(path)) return path;
            current = current.Parent;
        }
    }
    return null;
}

sealed class PickupHost : IObjDummyPickupRuntime
{
    public bool MapAvailable { get; set; } = true;
    public bool ThrowOnMapAvailability { get; set; }
    public bool ThrowOnPriority { get; set; }
    public List<ItemObject> PriorityAllowed { get; } = new();
    public string? LastReportedOperation { get; private set; }
    public int LastReportedStage { get; private set; }
    public bool CheckCanPickItem(TPlayObject actor, ItemObject item) => true;
    public bool DoPickUpItem(TPlayObject actor, int x, int y, ItemObject item, bool isGamePet, bool isToGamePetBag) => false;
    public bool IsPickupMapAvailable(TPlayObject actor)
    {
        if (ThrowOnMapAvailability) throw new InvalidOperationException("map availability failure");
        return MapAvailable;
    }
    public bool IsPriorityPickupAllowed(TPlayObject actor, ItemObject item)
    {
        if (ThrowOnPriority) throw new InvalidOperationException("priority policy failure");
        return PriorityAllowed.Contains(item);
    }
    public void ReportPickupException(TPlayObject actor, string operation, Exception exception, int stage)
    {
        LastReportedOperation = operation;
        LastReportedStage = stage;
    }
}

namespace GameOfGeeM2.CSharp.M2Engine
{
    public interface IObjDummyPickupRuntime
    {
        bool CheckCanPickItem(TPlayObject actor, ItemObject item);
        bool DoPickUpItem(TPlayObject actor, int x, int y, ItemObject item, bool isGamePet, bool isToGamePetBag);
        bool IsPickupMapAvailable(TPlayObject actor);
        bool IsPriorityPickupAllowed(TPlayObject actor, ItemObject item);
        void ReportPickupException(TPlayObject actor, string operation, Exception exception, int stage);
    }

    public class TBaseObject
    {
        public const byte RacePlayer = 0;
        public const byte RaceHero = 1;
        public byte m_btRaceServer { get; set; }
    }

    public sealed class ItemObject
    {
        public bool IsGhost { get; set; }
        public uint CanPickUpTick { get; set; }
        public object? DroppedBy { get; set; }
        public bool IsDeathDrop { get; set; }
    }

    public sealed record VisibleGroundItem(ItemObject Item, object? BaseObject, int X, int Y);

    public sealed class VisibleGroundItemIndex
    {
        private readonly List<VisibleGroundItem> _items = new();
        public void Add(ItemObject item, object? baseObject, int x, int y) => _items.Add(new(item, baseObject, x, y));
        public IReadOnlyList<VisibleGroundItem> Snapshot() => _items.ToArray();
    }

    public sealed class TestObjectRuntime { public uint TickCount { get; set; } }

    public partial class TPlayObject : TBaseObject
    {
        public IObjDummyPickupRuntime? DummyPickupRuntime { get; set; }
        public VisibleGroundItemIndex VisibleGroundItems { get; set; } = new();
        public TestObjectRuntime Runtime { get; } = new();
        public int m_nCurrX { get; set; }
        public int m_nCurrY { get; set; }
        public int m_nViewRange { get; set; }
        public bool CheckCanPickItem(ItemObject? item) => item is not null && !item.IsGhost && (DummyPickupRuntime ?? throw new InvalidOperationException()).CheckCanPickItem(this, item);
    }
}
