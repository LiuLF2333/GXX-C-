using GameOfGeeM2.CSharp.M2Engine;
using System.Globalization;
using System.Text.RegularExpressions;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PowerBase64.pas"));
Match indexMatch = Regex.Match(pas, @"CIPHER_INDEX:\s*array\[[^\]]+\]\s*of\s*BYTE\s*=\s*\((?<values>[^)]*)\)");
Match baseMatch = Regex.Match(pas, @"BASE_CIPHER:\s*array\[[^\]]+\]\s*of\s*BYTE\s*=\s*\((?<values>[^)]*)\)");
Check(indexMatch.Success && baseMatch.Success &&
      pas.Contains("pData[i] := pData[i] xor BASE_CIPHER[CIPHER_INDEX[i and $F]]", StringComparison.Ordinal),
    "the Delphi XOR implementation and source arrays are present");
byte[] sourceCipherIndex = indexMatch.Groups["values"].Value.Split(',')
    .Select(value => byte.Parse(value.Trim(), CultureInfo.InvariantCulture)).ToArray();
byte[] sourceBaseCipher = baseMatch.Groups["values"].Value.Split(',')
    .Select(value => byte.Parse(value.Trim().TrimStart('$'), NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray();
Check(sourceCipherIndex.Length == 16 && sourceBaseCipher.Length == 16 && sourceCipherIndex.All(index => index < sourceBaseCipher.Length),
    "Delphi declares a valid 16-byte lookup");
byte[] expectedCipher = sourceCipherIndex.Select(index => sourceBaseCipher[index]).ToArray();
Check(expectedCipher.SequenceEqual(new byte[]
{
    0xAF, 0xAA, 0xF9, 0x99, 0x55, 0x9F, 0xF6, 0xFA,
    0x66, 0x5F, 0xA5, 0xF5, 0x96, 0x6F, 0x5A, 0x69
}), "the source-indexed vector matches the separately checked Delphi values");
Check(pas.Contains("EncodeTable: array[0..64 - 1]", StringComparison.Ordinal) &&
      pas.Contains("Result := nBufLen", StringComparison.Ordinal) &&
      pas.Contains("if (pData = nil) or (nDataSize < nBufLen)", StringComparison.Ordinal),
    "the custom alphabet and decode sizing contract are anchored to Delphi source");

byte[] xorProbe = new byte[16];
PowerBase64.XorEncrypt(xorProbe);
Check(xorProbe.SequenceEqual(expectedCipher), "XOR output matches BASE_CIPHER indexed by Delphi CIPHER_INDEX");
PowerBase64.XorEncrypt(xorProbe);
Check(xorProbe.All(static value => value == 0), "the XOR transform is self-inverse across its 16-byte cycle");

string encryptedZeroes = PowerBase64.EncryptAndEncodeBase64(new byte[16]);
Check(encryptedZeroes == "HCa2ZWNnODHZfVa1W2mWB544++",
    "encrypted zero bytes use the Delphi cipher sequence and custom Base64 alphabet");
byte[] decrypted = Enumerable.Repeat((byte)0xCC, 16).ToArray();
Check(PowerBase64.DecryptAndiDecodeBase64(encryptedZeroes, decrypted) == 16 &&
      decrypted.All(static value => value == 0),
    "encrypted custom-Base64 data decrypts back to its raw input");

byte[] undersized = Enumerable.Repeat((byte)0xCC, 15).ToArray();
Check(PowerBase64.DecryptAndiDecodeBase64(encryptedZeroes, undersized) == 16 &&
      undersized.All(static value => value == 0xCC),
    "an undersized decrypt buffer returns required length without mutation");

Check(PowerBase64.EncodeBase64(new byte[] { 0, 1, 2 }) == "48g4",
    "complete quartets use the source's little-endian 6-bit order");
Check(PowerBase64.EncodeBase64(new byte[] { 0 }) == "4444++" &&
      PowerBase64.EncodeBase64(new byte[] { 0, 1 }) == "4844+",
    "one-byte and two-byte tails preserve Delphi padding");
byte[] plain = new byte[3];
Check(PowerBase64.DecodeBase64("48g4", plain) == 3 && plain.SequenceEqual(new byte[] { 0, 1, 2 }),
    "the source-compatible decoder recovers complete groups");
Check(PowerBase64.DecodeBase64("4444++") == 1 && PowerBase64.DecodeBase64("4844+") == 2,
    "decode sizing follows the source's two padding forms");
Check(PowerBase64.DecodeBase64(new byte[] { 0xC3, 0xA9, 0x41, 0x42 }, new byte[8]) == 0,
    "bytes above ASCII are rejected by the decoder");

Console.WriteLine("PowerBase64 Delphi compatibility checks passed.");
