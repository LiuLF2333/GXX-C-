using GameOfGeeM2.CSharp.M2Engine;

var runtime = new TestRuntime();
var environment = new TestEnvironment();
var nilManager = new ItemManager(runtime);
nilManager.AddItem(null);
Check(nilManager.ItemCount == 1,
    "production AddItem stores a nil entry, matching inherited Delphi TList.Add");
nilManager.Run();
Check(runtime.ReportedException is NullReferenceException,
    "the later Delphi-style scan dereferences nil and reports the failure from Run");
nilManager.Dispose();

var itemManager = new ItemManager(runtime);
var item = new ItemObject(runtime) { Environment = environment, MapX = 4, MapY = 7 };
itemManager.AddItem(item);
Check(itemManager.ItemCount == 1 && ReferenceEquals(itemManager.FindItem(environment, 4, 7), item),
    "production manager retains and finds a non-nil item");
itemManager.Dispose();
Check(environment.DeleteCalls == 1 && item.Environment is null,
    "production manager disposal removes live entries from their environments");

Console.WriteLine("Wave9/060 ItemEvent nil-insertion compatibility checks passed.");

var nullEnvironmentRuntime = new TestRuntime { TickCount = 100 };
var nullEnvironmentManager = new ItemManager(nullEnvironmentRuntime);
nullEnvironmentManager.AddItem(new ItemObject(nullEnvironmentRuntime));
nullEnvironmentRuntime.TickCount = 351;
nullEnvironmentManager.Run();
Check(nullEnvironmentRuntime.ReportedException is NullReferenceException,
    "a live, non-expired item with no environment follows Delphi's failed map-flag dereference and manager exception handler");
nullEnvironmentManager.Dispose();

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestRuntime : IItemEventRuntime
{
    public uint TickCount { get; set; } = 100;
    public uint ClearDropOnFloorItemTime => uint.MaxValue;
    public uint FloorItemCanPickUpTime => uint.MaxValue;
    public IItemStandardRecord? GetStandardItem(ushort itemIndex) => null;
    public void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description) { }
    public Exception? ReportedException { get; private set; }
    public void ReportItemManagerException(Exception exception) => ReportedException = exception;
}

sealed class TestEnvironment : IItemEnvironment
{
    public int DeleteCalls { get; private set; }
    public bool IsInstanceMap => false;
    public bool IsInstanceMapCreated => true;
    public string MapName => "test";
    public bool DeleteFromMap(int x, int y, ItemObject item)
    {
        DeleteCalls++;
        return true;
    }
}
