using GameOfGeeM2.CSharp.ClientHge;
using System.Text;

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
var map = new TStringHashMap(0, Encoding.Latin1);
Check(map.BucketCount == 4, "min capacity");
Check(map.TryAdd("a", (nint)1), "add first");
Check(!map.TryAdd("a", (nint)99), "duplicate add");
Check(map.TryGetValue("a", out var av) && av == (nint)1, "lookup");
map.AddOrSet("a", (nint)2);
Check(map.Count == 1 && map["a"] == (nint)2, "set existing");
Check(!map.TryGetValue("missing", out var missing) && missing == 0, "missing lookup");
// Force several growths and confirm all values survive rehash.
for (int i = 0; i < 300; i++) map.AddOrSet("key" + i, (nint)(i + 10));
for (int i = 0; i < 300; i++) Check(map.TryGetValue("key" + i, out var v) && v == (nint)(i + 10), "rehash " + i);
Check(map.Count == 301 && map.BucketCount >= 512, "growth size");
var values = map.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
Check(values.Count == map.Count, "enumeration");
Check(map.Remove("key42") && !map.Remove("key42") && !map.IsContainKey("key42"), "remove");
Check(map.Modify("key41", (nint)12345) && map["key41"] == (nint)12345, "modify");
Check(map.HashOf("abc") == map.HashOf(Encoding.Latin1.GetBytes("abc")), "string byte hash");

// Delphi declares the key and pointer/integer hash overloads virtual. Exercise each
// managed override and ensure assigning a new key hashes once, using that bucket.
var virtualMap = new ProbeHashMap(8, Encoding.Latin1);
virtualMap.AddOrSet("once", (nint)17);
Check(virtualMap.StringHashCalls == 1, "new-key insertion calls virtual string hash once");
Check(virtualMap.TryGetValue("once", out var onceValue) && onceValue == (nint)17,
    "overridden hash bucket is used for insertion and lookup");
Check(virtualMap.StringHashCalls == 2, "lookup dispatches to overridden string hash");
_ = virtualMap.HashOf(42);
Check(virtualMap.IntegerHashCalls == 1, "integer hash overload is virtual");
byte[] data = [1, 2, 3];
_ = virtualMap.HashOf((ReadOnlySpan<byte>)data);
Check(virtualMap.SpanHashCalls == 1, "span hash overload is virtual");
unsafe
{
    fixed (byte* pointer = data)
        _ = virtualMap.HashOf((nint)pointer, data.Length);
}
Check(virtualMap.PointerHashCalls == 1, "pointer hash overload is virtual");
map.Clear();
Check(map.Count == 0 && !map.IsContainKey("a"), "clear");
Console.WriteLine("PASS StringHashMap: growth, duplicates, lookup, enumeration, remove, modify, clear, virtual hashes");

sealed class ProbeHashMap(int size, Encoding encoding) : TStringHashMap(size, encoding)
{
    public int StringHashCalls { get; private set; }
    public int SpanHashCalls { get; private set; }
    public int PointerHashCalls { get; private set; }
    public int IntegerHashCalls { get; private set; }

    public override uint HashOf(string key)
    {
        StringHashCalls++;
        return base.HashOf(key);
    }

    public override uint HashOf(ReadOnlySpan<byte> data)
    {
        SpanHashCalls++;
        return base.HashOf(data);
    }

    public override uint HashOf(nint data, int length)
    {
        PointerHashCalls++;
        return base.HashOf(data, length);
    }

    public override uint HashOf(int key)
    {
        IntegerHashCalls++;
        return base.HashOf(key);
    }
}
