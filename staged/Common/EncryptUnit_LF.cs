using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of the project-local Common/EncryptUnit_LF.pas wrapper.
///
/// This wrapper uses the shared Common UnitDes DES/SHA-1 implementation, Common
/// EDcode's checked-in plain six-bit alphabet (EDCODEBEIJING = 0), and standard
/// Base64. It is not the separate DES variant from the RunGate-local DesUtils.
/// Delphi AnsiString input is represented by an explicit encoding at string API
/// boundaries. By default it uses the Windows process ANSI code page, as Delphi
/// AnsiString does; callers can supply a specific Encoding for stored data.
/// Raw byte overloads are preferred for protocol data.
/// Ciphertext returned by the script helpers is an opaque byte string and uses a
/// Latin-1 byte-to-char mapping so every byte survives a managed string round-trip.
/// </summary>
public static class EncryptUnitLf
{
    // Common/UnitDes.pas initializes NewEncryKey^ to $0C08BE531. As PLongWord this
    // is the unsigned value 3230393649; IntToStr converts it to positive decimal.
    public const uint DefaultNewEncryptionKey = 0xC08BE531;

    private static readonly Encoding OpaqueByteEncoding = Encoding.Latin1;
    private static readonly Encoding DefaultAnsiEncoding = CreateDefaultAnsiEncoding();

