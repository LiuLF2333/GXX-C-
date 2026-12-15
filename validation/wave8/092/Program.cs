using GameOfGeeM2.CSharp.LoginGate;
using RunGateEDcode = GameOfGeeM2.CSharp.RunGateNewIocp2.EDcode;

static void Assert(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

static int GetEncodeSize(int length) => (length * 4 + 2) / 3;
static int GetDecodeSize(int length) => length * 3 / 4;

for (var length = 0; length <= 768; length++)
{
    var source = Enumerable.Range(0, length)
        .Select(i => (byte)((i * 73 + length * 19 + (i >> 2)) & 0xff))
        .ToArray();

    foreach (var (name, encode, decode, referenceEncode, referenceDecode) in new (
        string,
        Func<ReadOnlyMemory<byte>, byte[]>,
        Func<ReadOnlyMemory<byte>, byte[]>,
        Func<ReadOnlyMemory<byte>, byte[]>,
        Func<ReadOnlyMemory<byte>, byte[]>)[]
    {
        ("C/S", memory => Wave8_092_EDcodeVariantPolicy.EncodeC(memory.Span), memory => Wave8_092_EDcodeVariantPolicy.DecodeS(memory.Span), memory => EncodeReference(memory.Span, server: false), memory => DecodeReference(memory.Span, server: true)),
        ("S/C", memory => Wave8_092_EDcodeVariantPolicy.EncodeS(memory.Span), memory => Wave8_092_EDcodeVariantPolicy.DecodeC(memory.Span), memory => EncodeReference(memory.Span, server: true), memory => DecodeReference(memory.Span, server: false)),
    })
    {
        var encoded = encode(source);
        Assert(encoded.Length == GetEncodeSize(length), $"{name} encoded length {length}");
        Assert(encoded.All(value => value is >= 0x3c and < 0x7c), $"{name} alphabet {length}");
        Assert(encoded.AsSpan().SequenceEqual(referenceEncode(source)), $"{name} independent wire vector {length}");
        Assert(decode(encoded).AsSpan().SequenceEqual(referenceDecode(encoded)), $"{name} independent decoded result {length}");
        var roundTrip = decode(encoded);
        Assert(roundTrip.AsSpan().SequenceEqual(source), $"{name} round trip {length}: {Convert.ToHexString(source)} -> {Convert.ToHexString(encoded)} -> {Convert.ToHexString(roundTrip)}");
    }
}

var sample = Enumerable.Range(0, 12).Select(i => (byte)(i * 17 + 3)).ToArray();
var cEncoded = Wave8_092_EDcodeVariantPolicy.EncodeC(sample);
var sEncoded = Wave8_092_EDcodeVariantPolicy.EncodeS(sample);
var nEncoded = EDcode.Encode6BitBuf(sample);
Assert(!cEncoded.AsSpan().SequenceEqual(nEncoded), "C variant must retain its separate wire alphabet mapping");
Assert(!sEncoded.AsSpan().SequenceEqual(nEncoded), "S variant must retain its separate wire alphabet mapping");
Assert(!cEncoded.AsSpan().SequenceEqual(sEncoded), "C and S variants must remain distinct");

foreach (var destinationLength in Enumerable.Range(0, 12))
{
    var cDestination = Enumerable.Repeat((byte)0xff, destinationLength).ToArray();
    var sDestination = Enumerable.Repeat((byte)0xff, destinationLength).ToArray();
    var sourceLength = GetDecodeSize(destinationLength);
    var expectedC = Wave8_092_EDcodeVariantPolicy.EncodeC(sample.AsSpan(0, Math.Min(sourceLength, sample.Length)));
    var expectedS = Wave8_092_EDcodeVariantPolicy.EncodeS(sample.AsSpan(0, Math.Min(sourceLength, sample.Length)));
    var cCount = Wave8_092_EDcodeVariantPolicy.EncodeCInto(sample, cDestination);
    var sCount = Wave8_092_EDcodeVariantPolicy.EncodeSInto(sample, sDestination);
    Assert(cCount == expectedC.Length && cDestination.AsSpan(0, cCount).SequenceEqual(expectedC), $"C capacity {destinationLength}");
    Assert(sCount == expectedS.Length && sDestination.AsSpan(0, sCount).SequenceEqual(expectedS), $"S capacity {destinationLength}");
}

var bad = new byte[] { 0x3c, 0x7c, 0x3d };
var clearedC = Enumerable.Repeat((byte)0xff, 8).ToArray();
var clearedS = Enumerable.Repeat((byte)0xff, 8).ToArray();
Assert(Wave8_092_EDcodeVariantPolicy.DecodeCInto(bad, clearedC) == 0 && clearedC.All(value => value == 0), "C invalid alphabet clears destination");
Assert(Wave8_092_EDcodeVariantPolicy.DecodeSInto(bad, clearedS) == 0 && clearedS.All(value => value == 0), "S invalid alphabet clears destination");

Console.WriteLine("LoginGate C/S EDcode variant checks passed.");

static byte[] EncodeReference(ReadOnlySpan<byte> source, bool server)
{
    var destination = new byte[GetEncodeSize(source.Length)];
    var count = server
        ? RunGateEDcode.Encode6BitBuf_S(source, destination)
        : RunGateEDcode.Encode6BitBuf_C(source, destination);
    return destination.AsSpan(0, count).ToArray();
}

static byte[] DecodeReference(ReadOnlySpan<byte> source, bool server)
{
    var destination = new byte[GetDecodeSize(source.Length)];
    var count = server
        ? RunGateEDcode.Decode6BitBuf_S(source, destination)
        : RunGateEDcode.Decode6BitBuf_C(source, destination);
    return destination.AsSpan(0, Math.Min(Math.Max(count, 0), destination.Length)).ToArray();
}
