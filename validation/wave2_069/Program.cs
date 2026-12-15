using GameOfGeeM2.CSharp.LoginGate;
using System.Buffers.Binary;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Require(EDcode1.Encode6BitBuf(new byte[] { 0x61, 0x62, 0x63 }).SequenceEqual(new byte[] { 0x54, 0x52, 0x45, 0x5f }),
    "Legacy N-codec reference vector changed");
Require(EDcode1.Encode6BitBuf(new byte[] { 0xff }).SequenceEqual(new byte[] { 0x7b, 0x6c }),
    "Single-byte tail reference vector changed");

for (int length = 0; length <= 512; length++)
{
    byte[] input = Enumerable.Range(0, length).Select(i => (byte)((i * 73 + length * 19) & 0xff)).ToArray();
    byte[] encoded = EDcode1.Encode6BitBuf(input);
    Require(encoded.SequenceEqual(EDcode.Encode6BitBuf(input)), $"6-bit output changed at {length} bytes");
    Require(EDcode1.GetEncodeSize(length) == encoded.Length, "Encode size mismatch");
    Require(EDcode1.GetDecodeSize(encoded.Length) == input.Length, "Decode size mismatch");
    Require(EDcode1.Decode6BitBuf(encoded).SequenceEqual(input), $"6-bit round-trip failed at {length} bytes");
    Require(EDcode1.EncodeString(input).SequenceEqual(encoded), "EncodeString alias mismatch");
    Require(EDcode1.EncodeBuffer(input).SequenceEqual(encoded), "EncodeBuffer alias mismatch");
    Require(EDcode1.DecodeString(encoded).SequenceEqual(input), "DecodeString alias mismatch");
    Require(EDcode1.DecodeBuffer(encoded).SequenceEqual(input), "DecodeBuffer alias mismatch");
    Require(EDcode1.EncodeStringK(input).SequenceEqual(encoded) && EDcode1.DecodeStringK(encoded).SequenceEqual(input), "K aliases mismatch");
    Require(EDcode1.ZEncodeString(input).SequenceEqual(encoded) && EDcode1.ZEncodeBuffer(input, input.Length).SequenceEqual(encoded), "z encode aliases mismatch");
    Require(EDcode1.ZDecodeString(encoded).SequenceEqual(input) && EDcode1.ZDecodeBuffer(encoded).SequenceEqual(input), "z decode aliases mismatch");

    var dst = new byte[encoded.Length];
    Require(EDcode1.Encode6BitBuf(input, dst) == encoded.Length && dst.SequenceEqual(encoded), "destination encode overload mismatch");
    var decoded = new byte[input.Length];
    Require(EDcode1.Decode6BitBuf(encoded, decoded) == input.Length && decoded.SequenceEqual(input), "destination decode overload mismatch");
}

byte[] payload = Enumerable.Range(0, 4096).Select(i => (byte)((i * i + 3 * i + 71) & 0xff)).ToArray();
byte[] compressed = EDcode1.ZLibCompressBuffer(payload);
Require(EDcode1.ZLibDecompressBuffer(compressed).SequenceEqual(payload), "Raw zlib buffer round-trip failed");
Require(EDcode1.ZLibCompressString(payload).SequenceEqual(compressed), "Raw zlib string/buffer aliases differ");
Require(EDcode1.ZLibDecompressString(compressed).SequenceEqual(payload), "Raw zlib string decompress failed");
byte[] wire = EDcode1.ZLibEncodeBuffer(payload);
Require(wire.SequenceEqual(EDcode.ZLibEncodeBuffer(payload)), "Compressed 6-bit wire bytes differ from shared EDcode");
Require(EDcode1.ZLibDecodeBuffer(wire).SequenceEqual(payload), "Compressed 6-bit wire round-trip failed");
Require(EDcode1.ZLibEncodeString(payload).SequenceEqual(wire) && EDcode1.ZLibDecodeString(wire).SequenceEqual(payload), "Compressed string aliases mismatch");

foreach (int capacity in new[] { 0, 1, 4, payload.Length - 1, payload.Length, payload.Length + 1 })
{
    var rawDest = Enumerable.Repeat((byte)0xcc, capacity).ToArray();
    int count = EDcode1.ZLibDecompressBuffer(compressed, rawDest);
    if (capacity < payload.Length) Require(count == 0, "Raw decompress should report destination too small");
    else Require(count == payload.Length && rawDest.AsSpan(0, count).SequenceEqual(payload), "Raw decompress capacity result mismatch");
}

var message = EDcode1.MakeDefaultMsg(0x1234, unchecked((long)0x8877665544332211), 0x0102, 0x0304, 0x0506);
byte[] encodedMessage = EDcode1.EncodeMessage(message);
Require(encodedMessage.SequenceEqual(EDcode.EncodeMessage(new EDcode.DefaultMessage(message.Recog, message.Ident, message.Param, message.Tag, message.Series))), "DefaultMessage wire bytes differ");
Require(EDcode1.DecodeMessage(encodedMessage) == message, "DefaultMessage round-trip failed");
Require(EDcode1.DecodeMessage(ReadOnlySpan<byte>.Empty) == default, "Empty message should return zero value");

byte[] invalid = [0x3b, 0x3c, 0x3d];
byte[] invalidDestination = Enumerable.Repeat((byte)0xaa, 12).ToArray();
Require(EDcode1.Decode6BitBuf(invalid, invalidDestination) == 0 && invalidDestination.All(x => x == 0), "Invalid six-bit input must clear destination and return zero");

bool lengthRejected = false;
try { _ = EDcode1.ZEncodeBuffer(payload, payload.Length + 1); }
catch (ArgumentOutOfRangeException) { lengthRejected = true; }
Require(lengthRejected, "Explicit source length beyond buffer must be rejected");

Span<byte> packed = stackalloc byte[16];
BinaryPrimitives.WriteInt64LittleEndian(packed, message.Recog);
BinaryPrimitives.WriteUInt16LittleEndian(packed[8..], message.Ident);
BinaryPrimitives.WriteUInt16LittleEndian(packed[10..], message.Param);
BinaryPrimitives.WriteUInt16LittleEndian(packed[12..], message.Tag);
BinaryPrimitives.WriteUInt16LittleEndian(packed[14..], message.Series);
Require(encodedMessage.Length == EDcode1.GetEncodeSize(16), "DefaultMessage Delphi packed layout should be 16 bytes");
Require(EDcode1.Decode6BitBuf(encodedMessage).SequenceEqual(packed.ToArray()), "DefaultMessage field layout mismatch");

Console.WriteLine("EDcode1 compatibility surface checks passed");
