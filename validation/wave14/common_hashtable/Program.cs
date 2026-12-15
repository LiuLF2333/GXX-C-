using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

// Count is the fixed bucket-array capacity; RecordCount tracks every node,
// including duplicate keys.
using var table = new THashTable(11);
Check(table.Count == 11 && table.RecordCount == 0, "capacity and initial record count");
Check(table.GetValue("missing") == string.Empty && table.GetInteger("missing") == -1 &&
      table.GetData("missing") is null, "missing key defaults");

using (var derived = new InspectableHashTable())
{
    Check(derived.Add("inherited", "visible", null) && derived.FindValue("inherited") == "visible" &&
          derived.FindValue("missing") is null, "protected Find remains available to subclasses");
}

// Find distinct colliding keys rather than assuming a hash implementation
// detail, then verify they remain independently addressable in one chain.
var keysByBucket = new Dictionary<int, string>();
string firstCollision = string.Empty;
string secondCollision = string.Empty;
for (int i = 0; i < 100 && secondCollision.Length == 0; i++)
{
    string key = "collision-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture);
    int bucket = table.IndexOf(key);
    if (keysByBucket.TryGetValue(bucket, out string? previous))
    {
        firstCollision = previous;
        secondCollision = key;
    }
    else
    {
        keysByBucket.Add(bucket, key);
    }
}
Check(secondCollision.Length != 0, "collision fixture found");
int collisionBucket = table.IndexOf(firstCollision);
Check(collisionBucket == table.IndexOf(secondCollision), "same bucket index");
Check(table.Add(firstCollision, "first", null, 17), "Add reports successful insertion");
Check(table.Add(secondCollision, "second", new object(), 23), "collision Add");
Check(table.GetValue(firstCollision) == "first" && table.GetValue(secondCollision) == "second" &&
      table.RecordCount == 2, "colliding keys compare by exact key");
Check(table.GetBucketItems(collisionBucket).Select(item => item.Key)
          .SequenceEqual(new[] { secondCollision, firstCollision }), "bucket enumeration is head first");

// Exact key equality is ordinal/case-sensitive; empty strings are valid keys
// and values, and empty values are distinct from missing-key status only via
// RecordCount / enumeration, as in the Pascal API.
Check(table.Add("Name", "upper", null) && table.Add("name", "lower", null), "case variants insert");
Check(table.GetValue("Name") == "upper" && table.GetValue("name") == "lower", "case-sensitive key lookup");
Check(table.Add(string.Empty, string.Empty, null), "empty key and value insert");
Check(table.GetValue(string.Empty) == string.Empty &&
      table.GetBucketItems(table.IndexOf(string.Empty)).Any(item => item.Key == string.Empty),
      "empty key is stored despite empty-value lookup result");

// Delphi string equality compares the actual UTF-16 sequence, without case
// folding or Unicode normalization. The source's Pointer(Name), Length(Name)
// CRC call hashes the first Length(Name) bytes of that UTF-16 storage.
Check(new THashTable(257).HashOf("a") == 0xB01B, "single-character UTF-16 prefix hash");
Check(new THashTable(257).HashOf("abc") == 0xF1B3, "odd-length UTF-16 prefix hash");
Check(new THashTable(257).HashOf("中文") == 0x5D70, "non-ASCII UTF-16 prefix hash");
char[] longHashInput = Enumerable.Repeat('a', 65).ToArray();
char[] unsampledByteChange = (char[])longHashInput.Clone();
unsampledByteChange[2] = 'b'; // UTF-16 bytes 4 and 5 are skipped by the source's step=3 scan.
char[] sampledByteChange = (char[])longHashInput.Clone();
sampledByteChange[0] = 'b';
var hashTableForLongStrings = new THashTable(257);
Check(hashTableForLongStrings.HashOf(new string(longHashInput)) ==
      hashTableForLongStrings.HashOf(new string(unsampledByteChange)),
      "long Delphi string hash samples byte offsets, not every character");
Check(hashTableForLongStrings.HashOf(new string(longHashInput)) !=
      hashTableForLongStrings.HashOf(new string(sampledByteChange)),
      "long Delphi string hash observes sampled byte changes");
