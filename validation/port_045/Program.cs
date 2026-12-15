using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
}

static void SequenceEqual(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string name)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{name}: expected [{Convert.ToHexString(expected)}], got [{Convert.ToHexString(actual)}]");
}

Equal(string.Empty, PowerBase64.EncodeBase64([]), "empty encoding");
Equal("4444++", PowerBase64.EncodeBase64([0x00]), "one-byte custom vector");
Equal("t544++", PowerBase64.EncodeBase64([0x4D]), "one-byte M vector");
Equal("t9#4+", PowerBase64.EncodeBase64([0x4D, 0x61]), "two-byte Ma vector");
Equal("t9mb", PowerBase64.EncodeBase64(Encoding.ASCII.GetBytes("Man")), "full custom vector");

Span<byte> decoded = stackalloc byte[3];
Equal(3u, PowerBase64.DecodeBase64("t9mb", decoded), "full decode length");
SequenceEqual("Man"u8, decoded, "full decode bytes");
Equal(1u, PowerBase64.DecodeBase64("t544++"), "single-byte decode sizing");
Equal(2u, PowerBase64.DecodeBase64("t9#4+"), "two-byte decode sizing");
Equal(0u, PowerBase64.DecodeBase64("bad"), "short malformed input");
Equal(3u, PowerBase64.DecodeBase64("!!!!"), "unsupported ASCII quartet still sizes as three bytes");

byte[] undersized = [0xCC, 0xCC];
Equal(3u, PowerBase64.DecodeBase64("t9mb", undersized), "undersized reports required length");
SequenceEqual([0xCC, 0xCC], undersized, "undersized output untouched");

byte[] xor = [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
byte[] expectedXor = [0xAF, 0xAB, 0xFB, 0x9A, 0x51, 0x9A, 0xF0, 0xFD, 0x6E, 0x56, 0xAF, 0xFE, 0x9A, 0x62, 0x54, 0x66, 0xBF];
PowerBase64.XorEncrypt(xor);
SequenceEqual(expectedXor, xor, "XOR cipher vector");
PowerBase64.XorEncrypt(xor);
SequenceEqual(Enumerable.Range(0, 17).Select(x => (byte)x).ToArray(), xor, "XOR involution");

foreach (int length in Enumerable.Range(0, 100))
{
    byte[] input = Enumerable.Range(0, length).Select(x => (byte)(x * 73 + 19)).ToArray();
    string encoded = PowerBase64.EncodeBase64(input);
    uint size = PowerBase64.DecodeBase64(encoded);
    Equal((uint)length, size, $"roundtrip sizing {length}");
    byte[] output = new byte[length];
    Equal((uint)length, PowerBase64.DecodeBase64(encoded, output), $"roundtrip decoded length {length}");
    SequenceEqual(input, output, $"roundtrip bytes {length}");

    string encrypted = PowerBase64.EncryptAndEncodeBase64(input);
    byte[] plain = new byte[length];
    Equal((uint)length, PowerBase64.DecryptAndiDecodeBase64(encrypted, plain), $"encrypted decoded length {length}");
    SequenceEqual(input, plain, $"encrypted bytes {length}");
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp1252 = Encoding.GetEncoding(1252);
Equal("é", PowerBase64.DecodeBase64String(PowerBase64.EncodeBase64String("é", cp1252), cp1252), "AnsiString codepage roundtrip");

Console.WriteLine("PowerBase64 custom alphabet, padding, decode sizing, cipher, and AnsiString checks passed.");
