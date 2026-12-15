using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Managed port of GameOfGeeM2/Common/Base64.pas (DCPcrypt Base64 unit).
///
/// This intentionally follows the source's byte alphabet, padding rules, and
/// raw-buffer length behavior: encoding adds '=' padding, decoding consumes
/// only complete four-byte groups and returns the number of produced bytes.
/// The Delphi decoder has no invalid-character branch; an invalid byte leaves
/// that quartet slot unchanged. Here the first value for such a slot is zero,
/// after which the prior slot value is retained, giving that undefined Delphi
/// behavior a deterministic managed representation without rejecting input.
/// AnsiString conversions take an Encoding so callers can select the original
/// Windows code page (for example CP936) used by their Delphi build.
/// </summary>
public static class Base64
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";

    /// <summary>Returns the padded Base64 byte count for a raw input.</summary>
    public static int GetEncodedSize(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(size);
        return checked(((size + 2) / 3) * 4);
    }

    /// <summary>Returns the maximum decoded byte count for complete input quartets.</summary>
    public static int GetDecodedCapacity(int encodedSize)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(encodedSize);
        return checked((encodedSize / 4) * 3);
    }

    /// <summary>Encodes a raw byte sequence using the source's standard Base64 alphabet.</summary>
    public static byte[] Encode(ReadOnlySpan<byte> input)
    {
        var output = new byte[GetEncodedSize(input.Length)];
        Encode(input, output);
        return output;
    }

    /// <summary>
    /// Encodes Size bytes from input into output and returns the byte count.
    /// The output buffer must have room for GetEncodedSize(Size) bytes.
    /// </summary>
    public static int Encode(ReadOnlySpan<byte> input, Span<byte> output, int? size = null)
    {
        int length = size ?? input.Length;
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length > input.Length)
            throw new ArgumentException("The requested input size exceeds the source buffer.", nameof(size));

        int outputLength = GetEncodedSize(length);
        if (output.Length < outputLength)
            throw new ArgumentException("The output buffer is too small.", nameof(output));

        int inputOffset = 0;
        int outputOffset = 0;
        int fullGroups = length / 3;
        for (int group = 0; group < fullGroups; group++)
        {
            int a = input[inputOffset++];
            int b = input[inputOffset++];
            int c = input[inputOffset++];
            output[outputOffset++] = (byte)Alphabet[a >> 2];
            output[outputOffset++] = (byte)Alphabet[((a & 3) << 4) | (b >> 4)];
            output[outputOffset++] = (byte)Alphabet[((b & 15) << 2) | (c >> 6)];
            output[outputOffset++] = (byte)Alphabet[c & 63];
        }

        switch (length % 3)
        {
            case 1:
            {
                int a = input[inputOffset];
                output[outputOffset] = (byte)Alphabet[a >> 2];
                output[outputOffset + 1] = (byte)Alphabet[(a & 3) << 4];
                output[outputOffset + 2] = (byte)'=';
                output[outputOffset + 3] = (byte)'=';
                break;
            }
            case 2:
            {
                int a = input[inputOffset];
                int b = input[inputOffset + 1];
                output[outputOffset] = (byte)Alphabet[a >> 2];
                output[outputOffset + 1] = (byte)Alphabet[((a & 3) << 4) | (b >> 4)];
                output[outputOffset + 2] = (byte)Alphabet[(b & 15) << 2];
                output[outputOffset + 3] = (byte)'=';
                break;
            }
        }

        return outputLength;
    }

    /// <summary>Decodes complete four-byte groups; trailing one to three bytes are ignored.</summary>
    public static byte[] Decode(ReadOnlySpan<byte> input)
    {
        var output = new byte[GetDecodedCapacity(input.Length)];
        int count = Decode(input, output);
        return output.AsSpan(0, count).ToArray();
    }

    /// <summary>
    /// Decodes Size input bytes into output and returns the produced byte count.
    /// As in Delphi, an incomplete final Base64 group is ignored.
    /// </summary>
    public static int Decode(ReadOnlySpan<byte> input, Span<byte> output, int? size = null)
    {
        int length = size ?? input.Length;
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        if (length > input.Length)
            throw new ArgumentException("The requested input size exceeds the source buffer.", nameof(size));

        int groups = length / 4;
        if (output.Length < groups)
            throw new ArgumentException("The output buffer is too small for at least one byte per group.", nameof(output));

        Span<byte> temp = stackalloc byte[4];
        temp.Clear();
        int inputOffset = 0;
        int outputOffset = 0;

        for (int group = 0; group < groups; group++)
        {
            for (int j = 0; j < 4; j++)
            {
                byte ch = input[inputOffset++];
                if (ch == (byte)'=')
                {
                    temp[j] = 0xFF;
                }
                else if (TryDecodeCharacter(ch, out byte value))
                {
                    temp[j] = value;
                }
                // Deliberately leave the slot unchanged for other input bytes:
                // the Delphi case statement also had no default arm.
            }

            EnsureOutput(output, outputOffset + 1);
            output[outputOffset] = unchecked((byte)((temp[0] << 2) | (temp[1] >> 4)));
            int result = outputOffset + 1;

            if (temp[2] != 0xFF && temp[3] == 0xFF)
            {
                EnsureOutput(output, outputOffset + 2);
                output[outputOffset + 1] = unchecked((byte)((temp[1] << 4) | (temp[2] >> 2)));
                result = outputOffset + 2;
                outputOffset++;
            }
            else if (temp[2] != 0xFF)
            {
                EnsureOutput(output, outputOffset + 3);
                output[outputOffset + 1] = unchecked((byte)((temp[1] << 4) | (temp[2] >> 2)));
                output[outputOffset + 2] = unchecked((byte)((temp[2] << 6) | temp[3]));
                result = outputOffset + 3;
                outputOffset += 2;
            }

            outputOffset++;
            if (group == groups - 1)
                return result;
        }

        return 0;
    }

    /// <summary>Encodes the bytes represented by an AnsiString in the requested legacy encoding.</summary>
    public static string Base64EncodeStr(string? value, Encoding? ansiEncoding = null)
    {
        byte[] source = (ansiEncoding ?? Encoding.Latin1).GetBytes(value ?? string.Empty);
        return Encoding.ASCII.GetString(Encode(source));
    }

    /// <summary>Decodes an ASCII Base64 string to bytes and interprets them as AnsiString.</summary>
    public static string Base64DecodeStr(string? value, Encoding? ansiEncoding = null)
    {
        byte[] encoded = Encoding.ASCII.GetBytes(value ?? string.Empty);
        byte[] decoded = Decode(encoded);
        return (ansiEncoding ?? Encoding.Latin1).GetString(decoded);
    }

    /// <summary>Raw-buffer counterpart to Base64Encode; returns the encoded byte count.</summary>
    public static int Base64Encode(ReadOnlySpan<byte> input, Span<byte> output, int size) => Encode(input, output, size);

    /// <summary>Raw-buffer counterpart to Base64Decode; ignores an incomplete final quartet.</summary>
    public static int Base64Decode(ReadOnlySpan<byte> input, Span<byte> output, int size) => Decode(input, output, size);

    public static string Base64EncryBuffer(ReadOnlySpan<byte> buffer) => Encoding.ASCII.GetString(Encode(buffer));

    /// <summary>Writes a Base64 buffer into caller-provided storage.</summary>
    public static int Base64EncryBuffer(ReadOnlySpan<byte> source, Span<byte> destination, int bufferSize) =>
        Encode(source, destination, bufferSize);

    /// <summary>Matches the Delphi procedure's input-size parameter (encoded source length).</summary>
    public static int Base64DecryBuffer(ReadOnlySpan<byte> source, Span<byte> destination, int bufferSize) =>
        Decode(source, destination, bufferSize);

    public static int Base64DecryBuffer(string? source, Span<byte> destination, int bufferSize)
    {
        return Decode(Encoding.ASCII.GetBytes(source ?? string.Empty), destination, bufferSize);
    }

    private static void EnsureOutput(Span<byte> output, int required)
    {
        if (output.Length < required)
            throw new ArgumentException("The output buffer is too small.", nameof(output));
    }

    private static bool TryDecodeCharacter(byte ch, out byte value)
    {
        if (ch is >= (byte)'A' and <= (byte)'Z') { value = (byte)(ch - 'A'); return true; }
        if (ch is >= (byte)'a' and <= (byte)'z') { value = (byte)(ch - 'a' + 26); return true; }
        if (ch is >= (byte)'0' and <= (byte)'9') { value = (byte)(ch - '0' + 52); return true; }
        if (ch == (byte)'+') { value = 62; return true; }
        if (ch == (byte)'/') { value = 63; return true; }
        value = 0;
        return false;
    }
}
