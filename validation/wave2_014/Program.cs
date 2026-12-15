using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(Marshal.SizeOf<TBagItemRecord>() == 16, "Packed Delphi item size must be 16 bytes.");
Check(Marshal.OffsetOf<TBagItemRecord>(nameof(TBagItemRecord.StdMode)).ToInt32() == 4, "StdMode offset");
Check(Marshal.OffsetOf<TBagItemRecord>(nameof(TBagItemRecord.AC1)).ToInt32() == 8, "AC1 offset");

using var list = new TBagItemList(4);
IBagItem item50 = list.Add(50);
item50.StdMode = 3;
item50.Shape = 9;
item50.AC1 = 12;
item50.MAC1 = -5;
IBagItem item10 = list.Add(10);
IBagItem item90 = list.Add(90);
Check(list.Count == 3, "Count after inserts");
Check(list.Find(10) == item10, "Find returns the stored item reference.");
Check(ReferenceEquals(list.Add(50), item50), "Adding an existing key returns the existing record.");
Check(list.Count == 3, "Duplicate Add does not insert.");
Check(list.Find(11) is null, "Missing key returns null.");
Check(list.Find(90) == item90, "Find last sorted item.");

item50.MakeIndex = 55;
Check(list.Find(50) is null, "Mutating MakeIndex does not silently resort the list.");
Check(list.Find(55) == item50, "Search reads the current mutable item key at its stored position.");
list.Clear();
Check(list.Count == 0, "Clear empties list.");
list.Add(30);
list.Delete(-1);
list.Delete(1);
Check(list.Count == 1, "Delete ignores invalid indexes.");
list.Remove(new TBagItem { MakeIndex = 30 });
Check(list.Count == 1, "Remove by a foreign reference is a no-op.");
list.Remove(30);
Check(list.Count == 0, "Remove by key.");

list.Lock();
list.Lock();
list.Add(1);
list.UnLock();
list.UnLock();
Check(list.Count == 1, "Lock is reentrant.");

var source = new TBagItem { MakeIndex = -42, StdMode = 2, Shape = 7, Reserved = 0x1234, AC1 = int.MinValue, MAC1 = int.MaxValue };
TBagItemRecord record = source.ToRecord();
TBagItem copy = TBagItem.FromRecord(record);
Check(copy.MakeIndex == source.MakeIndex && copy.StdMode == source.StdMode && copy.Shape == source.Shape &&
      copy.Reserved == source.Reserved && copy.AC1 == source.AC1 && copy.MAC1 == source.MAC1,
    "Record adapter roundtrip");

Console.WriteLine("Wave2_014 BagItemList checks passed.");
