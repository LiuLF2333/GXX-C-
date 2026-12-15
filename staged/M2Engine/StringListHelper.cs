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
/// non-ASCII UTF-8 as UTF-8 and falls back to Encoding.Default. The code-page
/// fallback is injectable because .NET's Encoding.Default is UTF-8 on modern
/// runtimes while Delphi's Windows default is the active ANSI code page.
/// </summary>
public static class StringListHelper
{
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
        int preambleLength = GetBufferEncoding(buffer, ref selected, defaultEncoding ?? GetWindowsAnsiFallback());
        Encoding actualEncoding = selected ?? defaultEncoding ?? GetWindowsAnsiFallback();
        string text = actualEncoding.GetString(buffer, preambleLength, buffer.Length - preambleLength);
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
                encoding = Encoding.UTF8;
            else if (HasPrefix(buffer, Encoding.Unicode.GetPreamble()))
                encoding = Encoding.Unicode;
            else if (HasPrefix(buffer, Encoding.BigEndianUnicode.GetPreamble()))
                encoding = Encoding.BigEndianUnicode;
            else if (IsDelphiUtf8(buffer))
                encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);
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
