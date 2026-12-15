using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

Encoding encoding = Encoding.ASCII;
byte[] oversizedField = Enumerable.Repeat((byte)0x7F, 300).ToArray();
GrobalShortString.Write(new string('x', 300), oversizedField, encoding);
Check(oversizedField[0] == byte.MaxValue, "ShortString byte prefix caps payload length at 255");
Check(oversizedField.AsSpan(1, byte.MaxValue).IndexOfAnyExcept((byte)'x') < 0,
    "the first 255 payload bytes are preserved");
Check(oversizedField.AsSpan(256).IndexOfAnyExcept((byte)0) < 0,
    "the remaining fixed field bytes are cleared");
Check(GrobalShortString.Read(oversizedField, encoding).Length == byte.MaxValue,
    "reader observes the capped Delphi payload length");

byte[] fixedField = [0x7F, 0x7F, 0x7F, 0x7F];
GrobalShortString.Write("hello", fixedField, encoding);
Check(fixedField.SequenceEqual(new byte[] { 3, (byte)'h', (byte)'e', (byte)'l' }),
    "smaller packed fields still truncate to destination capacity and clear their tail");

Console.WriteLine("GrobalShortString Delphi 255-byte limit checks passed.");
