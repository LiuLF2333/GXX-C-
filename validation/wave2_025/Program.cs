using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Count is bucket capacity; RecordCount is current chain-node count.
using var table = new THashTable(8);
Check(table.Count == 8 && table.RecordCount == 0, "constructor count semantics");
Check(table.GetValue("missing") == "" && table.GetInteger("missing") == -1 && table.GetData("missing") is null,
    "missing lookups");

var ownedByCaller = new TestData();
Check(table.Add("same", "older", ownedByCaller, 42), "Add result");
Check(table.Add("same", "newer", null), "duplicate Add result");
Check(table.RecordCount == 2 && table.GetValue("same") == "newer", "duplicate insertion is head-first");
Check(table.GetInteger("same") == -1 && ReferenceEquals(table.GetData("same"), null), "newest node fields");
Check(table.Modify("same", "modified") && table.GetValue("same") == "modified", "Modify newest duplicate");
table.SetInteger("same", 7);
Check(table.GetInteger("same") == 7, "integer setter");

// Values[] and Datas[] writes each append a new node and reset unspecified fields.
table["same"] = "value-write";
Check(table.RecordCount == 3 && table.GetValue("same") == "value-write" && table.GetInteger("same") == -1,
    "Values setter inserts duplicate and defaults Int");
table.SetData("same", ownedByCaller);
Check(table.RecordCount == 4 && table.GetValue("same") == "" && ReferenceEquals(table.GetData("same"), ownedByCaller),
    "Datas setter inserts duplicate");
Check(table.GetInteger("same") == -1, "Datas setter defaults Int");

int bucket = table.IndexOf("same");
Check(table.GetString(bucket) == "" && ReferenceEquals(table.GetItem(bucket), ownedByCaller), "bucket head API");
table.SetString(bucket, "bucket-updated");
table.SetItem(bucket, null);
Check(table.GetValue("same") == "bucket-updated" && table.GetData("same") is null, "bucket head setters");

table.Remove("same");
Check(table.RecordCount == 3 && table.GetValue("same") == "value-write", "Remove deletes one newest matching node");
table.Delete(bucket);
Check(table.RecordCount == 2 && table.GetValue("same") == "modified", "Delete removes bucket head only");
table.Remove("same");
Check(table.RecordCount == 1 && table.GetValue("same") == "older", "Remove preserves earlier duplicate");
Check(ReferenceEquals(table.GetData("same"), ownedByCaller), "earlier opaque Data survives node removals");

table.Clear();
Check(table.RecordCount == 0 && table.Count == 8 && !ownedByCaller.IsDisposed, "Clear preserves bucket capacity and does not dispose caller-owned Data");

// HashIndex and string hash preserve the source's sampled CRC16 traversal.
Check(THashTable.HashIndex(0) == 207, "HashIndex(0)");
Check(THashTable.HashIndex(12345) == 132, "HashIndex(12345)");
Check(new THashTable(257).HashOf("a") == 0xB01B, "single-char Delphi UTF-16 prefix hashing");
Check(new THashTable(257).HashOf("abc") == 0xF1B3, "odd UTF-16 prefix hashing");
Check(new THashTable(257).HashOf("中文") == 0x5D70, "non-ASCII UTF-16 prefix hashing");

var zeroRejected = false;
try { _ = new THashTable(0).IndexOf("x"); }
catch (DivideByZeroException) { zeroRejected = true; }
Check(zeroRejected, "zero-size table retains modulo-by-zero behavior on hash operations");

Console.WriteLine("HashTable ownership, duplicate, bucket and hash checks passed.");

sealed class TestData : IDisposable
{
    public bool IsDisposed { get; private set; }
    public void Dispose() => IsDisposed = true;
}
