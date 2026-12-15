using System;
using System.Globalization;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Port of the buffer-encoding detection helpers in Common/EncodingHelper.pas.
/// The UTF-8 probe intentionally follows the legacy byte-pattern test, including
/// its acceptance of obsolete five- and six-byte sequences and overlong forms.
/// </summary>
public static class EncodingHelper
{
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    /// <summary>UTF-8 encoding whose preamble is empty, like Delphi NoBomUTF8.</summary>
    public static Encoding NoBomUTF8 => Utf8NoBom;

    /// <summary>
    /// Detects a BOM or valid legacy UTF-8 byte pattern when <paramref name="encoding"/>
    /// is null. If detection fails, assigns the current Windows ANSI encoding.
    /// The returned count is the BOM length to skip.
    /// </summary>
    public static int GetBufferEncoding(ReadOnlySpan<byte> buffer, ref Encoding? encoding) =>
        GetBufferEncoding(buffer, ref encoding, GetDefaultEncoding());

    /// <summary>
    /// Detects the encoding and returns the matching preamble length. A supplied
    /// default is assigned only when no BOM or legacy UTF-8 pattern is detected.
    /// </summary>
    public static int GetBufferEncoding(ReadOnlySpan<byte> buffer, ref Encoding? encoding,
        Encoding defaultEncoding)
    {
        ArgumentNullException.ThrowIfNull(defaultEncoding);
        if (encoding is null)
        {
            if (StartsWith(buffer, Encoding.UTF8.GetPreamble()))
                encoding = Encoding.UTF8;
            else if (StartsWith(buffer, Encoding.Unicode.GetPreamble()))
                encoding = Encoding.Unicode;
            else if (StartsWith(buffer, Encoding.BigEndianUnicode.GetPreamble()))
                encoding = Encoding.BigEndianUnicode;
            else if (IsBufferUtf8(buffer))
                encoding = NoBomUTF8;
            else
            {
                encoding = defaultEncoding;
                return 0;
            }

            return encoding.GetPreamble().Length;
        }

        byte[] preamble = encoding.GetPreamble();
        return StartsWith(buffer, preamble) ? preamble.Length : 0;
    }

    /// <summary>Returns whether every byte fits the source's legacy UTF-8 pattern.</summary>
    public static bool IsBufferUTF8(ReadOnlySpan<byte> buffer) => IsBufferUtf8(buffer);

    private static bool StartsWith(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> signature) =>
        buffer.StartsWith(signature);

    private static bool IsBufferUtf8(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty) return false;

        int position = 0;
        while (position < buffer.Length && buffer[position] <= 0x7F) position++;
        if (position == buffer.Length) return false;

        while (position < buffer.Length)
        {
            byte lead = buffer[position];
            int sequenceLength = lead switch
            {
                <= 0x7F => 1,
                >= 0xC0 and <= 0xDF => 2,
                >= 0xE0 and <= 0xEF => 3,
                >= 0xF0 and <= 0xF7 => 4,
                >= 0xF8 and <= 0xFB => 5,
                >= 0xFC and <= 0xFD => 6,
                _ => 0
            };
            if (sequenceLength == 0 || position + sequenceLength > buffer.Length) return false;
            for (int continuation = 1; continuation < sequenceLength; continuation++)
            {
                byte value = buffer[position + continuation];
                if (value is < 0x80 or > 0xBF) return false;
            }
            position += sequenceLength;
        }

        return true;
    }

    private static Encoding GetDefaultEncoding()
    {
        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            int codePage = CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
            return Encoding.GetEncoding(codePage);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }
}
