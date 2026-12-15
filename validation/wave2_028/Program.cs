using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Check failed: {name}");
}

static void Equal(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string name)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"Check failed: {name}; expected={Convert.ToHexString(expected)}, actual={Convert.ToHexString(actual)}");
}

const uint key = EncryptUnitLf.DefaultNewEncryptionKey;
Check(key == 0xC08BE531 && key.ToString() == "3230393649", "NewEncryKey dword and positive Cardinal decimal");
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

// Fixed regression vectors from the checked-in Common UnitDes algorithm/key.
byte[] plain20 = Enumerable.Range(0, 20).Select(i => (byte)i).ToArray();
byte[] cipher20 = EncryptUnitLf.EncryBufferA_LF(plain20);
Check(Convert.ToHexString(cipher20) == "46892822A811172E87868584838281809F9E9D9C", "fixed 20-byte DES vector");
Check(cipher20.Length == 20, "full 20-byte block length");
Equal(plain20, EncryptUnitLf.DecryBufferA_LF(cipher20), "full-block raw round-trip");

foreach (int length in new[] { 1, 7, 8, 19, 20, 21, 39, 40, 41 })
{
    byte[] input = Enumerable.Range(0, length).Select(i => unchecked((byte)(i * 37 + 11))).ToArray();
    byte[] cipher = EncryptUnitLf.EncryBufferA_LF(input);
    Check(cipher.Length == input.Length, $"partial length preserved {length}");
    Equal(input, EncryptUnitLf.DecryBufferA_LF(cipher), $"partial-tail round-trip {length}");
}

// Confirm wrapping order: UnitDes -> standard Base64 -> checked-in plain EDcode alphabet.
byte[] wrappedPlain = Encoding.Latin1.GetBytes("legacy data\0 bytes");
byte[] expectedCipher = UnitDes.EncryptDes(wrappedPlain, Encoding.ASCII.GetBytes("3230393649"));
byte[] expectedBase64 = Base64.Encode(expectedCipher);
string expectedWrapped = Encoding.ASCII.GetString(EDcode.EncodeString(expectedBase64));
string wrapped = EncryptUnitLf.EncryBuffer_LF(wrappedPlain);
Check(wrapped == expectedWrapped, "cipher/base64/EDcode order");
Equal(wrappedPlain, EncryptUnitLf.DecryBuffer_LF(wrapped), "wrapped buffer round-trip");

Encoding cp936 = Encoding.GetEncoding(936, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
const string chinese = "帐号甲乙";
string chineseWrapped = EncryptUnitLf.EncryString_LF(chinese, cp936);
Check(EncryptUnitLf.DecryString_LF(chineseWrapped, cp936) == chinese, "explicit CP936 AnsiString round-trip");

string opaqueCipher = EncryptUnitLf.EncryScript_LF(chinese, cp936);
Check(EncryptUnitLf.DecryScript_LF(opaqueCipher, cp936) == chinese, "opaque ciphertext byte mapping");
Check(EncryptUnitLf.EncryString_LF(string.Empty) == string.Empty, "empty string encrypt");
Check(EncryptUnitLf.DecryString_LF(string.Empty) == string.Empty, "empty string decrypt");
Check(EncryptUnitLf.EncryBufferA_LF(ReadOnlySpan<byte>.Empty).Length == 0, "empty raw buffer");

string hex = EncryptUnitLf.EncryStringHex_LF("hex-vector");
Check(EncryptUnitLf.DecryStringHex_LF(hex) == "hex-vector", "hex/base64 decrypt path");
Check(EncryptUnitLf.DecryStringHex_LF("zz") == "", "invalid hex nibble maps to zero then malformed base64 yields no plaintext");
Check(EncryptUnitLf.DecryStringHex_LF(hex + "f") == "hex-vector", "odd trailing hex digit ignored");

byte[] destination = Enumerable.Repeat((byte)0xA5, 32).ToArray();
EncryptUnitLf.DecryBuffer_LF(wrapped, destination, wrappedPlain.Length);
Equal(wrappedPlain, destination.AsSpan(0, wrappedPlain.Length), "sized wrapped procedure overload");
Check(destination.AsSpan(wrappedPlain.Length).ToArray().All(b => b == 0xA5), "sized procedure preserves bytes after destination range");

byte[] untouched = Enumerable.Repeat((byte)0x6D, 4).ToArray();
EncryptUnitLf.DecryBuffer_LF(string.Empty, untouched, untouched.Length);
Check(untouched.All(b => b == 0x6D), "empty procedure source leaves output unchanged");

try
{
    EncryptUnitLf.DecryBuffer_LF(wrapped, new byte[1], wrappedPlain.Length);
    throw new InvalidOperationException("Expected destination-size validation.");
}
catch (ArgumentException)
{
}

Console.WriteLine("Common EncryptUnit_LF compatibility checks passed.");
