using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.Common;
using ReferenceDes = GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.UnitDes;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void EqualBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"FAILED: {message}: expected={Convert.ToHexString(expected)}, actual={Convert.ToHexString(actual)}");
}

static void Equal(string expected, string actual, string message)
{
    if (!StringComparer.Ordinal.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}: expected={Convert.ToHexString(Encoding.Unicode.GetBytes(expected))}, actual={Convert.ToHexString(Encoding.Unicode.GetBytes(actual))}");
}

static byte[] ParseLegacyHex(string value)
{
    var bytes = new byte[value.Length / 2];
    for (int i = 0; i < bytes.Length; i++)
    {
        int result = 0;
        foreach (char ch in value.AsSpan(i * 2, 2))
        {
            if (ch is >= '0' and <= '9') result = result * 16 + ch - '0';
            else if (ch is >= 'A' and <= 'F') result = result * 16 + ch - 'A' + 10;
            else if (ch is >= 'a' and <= 'f') result = result * 16 + ch - 'a' + 10;
        }
        bytes[i] = (byte)result;
    }
    return bytes;
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding ansi = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
Check(UnitDes.PakEncryKey == ReferenceDes.PakEncryKey, "PAK key constant");
Check(UnitDes.NewEncryKey == ReferenceDes.NewEncryKey, "new encryption key constant");
Check(UnitDes.PakEncryKey2 == ReferenceDes.PakEncryKey2, "second PAK key constant");

byte[][] keys = [[], "k"u8.ToArray(), "20120101"u8.ToArray(), "3230393649"u8.ToArray(), Enumerable.Range(0, 64).Select(i => (byte)i).ToArray()];
int[] lengths = [0, 1, 7, 8, 19, 20, 21, 27, 39, 40, 41, 59, 60, 61, 97];
foreach (byte[] key in keys)
foreach (int length in lengths)
{
    byte[] plain = Enumerable.Range(0, length).Select(i => unchecked((byte)(i * 37 + length))).ToArray();
    byte[] expectedCipher = ReferenceDes.EncryptDes(plain, key);
    byte[] actualCipher = UnitDes.EncryptDes(plain, key);
    EqualBytes(expectedCipher, actualCipher, $"DES/CBC ciphertext key={Convert.ToHexString(key)} length={length}");
    EqualBytes(plain, UnitDes.DecryptDes(expectedCipher, key), $"DES/CBC decryption length={length}");
    EqualBytes(plain, ReferenceDes.DecryptDes(actualCipher, key), $"reference DES/CBC decryption length={length}");

    foreach (int variant in new[] { 0, 1, 2 })
    {
        var actualState = variant switch
        {
            0 => UnitDes.GetKeyData(key),
            1 => UnitDes.GetKeyDataPak(key),
            _ => UnitDes.GetKeyDataPak2(key)
        };
        byte[] expectedChain = new byte[ReferenceDes.ChainingRecordSize];
        var expectedState = variant switch
        {
            0 => ReferenceDes.GetKeyData(key, expectedChain),
            1 => ReferenceDes.GetKeyDataPak(key, expectedChain),
            _ => ReferenceDes.GetKeyDataPak2(key, expectedChain)
        };
        EqualBytes(expectedChain, actualState.Chain, $"variant {variant} initial chain");

        byte[] actualChain = actualState.Chain.ToArray();
        byte[] actualBuffer = plain.ToArray();
        byte[] expectedBuffer = new byte[length];
        ReferenceDes.EncryptCBC(plain, expectedBuffer, length, expectedChain, expectedState);
        UnitDes.EncryptCbc(actualBuffer, actualChain, actualState);
        EqualBytes(expectedBuffer, actualBuffer, $"variant {variant} CBC encryption");
        EqualBytes(expectedChain, actualChain, $"variant {variant} final encryption chain");

        byte[] cipherForDecrypt = expectedBuffer.ToArray();
        byte[] actualPlain = cipherForDecrypt.ToArray();
        byte[] actualDecryptChain = actualState.Chain.ToArray();
        byte[] expectedPlain = new byte[length];
        byte[] expectedDecryptChain = actualState.Chain.ToArray();
        ReferenceDes.DecryptCBC(cipherForDecrypt, expectedPlain, length, expectedDecryptChain, expectedState);
        UnitDes.DecryptCbc(actualPlain, actualDecryptChain, actualState);
        EqualBytes(plain, actualPlain, $"variant {variant} CBC decryption");
        EqualBytes(expectedPlain, actualPlain, $"variant {variant} differential CBC plaintext");
        EqualBytes(expectedDecryptChain, actualDecryptChain, $"variant {variant} final decryption chain");
    }
}

// Compare stateful decryption separately, preserving the input buffer because the
// public Common facade exposes its CBC operations as in-place span transforms.
foreach (byte[] key in keys)
foreach (int length in lengths)
{
    byte[] plain = Enumerable.Range(0, length).Select(i => unchecked((byte)(i * 19 + 0x53))).ToArray();
    byte[] encrypted = ReferenceDes.EncryptDes(plain, key);
    var state = UnitDes.GetKeyData(key);
    byte[] actual = encrypted.ToArray();
    UnitDes.DecryptCbc(actual, state.Chain, state);
    EqualBytes(plain, actual, $"stateful CBC decrypt key={Convert.ToHexString(key)} length={length}");
}

// Delphi AnsiString inputs/outputs use the active Windows ANSI code page; cipher
// strings remain opaque one-byte mappings so arbitrary ciphertext survives.
string plainText = "Legacy DES text: café";
string keyText = "AnsiKey42";
byte[] plainTextBytes = ansi.GetBytes(plainText);
byte[] keyTextBytes = ansi.GetBytes(keyText);
byte[] cipherBytes = ReferenceDes.EncryptDes(plainTextBytes, keyTextBytes);
string opaqueCipher = Encoding.Latin1.GetString(cipherBytes);
Equal(opaqueCipher, UnitDes.EncryptStrDes(plainText, keyText), "AnsiString input and opaque cipher output");
Equal(ansi.GetString(plainTextBytes), UnitDes.DecryptStrDes(opaqueCipher, keyText), "opaque cipher input and AnsiString plaintext output");
string hexCipher = Convert.ToHexString(cipherBytes).ToLowerInvariant();
Equal(hexCipher, UnitDes.EncryStringHex(plainText, keyText), "hex encoder uses AnsiString bytes");
Equal(ansi.GetString(plainTextBytes), UnitDes.DecryStringHex(hexCipher, keyText), "hex decoder returns AnsiString text");
string oddInvalidHex = "g1Z2FFf";
Equal(ansi.GetString(ReferenceDes.DecryptDes(ParseLegacyHex(oddInvalidHex), keyTextBytes)),
    UnitDes.DecryStringHex(oddInvalidHex, keyText), "hex decoder ignores malformed nibbles and drops an odd tail");
Check(UnitDes.EncryStringHex(string.Empty, keyText).Length == 0, "empty hex encryption");
Check(UnitDes.DecryStringHex(string.Empty, keyText).Length == 0, "empty hex decryption");

Console.WriteLine("Common UnitDes Release differential checks passed.");
