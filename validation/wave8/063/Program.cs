using System.Buffers.Binary;
using GameOfGeeM2.CSharp.M2Engine;

static void Assert(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + message);
}

static byte[] Pack(params ushort[] values)
{
    var result = new byte[values.Length * sizeof(ushort)];
    for (var index = 0; index < values.Length; index++)
        BinaryPrimitives.WriteUInt16LittleEndian(result.AsSpan(index * sizeof(ushort)), values[index]);
    return result;
}

var items = new ClientPickItemsCfg();
items.SetData(Pack(0x8007, 0x4002));
var initial = items.GetData();

Assert(!NegativeOddBufferLengthPolicy.SetData(items, null, -1), "negative odd length exits before dereferencing buffer");
Assert(items.GetData().SequenceEqual(initial), "negative odd length preserves current entries");
Assert(!NegativeOddBufferLengthPolicy.SetData(items, new byte[] { 0xFF }, 1), "positive odd length exits");
Assert(items.GetData().SequenceEqual(initial), "positive odd length also preserves current entries");

try
{
    NegativeOddBufferLengthPolicy.SetData(items, Array.Empty<byte>(), -2);
    throw new InvalidOperationException("Expected the even negative length to fail during resize");
}
catch (ArgumentOutOfRangeException)
{
    Assert(items.GetData().SequenceEqual(initial), "failed negative even resize preserves current entries");
}

Assert(NegativeOddBufferLengthPolicy.SetData(items, Pack(0xC001), 2), "even nonnegative length delegates to the port");
Assert(items.Count == 1 && items.CheckCanPickItem(1), "delegated replacement is applied");

Console.WriteLine("Negative odd buffer-length policy tests passed.");
