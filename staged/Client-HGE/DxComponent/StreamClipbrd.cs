using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Boundary around Win32 global-memory handles and OLE clipboard ownership.
/// Implementations own the details of Open/Close, registered format names,
/// handle locking/unlocking, and the ownership transfer on SetFormat.
/// </summary>
public interface IClipboardFormatStore
{
    void Open();
    void Close();
    void Clear();
    IReadOnlyList<uint> GetFormats();
    string? GetFormatName(uint format);
    uint RegisterFormat(string formatName);
    bool TryGetFormat(uint format, out ReadOnlyMemory<byte> data);
    void SetFormat(uint format, ReadOnlyMemory<byte> data);
}

/// <summary>
/// Stream/clipboard operations from Client-HGE/DxComponent/StreamClipbrd.pas.
/// The Win32/OLE implementation is supplied through <see cref="IClipboardFormatStore"/>
/// so the data and stream behavior can be tested without opening the desktop clipboard.
/// </summary>
public static class StreamClipbrd
{
    /// <summary>Custom application format used by StreamSaveToClipboard/StreamLoadFromClipboard.</summary>
    public const uint CustomStreamFormat = 55555;

    /// <summary>
    /// Delphi's TReader/TWriter uses the process ANSI code page for short strings.
    /// Pass that encoding explicitly when saving/loading formats with names.
    /// </summary>
    public static Encoding DefaultLegacyEncoding { get; set; } = Encoding.Latin1;

    /// <summary>
    /// Copies bytes from the stream's beginning to the specified clipboard format,
    /// then restores the source position to zero, matching the original routine.
    /// </summary>
    public static void CopyStreamToClipboard(uint format, Stream stream, IClipboardFormatStore clipboard)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(clipboard);
        EnsureSeekable(stream, nameof(stream));

        stream.Position = 0;
        var size = GetRemainingSize(stream);
        if (size > int.MaxValue)
            throw new IOException("Clipboard data is too large for a managed buffer.");

