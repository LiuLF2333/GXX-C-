using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

public enum TClientVersion : byte
{
    cv176,
    cv185,
    cvHero,
    cvSerial,
    cvMirSequel,
    cvMirNewUI205
}

/// <summary>
/// Packed Win32 Delphi record used to pass launcher settings to the client.
/// ShortString storage includes its leading length byte; booleans and enum are bytes.
/// DomainName is stored as 1000 UTF-16 code units by Delphi 10.3's Char type.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public unsafe struct TLoginClientParam
{
    public int Handle;
    public fixed byte sGameLoginFileName[256];
    public fixed byte sServerCaption[101];
    public fixed byte sServeraddr[101];
    public int nServerPort;
    public fixed byte sUpdateAddr[101];
    public int nUpdatePort;
    public fixed byte sUpdatePassWord[101];
    public uint nClientCrc;
    public uint nLoginCrc;
    public fixed byte sDomainName[2000];
    public fixed byte sHomePage[256];
    public byte btMaxClientCount;
    public ushort wScreenWidth;
    public ushort wScreenHeight;
    public byte btBitCount;
    public byte boWindowMode;
    public byte boVSync;
    public byte boHardware;
    public TClientVersion ClientVersion;
    public fixed byte sSemaphoreName[41];
    public fixed byte sMachineID[33];
    public fixed byte sClientDataFile[256];
    public fixed byte ConfigUrlMD5[16];
    public fixed byte sPromotionFlag[41];
}

/// <summary>ClientDatBuilder's legacy launcher/client encryption and parameter codec.</summary>
public static class GxxCrypto
{
    private const string DefaultCipherKey = "-1064573647";
    private const string ListCipherKey = "3230393649";
    private static readonly byte[] KeyAlphabet =
    [
        65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 77, 78, 79, 80,
        81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 97, 98, 99, 100, 101, 102,
        103, 104, 105, 106, 107, 108, 109, 110, 111, 112, 113, 114, 115, 116,
        117, 118, 119, 120, 121, 122, 60, 61, 62, 64, 91, 92, 93
    ];
    private static readonly Encoding Ansi = CreateAnsiEncoding();

    private static Encoding CreateAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Delphi's default AnsiString uses the Windows system ACP. A thread
        // culture can carry a different ANSI code page, so it is not a valid
        // substitute on Windows (for example, an en-US process on ACP 936).
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    public static int LoginClientParamSize => Marshal.SizeOf<TLoginClientParam>();

    public static int RandomClientKey()
    {
        int low = Random.Shared.Next(58) | (Random.Shared.Next(58) << 8);
        int high = Random.Shared.Next(58) | (Random.Shared.Next(58) << 8);
        return unchecked(low | (high << 16));
    }

    public static byte[] ClientKeyBytes(int key)
    {
        var text = new byte[4];
        for (int i = 0; i < text.Length; i++)
        {
            int symbol = (byte)(key >> (i * 8));
            if ((uint)symbol >= (uint)KeyAlphabet.Length)
                throw new ArgumentOutOfRangeException(nameof(key), "Each key byte must be in the range 0..57.");
            text[i] = KeyAlphabet[symbol];
        }
        return text;
    }

    public static string ClientKeyText(int key) => Encoding.ASCII.GetString(ClientKeyBytes(key));

    /// <summary>Base64 text encoded through the legacy printable 6-bit alphabet (offset 0x3c).</summary>
    public static string Encode6Bit(ReadOnlySpan<byte> value)
    {
        if (value.IsEmpty) return string.Empty;
        var result = new StringBuilder((value.Length * 4 + 2) / 3);
        int i = 0;
        while (i + 2 < value.Length)
        {
            byte a = value[i++], b = value[i++], c = value[i++];
            result.Append((char)(((a >> 2) & 0x3f) + 0x3c));
            result.Append((char)((((a << 4) | (b >> 4)) & 0x3f) + 0x3c));
            result.Append((char)((((b << 2) | (c >> 6)) & 0x3f) + 0x3c));
            result.Append((char)((c & 0x3f) + 0x3c));
        }
        int remainder = value.Length - i;
        if (remainder == 1)
        {
            byte a = value[i];
            result.Append((char)(((a >> 2) & 0x3f) + 0x3c));
            result.Append((char)((((a & 3) << 4) & 0x3f) + 0x3c));
        }
        else if (remainder == 2)
        {
            byte a = value[i], b = value[i + 1];
            result.Append((char)(((a >> 2) & 0x3f) + 0x3c));
            result.Append((char)((((a << 4) | (b >> 4)) & 0x3f) + 0x3c));
            result.Append((char)(((b << 2) & 0x3f) + 0x3c));
        }
        return result.ToString();
    }

