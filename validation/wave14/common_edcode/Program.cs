using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

byte[] input = Enumerable.Range(0, 128).Select(i => (byte)(i * 73 + 19)).ToArray();
byte[] packed = EDcode.ZLibCompressBuffer(input);
Check(EDcode.ZLibDecompressBuffer(packed).SequenceEqual(input), "raw zlib buffer round trip");
Check(EDcode.ZLibDecodeBuffer(EDcode.ZLibEncodeBuffer(input)).SequenceEqual(input), "zlib plus six-bit buffer round trip");
Check(EDcode.ZLibDecodeString(EDcode.ZLibEncodeString(input)).SequenceEqual(input), "zlib plus six-bit string overload round trip");

int shortLength = 10;
byte[] expectedPartial = new byte[shortLength];
int expectedLength = EDcode.Encode6BitBuf(packed, expectedPartial);
Check(expectedLength == shortLength, "fixture reaches codec's short-destination truncation path");

byte[] bufferDestination = Enumerable.Repeat((byte)0xA5, shortLength).ToArray();
int bufferLength = EDcode.ZLibEncodeBuffer(input, bufferDestination);
Check(bufferLength == expectedLength && bufferDestination.SequenceEqual(expectedPartial),
    "buffer destination overload follows Release Delphi partial encoding behavior");

byte[] stringDestination = Enumerable.Repeat((byte)0xA5, shortLength).ToArray();
int stringLength = EDcode.ZLibEncodeString(input, stringDestination);
Check(stringLength == expectedLength && stringDestination.SequenceEqual(expectedPartial),
    "string destination overload follows Release Delphi partial encoding behavior");

byte[] fullDestination = new byte[EDcode.GetEncodeSize(packed.Length)];
Check(EDcode.ZLibEncodeBuffer(input, fullDestination) == fullDestination.Length &&
      EDcode.ZLibDecodeBuffer(fullDestination).SequenceEqual(input),
    "destination overload preserves full-capacity wire output");

Console.WriteLine("Common EDcode Release checks passed.");
