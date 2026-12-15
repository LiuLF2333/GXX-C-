using System.Globalization;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of Common/EncryptUnit.pas. The ciphertext core is the legacy
/// UnitDes 20-byte chain (DES transforms only the first 8 bytes of each chain
/// record), not the separate marker-padded 8-byte DesUnit format. String APIs
/// cross Delphi AnsiString boundaries through <see cref="LegacyEncoding"/>;
/// callers with a known ACP such as CP936 should set it explicitly. Byte APIs
/// preserve arbitrary binary data without a text conversion.
/// </summary>
public static class EncryptUnit
{
    private const int EncryKey = 20120101;
    private const int RandomAlphabetSize = 55;
    private const int KeyAlphabetSize = 58;
    private const string KeyAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz<=>@[\\]";
    private static readonly byte[] RandomAlphabet =
    [
        50, 51, 52, 53, 54, 55, 56, 57,
        65, 66, 67, 68, 69, 70, 71, 72, 74, 75, 76, 77, 78, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90,
        97, 98, 99, 100, 101, 102, 103, 104, 106, 107, 109, 110, 112, 113, 114, 115, 116, 117, 118, 119, 120, 121, 122
    ];

    /// <summary>Encoding used where Delphi implicitly converts string to/from AnsiString.</summary>
    public static Encoding LegacyEncoding { get; set; } = CreateDefaultLegacyEncoding();

    /// <summary>Deterministic overloads accept Random(max) through this callback.</summary>
    public delegate int RandomValue(int exclusiveMaximum);

    public static string EncryScript(string value) => EncryptToLegacyString(ToLegacyBytes(value), FixedKeyBytes());
    public static string DecryScript(string value) => DecryptToLegacyString(ToLegacyBytes(value), FixedKeyBytes());

