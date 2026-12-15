using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Eq(string expected, string actual)
{
    if (expected != actual) throw new Exception($"Expected {expected}, got {actual}");
}

Eq("", Base64.Base64EncodeStr(""));
Eq("Zg==", Base64.Base64EncodeStr("f"));
Eq("Zm8=", Base64.Base64EncodeStr("fo"));
Eq("Zm9v", Base64.Base64EncodeStr("foo"));
Eq("Zm9vYg==", Base64.Base64EncodeStr("foob"));
Eq("f", Base64.Base64DecodeStr("Zg=="));
Eq("fo", Base64.Base64DecodeStr("Zm8="));
Eq("foo", Base64.Base64DecodeStr("Zm9v"));
Eq("foo", Base64.Base64DecodeStr("Zm9vX")); // raw decoder ignores incomplete tail

for (int n = 0; n <= 768; n++)
{
    byte[] data = Enumerable.Range(0, n).Select(i => (byte)((i * 73 + n) & 0xff)).ToArray();
    string expected = Convert.ToBase64String(data);
    byte[] encoded = Base64.Encode(data);
    Eq(expected, Encoding.ASCII.GetString(encoded));
    byte[] decoded = Base64.Decode(encoded);
    if (!data.AsSpan().SequenceEqual(decoded)) throw new Exception($"Round trip failed at {n}");
}

// A size which is not a multiple of four must ignore the trailing bytes.
Eq("f", Encoding.ASCII.GetString(Base64.Decode(Encoding.ASCII.GetBytes("Zg==x"))));

Console.WriteLine("Base64 compatibility checks passed");