    /// <summary>Encrypts an AnsiString directly to the opaque DES ciphertext bytes.</summary>
    public static string EncryScript_LF(string value, Encoding? ansiEncoding = null,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] encrypted = EncryBufferA_LF((ansiEncoding ?? DefaultAnsiEncoding).GetBytes(value), newEncryKey);
        return OpaqueByteEncoding.GetString(encrypted);
    }

    /// <summary>Decrypts opaque DES ciphertext bytes and decodes plaintext as AnsiString.</summary>
    public static string DecryScript_LF(string value, Encoding? ansiEncoding = null,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] encrypted = OpaqueByteEncoding.GetBytes(value);
        byte[] plain = DecryBufferA_LF(encrypted, newEncryKey);
        return (ansiEncoding ?? DefaultAnsiEncoding).GetString(plain);
    }

    /// <summary>Encrypts raw AnsiString bytes, then Base64 and EDcode six-bit wraps them.</summary>
    public static string EncryBuffer_LF(ReadOnlySpan<byte> buffer,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        if (buffer.IsEmpty) return string.Empty;
        byte[] cipher = EncryBufferA_LF(buffer, newEncryKey);
        byte[] base64 = Base64.Encode(cipher);
        return Encoding.ASCII.GetString(EDcode.EncodeString(base64));
    }

    /// <summary>Encrypts an AnsiString and applies the legacy Base64/EDcode wrapper.</summary>
    public static string EncryString_LF(string value, Encoding? ansiEncoding = null,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0) return string.Empty;
        return EncryBuffer_LF((ansiEncoding ?? DefaultAnsiEncoding).GetBytes(value), newEncryKey);
    }

    /// <summary>Decodes the legacy wrapper and returns the decrypted AnsiString.</summary>
    public static string DecryString_LF(string value, Encoding? ansiEncoding = null,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0) return string.Empty;
        return (ansiEncoding ?? DefaultAnsiEncoding).GetString(DecryBuffer_LF(value, newEncryKey));
    }

    /// <summary>Decodes an EDcode/Base64 wrapped cipher and decrypts its complete byte length.</summary>
    public static byte[] DecryBuffer_LF(string source,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return Array.Empty<byte>();
        byte[] encoded = Encoding.ASCII.GetBytes(source);
        byte[] base64 = EDcode.DecodeString(encoded);
        byte[] cipher = Base64.Decode(base64);
        return DecryBufferA_LF(cipher, newEncryKey);
    }

    /// <summary>
    /// Delphi procedure overload: if source is empty it leaves the destination unchanged;
    /// otherwise it decrypts exactly size bytes from the wrapped value.
    /// </summary>
    public static void DecryBuffer_LF(string source, Span<byte> destination, int size,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        ValidateSize(size, destination.Length, nameof(size));
        if (source.Length == 0) return;

        byte[] encoded = Encoding.ASCII.GetBytes(source);
        byte[] base64 = EDcode.DecodeString(encoded);
        byte[] cipher = Base64.Decode(base64);
        if (cipher.Length < size)
            throw new ArgumentException("The decoded ciphertext is shorter than the requested output size.", nameof(source));
        DecryBufferA_LF(cipher.AsSpan(0, size), destination[..size], size, newEncryKey);
    }

    /// <summary>Encrypts AnsiString bytes, Base64 encodes the result, and returns lowercase hex.</summary>
    public static string EncryStringHex_LF(string source, Encoding? ansiEncoding = null,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] plain = (ansiEncoding ?? DefaultAnsiEncoding).GetBytes(source);
        if (plain.Length == 0) return string.Empty;
        byte[] base64 = Base64.Encode(EncryBufferA_LF(plain, newEncryKey));
        return Convert.ToHexStringLower(base64);
    }

    /// <summary>
    /// Decodes hex/Base64 and decrypts. Invalid hex digits contribute no value,
    /// matching the source's non-raising HexToInt helper; an odd trailing nibble is ignored.
    /// </summary>
    public static string DecryStringHex_LF(string source, Encoding? ansiEncoding = null,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Length == 0) return string.Empty;
        byte[] base64 = DecodeHexIgnoringNonHex(source);
        byte[] cipher = Base64.Decode(base64);
        byte[] plain = DecryBufferA_LF(cipher, newEncryKey);
        return (ansiEncoding ?? DefaultAnsiEncoding).GetString(plain);
    }

    /// <summary>Raw UnitDes encryption used by the A overloads.</summary>
    public static byte[] EncryBufferA_LF(ReadOnlySpan<byte> buffer,
        uint newEncryKey = DefaultNewEncryptionKey) =>
        UnitDes.EncryptDes(buffer, KeyBytes(newEncryKey));

    /// <summary>Raw encryption of the first size bytes, matching the pointer overload.</summary>
    public static byte[] EncryBufferA_LF(ReadOnlySpan<byte> buffer, int size,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ValidateSize(size, buffer.Length, nameof(size));
        return EncryBufferA_LF(buffer[..size], newEncryKey);
    }

    /// <summary>Raw UnitDes encryption into caller-provided storage.</summary>
    public static void EncryBufferA_LF(ReadOnlySpan<byte> source, Span<byte> destination,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        if (destination.Length < source.Length)
            throw new ArgumentException("The destination is shorter than the source.", nameof(destination));
        UnitDes.EncryptDes(source, KeyBytes(newEncryKey)).CopyTo(destination);
    }

    /// <summary>Raw encryption of size bytes into caller-provided storage.</summary>
    public static void EncryBufferA_LF(ReadOnlySpan<byte> source, int size, Span<byte> destination,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ValidateSize(size, source.Length, nameof(size));
        EncryBufferA_LF(source[..size], destination, newEncryKey);
    }

    /// <summary>Raw UnitDes decryption; input and result lengths are equal.</summary>
    public static byte[] DecryBufferA_LF(ReadOnlySpan<byte> buffer,
        uint newEncryKey = DefaultNewEncryptionKey) =>
        UnitDes.DecryptDes(buffer, KeyBytes(newEncryKey));

    /// <summary>Decrypts size bytes from a raw input buffer.</summary>
    public static byte[] DecryBufferA_LF(ReadOnlySpan<byte> source, int size,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ValidateSize(size, source.Length, nameof(size));
        return DecryBufferA_LF(source[..size], newEncryKey);
    }

    /// <summary>Decrypts size raw bytes into caller-provided storage.</summary>
    public static void DecryBufferA_LF(ReadOnlySpan<byte> source, Span<byte> destination, int size,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ValidateSize(size, source.Length, nameof(size));
        if (destination.Length < size)
            throw new ArgumentException("The destination is shorter than the requested output size.", nameof(destination));
        UnitDes.DecryptDes(source[..size], KeyBytes(newEncryKey)).CopyTo(destination);
    }

    /// <summary>Decrypts raw ciphertext bytes represented by an AnsiString and decodes plaintext with its ANSI encoding.</summary>
    public static string DecryBufferA_LF(string source,
        uint newEncryKey = DefaultNewEncryptionKey, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The source is raw cipher bytes held in AnsiString, while the result is
        // plaintext AnsiString and must therefore use the active ANSI code page.
        return (ansiEncoding ?? DefaultAnsiEncoding).GetString(
            DecryBufferA_LF(OpaqueByteEncoding.GetBytes(source), newEncryKey));
    }

    /// <summary>Delphi raw-cipher AnsiString procedure overload.</summary>
    public static void DecryBufferA_LF(string source, Span<byte> destination, int size,
        uint newEncryKey = DefaultNewEncryptionKey)
    {
        ArgumentNullException.ThrowIfNull(source);
        DecryBufferA_LF(OpaqueByteEncoding.GetBytes(source), destination, size, newEncryKey);
    }

    private static byte[] KeyBytes(uint key) =>
        Encoding.ASCII.GetBytes(key.ToString(CultureInfo.InvariantCulture));

    private static Encoding CreateDefaultAnsiEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            try
            {
                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                uint codePage = GetACP();
                if (codePage != 0)
                    return Encoding.GetEncoding((int)codePage,
                        EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
            }
            catch
            {
                // Use a deterministic one-byte fallback if the code page is unavailable.
            }
        }

        return Encoding.Latin1;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private static byte[] DecodeHexIgnoringNonHex(string source)
    {
        byte[] bytes = new byte[source.Length / 2];
        for (int i = 0; i < bytes.Length; i++)
        {
            int value = 0;
            for (int j = 0; j < 2; j++)
            {
                char ch = source[(i * 2) + j];
                if (ch is >= '0' and <= '9') value = value * 16 + ch - '0';
                else if (ch is >= 'A' and <= 'F') value = value * 16 + ch - 'A' + 10;
                else if (ch is >= 'a' and <= 'f') value = value * 16 + ch - 'a' + 10;
            }
            bytes[i] = unchecked((byte)value);
        }
        return bytes;
    }

    private static void ValidateSize(int size, int sourceLength, string parameterName)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size, parameterName);
        if (size > sourceLength)
            throw new ArgumentException("The requested size exceeds the source buffer.", parameterName);
    }
}