    /// <summary>
    /// Preserves Delphi 10.3's PChar/Length behavior: Length counts UTF-16 code
    /// units, but that many bytes (not twice that many) are read from the
    /// UTF-16LE string storage before encryption.
    /// </summary>
    public static string EncryString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0) return string.Empty;
        byte[] utf16 = Encoding.Unicode.GetBytes(value);
        return EncryBuffer(utf16.AsSpan(0, value.Length));
    }

    public static string DecryString(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length <= 4) return string.Empty;
        byte[] keyBytes = GetWrappedKey(value);
        byte[] cipher = DecodeEdBase64(value.AsSpan(2, value.Length - 4));
        return FromLegacyBytes(UnitDes.DecryptDes(cipher, keyBytes));
    }

    public static string EncryBuffer(ReadOnlySpan<byte> buffer, RandomValue? random = null)
    {
        if (buffer.IsEmpty) return string.Empty;
        random ??= static maximum => Random.Shared.Next(maximum);
        Span<char> keyChars = stackalloc char[4];
        Span<byte> keyBytes = stackalloc byte[4];
        for (int i = 0; i < keyChars.Length; i++)
        {
            int index = NextIndex(random, KeyAlphabetSize);
            keyChars[i] = KeyAlphabet[index];
            keyBytes[i] = (byte)keyChars[i];
        }

        byte[] cipher = UnitDes.EncryptDes(buffer, keyBytes);
        string body = EncodeEdBase64(cipher);
        return string.Concat(keyChars[0], keyChars[1], body, keyChars[2], keyChars[3]);
    }

    public static string EncryBuffer(string value, RandomValue? random = null) =>
        EncryBuffer(ToLegacyBytes(value), random);

    public static void DecryBuffer(string source, Span<byte> buffer, int bufferSize)
    {
        ValidateBufferSize(buffer, bufferSize);
        if (source.Length <= 4 || bufferSize == 0) return;
        byte[] key = GetWrappedKey(source);
        byte[] cipher = DecodeEdBase64(source.AsSpan(2, source.Length - 4));
        DecryptInto(cipher, key, buffer[..bufferSize]);
    }

    public static byte[] DecryBuffer(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length <= 4) return [];
        byte[] key = GetWrappedKey(source);
        byte[] cipher = DecodeEdBase64(source.AsSpan(2, source.Length - 4));
        return UnitDes.DecryptDes(cipher, key);
    }

    public static string EncryBufferK(ReadOnlySpan<byte> buffer, string key)
    {
        if (buffer.IsEmpty) return string.Empty;
        return EncodeEdBase64(UnitDes.EncryptDes(buffer, ToLegacyBytes(key)));
    }

    public static string EncryBufferK(string value, string key) => EncryBufferK(ToLegacyBytes(value), key);

    public static void DecryBufferK(string source, Span<byte> buffer, int bufferSize, string key)
    {
        ValidateBufferSize(buffer, bufferSize);
        if (source.Length == 0 || bufferSize == 0) return;
        byte[] cipher = DecodeEdBase64(source);
        DecryptInto(cipher, ToLegacyBytes(key), buffer[..bufferSize]);
    }

    public static string zEncryBufferK(ReadOnlySpan<byte> buffer, string key)
    {
        if (buffer.IsEmpty) return string.Empty;
        byte[] compressed = Compress(buffer);
        return EncodeEdBase64(UnitDes.EncryptDes(compressed, ToLegacyBytes(key)));
    }

    public static string zEncryBufferK(string value, string key) => zEncryBufferK(ToLegacyBytes(value), key);

    public static void zDecryBufferK(string source, Span<byte> buffer, int bufferSize, string key)
    {
        ValidateBufferSize(buffer, bufferSize);
        if (source.Length == 0 || bufferSize == 0) return;
        byte[] cipher = DecodeEdBase64(source);
        byte[] compressed = UnitDes.DecryptDes(cipher, ToLegacyBytes(key));
        byte[] decompressed = Decompress(compressed);
        decompressed.AsSpan(0, Math.Min(decompressed.Length, bufferSize)).CopyTo(buffer);
    }

    public static string EncryStringK(string source, string key)
    {
        if (source.Length == 0) return string.Empty;
        return EncodeEdBase64(UnitDes.EncryptDes(ToLegacyBytes(source), ToLegacyBytes(key)));
    }

    public static string DecryStringK(string source, string key)
    {
        if (source.Length == 0) return string.Empty;
        return FromLegacyBytes(UnitDes.DecryptDes(DecodeEdBase64(source), ToLegacyBytes(key)));
    }

    /// <summary>The Delphi z-string wrapper only aliases EDcode EncodeString; it does not compress.</summary>
    public static string zEncryStringK(string source, string key) => EncryStringK(source, key);
    public static string zDecryStringK(string source, string key) => DecryStringK(source, key);

    public static byte[] EncryBufferABytes(ReadOnlySpan<byte> buffer) => UnitDes.EncryptDes(buffer, FixedKeyBytes());

    /// <summary>
    /// Exact UnicodeString representation of Delphi's raw PChar output overload:
    /// the result has Bufsize UTF-16 code units, while ciphertext bytes are
    /// written into its UTF-16LE storage starting at the first code unit.
    /// Use <see cref="EncryBufferABytes"/> when the desired result is raw bytes.
    /// </summary>
    public static string EncryBufferA(ReadOnlySpan<byte> buffer) => BytesAsUnicodeStorageString(EncryBufferABytes(buffer), buffer.Length);

    public static void EncryBufferA(ReadOnlySpan<byte> buffer, Span<byte> output)
    {
        if (output.Length < buffer.Length) throw new ArgumentException("Output buffer is too small.", nameof(output));
        EncryBufferABytes(buffer).CopyTo(output);
    }

    public static void DecryBufferA(string source, Span<byte> buffer, int bufferSize)
    {
        ValidateBufferSize(buffer, bufferSize);
        if (bufferSize == 0 || source.Length == 0) return;
        byte[] utf16 = Encoding.Unicode.GetBytes(source);
        if (bufferSize > utf16.Length) throw new ArgumentException("The Delphi PChar source storage is shorter than the requested byte count.", nameof(bufferSize));
        DecryptInto(utf16.AsSpan(0, bufferSize), FixedKeyBytes(), buffer[..bufferSize]);
    }

    public static void DecryBufferA(ReadOnlySpan<byte> source, Span<byte> output)
    {
        if (output.Length < source.Length) throw new ArgumentException("Output buffer is too small.", nameof(output));
        UnitDes.DecryptDes(source, FixedKeyBytes()).CopyTo(output);
    }

    public static byte[] DecryBufferABytes(ReadOnlySpan<byte> buffer) => UnitDes.DecryptDes(buffer, FixedKeyBytes());

    public static string DecryBufferA(ReadOnlySpan<byte> buffer) => BytesAsUnicodeStorageString(DecryBufferABytes(buffer), buffer.Length);
    public static string DecryBufferA(string source) => DecryptToLegacyString(ToLegacyBytes(source), FixedKeyBytes());

    public static string EncryStrHex(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var builder = new StringBuilder(value.Length * 2);
        foreach (char character in value)
        {
            string hex = ((int)character).ToString("x", CultureInfo.InvariantCulture);
            if (hex.Length == 1) builder.Append('0');
            builder.Append(hex);
        }
        return builder.ToString();
    }

    public static string DecryStrHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        var result = new StringBuilder(hex.Length / 2);
        for (int i = 0; i + 1 < hex.Length; i += 2)
        {
            int value = (HexDigit(hex[i]) << 4) | HexDigit(hex[i + 1]);
            result.Append((char)value);
        }
        return result.ToString();
    }

    public static string GetKeyValue(int value)
    {
        uint bits = unchecked((uint)value);
        Span<char> result = stackalloc char[4];
        for (int i = 0; i < result.Length; i++) result[i] = KeyAlphabet[(byte)(bits >> (i * 8))];
        return new string(result);
    }

    public static int GetKeyValue(RandomValue? random = null) => MakePackedRandom(KeyAlphabetSize, random);

    public static string GetRandomValue(int value)
    {
        uint bits = unchecked((uint)value);
        Span<char> result = stackalloc char[4];
        for (int i = 0; i < result.Length; i++) result[i] = (char)RandomAlphabet[(byte)(bits >> (i * 8))];
        return new string(result);
    }

    public static int GetRandomValue(RandomValue? random = null) => MakePackedRandom(RandomAlphabetSize, random);

    private static int MakePackedRandom(int maximum, RandomValue? random)
    {
        random ??= static bound => Random.Shared.Next(bound);
        uint result = 0;
        for (int i = 0; i < 4; i++) result |= (uint)NextIndex(random, maximum) << (i * 8);
        return unchecked((int)result);
    }

    private static int NextIndex(RandomValue random, int maximum)
    {
        int value = random(maximum);
        if ((uint)value >= (uint)maximum)
            throw new ArgumentOutOfRangeException(nameof(random), $"Random callback must return a value from 0 through {maximum - 1}.");
        return value;
    }

    private static byte[] FixedKeyBytes() => ToLegacyBytes(FixedKey());
    private static string FixedKey() => EncryKey.ToString(CultureInfo.InvariantCulture);

    private static byte[] GetWrappedKey(string source)
    {
        ArgumentNullException.ThrowIfNull(source);
        Span<byte> key = stackalloc byte[4];
        key[0] = CheckedAscii(source[0]);
        key[1] = CheckedAscii(source[1]);
        key[2] = CheckedAscii(source[^2]);
        key[3] = CheckedAscii(source[^1]);
        return key.ToArray();
    }

    private static string EncodeEdBase64(ReadOnlySpan<byte> bytes)
    {
        byte[] base64 = Base64.Encode(bytes);
        return Encoding.ASCII.GetString(EDcode.EncodeString(base64));
    }

    private static byte[] DecodeEdBase64(string value) => DecodeEdBase64(Encoding.ASCII.GetBytes(value));

    private static byte[] DecodeEdBase64(ReadOnlySpan<char> value)
    {
        byte[] encoded = Encoding.ASCII.GetBytes(value.ToString());
        return DecodeEdBase64(encoded);
    }

    private static byte[] DecodeEdBase64(ReadOnlySpan<byte> value)
    {
        byte[] base64 = EDcode.DecodeString(value);
        return Base64.Decode(base64);
    }

    private static void DecryptInto(ReadOnlySpan<byte> cipher, ReadOnlySpan<byte> key, Span<byte> target)
    {
        int count = target.Length;
        if (count == 0) return;
        if (count > cipher.Length)
            throw new ArgumentException("The decoded ciphertext is shorter than the requested Delphi buffer size.", nameof(cipher));
        UnitDes.DecryptDes(cipher[..count], key).CopyTo(target);
    }

    private static string EncryptToLegacyString(ReadOnlySpan<byte> source, ReadOnlySpan<byte> key) =>
        FromLegacyBytes(UnitDes.EncryptDes(source, key));

    private static string DecryptToLegacyString(ReadOnlySpan<byte> source, ReadOnlySpan<byte> key) =>
        FromLegacyBytes(UnitDes.DecryptDes(source, key));

    private static byte[] ToLegacyBytes(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return LegacyEncoding.GetBytes(value);
    }

    private static string FromLegacyBytes(ReadOnlySpan<byte> bytes) => LegacyEncoding.GetString(bytes);

    private static string BytesAsUnicodeStorageString(ReadOnlySpan<byte> bytes, int charLength)
    {
        var chars = new char[charLength];
        for (int i = 0; i < bytes.Length && i < checked(charLength * sizeof(char)); i++)
            chars[i / sizeof(char)] = (char)(chars[i / sizeof(char)] | (char)(bytes[i] << ((i % sizeof(char)) * 8)));
        return new string(chars);
    }

    private static byte CheckedAscii(char value) => value <= 0x7f
        ? (byte)value
        : throw new FormatException("Wrapped key characters must be ASCII.");

    private static int HexDigit(char value) => value switch
    {
        >= '0' and <= '9' => value - '0',
        >= 'A' and <= 'F' => value - 'A' + 10,
        >= 'a' and <= 'f' => value - 'a' + 10,
        _ => throw new FormatException("Error: not a Hex String")
    };

    private static void ValidateBufferSize(Span<byte> buffer, int bufferSize)
    {
        if ((uint)bufferSize > (uint)buffer.Length) throw new ArgumentOutOfRangeException(nameof(bufferSize));
    }

    private static byte[] Compress(ReadOnlySpan<byte> source)
    {
        using var output = new MemoryStream();
        using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(source);
        return output.ToArray();
    }

    private static byte[] Decompress(ReadOnlySpan<byte> source)
    {
        using var input = new MemoryStream(source.ToArray(), writable: false);
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    private static Encoding CreateDefaultLegacyEncoding()
    {
        // Delphi's string wrappers eventually pass through UnitDes.AnsiString;
        // that conversion uses the process Windows ACP, independently of the
        // managed thread culture. Keep the default injectable for callers that
        // must read a file produced with a pinned historical code page.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage,
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
