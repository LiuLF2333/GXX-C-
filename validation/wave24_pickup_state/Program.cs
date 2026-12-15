using GameOfGeeM2.CSharp.M2Engine;
using System.IO;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var runtime = new Runtime();
var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ObjBase.pas"));
Check(source.Contains("m_SelItemObject: TItemObject", StringComparison.Ordinal), "Delphi selected-item field anchor");
Check(source.Contains("m_PickUpItemFailList: TList", StringComparison.Ordinal), "Delphi failed-pick list anchor");
var first = new ItemObject(runtime);
var second = new ItemObject(runtime);
var state = new AnimalPickupState { SelectedItem = first };
state.AddFailedItem(first);
state.AddFailedItem(first);
state.AddFailedItem(second);
Check(ReferenceEquals(state.SelectedItem, first), "selected item preserves object identity");
Check(state.FailedItems.Count == 3, "TList.Add preserves order and duplicates");
Check(state.ContainsFailedItem(first) && state.ContainsFailedItem(second), "failed lookup compares references");
state.ClearFailedItems();
Check(state.FailedItems.Count == 0, "Clear removes references without disposing items");
Console.WriteLine("Animal pickup state checks passed");

sealed class Runtime : IItemEventRuntime
{
    public uint TickCount => 1;
    public uint ClearDropOnFloorItemTime => 1000;
    public uint FloorItemCanPickUpTime => 100;
    public IItemStandardRecord? GetStandardItem(ushort itemIndex) => null;
    public void LogItemDisappear(string mapName, int x, int y, string itemName, int makeIndex, string description) { }
    public void ReportItemManagerException(Exception exception) => throw exception;
}
