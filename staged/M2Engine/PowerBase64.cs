using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Port of M2Engine/PowerBase64.pas. This is a custom little-endian, mutable-
/// alphabet Base64 variant; it is not interoperable with RFC 4648 Base64.
/// String overloads convert text through the effective ANSI encoding: the
/// Windows process ACP (GetACP), or a deterministic Latin-1 fallback elsewhere.
/// Callers can supply an explicit encoding to override the default.
/// </summary>
public static class PowerBase64
{
    private const string EncodeTable = "456789#/opqrstuvQRSTUVWXYZabcdefghijklmnABCDEFGHIJKLMNOPwxyz0123";
    private const byte FillChar = (byte)'+';
    private static readonly byte[] DecodeTable = BuildDecodeTable();
    private static readonly Encoding DefaultAnsiEncoding = CreateDefaultAnsiEncoding();
    private static readonly byte[] Cipher =
    [
        0xAF, 0xAA, 0xF9, 0x99, 0x55, 0x9F, 0xF6, 0xFA,
        0x66, 0x5F, 0xA5, 0xF5, 0x96, 0x6F, 0x5A, 0x69
    ];

    /// <summary>Encodes raw bytes using the source's custom alphabet and padding.</summary>
    public static string EncodeBase64(ReadOnlySpan<byte> data) =>
        Encoding.ASCII.GetString(EncodeBase64Bytes(data));

    /// <summary>Encodes <paramref name="dataSize"/> bytes from a source buffer.</summary>
    public static string EncodeBase64(ReadOnlySpan<byte> data, int dataSize)
    {
        if (dataSize < 0 || dataSize > data.Length)
            throw new ArgumentOutOfRangeException(nameof(dataSize));
        return EncodeBase64(data[..dataSize]);
    }

    public static byte[] EncodeBase64Bytes(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return [];

        int cycles = data.Length / 3;
        int remainder = data.Length % 3;
        int fillLength = remainder == 0 ? 0 : 3 - remainder;
        int outputLength = fillLength == 0 ? cycles * 4 : (cycles + 1) * 4 + fillLength;
        var output = new byte[outputLength];
        int inputOffset = 0;
        int outputOffset = 0;

        for (int cycle = 0; cycle < cycles; cycle++)
        {
            uint value = (uint)(data[inputOffset] | (data[inputOffset + 1] << 8) | (data[inputOffset + 2] << 16));
            WriteQuartet(value, output, outputOffset);
            inputOffset += 3;
            outputOffset += 4;
        }

        if (fillLength != 0)
        {
            uint value = data[inputOffset];
            if (remainder == 2)
                value |= (uint)data[inputOffset + 1] << 8;
            WriteQuartet(value, output, outputOffset);
            output[outputOffset + 4] = FillChar;
            if (fillLength == 2)
                output[outputOffset + 5] = FillChar;
        }

        return output;
    }

    /// <summary>
    /// Decodes using Delphi's sizing contract. With insufficient output storage,
    /// returns the required decoded size and leaves the output untouched.
    /// </summary>
    public static uint DecodeBase64(ReadOnlySpan<byte> encoded, Span<byte> output)
    {
        int length = encoded.Length;
        if (length < 4)
            return 0;

        // The original 1-based code tests Length-1 before Length: penultimate
        // '+' means the one-byte case (two pad characters), final '+' alone
        // means the two-byte case (one pad character).
        int fillLength = encoded[^2] == FillChar ? 2 : encoded[^1] == FillChar ? 1 : 0;
        if (length - fillLength < 4 || ((length - fillLength) & 3) != 0)
            return 0;

        int cycles = (length - fillLength) / 4;
        int required = checked(cycles * 3 - fillLength);
        if (output.Length < required)
            return checked((uint)required);

        int fullCycles = fillLength == 0 ? cycles : cycles - 1;
        int inputOffset = 0;
        int outputOffset = 0;
        for (int cycle = 0; cycle < fullCycles; cycle++)
        {
            if (!TryReadQuartet(encoded, inputOffset, out uint value))
                return 0;
            output[outputOffset] = (byte)value;
            output[outputOffset + 1] = (byte)(value >> 8);
            output[outputOffset + 2] = (byte)(value >> 16);
            inputOffset += 4;
            outputOffset += 3;
        }

        if (fillLength != 0)
        {
            if (!TryReadQuartet(encoded, inputOffset, out uint value))
                return 0;
            output[outputOffset] = (byte)value;
            if (fillLength == 1)
                output[outputOffset + 1] = (byte)(value >> 8);
        }

        return checked((uint)required);
    }

