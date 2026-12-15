using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

byte[] Hex(string value) => Convert.FromHexString(value);
string HexString(ReadOnlySpan<byte> value) => Convert.ToHexString(value);

byte[] key = Hex("133457799BBCDFF1");
byte[] plaintext = Hex("0123456789ABCDEF");
byte[] expected = Hex("85E813540F0AB405");
byte[] encrypted = DES.TransformBlock(plaintext, key);
Check(encrypted.SequenceEqual(expected), $"FIPS DES encrypt vector: {HexString(encrypted)}");
Check(DES.TransformBlock(expected, key, decrypt: true).SequenceEqual(plaintext), "FIPS DES decrypt vector");

string keyString = Encoding.Latin1.GetString(key);
string plainString = Encoding.Latin1.GetString(plaintext);
string cipherString = DES.EncryStr(plainString, keyString);
Check(Encoding.Latin1.GetBytes(cipherString).SequenceEqual(expected), "Delphi binary string wrapper vector");
Check(DES.DecryStr(cipherString, keyString) == plainString, "Delphi binary string wrapper round-trip");
Check(DES.EncryStrHex(plainString, keyString) == "85e813540f0ab405", "hex encryption wrapper vector");
Check(DES.DecryStrHex("85E813540F0AB405", keyString) == plainString, "hex decryption wrapper vector");

string padded = DES.EncryStr("hello", "key");
Check(padded.Length == 8, "source zero pads encryption to an eight-byte block");
Check(DES.DecryStr(padded, "key") == "hello", "trailing zero padding is removed on decrypt");
Check(DES.DecryStr(padded + "junk", "key") == "hello", "incomplete ciphertext suffix is ignored");
Check(DES.EncryStr(string.Empty, "key").Length == 0, "empty input remains empty");

string oddHex = DES.EncryStrHex("x", "k");
Check(DES.DecryStrHex(oddHex + "f", "k") == "x", "odd trailing hex nibble is ignored");

Console.WriteLine("Common/DES vectors and byte-string compatibility checks passed.");
