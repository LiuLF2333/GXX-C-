using System.Text;
using GameOfGeeM2.CSharp.Common;

string root = FindGameRoot();
CheckPascalSource(root);
CheckListBehavior();
CheckHashStorage();
CheckOwnership();
Console.WriteLine("Wave14 Common/HashObjList strict Release checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "HashObjList.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckPascalSource(string root)
{
    string source = File.ReadAllText(Path.Combine(root, "Common", "HashObjList.pas"));
    string add = MethodBody(source, "function THashObjectList.Add(");
    string remove = MethodBody(source, "procedure THashObjectList.Remove(");
    string delete = MethodBody(source, "procedure THashObjectList.Delete(");
    string clear = MethodBody(source, "procedure THashObjectList.Clear;");
    string hash = MethodBody(source, "function THashObjectList.HashOf(");
    string get = MethodBody(source, "function THashObjectList.Get(");
    string put = MethodBody(source, "procedure THashObjectList.Put(");

    Check(add.Contains("Bucket^.Next := Buckets[Hash]", StringComparison.Ordinal) &&
          add.Contains("Buckets[Hash] := Bucket", StringComparison.Ordinal) &&
          add.Contains("Inc(FRecordCount)", StringComparison.Ordinal),
        "Pascal Add prepends records and increments the record count");
    Check(remove.Contains("Prev := Find(Name)", StringComparison.Ordinal) &&
          remove.Contains("Prev^ := P^.Next", StringComparison.Ordinal) &&
          remove.Contains("Dec(FRecordCount)", StringComparison.Ordinal),
        "Pascal Remove unlinks only the first exact chain match and adjusts count");
    Check(delete.Contains("Prev := @Buckets[Index]", StringComparison.Ordinal) &&
          delete.Contains("Prev^ := P^.Next", StringComparison.Ordinal) &&
          delete.Contains("Dec(FRecordCount)", StringComparison.Ordinal),
        "Pascal Delete removes the selected bucket head and adjusts count");
    Check(clear.Contains("FRecordCount := 0", StringComparison.Ordinal) &&
          clear.Contains("Dispose(P)", StringComparison.Ordinal) &&
          !clear.Contains("Dispose(P^.Item)", StringComparison.Ordinal),
        "Pascal Clear frees chain nodes, resets count, and does not free item payloads");
    Check(hash.Contains("CRC16(Pointer(Name), Length(Name), 0)", StringComparison.Ordinal),
        "Pascal HashOf passes Length(Name) raw bytes from the native string storage");
    Check(get.Contains("PHashItem(Buckets[Index]).Item", StringComparison.Ordinal) &&
          put.Contains("PHashItem(Buckets[Index]).Item := Value", StringComparison.Ordinal),
        "Pascal Objects index reads and writes the head node payload only");
}

static string MethodBody(string source, string signature)
{
    int start = source.IndexOf(signature, StringComparison.Ordinal);
    if (start < 0) throw new InvalidOperationException("FAILED: Delphi method not found: " + signature);
    int nextFunction = source.IndexOf("\nfunction THashObjectList.", start + signature.Length, StringComparison.Ordinal);
    int nextProcedure = source.IndexOf("\nprocedure THashObjectList.", start + signature.Length, StringComparison.Ordinal);
    int boundary = nextFunction < 0 ? nextProcedure :
        nextProcedure < 0 ? nextFunction : Math.Min(nextFunction, nextProcedure);
    if (boundary < 0) boundary = source.Length;
    int end = source.LastIndexOf("\nend;", boundary - 1, StringComparison.Ordinal);
    if (end < 0) throw new InvalidOperationException("FAILED: Delphi method end not found: " + signature);
    return source[start..end];
}

static void CheckListBehavior()
{
    var list = new CollisionList(4);
    Check(list.MaxCount == 4 && list.Count == 0, "capacity and initial count");
    Check(list.IndexOf("a") == 1, "IndexOf returns the bucket number");
    Check(list.Add("first", new IntPtr(11)), "successful add result");
    Check(list.Add("last", new IntPtr(31)), "colliding key add");
    Check(list.Add("key", new IntPtr(21)), "first duplicate add");
    Check(list.Add("key", new IntPtr(22)), "duplicate keys are accepted");
    Check(list.Count == 4 && list[1] == new IntPtr(22), "bucket head is newest record");

    list.Remove("key");
    Check(list.Count == 3 && list[1] == new IntPtr(21), "Remove unlinks newest matching duplicate only");
    list[1] = new IntPtr(211);
    Check(list[1] == new IntPtr(211), "Objects setter updates only the bucket head payload");
    list.Delete(1);
    Check(list.Count == 2 && list[1] == new IntPtr(31), "Delete preserves collision-chain tail");
    list.Delete(1);
    Check(list.Count == 1 && list[1] == new IntPtr(11), "second Delete removes next bucket head");
    list.Remove("missing");
    Check(list.Count == 1, "missing Remove is a no-op");
    list.Clear();
    Check(list.Count == 0 && list[1] == IntPtr.Zero, "Clear empties buckets and count");

    using var modify = new CollisionList(2);
    modify.Add("x", new IntPtr(1));
    Check(!modify.Modify("x", "new") && modify[1] == new IntPtr(1), "Modify leaves records unchanged");

    var empty = new THashObjectList(0);
    Check(empty.MaxCount == 0 && empty.Count == 0, "zero buckets can be constructed");
    try
    {
        empty.Add("x", IntPtr.Zero);
        throw new InvalidOperationException("FAILED: zero-size add should divide by zero");
    }
    catch (DivideByZeroException) { }
}

static void CheckHashStorage()
{
    var utf16 = new THashObjectList(17);
    var ansi = new THashObjectList(17, Encoding.Latin1);
    Check(utf16.HashOf("A") == CrcOf(new byte[] { 0x41 }), "Unicode Delphi hashes Length(string) bytes");
    Check(ansi.HashOf("A") == CrcOf(new byte[] { 0x41 }), "ANSI Delphi hashes encoded byte storage");
    Check(utf16.HashOf("中") == CrcOf(new byte[] { 0x2D }), "Unicode path takes first byte of UTF-16LE");
    Check(ansi.HashOf("中") != utf16.HashOf("中"), "encoding selects legacy ANSI storage");
    Check(utf16.HashOf("\uD800") == CrcOf(new byte[] { 0x00 }), "unpaired surrogate uses its raw UTF-16LE byte");
    Check(THashObjectList.HashIndex(123) is >= 0 and < 2000, "integer helper reduces modulo 2000");
}

static void CheckOwnership()
{
    IntPtr payload = new(0x1234);
    var list = new CollisionList(2);
    list.Add("owned-by-caller", payload);
    list.Delete(1);
    Check(payload == new IntPtr(0x1234), "Delete leaves opaque payload value with caller");
    list.Add("owned-by-caller", payload);
    list.Clear();
    Check(payload == new IntPtr(0x1234), "Clear leaves opaque payload value with caller");
    list.Add("owned-by-caller", payload);
    list.Dispose();
    Check(payload == new IntPtr(0x1234), "Dispose leaves opaque payload value with caller");
}

static ushort CrcOf(ReadOnlySpan<byte> bytes)
{
    uint crc = 0xFFFF;
    foreach (byte value in bytes)
        crc = CrcByte(crc, value);
    crc = CrcByte(crc, 0);
    crc = CrcByte(crc, 0);
    return (ushort)crc;
}

static uint CrcByte(uint crc, byte value)
{
    ushort table = Table((byte)(crc >> 8));
    return table ^ ((crc << 8) & 0xFFFF) ^ value;
}

static ushort Table(byte value)
{
    uint crc = (uint)value << 8;
    for (int bit = 0; bit < 8; bit++)
        crc = (crc & 0x8000) != 0 ? (crc << 1) ^ 0x1021 : crc << 1;
    return (ushort)crc;
}

sealed class CollisionList(int size) : THashObjectList(size)
{
    public override uint HashOf(string name) => 1;
}