    /// <summary>Returns the decoded byte count without writing output.</summary>
    public static uint DecodeBase64(string encoded)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        return DecodeBase64(ToAnsiBytes(encoded), Span<byte>.Empty);
    }

    public static uint DecodeBase64(string encoded, Span<byte> output)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        return DecodeBase64(ToAnsiBytes(encoded), output);
    }

    public static string EncodeBase64String(string source, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        return EncodeBase64(ToAnsiBytes(source, ansiEncoding));
    }

    public static string DecodeBase64String(string encoded, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        Encoding encoding = ResolveAnsiEncoding(ansiEncoding);
        byte[] bytes = ToAnsiBytes(encoded, encoding);
        uint size = DecodeBase64(bytes, Span<byte>.Empty);
        if (size == 0)
            return string.Empty;
        var output = new byte[size];
        if (DecodeBase64(bytes, output) == 0)
            return string.Empty;
        return encoding.GetString(output);
    }

    public static string EncryptAndEncodeBase64(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
            return string.Empty;
        byte[] encrypted = data.ToArray();
        XorEncrypt(encrypted);
        return EncodeBase64(encrypted);
    }

    /// <summary>
    /// Decodes and decrypts. As in the Delphi API, an undersized output span
    /// returns the required plaintext length without modifying it.
    /// </summary>
    public static uint DecryptAndiDecodeBase64(string encoded, Span<byte> output)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        byte[] encodedBytes = ToAnsiBytes(encoded);
        uint required = DecodeBase64(encodedBytes, Span<byte>.Empty);
        if (output.Length < required)
            return required;
        uint written = DecodeBase64(encodedBytes, output);
        // Delphi passes the caller's capacity to XOR_decrypt, rather than the
        // actual decoded length. Preserve this observable behavior.
        XorEncrypt(output);
        return written;
    }

    public static string EncryptAndEncodeBase64String(string source, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        byte[] bytes = ToAnsiBytes(source, ansiEncoding);
        XorEncrypt(bytes);
        return EncodeBase64(bytes);
    }

    public static string DecryptAndDecodeBase64String(string encoded, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(encoded);
        Encoding encoding = ResolveAnsiEncoding(ansiEncoding);
        byte[] encodedBytes = ToAnsiBytes(encoded, encoding);
        uint length = DecodeBase64(encodedBytes, Span<byte>.Empty);
        if (length == 0)
            return string.Empty;
        var bytes = new byte[length];
        if (DecodeBase64(encodedBytes, bytes) == 0)
            return string.Empty;
        XorEncrypt(bytes);
        return encoding.GetString(bytes);
    }

    /// <summary>Applies the repeating 16-byte XOR transform in place.</summary>
    public static void XorEncrypt(Span<byte> data)
    {
        for (int i = 0; i < data.Length; i++)
            data[i] ^= Cipher[i & 0xF];
    }

    private static void WriteQuartet(uint value, Span<byte> output, int offset)
    {
        for (int slot = 0; slot < 4; slot++)
        {
            output[offset + slot] = (byte)EncodeTable[(int)(value & 0x3F)];
            value >>= 6;
        }
    }

    private static bool TryReadQuartet(ReadOnlySpan<byte> encoded, int offset, out uint value)
    {
        value = 0;
        Span<byte> digits = stackalloc byte[4];
        for (int slot = 0; slot < 4; slot++)
        {
            byte ch = encoded[offset + slot];
            // Delphi rejects bytes outside ASCII but maps other unsupported
            // ASCII bytes through the zero-initialized decode table.
            if (ch > 0x7F)
                return false;
            digits[slot] = DecodeTable[ch];
        }

        value = (uint)(digits[0] | (digits[1] << 6) | (digits[2] << 12) | (digits[3] << 18));
        return true;
    }

    private static byte[] BuildDecodeTable()
    {
        var table = new byte[128];
        for (int i = 0; i < EncodeTable.Length; i++)
            table[(byte)EncodeTable[i]] = (byte)i;
        return table;
    }

    private static byte[] ToAnsiBytes(string value, Encoding? ansiEncoding = null) =>
        ResolveAnsiEncoding(ansiEncoding).GetBytes(value);

    private static Encoding ResolveAnsiEncoding(Encoding? ansiEncoding) =>
        ansiEncoding ?? DefaultAnsiEncoding;

    private static Encoding CreateDefaultAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        if (OperatingSystem.IsWindows())
        {
            try
            {
                return Encoding.GetEncoding(
                    checked((int)GetACP()),
                    EncoderFallback.ReplacementFallback,
                    DecoderFallback.ReplacementFallback);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or EntryPointNotFoundException)
            {
            }
        }

        return Encoding.GetEncoding(
            Encoding.Latin1.CodePage,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
