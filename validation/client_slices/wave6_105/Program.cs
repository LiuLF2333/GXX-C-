using System.Text;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp936 = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
Encoding latin1 = Encoding.Latin1;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(DropItemShortStringPolicy.Store(null, cp936) == string.Empty, "nil short string maps to empty");
Check(DropItemShortStringPolicy.Store("", cp936) == string.Empty, "empty short string remains empty");
Check(DropItemShortStringPolicy.Store(new string('a', 60), latin1) == new string('a', 60), "exact byte capacity is preserved");
Check(DropItemShortStringPolicy.Store(new string('a', 61), latin1) == new string('a', 60), "single-byte string truncates at 60 bytes");

string thirtyOneCjk = new string('中', 31);
string thirtyCjk = new string('中', 30);
Check(cp936.GetByteCount(thirtyOneCjk) == 62, "fixture is 62 encoded bytes");
Check(DropItemShortStringPolicy.Store(thirtyOneCjk, cp936) == thirtyCjk,
    "double-byte string truncates by bytes rather than UTF-16 character count");

string boundaryCrossing = thirtyCjk + "a";
Check(cp936.GetByteCount(boundaryCrossing) == 61, "mixed fixture crosses the byte boundary by one");
Check(DropItemShortStringPolicy.Store(boundaryCrossing, cp936) == thirtyCjk,
    "a character beyond the fixed byte boundary is dropped");
Check(DropItemShortStringPolicy.Store("abc", cp936, 0) == string.Empty, "zero-width destination truncates all bytes");

bool rejectedNegativeCapacity = false;
try { _ = DropItemShortStringPolicy.Store("x", cp936, -1); }
catch (ArgumentOutOfRangeException ex) { rejectedNegativeCapacity = ex.ParamName == "capacityBytes"; }
Check(rejectedNegativeCapacity, "negative capacity rejected explicitly");

Console.WriteLine("DropItemShortStringPolicy checks passed.");
