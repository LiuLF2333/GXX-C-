using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Managed equivalent of the TStringList class helper in StringListHelper.pas.
/// Delphi selects an encoding from a BOM, otherwise treats syntactically valid
/// non-ASCII UTF-8 as UTF-8 and otherwise uses the list's default encoding
/// (normally the active Windows ANSI code page). The code-page fallback is
/// injectable because .NET's Encoding.Default is UTF-8 on modern runtimes.
/// </summary>
public static class StringListHelper
{
    private const uint MbErrInvalidChars = 0x00000008;
    private const int ErrorInvalidParameter = 87;

    // Delphi's TUTF8Encoding/TUTF8NoBomEncoding use MB_ERR_INVALID_CHARS, while
    // System.Text.Encoding.UTF8 intentionally uses replacement fallbacks.
    private static readonly Encoding Utf8WithPreamble =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
    private static readonly Encoding Utf8WithoutPreamble =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Loads a file while denying concurrent writers, like fmShareDenyWrite.</summary>
    public static void LoadFromFile(string fileName, IList<string> destination,
        Encoding? encoding = null, Encoding? defaultEncoding = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentNullException.ThrowIfNull(destination);
        using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read);
        LoadFromStream(stream, destination, encoding, defaultEncoding);
    }

    /// <summary>
    /// Reads from the stream's current position through its declared end, detects
    /// the Delphi-compatible BOM/UTF-8 policy, updates the destination list, and
    /// returns the encoding selected for the read.
    /// </summary>
    public static Encoding LoadFromStream(Stream stream, IList<string> destination,
        Encoding? encoding = null, Encoding? defaultEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(destination);
        if (!stream.CanRead) throw new ArgumentException("Stream must be readable.", nameof(stream));
        if (!stream.CanSeek) throw new ArgumentException("The Delphi helper requires Size and Position.", nameof(stream));

        long remaining = stream.Length - stream.Position;
        if (remaining < 0 || remaining > int.MaxValue)
            throw new IOException("The remaining stream length is outside Delphi's supported Integer range.");

        byte[] buffer = new byte[(int)remaining];
        // The Delphi helper issues one Read call and ignores its return count.
        _ = stream.Read(buffer, 0, buffer.Length);

        Encoding? selected = encoding;
        Encoding fallback = defaultEncoding ?? GetWindowsAnsiFallback();
        int preambleLength = GetBufferEncoding(buffer, ref selected, fallback);
        Encoding actualEncoding = selected ?? fallback;
        string text = Decode(buffer, preambleLength, buffer.Length - preambleLength, actualEncoding);
        SetText(destination, text);
        return actualEncoding;
    }

    /// <summary>Encoding-detection overload corresponding to TEncoding.GetBufferEncoding.</summary>
    public static int GetBufferEncoding(ReadOnlySpan<byte> buffer, ref Encoding? encoding,
        Encoding? defaultEncoding = null)
    {
        defaultEncoding ??= GetWindowsAnsiFallback();
        if (encoding is null)
        {
            if (HasPrefix(buffer, Encoding.UTF8.GetPreamble()))
                encoding = Utf8WithPreamble;
            else if (HasPrefix(buffer, Encoding.Unicode.GetPreamble()))
                encoding = Encoding.Unicode;
            else if (HasPrefix(buffer, Encoding.BigEndianUnicode.GetPreamble()))
                encoding = Encoding.BigEndianUnicode;
            else if (IsDelphiUtf8(buffer))
                encoding = Utf8WithoutPreamble;
            else
            {
                encoding = defaultEncoding;
                return 0;
            }

            return encoding.GetPreamble().Length;
        }

        byte[] preamble = encoding.GetPreamble();
        return HasPrefix(buffer, preamble) ? preamble.Length : 0;
    }

    /// <summary>Sets an encoding's fallback from the current Windows ANSI code page.</summary>
    public static Encoding GetWindowsAnsiFallback()
    {
        // Delphi's Encoding.Default follows the process ACP, not the current
        // thread culture's ANSI code page. Those values can differ (for example,
        // an en-US thread in a zh-CN Windows process).
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        if (codePage <= 0 || codePage == Encoding.UTF8.CodePage) return Encoding.Default;

        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(codePage);
        }
        catch (ArgumentException)
        {
            // Leave code-page registration to the host when that provider is not available.
            return Encoding.Default;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    [DllImport("kernel32.dll", EntryPoint = "MultiByteToWideChar", ExactSpelling = true, SetLastError = true)]
    private static extern int MultiByteToWideChar(uint codePage, uint flags, IntPtr bytes,
        int byteCount, IntPtr chars, int charCount);

    private static string Decode(byte[] buffer, int offset, int count, Encoding encoding)
    {
        if (count == 0) return string.Empty;

        int codePage = encoding.CodePage;
        if (codePage == Encoding.Unicode.CodePage)
            return DecodeUtf16(buffer, offset, count, bigEndian: false);
        if (codePage == Encoding.BigEndianUnicode.CodePage)
            return DecodeUtf16(buffer, offset, count, bigEndian: true);

        if (OperatingSystem.IsWindows() && codePage > 0)
        {
            bool strictUtf8 = codePage == Encoding.UTF8.CodePage &&
                !ReferenceEquals(encoding, Encoding.Default);
            uint flags = strictUtf8 ? MbErrInvalidChars : 0;
            return DecodeWindowsCodePage(buffer, offset, count, codePage, flags, encoding);
        }

        if (codePage == Encoding.UTF8.CodePage)
            return Utf8WithoutPreamble.GetString(buffer, offset, count);
        return encoding.GetString(buffer, offset, count);
    }

    // TUnicodeEncoding/TBigEndianUnicodeEncoding copy floor(ByteCount / 2)
    // UTF-16 code units verbatim. A lone trailing byte is ignored when at
    // least one full code unit exists; a one-byte payload makes GetString fail.
    private static string DecodeUtf16(byte[] buffer, int offset, int count, bool bigEndian)
    {
        int charCount = count / 2;
        if (charCount == 0)
            throw new DecoderFallbackException("The UTF-16 payload has no complete code unit.");

        char[] chars = new char[charCount];
        for (int i = 0; i < charCount; i++)
        {
            int index = offset + (i * 2);
            chars[i] = bigEndian
                ? (char)((buffer[index] << 8) | buffer[index + 1])
                : (char)(buffer[index] | (buffer[index + 1] << 8));
        }
        return new string(chars);
    }

    // TMBCSEncoding delegates to MultiByteToWideChar with flags 0. Using the
    // same API preserves Delphi behavior for NUL bytes after invalid DBCS
    // leads and for CP20127's byte-and-$7F mapping; .NET decoders differ.
    private static string DecodeWindowsCodePage(byte[] buffer, int offset, int count,
        int codePage, uint flags, Encoding encoding)
    {
        GCHandle inputHandle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            IntPtr source = IntPtr.Add(inputHandle.AddrOfPinnedObject(), offset);
            int charCount = MultiByteToWideChar((uint)codePage, flags, source, count, IntPtr.Zero, 0);
            if (charCount <= 0)
            {
                if (Marshal.GetLastPInvokeError() == ErrorInvalidParameter)
                    return encoding.GetString(buffer, offset, count);
                throw new DecoderFallbackException($"The byte sequence is invalid for {encoding.WebName}.");
            }

            char[] chars = new char[charCount];
            GCHandle outputHandle = GCHandle.Alloc(chars, GCHandleType.Pinned);
            try
            {
                int written = MultiByteToWideChar((uint)codePage, flags, source, count,
                    outputHandle.AddrOfPinnedObject(), charCount);
                if (written <= 0)
                    throw new DecoderFallbackException($"The byte sequence is invalid for {encoding.WebName}.");
                return new string(chars, 0, written);
            }
            finally
            {
                outputHandle.Free();
            }
        }
        finally
        {
            inputHandle.Free();
        }
    }

    private static bool HasPrefix(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> prefix) =>
        prefix.Length <= buffer.Length && buffer[..prefix.Length].SequenceEqual(prefix);

    // Mirrors EncodingHelper.IsBufferUTF8: leading ASCII is skipped, all-ASCII is
    // classified as the default ANSI encoding, and legacy 5/6-byte lead forms are accepted.
    private static bool IsDelphiUtf8(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return false;
        int index = 0;
        while (index < bytes.Length && bytes[index] <= 0x7f) index++;
        if (index == bytes.Length) return false;

        while (index < bytes.Length)
        {
            byte lead = bytes[index];
            int length = lead switch
            {
                <= 0x7f => 1,
                >= 0xc0 and <= 0xdf => 2,
                >= 0xe0 and <= 0xef => 3,
                >= 0xf0 and <= 0xf7 => 4,
                >= 0xf8 and <= 0xfb => 5,
                >= 0xfc and <= 0xfd => 6,
                _ => 0
            };
            if (length == 0 || index + length > bytes.Length) return false;
            for (int i = 1; i < length; i++)
                if (bytes[index + i] is < 0x80 or > 0xbf) return false;
            index += length;
        }
        return true;
    }

    // TStringList.SetTextStr splits CR, LF, and CRLF; a final line terminator does not
    // create an extra row. Empty lines between terminators are retained.
    private static void SetText(IList<string> destination, string text)
    {
        destination.Clear();
        int start = 0;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (ch is not ('\r' or '\n')) continue;
            destination.Add(text[start..i]);
            if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }
        if (start < text.Length) destination.Add(text[start..]);
    }
}
