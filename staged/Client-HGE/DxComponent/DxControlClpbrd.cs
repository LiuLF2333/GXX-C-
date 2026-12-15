using System;
using System.IO;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Compatibility facade for DxControlClpbrd.pas. Its six exported routines are
/// byte-for-byte API duplicates of StreamClipbrd.pas; the existing StreamClipbrd
/// port is the single implementation so clipboard format ownership and streaming
/// behavior do not diverge. StreamClipbrd additionally owns custom format 55555.
/// </summary>
public static class DxControlClpbrd
{
    /// <summary>Copies the stream payload to the given native clipboard format.</summary>
    public static void CopyStreamToClipboard(uint format, Stream stream, IClipboardFormatStore clipboard) =>
        StreamClipbrd.CopyStreamToClipboard(format, stream, clipboard);

    /// <summary>Appends a clipboard payload to the stream and resets its position on success.</summary>
    public static void CopyStreamFromClipboard(uint format, Stream stream, IClipboardFormatStore clipboard) =>
        StreamClipbrd.CopyStreamFromClipboard(format, stream, clipboard);

    /// <summary>Saves one nonempty format using the Delphi TWriter list-item encoding.</summary>
    public static void SaveClipboardFormat(ushort format, Stream writerStream,
        IClipboardFormatStore clipboard, Encoding? legacyEncoding = null) =>
        StreamClipbrd.SaveClipboardFormat(format, writerStream, clipboard, legacyEncoding);

    /// <summary>Reads one format item from the stream and transfers its bytes to the clipboard.</summary>
    public static void LoadClipboardFormat(Stream readerStream, IClipboardFormatStore clipboard,
        Encoding? legacyEncoding = null, int maximumPayloadBytes = 256 * 1024 * 1024) =>
        StreamClipbrd.LoadClipboardFormat(readerStream, clipboard, legacyEncoding, maximumPayloadBytes);

    /// <summary>Saves all nonempty clipboard formats as a Delphi TWriter list.</summary>
    public static void SaveClipboard(Stream stream, IClipboardFormatStore clipboard,
        Encoding? legacyEncoding = null) =>
        StreamClipbrd.SaveClipboard(stream, clipboard, legacyEncoding);

    /// <summary>Clears and restores all clipboard formats serialized by SaveClipboard.</summary>
    public static void LoadClipboard(Stream stream, IClipboardFormatStore clipboard,
        Encoding? legacyEncoding = null, int maximumPayloadBytes = 256 * 1024 * 1024) =>
        StreamClipbrd.LoadClipboard(stream, clipboard, legacyEncoding, maximumPayloadBytes);
}
