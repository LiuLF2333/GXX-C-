using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.IO.Compression;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Host boundary for the versioned HGE control payloads and resource access.</summary>
public interface IDxGuiExHost
{
    DxGuiControl? CreateControl(GuiType type, DxGuiControl? parent);

    /// <summary>
    /// Applies one real component body. The stream starts immediately after the control name,
    /// includes the 48-byte TGuiHeaderAdd region and its variable strings when present, and is
    /// bounded to the next indexed record so component readers cannot consume a sibling.
    /// </summary>
    void ApplyComponentPayload(DxGuiControl control, GuiType type, int guiVersion, Stream boundedBody);

    bool IsKnownControlName(string name);
    Stream? OpenResource(string resourceName, string resourceType);
    void Log(string message);
}

/// <summary>Decrypts encrypted 40-byte GUI control headers with the original UnitDes key.</summary>
public interface IDxGuiExHeaderDecryptor
{
    void Decrypt(Span<byte> encryptedHeader);
}

/// <summary>Bounded view of a record body; seeking and reading stay inside the current record.</summary>
public sealed class BoundedGuiStream : Stream
{
    private readonly Stream _baseStream;
    private readonly long _start;
    private readonly long _length;
    private long _position;

    public BoundedGuiStream(Stream baseStream, long start, long length)
    {
        ArgumentNullException.ThrowIfNull(baseStream);
        if (!baseStream.CanSeek || !baseStream.CanRead) throw new ArgumentException("A readable seekable stream is required.", nameof(baseStream));
        if (start < 0 || length < 0 || start > baseStream.Length - length) throw new ArgumentOutOfRangeException(nameof(start));
        _baseStream = baseStream;
        _start = start;
        _length = length;
        _baseStream.Position = start;
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => _length;
    public override long Position { get => _position; set => Seek(value, SeekOrigin.Begin); }
    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (offset < 0 || count < 0 || offset > buffer.Length - count) throw new ArgumentOutOfRangeException();
        var permitted = (int)Math.Min(count, _length - _position);
        if (permitted <= 0) return 0;
        _baseStream.Position = _start + _position;
        var read = _baseStream.Read(buffer, offset, permitted);
        _position += read;
        return read;
    }

    public override int Read(Span<byte> buffer)
    {
        var permitted = (int)Math.Min(buffer.Length, _length - _position);
        if (permitted <= 0) return 0;
        _baseStream.Position = _start + _position;
        var read = _baseStream.Read(buffer[..permitted]);
        _position += read;
        return read;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        var next = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        _position = Math.Clamp(next, 0, _length);
        return _position;
    }

    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    protected override void Dispose(bool disposing) { /* the caller owns the base stream */ }
}

public sealed record DxGuiExRecord(
    long HeaderOffset,
    long BodyOffset,
    long BodyLength,
    GuiType Type,
    int ChildCount,
    string Name);

/// <summary>
/// Safe stream/index port of LoadDxControlEx.pas. It reads the 56-byte file header and 40-byte
/// control headers, indexes record boundaries before applying component data, then walks the
/// serialized preorder tree. Each component body is isolated in BoundedGuiStream and delegated
/// to the host's concrete HGE/DirectX property adapter.
/// </summary>
public sealed class DxGuiExLoader
{
    public const int FileHeaderSize = 56;
    public const int ControlHeaderSize = 40;
    public const int ControlHeaderAddSize = 48;
    public const int HeaderExtensionVersion = 20160409;
    public const int EncryptedHeaderVersion = 20170226;
    public const int MaxGuiTextLength = 4096;
    private const int MaximumRecords = 100_000;
    private const int MaximumRootCount = 4000;
    private readonly IDxGuiExHost _host;
    private readonly IDxGuiExHeaderDecryptor? _decryptor;
    private readonly Encoding _ansiEncoding;
    private readonly HashSet<string>? _knownNames;
    private readonly List<DxGuiExRecord> _records = [];

