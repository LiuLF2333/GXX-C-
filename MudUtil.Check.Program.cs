using System.Text;
using GameOfGeeM2.CSharp.Common;

var sorted = new TQuickList(sorted: true);
if (!sorted.AddRecord("B", 2) || !sorted.AddRecord("A", 1) || !sorted.AddRecord("C", 3))
    throw new Exception("sorted insertion failed");
if (sorted[0] != "A" || sorted[2] != "C" || sorted.GetIndex("B") != 1)
    throw new Exception("sorted order or lookup mismatch");
if (sorted.AddRecord("B", 99)) throw new Exception("duplicate key was accepted");

var folded = new TQuickList();
if (!folded.AddRecord("Alice", 7) || !folded.AddRecord("alice", 8) || folded.Count != 1 || folded.GetIndex("ALICE") != 0)
    throw new Exception("case-insensitive insertion/lookup mismatch");
folded.AddRecord("Bob", 9);
if (folded.AddRecord("BOB", 10)) throw new Exception("multi-entry duplicate should be rejected");

var ids = new TQuickIDList();
ids.AddRecord("account-2", "Hero", 12, 4, true, Encoding.Latin1);
ids.AddRecord("account-1", new string('x', 35), 3, 2, false, Encoding.Latin1);
ids.AddRecord("account-1", "Mage", 4, 3, false, Encoding.Latin1);
if (ids.Accounts[0] != "account-1" || ids.GetChrList("account-1", out var chars) != 0 || chars?.Count != 2)
    throw new Exception("account grouping/order mismatch");
if (chars![0].CharacterName.Length != 30) throw new Exception("ShortString[30] truncation mismatch");
ids.DelRecord(0, "Mage");
if (ids.GetChrList("account-1", out chars) != 0 || chars?.Count != 1) throw new Exception("delete failed");
ids.DelRecord(0, chars![0].CharacterName);
if (ids.GetChrList("account-1", out chars) != -1) throw new Exception("empty account group was retained");
Console.WriteLine("MudUtil smoke checks passed");
