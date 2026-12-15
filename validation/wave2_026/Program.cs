using GameOfGeeM2.CSharp.Common;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var list = new CollisionList(4);
Check(list.MaxCount == 4 && list.Count == 0, "bucket capacity and initial record count");
Check(list.IndexOf("key") == 1, "index is bucket index");
Check(list.Add("first", new IntPtr(11)), "successful add result");
Check(list.Add("last", new IntPtr(31)), "collision add");
Check(list.Add("key", new IntPtr(21)), "first key add");
Check(list.Add("key", new IntPtr(22)), "duplicate key accepted");
Check(list.Count == 4 && list[1] == new IntPtr(22), "bucket chain head is newest bucket member");

list.Remove("key");
Check(list.Count == 3 && list[1] == new IntPtr(21), "remove affects only newest matching duplicate");
list[1] = new IntPtr(211);
Check(list[1] == new IntPtr(211), "indexer setter modifies head pointer only");
list.Delete(1);
Check(list.Count == 2 && list[1] == new IntPtr(31), "delete removes head and retains chain tail");
list.Delete(1);
Check(list.Count == 1 && list[1] == new IntPtr(11), "delete removes next head in collision bucket");
list.Remove("missing");
Check(list.Count == 1, "missing remove is no-op");
list.Clear();
Check(list.Count == 0 && list[1] == IntPtr.Zero, "clear empties buckets");

var utf16 = new THashObjectList(17);
var ansi = new THashObjectList(17, System.Text.Encoding.Latin1);
Check(utf16.HashOf("A") == CrcOf(new byte[] { 0x41 }), "Unicode Delphi string hashes Length(string) bytes");
Check(ansi.HashOf("A") == CrcOf(new byte[] { 0x41 }), "ANSI Delphi string hashes encoded character bytes");
Check(utf16.HashOf("中") == CrcOf(new byte[] { 0x2D }), "Unicode hash truncates the first byte of UTF-16LE storage");
Check(ansi.HashOf("中") != utf16.HashOf("中"), "encoding can select legacy ANSI string storage");
Check(THashObjectList.HashIndex(123) is >= 0 and < 2000, "integer helper modulo range");

var empty = new THashObjectList(0);
try
{
    empty.Add("x", IntPtr.Zero);
    throw new InvalidOperationException("zero-size add should divide by zero");
}
catch (DivideByZeroException) { }

using var modify = new CollisionList(2);
modify.Add("x", new IntPtr(1));
Check(!modify.Modify("x", "new") && modify[1] == new IntPtr(1), "source Modify is a no-op with false result");

Console.WriteLine("HashObjList checks passed.");

static ushort CrcOf(ReadOnlySpan<byte> bytes)
{
    uint crc = 0xFFFF;
    foreach (byte b in bytes)
        crc = CrcByte(crc, b);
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