    public DxGuiExLoader(IDxGuiExHost host, IDxGuiExHeaderDecryptor? decryptor = null,
        Encoding? ansiEncoding = null, IEnumerable<string>? knownControlNames = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _decryptor = decryptor;
        if (ansiEncoding is null)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            ansiEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        }
        _ansiEncoding = ansiEncoding;
        _knownNames = knownControlNames is null ? null : new HashSet<string>(knownControlNames, StringComparer.OrdinalIgnoreCase);
    }

    public byte[]? CreateDateBytes { get; private set; }
    public byte ClientVersion { get; private set; }
    public int GuiVersion { get; private set; }
    public int RootControlCount { get; private set; }
    public IReadOnlyList<string> Groups { get; private set; } = Array.Empty<string>();
    public IReadOnlyList<DxGuiExRecord> Records => _records;

    public int LoadControlFromStream(Stream stream, DxGuiControl? background, string uiName = "")
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek) throw new ArgumentException("GUI source must be readable and seekable.", nameof(stream));
        ReadFileHeader(stream);
        _records.Clear();
        BuildRecordIndex(stream);
        _host.Log($"[UILoad] record index built, count={_records.Count}");

        var index = 0;
        var controlsRead = 0;
        while (index < _records.Count && controlsRead < MaximumRootCount)
            ParseNode(stream, background, ref index, ref controlsRead, uiName, depth: 0, isRoot: true);

        _host.Log($"[UILoad] LoadControlFromStream done: controlsRead={controlsRead} records={_records.Count}");
        return RootControlCount;
    }

    public static MemoryStream? LoadCompressedUiData(IDxGuiExHost host, string resourceName, string resourceType)
    {
        ArgumentNullException.ThrowIfNull(host);
        Stream? resource = null;
        var output = new MemoryStream();
        try
        {
            resource = host.OpenResource(resourceName, resourceType);
            if (resource is null) { output.Dispose(); return null; }
            using (resource)
            using (var decompressor = new ZLibStream(resource, CompressionMode.Decompress, leaveOpen: false))
                decompressor.CopyTo(output);
            output.Position = 0;
            return output;
        }
        catch
        {
            resource?.Dispose();
            output.Dispose();
            return null;
        }
    }

    public static string ReadGuiText(Stream stream, int byteLength, Encoding? encoding = null)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (byteLength <= 0 || byteLength > MaxGuiTextLength) return string.Empty;
        var bytes = new byte[byteLength];
        var read = ReadAtMost(stream, bytes);
        if (read < byteLength) Array.Clear(bytes, read, byteLength - read);
        if (encoding is null)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            encoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        }
        return encoding.GetString(bytes);
    }

    private void ReadFileHeader(Stream stream)
    {
        stream.Position = 0;
        var header = ReadExactly(stream, FileHeaderSize);
        ClientVersion = header[36];
        var groupCount = BinaryPrimitives.ReadUInt16LittleEndian(header.AsSpan(38, 2));
        GuiVersion = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(40, 4));
        RootControlCount = BinaryPrimitives.ReadInt32LittleEndian(header.AsSpan(44, 4));
        CreateDateBytes = header.AsSpan(48, 8).ToArray();
        if (RootControlCount < 0 || RootControlCount > MaximumRecords || groupCount > 4096)
            throw new InvalidDataException("Invalid GUI file header counts.");

        var groups = new List<string>(GuiVersion >= HeaderExtensionVersion ? groupCount : 0);
        if (GuiVersion >= HeaderExtensionVersion)
        {
            for (var i = 0; i < groupCount; i++)
            {
                var length = ReadInt32(stream);
                if (length < 0 || length > 65_535) throw new InvalidDataException("Invalid GUI group name length.");
                groups.Add(_ansiEncoding.GetString(ReadExactly(stream, length)));
            }
        }
        Groups = groups;
        _host.Log($"[UILoad] GUI header cv={ClientVersion} ver={GuiVersion} group={groupCount} count={RootControlCount} size={stream.Length}");
    }

    private void BuildRecordIndex(Stream stream)
    {
        var save = stream.Position;
        var p = save;
        try
        {
            while (p + ControlHeaderSize + 1 <= stream.Length && _records.Count < MaximumRecords)
            {
                stream.Position = p;
                if (!TryReadHeaderAndName(stream, p, out var candidate, out var bodyOffset)) { p++; continue; }
                var q = bodyOffset;
                var alternate = -1L;
                var preferred = -1L;
                while (q + ControlHeaderSize + 1 <= stream.Length)
                {
                    stream.Position = q;
                    if (TryReadHeaderAndName(stream, q, out var next, out _))
                    {
                        var known = IsKnownName(next.Name);
                        if (alternate < 0 && (next.Name.Length >= 3 || known)) alternate = q;
                        if (known) { preferred = q; break; }
                    }
                    q++;
                }
                var end = preferred >= 0 ? preferred : alternate >= 0 ? alternate : stream.Length;
                if (end <= p) { p++; continue; }
                _records.Add(new DxGuiExRecord(p, bodyOffset, end - bodyOffset,
                    candidate.Type, candidate.ChildCount, candidate.Name));
                p = end;
            }
        }
        finally { stream.Position = save; }
    }

    private bool TryReadHeaderAndName(Stream stream, long offset, out ParsedHeader header, out long bodyOffset)
    {
        header = default;
        bodyOffset = offset;
        if (offset < 0 || offset + ControlHeaderSize > stream.Length) return false;
        var bytes = ReadExactly(stream, ControlHeaderSize);
        if (GuiVersion >= EncryptedHeaderVersion)
        {
            if (_decryptor is null) throw new InvalidOperationException("Encrypted GUI headers require the UnitDes header adapter.");
            _decryptor.Decrypt(bytes);
        }
        var guiRaw = bytes[0];
        if (guiRaw > 23) return false;
        var nameLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(28, 4));
        var childCount = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(36, 4));
        if (nameLength <= 0 || nameLength >= 128 || childCount < 0 || childCount >= 10_000 ||
            offset + ControlHeaderSize + nameLength > stream.Length) return false;
        var nameBytes = ReadExactly(stream, nameLength);
        if (nameBytes.Any(b => !((b >= (byte)'A' && b <= (byte)'Z') || (b >= (byte)'a' && b <= (byte)'z') ||
                                 (b >= (byte)'0' && b <= (byte)'9') || b == (byte)'_'))) return false;
        var name = Encoding.ASCII.GetString(nameBytes);
        header = new ParsedHeader((GuiType)guiRaw, childCount, name);
        bodyOffset = offset + ControlHeaderSize + nameLength;
        return true;
    }

    private bool IsKnownName(string name) => _knownNames?.Contains(name) ?? _host.IsKnownControlName(name);

    private DxGuiControl? ParseNode(Stream stream, DxGuiControl? owner, ref int index,
        ref int controlsRead, string uiName, int depth, bool isRoot)
    {
        if (depth > 256 || index >= _records.Count || controlsRead >= MaximumRootCount) return null;
        var record = _records[index++];
        if (record.BodyOffset > stream.Length - record.BodyLength) return null;
        var headerPosition = stream.Position;
        stream.Position = record.HeaderOffset;
        var rawHeader = ReadExactly(stream, ControlHeaderSize);
        if (GuiVersion >= EncryptedHeaderVersion) _decryptor!.Decrypt(rawHeader);
        var header = ParseHeader(rawHeader);
        var name = record.Name;
        var control = _host.CreateControl(record.Type, owner);
        if (control is not null)
        {
            control.Type = record.Type;
            control.Left = header.Left;
            control.Top = header.Top;
            control.Width = header.Width;
            control.Height = header.Height;
            control.Enabled = header.Enabled;
            control.Visible = isRoot ? false : header.Visible;
            control.Transparent = header.Transparent;
            control.EnableFocus = header.EnableFocus;
            control.Floating = header.Floating;
            control.OwnerMove = header.OwnerMove;
            control.MouseEvents = header.MouseEvents;
            control.Background = header.Background;
            control.Name = name;
            if (owner is not null) owner.Children.Add(control);
            controlsRead++;

            if (GuiVersion >= HeaderExtensionVersion && record.BodyLength >= ControlHeaderAddSize)
                ReadHeaderAdd(stream, record, control);

            using var body = new BoundedGuiStream(stream, record.BodyOffset, record.BodyLength);
            try { _host.ApplyComponentPayload(control, record.Type, GuiVersion, body); }
            catch (Exception exception) { _host.Log($"[UILoad] component payload failed type={(byte)record.Type} name={name}: {exception.Message}"); }
        }

        for (var i = 0; i < record.ChildCount && index < _records.Count; i++)
            ParseNode(stream, control ?? owner, ref index, ref controlsRead, uiName, depth + 1, isRoot: false);
        stream.Position = headerPosition;
        return control;
    }

    private void ReadHeaderAdd(Stream stream, DxGuiExRecord record, DxGuiControl control)
    {
        stream.Position = record.BodyOffset;
        var bytes = ReadExactly(stream, ControlHeaderAddSize);
        var showLength = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(0, 4));
        var referenceX = bytes[4];
        var adjustY = bytes[5] != 0;
        var topAlignment = bytes[6] != 0;
        var hintLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8, 2));
        bool hasHint = GuiVersion >= 20180619;
        if (showLength < 0 || showLength > MaxGuiTextLength ||
            (hasHint && (hintLength > MaxGuiTextLength ||
                (long)ControlHeaderAddSize + showLength + hintLength > record.BodyLength)) ||
            (!hasHint && (long)ControlHeaderAddSize + showLength > record.BodyLength)) return;
        control.ReferenceX = referenceX;
        control.AdjustYByHeight = adjustY;
        control.TopAlignment = topAlignment;
        stream.Position = record.BodyOffset + ControlHeaderAddSize;
        control.ShowName = _ansiEncoding.GetString(ReadExactly(stream, showLength));
        if (hasHint)
            control.Hint = _ansiEncoding.GetString(ReadExactly(stream, hintLength));
        if (GuiVersion <= 20171106) control.TopAlignment = false;
    }

    private static ParsedHeader ParseHeader(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != ControlHeaderSize) throw new InvalidDataException("Invalid GUI control header size.");
        return new ParsedHeader((GuiType)bytes[0],
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(36, 4)), string.Empty,
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(1, 4)),
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(5, 4)),
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(9, 4)),
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(13, 4)),
            bytes[17] != 0, bytes[18] != 0, bytes[19] != 0, bytes[20] != 0,
            bytes[21] != 0, bytes[22] != 0,
            BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(24, 4)),
            BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(32, 4)));
    }

    private static int ReadInt32(Stream stream) => BinaryPrimitives.ReadInt32LittleEndian(ReadExactly(stream, 4));

    private static byte[] ReadExactly(Stream stream, int count)
    {
        if (count < 0) throw new InvalidDataException("Negative byte count in GUI stream.");
        var bytes = new byte[count];
        var total = 0;
        while (total < count)
        {
            var read = stream.Read(bytes, total, count - total);
            if (read == 0) throw new EndOfStreamException("Truncated GUI stream.");
            total += read;
        }
        return bytes;
    }

    private static int ReadAtMost(Stream stream, byte[] bytes)
    {
        var total = 0;
        while (total < bytes.Length)
        {
            var read = stream.Read(bytes, total, bytes.Length - total);
            if (read == 0) break;
            total += read;
        }
        return total;
    }

    private readonly record struct ParsedHeader(
        GuiType Type, int ChildCount, string Name,
        int Left = 0, int Top = 0, int Width = 0, int Height = 0,
        bool Enabled = false, bool Visible = false, bool Transparent = false,
        bool EnableFocus = false, bool Floating = false, bool OwnerMove = false,
        uint MouseEvents = 0, int Background = 0);
}
