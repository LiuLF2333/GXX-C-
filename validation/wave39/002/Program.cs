using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

ValidateDelphiAnchors();
ValidateEncodingPolicy();
ValidateStringCodec();
ValidateBinaryCodec();

Console.WriteLine("Wave 39 / 002 PowerBase64 ANSI encoding checks passed.");

static void ValidateDelphiAnchors()
{
    string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PowerBase64.pas"));
    Check(source.Contains("function EncodeBase64String(strSrc: AnsiString): AnsiString;", StringComparison.Ordinal) &&
          source.Contains("function DecodeBase64String(strBase64: AnsiString): AnsiString;", StringComparison.Ordinal) &&
          source.Contains("function EncryptAndEncodeBase64String(strSrc: AnsiString): AnsiString;", StringComparison.Ordinal) &&
          source.Contains("function DecryptAndDecodeBase64String(strBase64: AnsiString): AnsiString;", StringComparison.Ordinal),
        "Delphi string-facing APIs use AnsiString");
    Check(source.Contains("function EncodeBase64(pData: Pointer; nDataSize: UINT): AnsiString;", StringComparison.Ordinal) &&
          source.Contains("function DecodeBase64(strBase64: AnsiString; pData: Pointer; nDataSize: UINT): UINT;", StringComparison.Ordinal) &&
          source.Contains("function EncryptAndEncodeBase64(pData: Pointer; nDataSize: UINT): AnsiString;", StringComparison.Ordinal) &&
          source.Contains("function DecryptAndiDecodeBase64(strBase64: AnsiString; pData: Pointer; nDataSize: UINT): UINT;", StringComparison.Ordinal),
        "Delphi retains raw buffer overloads alongside AnsiString APIs");
}

