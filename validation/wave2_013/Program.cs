using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void EqualBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string label)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{label}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

static void EqualString(string expected, string actual, string label)
{
    if (!StringComparer.Ordinal.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

static void EqualHex(string expected, ReadOnlySpan<byte> actual, string label) =>
    EqualString(expected, Convert.ToHexString(actual), label);

static string ToDelphiCipherUnicode(ReadOnlySpan<byte> cipher)
{
    byte[] unicodeStringStorage = new byte[cipher.Length * 2];
    cipher.CopyTo(unicodeStringStorage);
    return Encoding.Unicode.GetString(unicodeStringStorage);
}

static string WrapDelphiCipher(ReadOnlySpan<byte> cipher, Encoding ansi)
{
    byte[] ansiCipher = ansi.GetBytes(ToDelphiCipherUnicode(cipher));
    return Encoding.ASCII.GetString(EDcode.EncodeString(Base64.Encode(ansiCipher)));
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding cp936 = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
byte[] key = Encoding.ASCII.GetBytes(EncryptUnitLf.DefaultNewEncryptionKey.ToString(System.Globalization.CultureInfo.InvariantCulture));
EqualString("3230393649", Encoding.ASCII.GetString(key), "positive Delphi LongWord IntToStr key");

// Byte-buffer path: Delphi writes cipher bytes into a Unicode string buffer,
// then implicitly converts that UnicodeString to AnsiString before Base64.
byte[] buffer = Encoding.ASCII.GetBytes("RunGate LF wrapper vector: 20 byte chaining");
byte[] cipher = UnitDes.EncryptDes(buffer, key);
EqualHex("023D090A40D655C8C3C9AFF8FDEEFFFFEAFDAFF98A5531F82C923AD9F3E9CD81898BDF9C829CC697CD815A", cipher, "unsigned-key raw cipher vector");
string expectedBuffer = WrapDelphiCipher(cipher, cp936);
string actualBuffer = EncryptUnitLf.EncryBuffer_LF(buffer, EncryptUnitLf.DefaultNewEncryptionKey, cp936);
EqualString("PCdtGq=vJ>yLZ_\\kP?YmYq<gNp]LZ^yAWSMaLo`rIoDlOoAdZ@elTPA=LPA=LPA=LPA=LPA=LPA=LPA=LPA=LPA=LP@", actualBuffer, "ACP/Base64/EDcode fixed vector");
EqualString(expectedBuffer, actualBuffer, "ACP/Base64/EDcode wrapper vector");
byte[] decodedWrappedCipher = Base64.Decode(EDcode.DecodeString(cp936.GetBytes(actualBuffer)));
byte[] wrappedPlain = UnitDes.DecryptDes(decodedWrappedCipher, key);
EqualBytes(wrappedPlain, EncryptUnitLf.DecryBuffer_LF(actualBuffer, EncryptUnitLf.DefaultNewEncryptionKey, cp936), "ACP wrapped buffer decrypt bytes");
EqualString(cp936.GetString(wrappedPlain), EncryptUnitLf.DecryString_LF(actualBuffer, cp936), "ACP wrapped string decrypt");

// Delphi string/PChar path consumes Length chars as bytes from UTF-16 storage.
// It does not encrypt the ACP or UTF-8 encoding of the visible text.
string text = "allow-list|127.0.0.1|12345";
byte[] utf16 = Encoding.Unicode.GetBytes(text);
byte[] pcharBytes = utf16.AsSpan(0, text.Length).ToArray();
byte[] pcharCipher = UnitDes.EncryptDes(pcharBytes, key);
EqualHex("47CFADA17BA9A8CAF88FA28FE38FE68FFC8FFB8F05B232FC746B", pcharCipher, "UTF-16 PChar byte-view cipher vector");
string expectedString = WrapDelphiCipher(pcharCipher, cp936);
EqualString("PCdtGq<sN@ToWReaV`yTNOIlUbQhV_\\kWRuILPA=LPA=LPA=LPA=LPA=LP@", expectedString, "UTF-16 PChar wrapper fixed vector");
EqualString(expectedString, EncryptUnitLf.EncryString_LF(text, cp936), "Unicode PChar byte-view vector");
EqualString(expectedString, EncryptUnitLf.EncryBuffer_LF(text, text.Length, cp936), "PChar buffer-size overload");

// Hex uses the same PChar byte view, then writes bytes into UnicodeString and
// lets Base64EncodeStr apply ACP. A decrypt round trip is not guaranteed for
// arbitrary ciphertext because that Unicode-to-ANSI conversion may be lossy.
byte[] ansiPcharCipher = cp936.GetBytes(ToDelphiCipherUnicode(pcharCipher));
string expectedHex = Convert.ToHexStringLower(Base64.Encode(ansiPcharCipher));
EqualString("507a382f50374846336d6a656a4f5849337066656c6a382f6d6e4d4141414141414141414141414141414141", expectedHex, "UTF-16 PChar hex fixed vector");
EqualString(expectedHex, EncryptUnitLf.EncryStringHex_LF(text, cp936), "Unicode PChar hex vector");
byte[] hexCipher = Base64.Decode(Convert.FromHexString(expectedHex));
byte[] hexPlain = UnitDes.DecryptDes(hexCipher, key);
EqualString(cp936.GetString(hexPlain), EncryptUnitLf.DecryStringHex_LF(expectedHex, cp936), "hex wrapper decrypt conversion");

string script = "A-script-123";
byte[] scriptCipher = UnitDes.EncryptDes(cp936.GetBytes(script), key);
EqualHex("B19BD1F57AF18066A2BEBDBC", scriptCipher, "ACP AnsiString script cipher vector");
EqualString(cp936.GetString(scriptCipher), EncryptUnitLf.EncryScript_LF(script, cp936), "AnsiString script encryption");
string encryptedScript = EncryptUnitLf.EncryScript_LF(script, cp936);
byte[] expectedScriptPlain = UnitDes.DecryptDes(cp936.GetBytes(encryptedScript), key);
EqualString(cp936.GetString(expectedScriptPlain), EncryptUnitLf.DecryScript_LF(encryptedScript, cp936), "AnsiString script decrypt conversion");

// Raw PChar/A overloads round-trip bytes without ACP conversion.
string rawCipherString = EncryptUnitLf.EncryBufferA_LF(text, text.Length);
EqualString(ToDelphiCipherUnicode(pcharCipher), rawCipherString, "PChar A encryption string buffer");
EqualString(ToDelphiCipherUnicode(pcharBytes), EncryptUnitLf.DecryBufferA_LF(rawCipherString, text.Length), "PChar A decryption string buffer");
byte[] pcharOutput = new byte[text.Length];
EncryptUnitLf.EncryBufferA_LF(text, pcharOutput, text.Length);
EqualBytes(pcharCipher, pcharOutput, "PChar A encryption caller buffer");
byte[] pcharRestored = new byte[text.Length];
EncryptUnitLf.DecryBufferA_LF(rawCipherString, pcharRestored, text.Length);
EqualBytes(pcharBytes, pcharRestored, "PChar A decryption caller buffer");

byte[] raw = Enumerable.Range(0, 47).Select(i => (byte)(i * 29 + 7)).ToArray();
EqualBytes(raw, EncryptUnitLf.DecryBufferA_LF(EncryptUnitLf.EncryBufferA_LF(raw)), "raw A buffer round trip");

Console.WriteLine("RunGate EncryptUnit_LF ACP/Unicode vectors passed.");
