using System.Runtime.InteropServices;
using System.Text;
using System.Globalization;
using GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;
using ReferenceDes = GameOfGeeM2.CSharp.MircroServer.Vendor.Crypto.UnitDes;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}; got {actual}");
}

static void Bytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string name)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{name}: byte arrays differ");
}

byte[] fixture = [0, 1, 2, 0x7f, 0x80, 0xff, 42];

// UnitDes's string overloads model Delphi AnsiString and therefore must follow
// the Windows ACP even when the current .NET culture selects another code page.
CheckUnitDesStringOverloadsUseSystemAcp();

// Delphi's AnsiString conversion follows the Windows system ACP, not the
// current thread culture. Initialize GxxCrypto under a deliberately different
// culture and compare string overloads with their explicit ACP byte overloads.
CheckSystemAnsiEncodingIndependentOfCulture();

string sixBit = GxxCrypto.Encode6Bit(fixture);
Bytes(fixture, GxxCrypto.Decode6Bit(sixBit), "6-bit codec vector");
Equal("", GxxCrypto.Encode6Bit([]), "empty encode");
Equal(0, GxxCrypto.Decode6Bit("").Length, "empty decode");
Equal(1, GxxCrypto.Decode6Bit("A").Length, "legacy incomplete decode");

byte[] legacyPlain = Encoding.ASCII.GetBytes("legacy key test payload");
Bytes(UnitDes.EncryptDes(legacyPlain, Encoding.ASCII.GetBytes("-1064573647")),
    ReferenceDes.EncryptDes(legacyPlain, Encoding.ASCII.GetBytes("-1064573647")), "independent DES implementation");
string legacy = GxxCrypto.EncryptLegacyString(legacyPlain);
Bytes(legacyPlain, GxxCrypto.DecryptLegacyStringWithKeyBytes(legacy, "-1064573647"), "legacy DES text roundtrip");
string clientKeyCipher = GxxCrypto.EncryptClientKey(legacyPlain);
Bytes(legacyPlain, GxxCrypto.DecryptClientKeyBytes(clientKeyCipher), "new DES text roundtrip");
Equal(4, GxxCrypto.ClientKeyBytes(0x03020100).Length, "client key length");
Equal("ABCD", GxxCrypto.ClientKeyText(0x03020100), "client key alphabet");

string expectedListHex = Convert.ToHexString(Encoding.ASCII.GetBytes(
    Convert.ToBase64String(UnitDes.EncryptDes(Encoding.ASCII.GetBytes("abc|pass"), Encoding.ASCII.GetBytes("3230393649")))));
Equal(expectedListHex, GxxCrypto.EncryptListLine("abc|pass"), "list-line vector");

byte[] emptyPassword = Encoding.ASCII.GetBytes(GxxCrypto.EncryptPakPassword("secret"));
Equal("", GxxCrypto.EncryptPakPassword(""), "empty PAK password");
Equal(395, emptyPassword.Length, "PAK password encoded size");

int structSize = Marshal.SizeOf<TLoginClientParam>();
Equal(GxxCrypto.LoginClientParamSize, structSize, "packed parameter size");
var param = new TLoginClientParam { Handle = 0x12345678, nServerPort = 7000, nClientCrc = 0xdeadbeef, ClientVersion = TClientVersion.cvMirNewUI205 };
byte[] packed = GxxCrypto.Serialize(param);
Equal(structSize, packed.Length, "packed bytes size");
TLoginClientParam restored = GxxCrypto.Deserialize(packed);
Equal(param.Handle, restored.Handle, "record handle");
Equal(param.nServerPort, restored.nServerPort, "record server port");
Equal(param.nClientCrc, restored.nClientCrc, "record CRC");
Equal(param.ClientVersion, restored.ClientVersion, "record enum byte");
string encryptedParam = GxxCrypto.EncryptClientParam(param, 0x03020100);
if (!GxxCrypto.DecryptClientParam(encryptedParam, 0x03020100, out TLoginClientParam decoded))
    throw new InvalidOperationException("Client parameter decrypt failed.");
Equal(param.nClientCrc, decoded.nClientCrc, "parameter encryption roundtrip");
if (GxxCrypto.DecryptClientParam("garbage", 0x03020100, out TLoginClientParam invalid))
    throw new InvalidOperationException("Invalid parameter unexpectedly decoded.");