static void ValidateEncodingPolicy()
{
    int expectedCodePage = OperatingSystem.IsWindows()
        ? checked((int)GetACP())
        : Encoding.Latin1.CodePage;
    Encoding expectedDefault = CreateReplacementEncoding(expectedCodePage);

    FieldInfo defaultField = typeof(PowerBase64).GetField(
            "DefaultAnsiEncoding", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("FAILED: PowerBase64.DefaultAnsiEncoding was not found");
    Encoding actualDefault = (Encoding?)defaultField.GetValue(null)
        ?? throw new InvalidOperationException("FAILED: PowerBase64.DefaultAnsiEncoding was null");
    Check(actualDefault.CodePage == expectedCodePage,
        $"default ANSI encoding uses Windows GetACP ({expectedCodePage}) or Latin-1 fallback");
    Check(actualDefault.GetBytes("\u2603").SequenceEqual(expectedDefault.GetBytes("\u2603")),
        "default ANSI encoding uses replacement fallback for unrepresentable text");

    Encoding cp936 = CreateReplacementEncoding(936);
    Encoding cp1252 = CreateReplacementEncoding(1252);
    Check(cp936.GetBytes("\u4e2d\u6587ABC").SequenceEqual(
            new byte[] { 0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0x42, 0x43 }),
        "CP936 fixture encodes Chinese text as expected");

    MethodInfo toAnsiBytesMethod = typeof(PowerBase64).GetMethod(
            "ToAnsiBytes", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("FAILED: PowerBase64.ToAnsiBytes was not found");
    byte[] ToAnsiBytes(string value, Encoding? encoding = null)
    {
        object? result = toAnsiBytesMethod.Invoke(null, new object?[] { value, encoding });
        return result as byte[] ?? throw new InvalidOperationException(
            "FAILED: PowerBase64.ToAnsiBytes did not return bytes");
    }

    var chineseBytes = new byte[] { 0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0x42, 0x43 };
    Check(ToAnsiBytes("\u4e2d\u6587ABC", cp936).SequenceEqual(chineseBytes) &&
          ToAnsiBytes("\u4e2d\u6587ABC").SequenceEqual(expectedDefault.GetBytes("\u4e2d\u6587ABC")),
        "ToAnsiBytes uses the requested or default ANSI encoding instead of truncating UTF-16 units");
    Check(ToAnsiBytes("\u00e9", cp1252).SequenceEqual(new byte[] { 0xE9 }) &&
          ToAnsiBytes("\u00e9", cp936).SequenceEqual(new byte[] { 0xA8, 0xA6 }),
        "ToAnsiBytes preserves selected single-byte and multibyte encodings");
    Check(ToAnsiBytes("\u26039mb", cp936).SequenceEqual(new byte[] { 0x3F, 0x39, 0x6D, 0x62 }),
        "ToAnsiBytes applies the code page replacement byte instead of mapping to 0x80");
}

static void ValidateStringCodec()
{
    Encoding cp936 = CreateReplacementEncoding(936);
    Encoding cp1252 = CreateReplacementEncoding(1252);
    int expectedDefaultCodePage = OperatingSystem.IsWindows()
        ? checked((int)GetACP())
        : Encoding.Latin1.CodePage;
    Encoding expectedDefault = CreateReplacementEncoding(expectedDefaultCodePage);
    const string chinese = "\u4e2d\u6587ABC";
    var chineseBytes = new byte[] { 0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0x42, 0x43 };

    string encodedChinese = PowerBase64.EncodeBase64String(chinese, cp936);
    Check(encodedChinese == "W7FL8/kQ7544++" &&
          encodedChinese == PowerBase64.EncodeBase64(chineseBytes),
        "CP936 Chinese encoding produces the expected custom-Base64 vector");
    Check(PowerBase64.DecodeBase64String(encodedChinese, cp936) == chinese,
        "explicit CP936 string roundtrip preserves Chinese text");
    string encryptedChinese = PowerBase64.EncryptAndEncodeBase64String(chinese, cp936);
    Check(PowerBase64.DecryptAndDecodeBase64String(encryptedChinese, cp936) == chinese,
        "explicit CP936 encrypted string roundtrip preserves Chinese text");

    byte[] defaultBytes = expectedDefault.GetBytes(chinese);
    string expectedDefaultText = expectedDefault.GetString(defaultBytes);
    string defaultEncoded = PowerBase64.EncodeBase64String(chinese);
    Check(defaultEncoded == PowerBase64.EncodeBase64(defaultBytes),
        "default string encoding follows Windows ACP or the Latin-1 fallback");
    Check(PowerBase64.DecodeBase64String(defaultEncoded) == expectedDefaultText,
        "default DecodeBase64String uses the same ANSI encoding");
    byte[] defaultDecoded = new byte[defaultBytes.Length];
    Check(PowerBase64.DecodeBase64(defaultEncoded) == checked((uint)defaultBytes.Length) &&
          PowerBase64.DecodeBase64(defaultEncoded, defaultDecoded) == checked((uint)defaultBytes.Length) &&
          defaultDecoded.SequenceEqual(defaultBytes),
        "DecodeBase64 string overloads use the default ANSI encoding");

    byte[] expectedEncryptedBytes = defaultBytes.ToArray();
    PowerBase64.XorEncrypt(expectedEncryptedBytes);
    string defaultEncrypted = PowerBase64.EncryptAndEncodeBase64String(chinese);
    Check(defaultEncrypted == PowerBase64.EncodeBase64(expectedEncryptedBytes),
        "EncryptAndEncodeBase64String uses the default ANSI encoding");
    byte[] defaultDecrypted = new byte[defaultBytes.Length];
    Check(PowerBase64.DecryptAndiDecodeBase64(defaultEncrypted, defaultDecrypted) ==
              checked((uint)defaultBytes.Length) &&
          defaultDecrypted.SequenceEqual(defaultBytes) &&
          PowerBase64.DecryptAndDecodeBase64String(defaultEncrypted) == expectedDefaultText,
        "encrypted string overloads use the default ANSI encoding");

    string cp1252Encoded = PowerBase64.EncodeBase64String("\u00e9", cp1252);
    Check(cp1252Encoded != PowerBase64.EncodeBase64String("\u00e9", cp936) &&
          PowerBase64.DecodeBase64String(cp1252Encoded, cp1252) == "\u00e9" &&
          PowerBase64.DecodeBase64String(PowerBase64.EncodeBase64String("\u00e9", cp936), cp936) == "\u00e9",
        "explicit encodings remain independently selectable and symmetric");

    const string ansiProbe = "\u26039mb";
    byte[] expectedProbeBytes = expectedDefault.GetBytes(ansiProbe);
    uint expectedProbeSize = PowerBase64.DecodeBase64(expectedProbeBytes, Span<byte>.Empty);
    var expectedProbeOutput = new byte[expectedProbeSize];
    if (expectedProbeSize != 0)
    {
        Check(PowerBase64.DecodeBase64(expectedProbeBytes, expectedProbeOutput) == expectedProbeSize,
            "default ANSI probe decodes through binary overload");
    }
    var actualProbeOutput = new byte[expectedProbeSize];
    Check(PowerBase64.DecodeBase64(ansiProbe) == expectedProbeSize &&
          PowerBase64.DecodeBase64(ansiProbe, actualProbeOutput) == expectedProbeSize &&
          actualProbeOutput.SequenceEqual(expectedProbeOutput),
        "DecodeBase64(string) routes through the default ANSI encoding");

    byte[] expectedProbeDecrypted = expectedProbeOutput.ToArray();
    PowerBase64.XorEncrypt(expectedProbeDecrypted);
    var actualProbeDecrypted = new byte[expectedProbeSize];
    Check(PowerBase64.DecryptAndiDecodeBase64(ansiProbe, actualProbeDecrypted) == expectedProbeSize &&
          actualProbeDecrypted.SequenceEqual(expectedProbeDecrypted),
        "DecryptAndiDecodeBase64(string) routes through the default ANSI encoding");

    Check(PowerBase64.DecodeBase64String(ansiProbe, cp936) == "@an",
        "DecodeBase64String converts encoded input through the selected ACP");
    byte[] expectedCp936DecryptedProbe = new byte[] { 0x40, 0x61, 0x6E };
    PowerBase64.XorEncrypt(expectedCp936DecryptedProbe);
    string expectedCp936DecryptedText = cp936.GetString(expectedCp936DecryptedProbe);
    Check(expectedCp936DecryptedText.Length != 0 &&
          PowerBase64.DecryptAndDecodeBase64String(ansiProbe, cp936) == expectedCp936DecryptedText,
        "DecryptAndDecodeBase64String converts encoded input through the selected ACP");

    Check(PowerBase64.EncodeBase64String(string.Empty, cp936) == string.Empty &&
          PowerBase64.DecodeBase64String(string.Empty, cp936) == string.Empty &&
          PowerBase64.EncryptAndEncodeBase64String(string.Empty, cp936) == string.Empty &&
          PowerBase64.DecryptAndDecodeBase64String(string.Empty, cp936) == string.Empty,
        "empty string overloads return empty without replacement bytes");
    Check(PowerBase64.EncodeBase64String("Man", cp936) == "t9mb" &&
          PowerBase64.EncodeBase64String("Man") == "t9mb" &&
          PowerBase64.DecodeBase64String("t9mb", cp936) == "Man" &&
          PowerBase64.DecodeBase64String("t9mb") == "Man",
        "ASCII text produces the existing Man vector and roundtrips");

    byte[] truncatedCp936 = chineseBytes[..3];
    string encodedTruncated = PowerBase64.EncodeBase64(truncatedCp936);
    Check(encodedTruncated == "W7FL" &&
          PowerBase64.DecodeBase64String(encodedTruncated, cp936) == "\u4e2d?",
        "a CP936 multibyte character truncated by bytes decodes its partial tail with replacement");
    Check(PowerBase64.DecodeBase64String(PowerBase64.EncodeBase64(chineseBytes[..4]), cp936) == "\u4e2d\u6587",
        "byte-aligned CP936 truncation decodes to the complete prefix");

    Check(PowerBase64.DecodeBase64("bad") == 0 &&
          PowerBase64.DecodeBase64("abcde") == 0 &&
          PowerBase64.DecodeBase64("\u4e2d\u6587ABCD", new byte[16]) == 0 &&
          PowerBase64.DecodeBase64String("bad", cp936) == string.Empty &&
          PowerBase64.DecodeBase64String("\u4e2d\u6587ABCD", cp936) == string.Empty &&
          PowerBase64.DecryptAndDecodeBase64String("bad", cp936) == string.Empty,
        "malformed, misaligned, and high-byte ANSI inputs are rejected");
    Check(PowerBase64.DecodeBase64(new byte[] { 0xC3, 0xA9, 0x41, 0x42 }, new byte[8]) == 0,
        "binary decoder rejects bytes above ASCII 0x7F");
}

static void ValidateBinaryCodec()
{
    Check(PowerBase64.EncodeBase64(ReadOnlySpan<byte>.Empty) == string.Empty &&
          PowerBase64.EncodeBase64Bytes(ReadOnlySpan<byte>.Empty).Length == 0 &&
          PowerBase64.EncodeBase64(new byte[] { 0x4D, 0x61, 0x58 }, 0) == string.Empty &&
          PowerBase64.DecodeBase64(string.Empty) == 0,
        "empty binary inputs and zero dataSize produce empty output");
    Check(PowerBase64.EncodeBase64(new byte[] { 0x00 }) == "4444++" &&
          PowerBase64.EncodeBase64(new byte[] { 0x4D }) == "t544++" &&
          PowerBase64.EncodeBase64(new byte[] { 0x4D, 0x61 }) == "t9#4+" &&
          PowerBase64.EncodeBase64("Man"u8) == "t9mb" &&
          PowerBase64.EncodeBase64(new byte[] { 0x00, 0x01, 0x02 }) == "48g4" &&
          PowerBase64.EncodeBase64(new byte[] { 0x4D, 0x61, 0x58 }, 2) == "t9#4+",
        "custom alphabet, little-endian packing, padding, and dataSize vectors match Delphi");
    Check(Encoding.ASCII.GetString(PowerBase64.EncodeBase64Bytes("Man"u8)) == "t9mb",
        "EncodeBase64Bytes returns the same raw custom-Base64 bytes");

    var manOutput = new byte[3];
    Check(PowerBase64.DecodeBase64("t9mb", manOutput) == 3 &&
          manOutput.AsSpan().SequenceEqual("Man"u8),
        "full custom-Base64 quartet decodes to the Man vector");
    Check(PowerBase64.DecodeBase64("t544++") == 1 &&
          PowerBase64.DecodeBase64("t9#4+") == 2 &&
          PowerBase64.DecodeBase64("!!!!") == 3,
        "decode sizing follows Delphi padding and zero-initialized unsupported ASCII entries");

    var undersized = new byte[] { 0xCC, 0xCC };
    Check(PowerBase64.DecodeBase64("t9mb", undersized) == 3 &&
          undersized.SequenceEqual(new byte[] { 0xCC, 0xCC }),
        "undersized decode output reports required length without mutation");

    var xor = Enumerable.Range(0, 17).Select(static value => (byte)value).ToArray();
    var expectedXor = new byte[]
    {
        0xAF, 0xAB, 0xFB, 0x9A, 0x51, 0x9A, 0xF0, 0xFD, 0x6E,
        0x56, 0xAF, 0xFE, 0x9A, 0x62, 0x54, 0x66, 0xBF
    };
    PowerBase64.XorEncrypt(xor);
    Check(xor.SequenceEqual(expectedXor), "XOR cipher matches the Delphi-indexed vector");
    PowerBase64.XorEncrypt(xor);
    Check(xor.SequenceEqual(Enumerable.Range(0, 17).Select(static value => (byte)value)),
        "XOR transform is self-inverse");

    string encryptedZeroes = PowerBase64.EncryptAndEncodeBase64(new byte[16]);
    Check(encryptedZeroes == "HCa2ZWNnODHZfVa1W2mWB544++",
        "binary encryption uses the Delphi cipher and custom alphabet");
    var decryptedZeroes = new byte[16];
    Check(PowerBase64.DecryptAndiDecodeBase64(encryptedZeroes, decryptedZeroes) == 16 &&
          decryptedZeroes.All(static value => value == 0),
        "encrypted zero vector decrypts back to raw zero bytes");
    var undersizedDecrypt = Enumerable.Repeat((byte)0xCC, 15).ToArray();
    Check(PowerBase64.DecryptAndiDecodeBase64(encryptedZeroes, undersizedDecrypt) == 16 &&
          undersizedDecrypt.All(static value => value == 0xCC),
        "undersized decrypt output reports required length without mutation");

    for (int length = 0; length <= 64; length++)
    {
        byte[] input = Enumerable.Range(0, length)
            .Select(static value => (byte)(value * 73 + 19))
            .ToArray();
        string encoded = PowerBase64.EncodeBase64(input);
        byte[] encodedBytes = Encoding.ASCII.GetBytes(encoded);
        byte[] output = new byte[length];
        Check(PowerBase64.DecodeBase64(encodedBytes, output) == checked((uint)length) &&
              output.SequenceEqual(input),
            $"binary roundtrip length {length}");

        string encrypted = PowerBase64.EncryptAndEncodeBase64(input);
        var plain = new byte[length];
        Check(PowerBase64.DecryptAndiDecodeBase64(encrypted, plain) == checked((uint)length) &&
              plain.SequenceEqual(input),
            $"encrypted binary roundtrip length {length}");
    }
}

static Encoding CreateReplacementEncoding(int codePage) =>
    Encoding.GetEncoding(
        codePage,
        EncoderFallback.ReplacementFallback,
        DecoderFallback.ReplacementFallback);

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
