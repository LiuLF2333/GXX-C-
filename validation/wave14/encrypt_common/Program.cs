using System.Text;
using GameOfGeeM2.CSharp.Common;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding ansi = Encoding.GetEncoding(1252);
string plain = "café – naïve";
byte[] plainBytes = ansi.GetBytes(plain);

byte[] cipher = EncryptUnitLf.EncryBufferA_LF(plainBytes);
string rawCipherString = Encoding.Latin1.GetString(cipher);
string decryptedRawCipher = EncryptUnitLf.DecryBufferA_LF(rawCipherString,
    EncryptUnitLf.DefaultNewEncryptionKey, ansi);
if (decryptedRawCipher != plain)
    throw new InvalidOperationException($"raw AnsiString decryption failed: {decryptedRawCipher}");

string wrapped = EncryptUnitLf.EncryString_LF(plain, ansi);
if (EncryptUnitLf.DecryString_LF(wrapped, ansi) != plain)
    throw new InvalidOperationException("wrapped AnsiString roundtrip failed");

string hex = EncryptUnitLf.EncryStringHex_LF(plain, ansi);
if (EncryptUnitLf.DecryStringHex_LF(hex, ansi) != plain)
    throw new InvalidOperationException("hex/Base64 AnsiString roundtrip failed");

Console.WriteLine("Common EncryptUnit_LF ANSI string paths passed.");