Equal(0, invalid.nServerPort, "failed decode clears record");

Console.WriteLine($"GxxCrypto vectors passed; packed TLoginClientParam size={structSize}.");

static void CheckUnitDesStringOverloadsUseSystemAcp()
{
    if (!OperatingSystem.IsWindows()) return;
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    int systemCodePage = checked((int)NativeMethods.GetACP());
    Encoding systemEncoding = Encoding.GetEncoding(systemCodePage,
        EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    CultureInfo originalCulture = CultureInfo.CurrentCulture;
    string[][] probes =
    [
        ["zh-CN", "中文密钥"],
        ["ru-RU", "Ж"],
        ["ja-JP", "あ"]
    ];

    foreach (string[] probe in probes)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(probe[0]);
        if (culture.TextInfo.ANSICodePage == systemCodePage) continue;
        Encoding cultureEncoding = Encoding.GetEncoding(culture.TextInfo.ANSICodePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        string value = probe[1];
        if (systemEncoding.GetBytes(value).AsSpan().SequenceEqual(cultureEncoding.GetBytes(value))) continue;

        CultureInfo.CurrentCulture = culture;
        try
        {
            byte[] expected = UnitDes.EncryptDes(systemEncoding.GetBytes(value), systemEncoding.GetBytes(value));
            string expectedOpaque = Encoding.Latin1.GetString(expected);
            Equal(expectedOpaque, UnitDes.EncryptStrDes(value, value),
                $"UnitDes string overload uses system ACP {systemCodePage}, not culture ACP {culture.TextInfo.ANSICodePage}");

            byte[] expectedChain = new byte[UnitDes.ChainingUnitSize];
            uint[] expectedKeyData = new uint[32];
            UnitDes.GetKeyData(systemEncoding.GetBytes(value), expectedChain, expectedKeyData);
            byte[] actualChain = new byte[UnitDes.ChainingUnitSize];
            uint[] actualKeyData = new uint[32];
            UnitDes.GetKeyData(value, actualChain, actualKeyData);
            if (!expectedChain.AsSpan().SequenceEqual(actualChain) || !expectedKeyData.AsSpan().SequenceEqual(actualKeyData))
                throw new InvalidOperationException("UnitDes.GetKeyData(string) did not use the Windows ACP.");
        }
        finally { CultureInfo.CurrentCulture = originalCulture; }
        return;
    }

    throw new InvalidOperationException($"No test culture produced a distinct ANSI encoding for system ACP {systemCodePage}.");
}

static void CheckSystemAnsiEncodingIndependentOfCulture()
{
    if (!OperatingSystem.IsWindows()) return;
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    int systemCodePage = checked((int)NativeMethods.GetACP());
    CultureInfo originalCulture = CultureInfo.CurrentCulture;
    string[][] probes =
    [
        ["zh-CN", "中文"],
        ["ru-RU", "Ж"],
        ["ja-JP", "あ"],
        ["en-US", "€"]
    ];

    foreach (string[] probe in probes)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(probe[0]);
        int cultureCodePage = culture.TextInfo.ANSICodePage;
        if (cultureCodePage == systemCodePage) continue;
        Encoding systemEncoding = Encoding.GetEncoding(systemCodePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        Encoding cultureEncoding = Encoding.GetEncoding(cultureCodePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
        if (systemEncoding.GetBytes(probe[1]).AsSpan().SequenceEqual(cultureEncoding.GetBytes(probe[1])))
            continue;

        CultureInfo.CurrentCulture = culture;
        try
        {
            byte[] expectedBytes = systemEncoding.GetBytes(probe[1]);
            Equal(GxxCrypto.EncryptLegacyString(expectedBytes), GxxCrypto.EncryptLegacyString(probe[1]),
                $"string overload uses system ACP {systemCodePage}, not culture ACP {cultureCodePage}");
        }
        finally { CultureInfo.CurrentCulture = originalCulture; }
        return;
    }

    throw new InvalidOperationException($"No test culture produced a distinct ANSI encoding for system ACP {systemCodePage}.");
}

static class NativeMethods
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    internal static extern uint GetACP();
}