    /// <summary>Decodes the legacy printable 6-bit alphabet; incomplete final groups are ignored.</summary>
    public static byte[] Decode6Bit(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0) return [];
        var result = new byte[((value.Length + 3) / 4) * 3];
        int input = 0, output = 0;
        while (input < value.Length)
        {
            int groupStart = input;
            int available = Math.Min(4, value.Length - groupStart);
            int a = unchecked((byte)(value[input++] - 0x3c));
            int b = input < value.Length ? unchecked((byte)(value[input++] - 0x3c)) : 0;
            int c = input < value.Length ? unchecked((byte)(value[input++] - 0x3c)) : 0;
            int d = input < value.Length ? unchecked((byte)(value[input++] - 0x3c)) : 0;
            result[output++] = unchecked((byte)((a << 2) | (b >> 4)));
            if (available >= 3) result[output++] = unchecked((byte)((b << 4) | (c >> 2)));
            if (available >= 4) result[output++] = unchecked((byte)((c << 6) | d));
        }
        Array.Resize(ref result, output);
        return result;
    }

    public static string EncryptLegacyString(ReadOnlySpan<byte> value) =>
        EncryptLegacyStringWithKey(value, DefaultCipherKey);

    public static string EncryptLegacyString(string value) => EncryptLegacyString(Ansi.GetBytes(value));

    public static string EncryptLegacyStringWithKey(ReadOnlySpan<byte> value, string cipherKey)
    {
        if (value.IsEmpty) return string.Empty;
        return Encode6Bit(Encoding.ASCII.GetBytes(Convert.ToBase64String(
            UnitDes.EncryptDes(value, Ansi.GetBytes(cipherKey)))));
    }

    public static string EncryptLegacyStringWithKey(string value, string cipherKey) =>
        EncryptLegacyStringWithKey(Ansi.GetBytes(value), cipherKey);

    public static byte[] DecryptLegacyStringWithKeyBytes(string value, string cipherKey)
    {
        byte[] raw = DecodeBase64(Decode6Bit(value));
        return raw.Length == 0 ? raw : UnitDes.DecryptDes(raw, Ansi.GetBytes(cipherKey));
    }

    public static string DecryptLegacyStringWithKey(string value, string cipherKey) =>
        Ansi.GetString(DecryptLegacyStringWithKeyBytes(value, cipherKey));

    public static string EncryptPakPassword(string value)
    {
        byte[] password = Ansi.GetBytes(value);
        if (password.Length == 0) return string.Empty;
        byte[] packed = new byte[296];
        Span<uint> pakKeyData = MemoryMarshal.Cast<byte, uint>(packed.AsSpan(0, 128));
        Span<byte> pakChain = packed.AsSpan(128, 20);
        Span<uint> lzKeyData = MemoryMarshal.Cast<byte, uint>(packed.AsSpan(148, 128));
        Span<byte> lzChain = packed.AsSpan(276, 20);
        UnitDes.GetKeyDataPak(password, pakChain, pakKeyData);
        UnitDes.GetKeyData(password, lzChain, lzKeyData);
        return Encode6Bit(UnitDes.EncryptDes(packed, [10, 11, 2, 9, 2, 1, 12, 32, 1, 9, 5, 230, 211, 190]));
    }

    public static string EncryptListLine(string value)
    {
        byte[] bytes = Ansi.GetBytes(value);
        if (bytes.Length == 0) return string.Empty;
        byte[] encrypted = UnitDes.EncryptDes(bytes, Encoding.ASCII.GetBytes(ListCipherKey));
        return Convert.ToHexString(Encoding.ASCII.GetBytes(Convert.ToBase64String(encrypted)));
    }

    public static void EncryptListFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        string text = File.ReadAllText(fileName, Ansi);
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0) Array.Resize(ref lines, lines.Length - 1);
        var output = new string[lines.Length + 1];
        output[0] = ";++++++++++++++++++++";
        for (int i = 0; i < lines.Length; i++) output[i + 1] = lines[i].Length == 0 ? string.Empty : EncryptListLine(lines[i]);
        File.WriteAllText(fileName, string.Join("\r\n", output) + "\r\n", Ansi);
    }

    public static string EncryptClientKey(ReadOnlySpan<byte> value)
    {
        if (value.IsEmpty) return string.Empty;
        return Encode6Bit(Encoding.ASCII.GetBytes(Convert.ToBase64String(
            DesUtils.EncryptDesNew(value, DefaultCipherKey))));
    }

    public static string EncryptClientKey(string value) => EncryptClientKey(Ansi.GetBytes(value));

    public static byte[] DecryptClientKeyBytes(string value) => DecryptClientKeyWithKeyBytes(value, DefaultCipherKey);

    public static string DecryptClientKey(string value) => Ansi.GetString(DecryptClientKeyBytes(value));

    public static byte[] DecryptClientKeyWithKeyBytes(string value, string cipherKey)
    {
        byte[] raw = DecodeBase64(Decode6Bit(value));
        return raw.Length == 0 ? raw : DesUtils.DecryptDesNew(raw, cipherKey);
    }

    public static string DecryptClientKeyWithKey(string value, string cipherKey) =>
        Ansi.GetString(DecryptClientKeyWithKeyBytes(value, cipherKey));

    public static string EncryptClientParam(in TLoginClientParam param, int key)
    {
        byte[] raw = Serialize(param);
        byte[] compressed = ZLibEx.Compress(raw);
        return Encode6Bit(Encoding.ASCII.GetBytes(Convert.ToBase64String(UnitDes.EncryptDes(compressed, ClientKeyBytes(key)))));
    }

    public static bool DecryptClientParam(string value, int key, out TLoginClientParam param)
    {
        param = default;
        try
        {
            byte[] encrypted = DecodeBase64(Decode6Bit(value));
            if (encrypted.Length == 0) return false;
            byte[] compressed = UnitDes.DecryptDes(encrypted, ClientKeyBytes(key));
            byte[] raw = ZLibEx.Decompress(compressed, LoginClientParamSize);
            if (raw.Length != LoginClientParamSize) return false;
            param = Deserialize(raw);
            return true;
        }
        catch
        {
            param = default;
            return false;
        }
    }

    public static byte[] Serialize(in TLoginClientParam param)
    {
        if (!BitConverter.IsLittleEndian)
            throw new PlatformNotSupportedException("The Delphi launcher record is little-endian.");
        TLoginClientParam copy = param;
        return MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref copy, 1)).ToArray();
    }

    public static TLoginClientParam Deserialize(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != LoginClientParamSize) throw new ArgumentException("Incorrect packed parameter size.", nameof(bytes));
        if (!BitConverter.IsLittleEndian)
            throw new PlatformNotSupportedException("The Delphi launcher record is little-endian.");
        return MemoryMarshal.Read<TLoginClientParam>(bytes);
    }

    private static byte[] DecodeBase64(ReadOnlySpan<byte> ascii)
    {
        // Delphi's decoder maps unknown characters to zero and ignores an incomplete tail.
        int completeLength = ascii.Length / 4 * 4;
        if (completeLength == 0) return [];
        var result = new byte[(completeLength / 4) * 3];
        int output = 0;
        for (int i = 0; i < completeLength; i += 4)
        {
            int a = Base64Code(ascii[i]), b = Base64Code(ascii[i + 1]);
            int c = Base64Code(ascii[i + 2]), d = Base64Code(ascii[i + 3]);
            result[output++] = (byte)((a << 2) | (b >> 4));
            if (ascii[i + 2] != '=') result[output++] = (byte)((b << 4) | (c >> 2));
            if (ascii[i + 3] != '=') result[output++] = (byte)((c << 6) | d);
        }
        Array.Resize(ref result, output);
        return result;
    }

    private static byte[] DecodeBase64(string ascii) => DecodeBase64(Encoding.ASCII.GetBytes(ascii));

    private static int Base64Code(byte c) => c switch
    {
        >= (byte)'A' and <= (byte)'Z' => c - 'A',
        >= (byte)'a' and <= (byte)'z' => c - 'a' + 26,
        >= (byte)'0' and <= (byte)'9' => c - '0' + 52,
        (byte)'+' => 62,
        (byte)'/' => 63,
        _ => 0
    };
}
