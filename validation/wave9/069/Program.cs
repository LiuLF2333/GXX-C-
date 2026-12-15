using GameOfGeeM2.CSharp.SelGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var pool = new TFixedMemoryPool(8, 3);
byte[] current = pool.GetMemory(out _) ?? throw new Exception("current allocation");
byte[] other = pool.GetMemory(out _) ?? throw new Exception("other allocation");
pool.FirstMemory();
PoolMemoryNode cursor = pool.MemoryIDItem ?? throw new Exception("iterator did not select first live block");
Check(ReferenceEquals(cursor.MemItem.MemBuffer, current), "iterator points at the allocation to be freed");
Check(pool.FreeMemory(current), "current block frees successfully");

// Delphi leaves FPollMemNode untouched; it now points to a free node, so IsEnd
// reports true even though another live node remains. NextMemory follows the freed
// node's cleared NextNode link and remains at end; FirstMemory restarts iteration.
Check(ReferenceEquals(pool.MemoryIDItem, cursor), "free leaves the production cursor on the same descriptor");
Check(pool.IsEnd, "freeing the current descriptor makes the production cursor end");
pool.NextMemory();
Check(pool.IsEnd && pool.MemoryIDItem is null,
    "advancing from the freed cursor reaches end and skips later live nodes");
pool.FirstMemory();
Check(!pool.IsEnd && ReferenceEquals(pool.MemoryIDItem?.MemItem.MemBuffer, other),
    "restarting the cursor reaches the remaining live block");

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FixedMemoryPool.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PortedFixedMemoryPool.cs"));
int pasStart = pas.IndexOf("function TFixedMemoryPool.FreeMemory", StringComparison.Ordinal);
int pasEnd = pas.IndexOf("function TFixedMemoryPool.GetFreeBlock", pasStart, StringComparison.Ordinal);
Check(pasStart >= 0 && pasEnd > pasStart, "Delphi FreeMemory source is available");
Check(!pas[pasStart..pasEnd].Contains("FPollMemNode", StringComparison.Ordinal),
    "Delphi FreeMemory does not reposition the iteration cursor");
int csharpStart = csharp.IndexOf("private bool FreeNodeLocked", StringComparison.Ordinal);
int csharpEnd = csharp.IndexOf("public void FirstMemory", csharpStart, StringComparison.Ordinal);
Check(csharpStart >= 0 && csharpEnd > csharpStart, "production free implementation is available");
Check(!csharp[csharpStart..csharpEnd].Contains("_pollMemNode", StringComparison.Ordinal),
    "production FreeNodeLocked leaves the iteration cursor untouched");

// SelGate's TList is the production iterator-based list. Delphi erases the node
// from its list by repairing the neighbors, while the erased iterator retains its
// own Next pointer so a caller can advance after deleting the current entry.
var list = new TList(4);
TListIterator firstEntry = list.push_back(new IntPtr(1)) ?? throw new Exception("first list entry");
TListIterator currentEntry = list.push_back(new IntPtr(2)) ?? throw new Exception("current list entry");
TListIterator nextEntry = list.push_back(new IntPtr(3)) ?? throw new Exception("next list entry");
Check(list.erase(currentEntry), "production TList erases current iterator");
Check(ReferenceEquals(firstEntry.Next, nextEntry) && ReferenceEquals(nextEntry.Prior, firstEntry),
    "production TList unlinks current iterator from both neighbors");
Check(ReferenceEquals(currentEntry.Next, nextEntry),
    "production TList preserves erased iterator Next for advance-after-erase traversal");
Check(ReferenceEquals(currentEntry.Prior, firstEntry),
    "production TList leaves the erased iterator payload unchanged like Delphi");

string simplePas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SimpleClass.pas"));
int eraseStart = simplePas.IndexOf("function TList.erase", StringComparison.Ordinal);
int eraseEnd = simplePas.IndexOf("function TList.find", eraseStart, StringComparison.Ordinal);
Check(eraseStart >= 0 && eraseEnd > eraseStart, "Delphi TList.erase source is available");
Check(!simplePas[eraseStart..eraseEnd].Contains("Position.Next :=", StringComparison.Ordinal) &&
      !simplePas[eraseStart..eraseEnd].Contains("Position.Prior :=", StringComparison.Ordinal),
    "Delphi erase does not clear the erased iterator's own links");

Console.WriteLine("Wave9/069 cursor-delete compatibility checks passed.");
