using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Managed port of RunGate-NewIOCP2/EncryptUnit_LF.pas. This unit is a wrapper
/// around Common.UnitDes plus RunGate's EDcode and the shared Base64 codec; it
/// does not use the separate RunGate DesUtils cipher.
/// </summary>
/// <remarks>
/// Delphi's PChar is UTF-16 in this project, while these wrappers pass its
/// address to untyped byte-buffer APIs and use character counts as byte counts.
/// That can read half characters. The wrappers which pass <c>Str[1]</c> to an
/// untyped byte parameter preserve the original UTF-16LE byte view and character
/// count. The ciphertext is then written into a UTF-16 string buffer and
/// converted to AnsiString for Base64, matching the source's ACP conversion.
/// Methods accepting AnsiString likewise use the active Windows ANSI code page.
/// Raw byte overloads avoid these text conversions.
/// </remarks>
public static class EncryptUnitLf
{
    /// <summary>Value assigned to Common.UnitDes.NewEncryKey during initialization.</summary>
    public const uint DefaultNewEncryptionKey = 0xC08BE531;

    private static readonly Encoding DefaultAnsiEncoding = CreateDefaultAnsiEncoding();

    public static string EncryScript_LF(string value, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        return encoding.GetString(EncryBufferA_LF(encoding.GetBytes(value), newEncryKey));
    }

    public static string DecryScript_LF(string value, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        return encoding.GetString(DecryBufferA_LF(encoding.GetBytes(value), newEncryKey));
    }

    /// <summary>Encrypts bytes, then wraps them in Base64 and RunGate's 6-bit alphabet.</summary>
    public static string EncryBuffer_LF(ReadOnlySpan<byte> buffer, uint newEncryKey = DefaultNewEncryptionKey, Encoding? ansiEncoding = null)
    {
        if (buffer.IsEmpty) return string.Empty;
        byte[] cipher = EncryBufferA_LF(buffer, newEncryKey);
        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        // Delphi stores cipher bytes in a UnicodeString PChar buffer and then
        // passes that string to Base64EncodeStr(AnsiString), invoking ACP.
        byte[] ansiCipher = encoding.GetBytes(CipherBytesAsUnicodeString(cipher));
        byte[] base64 = Base64.Encode(ansiCipher);
        return Encoding.ASCII.GetString(EDcode.EncodeString(base64));
    }

    /// <summary>Delphi PChar overload. The byte count is applied to UTF-16 storage.</summary>
    public static string EncryBuffer_LF(string buffer, int size, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ValidateSize(size, checked(buffer.Length * 2), nameof(size));
        if (size == 0) return string.Empty;
        return EncryBuffer_LF(Encoding.Unicode.GetBytes(buffer).AsSpan(0, size), newEncryKey, ansiEncoding);
    }

