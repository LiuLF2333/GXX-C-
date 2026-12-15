using GameOfGeeM2.CSharp.Common;
using System.Text;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var list = new THashList(256);
list.Add("dup", new IntPtr(1));
var oldest = list.First!;
list.Add("dup", new IntPtr(2));
list.Add("tail", new IntPtr(3));
Check(list.Count == 3 && list.Find("dup") == new IntPtr(2), "newest duplicate lookup");
Check(list.First == oldest && list.First!.Next!.Item == new IntPtr(2), "Add iteration order");
list.Remove(oldest); // Delphi overload removes by key, so it removes the newest duplicate.
Check(list.Count == 2 && list.Find("dup") == new IntPtr(1), "node overload removes by key");
list.Insert("dup", new IntPtr(4));
Check(list.First!.Item == new IntPtr(4) && list.Find("dup") == new IntPtr(4), "Insert prepends");
Check(list.Exists("tail") && list.ExistsPos("missing") == -1, "exists APIs");
Check(list.Modify("tail", new IntPtr(5)) && list.Find("tail") == new IntPtr(5), "modify newest match");
Check(list.Prev(list.Last) is not null && list.Next(list.First) is not null, "ordered links");
Check(list.GetHash("123456789") == 0xF4, "source CRC8 table behavior");
list.Clear();
Check(list.Count == 0 && list.First is null && list.Last is null && !list.Exists("tail"), "clear");

var unicode = new THashList(257);
Check(unicode.GetHash("A") == 0x9479u, "CRC16 hashing consumes UTF-16 low byte and zero-extension bytes");
var wide = new THashList(65537);
Check(wide.GetHash("A") == 0x10000u, "CRC32 hash size mask for one UTF-16 code unit");

var collision = new THashList(1);
collision.Add("first", new IntPtr(10));
collision.Insert("second", new IntPtr(20));
Check(collision.Find("first") == new IntPtr(10) && collision.Find("second") == new IntPtr(20), "bucket collision chain");
Check(collision.First!.Key == "second" && collision.Last!.Key == "first", "collision list ordering");
Check(collision.TryLock(), "TryLock acquires unheld lock");
collision.UnLock();
Console.WriteLine("HashList duplicate/order/CRC smoke tests passed.");
