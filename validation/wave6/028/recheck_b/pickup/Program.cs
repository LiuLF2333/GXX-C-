using GameOfGeeM2.CSharp.M2Engine;

static void Need(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new Runtime { TickCount = 500, FloorItemCanPickUpTime = 400 };
var env = new EnvironmentState();
using var item = new ItemObject(runtime) { Environment = env };
var owner = new OwnerState();
var dropper = new OwnerState();
item.CanBePickedUpBy = owner;
item.DroppedBy = dropper;
item.CanPickUpTick = 100;

item.Run();
Need(ReferenceEquals(item.CanBePickedUpBy, owner) && ReferenceEquals(item.DroppedBy, dropper),
    "pickup claim remains through the exact configured duration; source uses strict greater-than");

runtime.TickCount = 501;
item.Run();
Need(item.CanBePickedUpBy is null && item.DroppedBy is null,
    "both owner and dropper restrictions clear once unsigned elapsed time exceeds threshold");

// Ghost participants are dropped independently even before the timeout expires.
runtime.TickCount = 700;
item.CanPickUpTick = 700;
var ghostOwner = new OwnerState { IsGhost = true };
var liveDropper = new OwnerState();
item.CanBePickedUpBy = ghostOwner;
item.DroppedBy = liveDropper;
item.Run();
Need(item.CanBePickedUpBy is null && ReferenceEquals(item.DroppedBy, liveDropper),
    "ghost owner clears while live dropper is retained");

var liveOwner = new OwnerState();
var ghostDropper = new OwnerState { IsGhost = true };
item.CanBePickedUpBy = liveOwner;
item.DroppedBy = ghostDropper;
item.Run();
Need(ReferenceEquals(item.CanBePickedUpBy, liveOwner) && item.DroppedBy is null,
    "live owner remains while ghost dropper clears");

// The Delphi expression is LongWord subtraction, so elapsed time wraps around.
runtime.TickCount = 3;
item.CanPickUpTick = uint.MaxValue - 2;
item.FloorItemCanPickUpTime = 6;
item.CanBePickedUpBy = liveOwner;
item.DroppedBy = liveDropper;
item.Run();
Need(ReferenceEquals(item.CanBePickedUpBy, liveOwner), "wrapped elapsed 6 is not greater than a threshold of 6");
item.FloorItemCanPickUpTime = 5;
item.Run();
Need(item.CanBePickedUpBy is null && item.DroppedBy is null, "wrapped elapsed 6 exceeds a threshold of 4");

item.CanBePickedUpBy = new object();
item.DroppedBy = null;
item.FloorItemCanPickUpTime = uint.MaxValue;
runtime.TickCount = 10;
item.Run();
Need(item.CanBePickedUpBy is not null, "non-owner claim object is not discarded by ghost-state checks");

Console.WriteLine("ItemEvent pickup-claim timing and owner cleanup checks passed.");

sealed class Runtime : IItemEventRuntime
{
    public uint TickCount { get; set; }
    public uint ClearDropOnFloorItemTime => uint.MaxValue;
    public uint FloorItemCanPickUpTime { get; set; }
    public IItemStandardRecord? GetStandardItem(ushort itemIndex) => null;
    public void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description) { }
    public void ReportItemManagerException(Exception exception) => throw exception;
}

sealed class EnvironmentState : IItemEnvironment
{
    public bool IsInstanceMap => false;
    public bool IsInstanceMapCreated => true;
    public string MapName => "test";
    public bool DeleteFromMap(int x, int y, ItemObject item) => true;
}

sealed class OwnerState : IItemOwnerState
{
    public bool IsGhost { get; init; }
}

