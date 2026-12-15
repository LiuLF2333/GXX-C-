using GameOfGeeM2.CSharp.Common;

for (var length = 0; length <= 512; length++)
{
    var input = Enumerable.Range(0, length).Select(i => (byte)((i * 73 + length * 19) & 0xff)).ToArray();
    var encoded = EDcode.Encode6BitBuf(input);
    if (encoded.Length != EDcode.GetEncodeSize(length)) throw new Exception($"encode size {length}");
    if (encoded.Any(b => b < 0x3c || b >= 0x7c)) throw new Exception($"encoded alphabet {length}");
    var decoded = EDcode.Decode6BitBuf(encoded);
    if (!decoded.AsSpan().SequenceEqual(input)) throw new Exception($"roundtrip {length}: {decoded.Length}");
    var msg = new DefaultMessage(unchecked((long)0x8877665544332211), 0x1234, 0x5678, 0x9abc, 0xdef0);
    var msg2 = EDcode.DecodeMessage(EDcode.EncodeMessage(msg));
    if (msg2 != msg) throw new Exception("message roundtrip");
}
var zero = new byte[8];
var encodedZero = EDcode.Encode6BitBuf(zero);
if (!encodedZero.AsSpan().SequenceEqual(new byte[] { 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c, 0x3c })) throw new Exception("zero encoding vector");
var bad = new byte[] { 0x3c, 0x00, 0x3c };
var dst = Enumerable.Repeat((byte)0xff, 12).ToArray();
if (EDcode.Decode6BitBuf(bad, dst) != 0 || dst.Any(b => b != 0)) throw new Exception("invalid decode clears destination");
Console.WriteLine("EDcode codec/message/zlib checks passed");