Check(THashTable.HashIndex(0) == 207 && THashTable.HashIndex(12345) == 132,
      "integer HashIndex CRC and modulo");
Check(table.Add("é", "composed", null) && table.Add("e\u0301", "decomposed", null),
      "normalization variants insert");
Check(table.GetValue("é") == "composed" && table.GetValue("e\u0301") == "decomposed",
      "Unicode keys compare by UTF-16 sequence");

// Duplicate writes push a new head and reset fields not assigned by that API.
var callerOwned = new Marker();
Check(table.Add("duplicate", "older", callerOwned, 41), "older duplicate");
Check(table.Add("duplicate", "newer", null), "newest duplicate");
Check(table.GetValue("duplicate") == "newer" && table.GetInteger("duplicate") == -1 &&
      table.GetData("duplicate") is null, "newest duplicate shadows older");
Check(table.Modify("duplicate", "modified") && table.GetValue("duplicate") == "modified" &&
      !table.Modify("absent", "ignored"), "Modify changes only newest match");
table.SetInteger("duplicate", 7);
table.SetInteger("absent", 8);
Check(table.GetInteger("duplicate") == 7 && table.GetInteger("absent") == -1,
      "integer setter updates existing node only");

table["duplicate"] = "value-setter";
Check(table.RecordCount == 10 && table.GetValue("duplicate") == "value-setter" &&
      table.GetInteger("duplicate") == -1 && table.GetData("duplicate") is null,
      "Values setter inserts a fresh node");
table.SetData("duplicate", callerOwned);
Check(table.RecordCount == 11 && table.GetValue("duplicate") == string.Empty &&
      ReferenceEquals(table.GetData("duplicate"), callerOwned) && table.GetInteger("duplicate") == -1,
      "Datas setter inserts a fresh node");

int duplicateBucket = table.IndexOf("duplicate");
Check(table.GetString(duplicateBucket) == string.Empty &&
      ReferenceEquals(table.GetItem(duplicateBucket), callerOwned), "Items/Strings read bucket head");
table.SetString(duplicateBucket, "bucket-value");
table.SetItem(duplicateBucket, null);
Check(table.GetValue("duplicate") == "bucket-value" && table.GetData("duplicate") is null,
      "Items/Strings setters mutate bucket head only");

table.Remove("duplicate");
Check(table.RecordCount == 10 && table.GetValue("duplicate") == "value-setter",
      "Remove deletes one newest exact match");
table.Delete(duplicateBucket);
Check(table.RecordCount == 9 && table.GetValue("duplicate") == "modified",
      "Delete deletes only the bucket head");
table.Remove("duplicate");
Check(table.RecordCount == 8 && table.GetValue("duplicate") == "older" &&
      ReferenceEquals(table.GetData("duplicate"), callerOwned), "older duplicate remains reachable");

// Empty buckets return Delphi's nil/empty defaults; writes through bucket
// properties are no-ops. Clearing frees nodes but never caller-owned Data.
int missingBucket = table.IndexOf("never-added");
Check(table.GetItem(missingBucket) is null && table.GetString(missingBucket) == string.Empty,
      "empty bucket getter defaults");
table.SetItem(missingBucket, new object());
table.SetString(missingBucket, "ignored");
Check(table.GetItem(missingBucket) is null && table.GetString(missingBucket) == string.Empty,
      "empty bucket setters do nothing");
table.Clear();
Check(table.Count == 11 && table.RecordCount == 0 && !callerOwned.IsDisposed,
      "Clear preserves capacity and caller-owned Data");

bool zeroSizeFault = false;
try { _ = new THashTable(0).IndexOf("key"); }
catch (DivideByZeroException) { zeroSizeFault = true; }
Check(zeroSizeFault, "zero-size table preserves modulo-by-zero failure");

Console.WriteLine("Common HashTable Wave14 checks passed.");

sealed class Marker : IDisposable
{
    public bool IsDisposed { get; private set; }
    public void Dispose() => IsDisposed = true;
}

sealed class InspectableHashTable : THashTable
{
    public InspectableHashTable() : base(5) { }
    public string? FindValue(string name) => Find(name)?.Value;
}