        var bytes = new byte[(int)size];
        if (bytes.Length > 0)
        {
            // The Delphi implementation makes one TStream.Read call and ignores its
            // return value. GHND zeroed the unfilled tail, so preserve that behavior.
            _ = stream.Read(bytes, 0, bytes.Length);
        }
        stream.Position = 0;
        clipboard.SetFormat(format, bytes);
    }

    /// <summary>
    /// Appends the clipboard format's complete payload at the stream's current
    /// position, then sets the stream position to zero. A missing format is a no-op.
    /// </summary>
    public static void CopyStreamFromClipboard(uint format, Stream stream, IClipboardFormatStore clipboard)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(clipboard);
        EnsureWritable(stream, nameof(stream));

        if (!clipboard.TryGetFormat(format, out var data)) return;
        stream.Write(data.Span);
        if (stream.CanSeek) stream.Position = 0;
    }

    /// <summary>Saves one clipboard format in Delphi TWriter's list item format.</summary>
    public static void SaveClipboardFormat(ushort format, Stream destination, IClipboardFormatStore clipboard, Encoding? legacyEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(clipboard);
        EnsureWritable(destination, nameof(destination));
        var encoding = legacyEncoding ?? DefaultLegacyEncoding;
        ArgumentNullException.ThrowIfNull(encoding);

        var payload = ReadClipboardFormat(format, clipboard);
        if (payload.Length == 0) return;

        var writer = new DelphiWriter(destination, encoding);
        writer.WriteInteger(format);
        writer.WriteString(clipboard.GetFormatName(format) ?? string.Empty);
        writer.WriteInteger(payload.Length);
        writer.Write(payload);
    }

    /// <summary>Reads one Delphi TWriter list item and transfers it to the clipboard.</summary>
    public static void LoadClipboardFormat(Stream source, IClipboardFormatStore clipboard, Encoding? legacyEncoding = null, int maximumPayloadBytes = 256 * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(clipboard);
        var reader = new DelphiReader(source, legacyEncoding ?? DefaultLegacyEncoding);
        var rawFormat = reader.ReadInteger();
        var formatName = reader.ReadString();
        var size = reader.ReadInteger();
        if (size < 0 || size > maximumPayloadBytes)
            throw new InvalidDataException($"Invalid clipboard payload length: {size}.");

        var payload = reader.ReadBytes(size);
        var format = formatName.Length > 0 ? clipboard.RegisterFormat(formatName) : unchecked((uint)rawFormat);
        if (format != 0) clipboard.SetFormat(format, payload);
    }

    /// <summary>
    /// Saves all nonempty formats as a Delphi TWriter list (vaList, entries, vaNull).
    /// Stream bytes follow the legacy format; no application-specific header is added.
    /// </summary>
    public static void SaveClipboard(Stream destination, IClipboardFormatStore clipboard, Encoding? legacyEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(clipboard);
        EnsureWritable(destination, nameof(destination));
        var writer = new DelphiWriter(destination, legacyEncoding ?? DefaultLegacyEncoding);
        clipboard.Open();
        try
        {
            writer.WriteListBegin();
            foreach (var format in clipboard.GetFormats())
            {
                // Delphi's TClipboard.Formats[index] returns Word. Keep its cast.
                SaveClipboardFormat(unchecked((ushort)format), destination, clipboard, legacyEncoding);
            }
            writer.WriteListEnd();
        }
        finally
        {
            clipboard.Close();
        }
    }

    /// <summary>Clears the clipboard then restores each format from a Delphi TWriter list.</summary>
    public static void LoadClipboard(Stream source, IClipboardFormatStore clipboard, Encoding? legacyEncoding = null, int maximumPayloadBytes = 256 * 1024 * 1024)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(clipboard);
        var reader = new DelphiReader(source, legacyEncoding ?? DefaultLegacyEncoding);
        clipboard.Open();
        try
        {
            clipboard.Clear();
            reader.ReadListBegin();
            while (!reader.EndOfList)
                LoadClipboardFormat(source, clipboard, legacyEncoding, maximumPayloadBytes);
            reader.ReadListEnd();
        }
        finally
        {
            clipboard.Close();
        }
    }

    /// <summary>Stores the stream's remaining bytes under the legacy format 55555.</summary>
    public static void StreamSaveToClipboard(Stream stream, IClipboardFormatStore clipboard)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(clipboard);
        if (!stream.CanSeek || !stream.CanRead)
            throw new ArgumentException("A readable, seekable stream is required.", nameof(stream));
        // The Delphi routine allocates S.Size bytes but reads from the current
        // position without rewinding. If the stream is partway through, the
        // unread tail remains zero-filled by GlobalAlloc(GMEM_MOVEABLE).
        var size = stream.Length;
        if (size > int.MaxValue) throw new IOException("Clipboard data is too large for a managed buffer.");
        var bytes = new byte[(int)size];
        if (bytes.Length > 0) _ = stream.Read(bytes, 0, bytes.Length);
        clipboard.SetFormat(CustomStreamFormat, bytes);
    }

    /// <summary>Appends format 55555 at the current stream position, then resets position to zero.</summary>
    public static void StreamLoadFromClipboard(Stream stream, IClipboardFormatStore clipboard)
    {
        CopyStreamFromClipboard(CustomStreamFormat, stream, clipboard);
    }

    private static byte[] ReadClipboardFormat(ushort format, IClipboardFormatStore clipboard)
    {
        if (!clipboard.TryGetFormat(format, out var data)) return Array.Empty<byte>();
        return data.ToArray();
    }

    private static long GetRemainingSize(Stream stream)
    {
        if (!stream.CanSeek) throw new NotSupportedException("The legacy clipboard routines require a seekable stream.");
        var size = stream.Length - stream.Position;
        if (size < 0) throw new IOException("Stream position is beyond the end of the stream.");
        return size;
    }

    private static void EnsureSeekable(Stream stream, string name)
    {
        if (!stream.CanSeek) throw new ArgumentException("A seekable stream is required.", name);
        if (!stream.CanRead) throw new ArgumentException("The stream must be readable.", name);
    }

    private static void EnsureWritable(Stream stream, string name)
    {
        if (!stream.CanWrite) throw new ArgumentException("The stream must be writable.", name);
    }

    private sealed class DelphiWriter
    {
        private readonly Stream _stream;
        private readonly Encoding _encoding;
        public DelphiWriter(Stream stream, Encoding encoding) { _stream = stream; _encoding = encoding; }

        public void WriteListBegin() => _stream.WriteByte(1); // vaList
        public void WriteListEnd() => _stream.WriteByte(0);   // vaNull

        public void WriteInteger(int value)
        {
            _stream.WriteByte(4); // vaInt32
            Span<byte> bytes = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
            _stream.Write(bytes);
        }

        public void WriteString(string value)
        {
            _stream.WriteByte(6); // vaString, followed by Delphi ShortString
            var bytes = _encoding.GetBytes(value);
            if (bytes.Length > byte.MaxValue) throw new InvalidDataException("A Delphi vaString cannot exceed 255 encoded bytes.");
            _stream.WriteByte((byte)bytes.Length);
            _stream.Write(bytes);
        }

        public void Write(ReadOnlySpan<byte> data) => _stream.Write(data);
    }

    private sealed class DelphiReader
    {
        private readonly Stream _stream;
        private readonly Encoding _encoding;
        public DelphiReader(Stream stream, Encoding encoding) { _stream = stream; _encoding = encoding; }

        public bool EndOfList
        {
            get
            {
                var next = _stream.ReadByte();
                if (next < 0) throw new EndOfStreamException("Clipboard list has no vaNull terminator.");
                _stream.Position--;
                return next == 0;
            }
        }

        public void ReadListBegin()
        {
            var type = ReadByte();
            if (type != 1) throw new InvalidDataException($"Expected vaList, got type {type}.");
        }

        public void ReadListEnd()
        {
            var type = ReadByte();
            if (type != 0) throw new InvalidDataException($"Expected vaNull, got type {type}.");
        }

        public int ReadInteger()
        {
            var type = ReadByte();
            if (type != 4) throw new InvalidDataException($"Expected vaInt32, got type {type}.");
            Span<byte> bytes = stackalloc byte[4];
            ReadExactly(bytes);
            return System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes);
        }

        public string ReadString()
        {
            var type = ReadByte();
            if (type != 6) throw new InvalidDataException($"Expected vaString, got type {type}.");
            var length = ReadByte();
            return _encoding.GetString(ReadBytes(length));
        }

        public byte[] ReadBytes(int count)
        {
            if (count < 0) throw new InvalidDataException("Negative byte count.");
            var bytes = new byte[count];
            ReadExactly(bytes);
            return bytes;
        }

        private byte ReadByte()
        {
            var value = _stream.ReadByte();
            if (value < 0) throw new EndOfStreamException();
            return (byte)value;
        }

        private void ReadExactly(Span<byte> target)
        {
            while (!target.IsEmpty)
            {
                var read = _stream.Read(target);
                if (read <= 0) throw new EndOfStreamException();
                target = target[read..];
            }
        }
    }
}