    public static string EncryString_LF(string value, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0) return string.Empty;
        return EncryBuffer_LF(DelphiPCharByteView(value), newEncryKey, ansiEncoding);
    }

    public static string DecryString_LF(string value, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0) return string.Empty;
        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        byte[] plain = DecryBuffer_LF(value, newEncryKey, encoding);
        return encoding.GetString(plain);
    }

    /// <summary>Decrypts the text wrapper into exactly <paramref name="size"/> bytes.</summary>
    public static void DecryBuffer_LF(string source, Span<byte> destination, int size, uint newEncryKey = DefaultNewEncryptionKey, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateSize(size, destination.Length, nameof(size));
        if (source.Length == 0)
        {
            if (size != 0) throw new ArgumentException("An empty encoded value cannot fill a non-empty destination.", nameof(source));
            return;
        }

        byte[] cipher = DecodeWrapped(source, ansiEncoding ?? DefaultAnsiEncoding);
        if (cipher.Length < size)
            throw new ArgumentException("The decoded ciphertext is shorter than the requested output size.", nameof(source));
        DecryptDes(cipher.AsSpan(0, size), destination[..size], newEncryKey);
    }

    public static byte[] DecryBuffer_LF(string source, uint newEncryKey = DefaultNewEncryptionKey, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return Array.Empty<byte>();
        byte[] cipher = DecodeWrapped(source, ansiEncoding ?? DefaultAnsiEncoding);
        return DecryBufferA_LF(cipher, newEncryKey);
    }

    public static string EncryStringHex_LF(string source, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return string.Empty;
        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        byte[] plain = DelphiPCharByteView(source);
        byte[] cipher = EncryBufferA_LF(plain, newEncryKey);
        byte[] ansiCipher = encoding.GetBytes(CipherBytesAsUnicodeString(cipher));
        byte[] base64 = Base64.Encode(ansiCipher);
        return Convert.ToHexStringLower(base64);
    }

    /// <summary>Decodes hex/Base64 and decrypts; invalid hex digits contribute zero as in Delphi.</summary>
    public static string DecryStringHex_LF(string source, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return string.Empty;
        byte[] base64 = DecodeHexIgnoringNonHex(source);
        byte[] cipher = Base64.Decode(base64);
        return (ansiEncoding ?? DefaultAnsiEncoding).GetString(DecryBufferA_LF(cipher, newEncryKey));
    }

    /// <summary>Raw UnitDes encryption; the input size is preserved, including partial 20-byte tails.</summary>
    public static byte[] EncryBufferA_LF(ReadOnlySpan<byte> buffer, uint newEncryKey = DefaultNewEncryptionKey) =>
        EncryptDes(buffer, destination: default, newEncryKey, allocate: true);

    /// <summary>Delphi PChar-to-string overload: input/output use raw UTF-16 storage views and size is bytes.</summary>
    public static string EncryBufferA_LF(string buffer, int size, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ValidateSize(size, checked(buffer.Length * 2), nameof(size));
        return CipherBytesAsUnicodeString(EncryBufferA_LF(Encoding.Unicode.GetBytes(buffer).AsSpan(0, size), newEncryKey));
    }

    public static void EncryBufferA_LF(ReadOnlySpan<byte> source, Span<byte> destination, uint newEncryKey = DefaultNewEncryptionKey) =>
        EncryptDes(source, destination, newEncryKey);

    public static void EncryBufferA_LF(string source, Span<byte> destination, int size, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateSize(size, checked(source.Length * 2), nameof(size));
        ValidateSize(size, destination.Length, nameof(size));
        EncryBufferA_LF(Encoding.Unicode.GetBytes(source).AsSpan(0, size), destination[..size], newEncryKey);
    }

    public static byte[] DecryBufferA_LF(ReadOnlySpan<byte> buffer, uint newEncryKey = DefaultNewEncryptionKey) =>
        DecryptDes(buffer, destination: default, newEncryKey, allocate: true);

    public static string DecryBufferA_LF(string buffer, int size, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ValidateSize(size, checked(buffer.Length * 2), nameof(size));
        return CipherBytesAsUnicodeString(DecryBufferA_LF(Encoding.Unicode.GetBytes(buffer).AsSpan(0, size), newEncryKey));
    }

    public static byte[] DecryBufferA_LF(ReadOnlySpan<byte> source, int size, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ValidateSize(size, source.Length, nameof(size));
        return DecryBufferA_LF(source[..size], newEncryKey);
    }

    public static void DecryBufferA_LF(ReadOnlySpan<byte> source, Span<byte> destination, int size, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ValidateSize(size, source.Length, nameof(size));
        if (destination.Length < size)
            throw new ArgumentException("The destination is shorter than the requested output size.", nameof(destination));
        DecryptDes(source[..size], destination[..size], newEncryKey);
    }

    public static void DecryBufferA_LF(string source, Span<byte> destination, int size, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateSize(size, checked(source.Length * 2), nameof(size));
        DecryBufferA_LF(Encoding.Unicode.GetBytes(source).AsSpan(0, size), destination, size, newEncryKey);
    }

    /// <summary>String overload matching Delphi's DecryBufferA_LF(AnsiString) endpoint.</summary>
    public static string DecryBufferA_LF(string source, Encoding? ansiEncoding = null, uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        Encoding encoding = ansiEncoding ?? DefaultAnsiEncoding;
        return encoding.GetString(DecryBufferA_LF(encoding.GetBytes(source), newEncryKey));
    }

    private static byte[] DecodeWrapped(string source)
    {
        byte[] encoded = DefaultAnsiEncoding.GetBytes(source);
        byte[] base64 = EDcode.DecodeString(encoded);
        return Base64.Decode(base64);
    }

    private static byte[] DecodeWrapped(string source, Encoding ansiEncoding)
    {
        byte[] encoded = ansiEncoding.GetBytes(source);
        byte[] base64 = EDcode.DecodeString(encoded);
        return Base64.Decode(base64);
    }

    private static byte[] EncryptDes(ReadOnlySpan<byte> source, Span<byte> destination, uint key, bool allocate = false)
    {
        // NewEncryKey is a Delphi LongWord. IntToStr is called with that unsigned
        // value and produces a positive decimal key, even when bit 31 is set.
        byte[] keyBytes = Encoding.ASCII.GetBytes(key.ToString(CultureInfo.InvariantCulture));
        byte[] encrypted = UnitDes.EncryptDes(source, keyBytes);
        if (!allocate)
        {
            if (destination.Length < encrypted.Length)
                throw new ArgumentException("The destination is shorter than the source.", nameof(destination));
            encrypted.CopyTo(destination);
        }
        return encrypted;
    }

    private static void EncryptDes(ReadOnlySpan<byte> source, Span<byte> destination, uint key) =>
        EncryptDes(source, destination, key, allocate: false);

    private static byte[] DecryptDes(ReadOnlySpan<byte> source, Span<byte> destination, uint key, bool allocate = false)
    {
        byte[] keyBytes = Encoding.ASCII.GetBytes(key.ToString(CultureInfo.InvariantCulture));
        byte[] plain = UnitDes.DecryptDes(source, keyBytes);
        if (!allocate)
        {
            if (destination.Length < plain.Length)
                throw new ArgumentException("The destination is shorter than the source.", nameof(destination));
            plain.CopyTo(destination);
        }
        return plain;
    }

    private static void DecryptDes(ReadOnlySpan<byte> source, Span<byte> destination, uint key) =>
        DecryptDes(source, destination, key, allocate: false);

    private static byte[] DecodeHexIgnoringNonHex(string source)
    {
        int count = source.Length / 2;
        byte[] bytes = new byte[count];
        for (int i = 0; i < count; i++)
        {
            int value = 0;
            for (int j = 0; j < 2; j++)
            {
                char ch = source[(i * 2) + j];
                if (ch is >= '0' and <= '9') value = (value * 16) + (ch - '0');
                else if (ch is >= 'A' and <= 'F') value = (value * 16) + (ch - 'A' + 10);
                else if (ch is >= 'a' and <= 'f') value = (value * 16) + (ch - 'a' + 10);
            }
            bytes[i] = unchecked((byte)value);
        }
        return bytes;
    }

    private static byte[] DelphiPCharByteView(string value)
    {
        // Under Delphi 10.3, string/PChar are UTF-16. EncryptUnit_LF.pas passes
        // @Str[1] and Length(Str) to an untyped byte routine; the observable
        // range is therefore the first N bytes of the N UTF-16 code units.
        byte[] utf16 = Encoding.Unicode.GetBytes(value);
        return utf16.AsSpan(0, value.Length).ToArray();
    }

    private static string CipherBytesAsUnicodeString(ReadOnlySpan<byte> cipher)
    {
        // SetLength allocates a Unicode string with cipher.Length characters;
        // EncryptDes writes cipher.Length bytes beginning at @Result[1].
        char[] chars = new char[cipher.Length];
        for (int i = 0; i < cipher.Length; i += 2)
        {
            int codeUnit = cipher[i];
            if (i + 1 < cipher.Length)
                codeUnit |= cipher[i + 1] << 8;
            chars[i / 2] = (char)codeUnit;
        }
        return new string(chars);
    }

    private static Encoding CreateDefaultAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();

    private static void ValidateSize(int size, int sourceLength, string parameterName)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size, parameterName);
        if (size > sourceLength)
            throw new ArgumentException("The requested size exceeds the source buffer.", parameterName);
    }
}
