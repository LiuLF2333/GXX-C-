using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void EqualBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected={Convert.ToHexString(expected)}, actual={Convert.ToHexString(actual)}");
}

static void Equal(string expected, string actual, string message)
{
    if (!StringComparer.Ordinal.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected='{expected}', actual='{actual}'");
}

// These exact ciphertext bytes were generated from the checked-in Common/UnitDes.pas
// key derivation and 20-byte CBC chain (0x8F), not from a separate DES wrapper.
byte[] plain20 = Enumerable.Range(0, 20).Select(i => (byte)i).ToArray();
byte[] fixedCipher = UnitDes.EncryptDes(plain20, Encoding.ASCII.GetBytes("20120101"));
Equal("849DDBB90E14A55787868584838281809F9E9D9C", Convert.ToHexString(fixedCipher), "fixed Common UnitDes ciphertext vector");
EqualBytes(plain20, UnitDes.DecryptDes(fixedCipher, Encoding.ASCII.GetBytes("20120101")), "fixed key raw round-trip");
EqualBytes(fixedCipher, EncryptUnit.EncryBufferABytes(plain20), "fixed-key raw buffer wrapper bytes");
EqualBytes(plain20, EncryptUnit.DecryBufferABytes(fixedCipher), "fixed-key raw buffer decrypt");
string pcharCipher = EncryptUnit.EncryBufferA(plain20);
Check(pcharCipher.Length == 20, "Delphi PChar output string length");
EqualBytes(fixedCipher, Encoding.Unicode.GetBytes(pcharCipher).AsSpan(0, fixedCipher.Length), "Delphi PChar output writes raw bytes into UTF-16 storage");
byte[] pcharDecoded = new byte[plain20.Length];
EncryptUnit.DecryBufferA(pcharCipher, pcharDecoded, pcharDecoded.Length);
EqualBytes(plain20, pcharDecoded, "DecryBufferA string overload reads bytes from UTF-16 PChar storage");

// Delphi's no-key wrapper embeds two key bytes at each end; deterministic random
// values let this test pin the exact serialized representation.
int next = 0;
string randomWrapped = EncryptUnit.EncryBuffer(plain20, _ => next++);
Equal("ABMO`nX@ijOSU]H@iDVBySMRXpNpEcN^iaWaesKLCD", randomWrapped, "fixed random-key wrapper vector");
EqualBytes(plain20, EncryptUnit.DecryBuffer(randomWrapped), "random-key wrapper round-trip");

string keyWrapped = EncryptUnit.EncryStringK("hello|legacy", "custom-key");
Equal("TpYuTsQfX@E=NQ]kIsQvH\\", keyWrapped, "fixed EDcode/Base64/DES wrapper vector");
Equal("hello|legacy", EncryptUnit.DecryStringK(keyWrapped, "custom-key"), "key wrapper round-trip");
Equal(keyWrapped, EncryptUnit.zEncryStringK("hello|legacy", "custom-key"), "z string source is an EDcode alias, not compression");

string scriptInput = "legacy script text";
string scriptCipher = EncryptUnit.EncryScript(scriptInput);
string scriptCipherExpected = EncryptUnit.LegacyEncoding.GetString(UnitDes.EncryptDes(EncryptUnit.LegacyEncoding.GetBytes(scriptInput), Encoding.ASCII.GetBytes("20120101")));
Equal(scriptCipherExpected, scriptCipher, "script wrapper applies legacy AnsiString conversion to opaque cipher bytes");
string scriptPlainExpected = EncryptUnit.LegacyEncoding.GetString(UnitDes.DecryptDes(EncryptUnit.LegacyEncoding.GetBytes(scriptCipher), Encoding.ASCII.GetBytes("20120101")));
Equal(scriptPlainExpected, EncryptUnit.DecryScript(scriptCipher), "script decrypt mirrors Delphi's AnsiString boundary");

// Explicitly pin Delphi's Unicode PChar length quirk: for "AB", Length is 2,
// so EncryString sends the first two UTF-16LE bytes (A, NUL) to the byte helper.
string unicodeWrapped = EncryptUnit.EncryString("AB");
byte[] unicodeCipher = Base64.Decode(EDcode.DecodeString(Encoding.ASCII.GetBytes(unicodeWrapped[2..^2])));
byte[] unicodeBytes = UnitDes.DecryptDes(unicodeCipher, Encoding.ASCII.GetBytes(unicodeWrapped[0..2] + unicodeWrapped[^2..]));
EqualBytes([0x41, 0x00], unicodeBytes, "Unicode EncryString reads Length bytes from UTF-16 storage");

byte[] compressedPlain = Encoding.UTF8.GetBytes("legacy z-buffer bytes\0中文");
string compressedWrapped = EncryptUnit.zEncryBufferK(compressedPlain, "custom-key");
byte[] decompressedTarget = Enumerable.Repeat((byte)0xA5, compressedPlain.Length + 3).ToArray();
EncryptUnit.zDecryBufferK(compressedWrapped, decompressedTarget, compressedPlain.Length, "custom-key");
EqualBytes(compressedPlain, decompressedTarget.AsSpan(0, compressedPlain.Length), "compressed byte wrapper round-trip");
Check(decompressedTarget.AsSpan(compressedPlain.Length).ToArray().All(value => value == 0xA5), "compressed wrapper respects output bound");

byte[] ansiText = EncryptUnit.LegacyEncoding.GetBytes("帐号甲乙");
string ansiWrapped = EncryptUnit.EncryStringK("帐号甲乙", "password");
byte[] ansiCipher = Base64.Decode(EDcode.DecodeString(Encoding.ASCII.GetBytes(ansiWrapped)));
EqualBytes(ansiText, UnitDes.DecryptDes(ansiCipher, EncryptUnit.LegacyEncoding.GetBytes("password")), "CP936 string wrapper uses AnsiString bytes");
Equal("帐号甲乙", EncryptUnit.DecryStringK(ansiWrapped, "password"), "CP936 plaintext decoding");

string hex = EncryptUnit.EncryStrHex("00A\\");
Equal("3030415c", hex, "hex encoder is plain per-char hex");
Equal("00A\\", EncryptUnit.DecryStrHex(hex + "F"), "hex decoder ignores odd tail nibble");
bool badHex = false;
try { _ = EncryptUnit.DecryStrHex("gg"); }
catch (FormatException) { badHex = true; }
Check(badHex, "invalid hex throws");

// Random-key byte selection and little-endian int packing match Delphi's MakeWord/MakeLong.
next = 0;
Equal("ABCD", EncryptUnit.GetKeyValue(EncryptUnit.GetKeyValue(_ => next++)), "key chars use four random indices");
next = 0;
Check(unchecked((uint)EncryptUnit.GetKeyValue(_ => next++)) == 0x03020100, "key value packs low byte first");
Equal("3456", EncryptUnit.GetRandomValue(unchecked((int)0x04030201)), "random text alphabet and byte order");

// Variable-length inputs exercise the UnitDes 20-byte CBC full and partial tails.
foreach (int length in new[] { 1, 7, 8, 19, 20, 21, 39, 40, 41 })
{
    byte[] input = Enumerable.Range(0, length).Select(i => unchecked((byte)(i * 37 + 11))).ToArray();
    byte[] cipher = UnitDes.EncryptDes(input, Encoding.ASCII.GetBytes("key"));
    EqualBytes(input, UnitDes.DecryptDes(cipher, Encoding.ASCII.GetBytes("key")), $"20-byte CBC round-trip length {length}");
}

Console.WriteLine("EncryptUnit fixed vector and wrapper checks passed.");
