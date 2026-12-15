using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Text;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Read-only reader for Paradox .DB tables. BDE's TDataSet integration is replaced
/// with a small managed cursor/record API; records and .MB blobs are read on demand.
/// </summary>
/// <remarks>
/// Supports ordinary unencrypted Paradox data files, their block chain, field
/// metadata, and memo/blob files. Index navigation, writes, Paradox encryption,
/// BDE field objects/events, and BCD decoding are not implemented. Character
/// decoding uses the table code page when available and falls back to the explicitly
/// configurable output Encoding;
/// this avoids silently assuming the host machine has Delphi's ANSI code page.
/// </remarks>
public sealed class ParadoxDataSet : IDisposable
{
    static ParadoxDataSet() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private readonly record struct LanguageProfile(byte SortOrder, ushort CodePage, string SortOrderId);
    private static readonly LanguageProfile[] SupportedLanguageProfiles =
    {
        new(58, 1251, "ACCNRDAN"), new(129, 866, "db866ru0"), new(192, 866, "cyrr"),
        new(230, 1251, "BGPD1251"), new(143, 1251, "ancyrr")
    };
    public const byte Alpha = 0x01, Date = 0x02, Short = 0x03, Long = 0x04,
        Currency = 0x05, Number = 0x06, Logical = 0x09, MemoBlob = 0x0C,
        Blob = 0x0D, FormattedMemoBlob = 0x0E, Ole = 0x0F, Graphic = 0x10,
        Time = 0x14, Timestamp = 0x15, AutoInc = 0x16, Bcd = 0x17, Bytes = 0x18;

    private const int FileHeaderSize = 0x58;
    private const int DataHeaderSize = 0x20;
    private const int BlockHeaderSize = 6;
    private const int BlobHeaderSize = 10;

    private readonly FileStream _table;
    private readonly FileStream? _blob;
    private readonly List<BlockRange> _blocks = new();
    private readonly List<ParadoxField> _fields = new();
    private readonly Dictionary<string, int> _fieldNumbers = new(StringComparer.OrdinalIgnoreCase);
    private bool _disposed;
    private int _cursor;

    private readonly record struct BlockRange(ushort Number, int FirstRecord, int RecordCount);

    private ParadoxDataSet(string path, Encoding textEncoding)
    {
        TableName = Path.GetFullPath(path);
        TextEncoding = textEncoding;
        CodepageName = textEncoding.CodePage switch
        {
            65001 => "UTF-8", 20866 => "KOI8R", 1251 => "CP1251", _ => $"CP{textEncoding.CodePage}"
        };
        _table = new FileStream(TableName, FileMode.Open, FileAccess.Read, FileShare.Read);
        try
        {
            FileHeader = ReadFileHeader(_table);
            if (FileHeader.FileType is not (0 or 2))
                throw new ParadoxDataException($"'{TableName}' is not a Paradox .DB data file.");
            if (FileHeader.RecordSize <= 0 || FileHeader.HeaderSize < FileHeaderSize || FileHeader.MaxTableSize == 0)
                throw new ParadoxDataException("The Paradox header contains invalid record/block dimensions.");

            if (FileHeader.FileVersionId >= 5)
            {
                if (_table.Length < FileHeaderSize + DataHeaderSize)
                    throw new ParadoxDataException("The Paradox data header is truncated.");
                _table.Position = FileHeaderSize;
                DataHeader = ReadDataHeader(_table);
                IsEncrypted = DataHeader.Encryption != 0;
            }
            else
            {
                IsEncrypted = FileHeader.Encryption != 0;
            }

            if (IsEncrypted)
                throw new ParadoxDataException("Encrypted Paradox tables are not supported by this managed reader.");

            ReadFieldDefinitions();
            BlobFileName = FindBlobFile(TableName);
            if (BlobFileName is not null)
                _blob = new FileStream(BlobFileName, FileMode.Open, FileAccess.Read, FileShare.Read);
            ReadBlockChain();
        }
        catch
        {
            _blob?.Dispose();
            _table.Dispose();
            throw;
        }
    }

    public string TableName { get; }
    public string? BlobFileName { get; }
    public Encoding TextEncoding { get; set; }
    public ParadoxFileHeader FileHeader { get; }
    public ParadoxDataHeader? DataHeader { get; }
    public IReadOnlyList<ParadoxField> Fields => new ReadOnlyCollection<ParadoxField>(_fields);
    public int RecordCount => FileHeader.RecordCount;
    public int RecordNumber => _cursor;
    public bool IsEncrypted { get; }
    public string SortOrderId { get; private set; } = string.Empty;
    public int DetectedLanguageId { get; private set; }

    /// <summary>Callback equivalent of the Delphi OnEncode event.</summary>
    public Func<ParadoxField, string, string>? OnEncode { get; set; }
    public bool EncodeMemo { get; set; } = true;

    public static ParadoxDataSet Open(string path, Encoding? textEncoding = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return new ParadoxDataSet(path, textEncoding ?? Encoding.UTF8);
    }

    public void First() => _cursor = 0;
    public void Last() => _cursor = RecordCount + 1;

    /// <summary>Sets a 1-based record number. An out-of-range value leaves the cursor unchanged.</summary>
    public void SetRecordNumber(int value)
    {
        ThrowIfDisposed();
        if (value >= 1 && value <= RecordCount) _cursor = value;
    }

    /// <summary>Reads a record by its 1-based ordinal, following the table's linked data blocks.</summary>
    public ParadoxRecord ReadRecord(int recordNumber)
    {
        ThrowIfDisposed();
        if (recordNumber < 1 || recordNumber > RecordCount)
            throw new ArgumentOutOfRangeException(nameof(recordNumber));

        var block = _blocks.FirstOrDefault(x => recordNumber >= x.FirstRecord && recordNumber < x.FirstRecord + x.RecordCount);
        if (block.RecordCount == 0)
            throw new ParadoxDataException($"No data block contains record {recordNumber}.");

        long offset = FileHeader.HeaderSize + (long)(block.Number - 1) * FileHeader.BlockSize
                    + BlockHeaderSize + (long)(recordNumber - block.FirstRecord) * FileHeader.RecordSize;
        if (offset < 0 || offset + FileHeader.RecordSize > _table.Length)
            throw new ParadoxDataException($"Record {recordNumber} points outside the .DB file.");

        var bytes = new byte[FileHeader.RecordSize];
        _table.Position = offset;
        ReadExactly(_table, bytes);

        var values = new Dictionary<string, object?>(_fields.Count, StringComparer.OrdinalIgnoreCase);
        foreach (var field in _fields)
        {
            var span = bytes.AsSpan(field.Offset, field.Size);
            values[field.Name] = ReadField(field, span);
        }
        _cursor = recordNumber;
        return new ParadoxRecord(recordNumber, values);
    }

    public object? ReadField(int recordNumber, string fieldName)
    {
        if (!_fieldNumbers.TryGetValue(fieldName, out var index))
            throw new KeyNotFoundException($"No Paradox field named '{fieldName}'.");
        return ReadRecord(recordNumber)[_fields[index].Name];
    }

    private object? ReadField(ParadoxField field, ReadOnlySpan<byte> raw)
    {
        switch (field.Type)
        {
            case Alpha:
            {
                int length = raw.IndexOf((byte)0);
                if (length < 0) length = raw.Length;
                return GetTableSourceEncoding().GetString(raw[..length]);
            }
            case Logical:
                return raw.Length > 0 && raw[0] == 0x80;
            case MemoBlob:
            case Blob:
            case FormattedMemoBlob:
            case Ole:
            case Graphic:
                return ReadBlob(field, raw);
            case Bytes:
                return raw.ToArray();
            case Bcd:
                // Delphi's BDE ftBCD interpretation is packed-decimal; keep raw bytes losslessly.
                return raw.ToArray();
        }

        if (raw.Length == 0 || raw.IndexOfAnyExcept((byte)0) < 0)
            return null; // Paradox numeric null marker (all bytes zero).

        var ordered = raw.ToArray();
        Array.Reverse(ordered);
        ordered[^1] ^= 0x80;
        return field.Type switch
        {
            Date when ordered.Length >= 4 => BinaryPrimitives.ReadInt32LittleEndian(ordered),
            Short when ordered.Length >= 2 => BinaryPrimitives.ReadInt16LittleEndian(ordered),
            Long or AutoInc when ordered.Length >= 4 => BinaryPrimitives.ReadInt32LittleEndian(ordered),
            Currency or Number or Time or Timestamp when ordered.Length >= 8 =>
                BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(ordered)),
            _ => throw new ParadoxDataException($"Unsupported or malformed Paradox field type 0x{field.Type:X2} ({field.Name}).")
        };
    }

    private byte[]? ReadBlob(ParadoxField field, ReadOnlySpan<byte> fieldBytes)
    {
        if (fieldBytes.Length < BlobHeaderSize) return null;
        int infoAt = fieldBytes.Length - BlobHeaderSize;
        int fileLocation = BinaryPrimitives.ReadInt32LittleEndian(fieldBytes[infoAt..]);
        int length = BinaryPrimitives.ReadInt32LittleEndian(fieldBytes[(infoAt + 4)..]);
        if (length <= 0) return Array.Empty<byte>();
        if (length > 256 * 1024 * 1024) throw new ParadoxDataException("Paradox blob length exceeds the 256 MiB safety limit.");

        byte[] result;
        if (length <= fieldBytes.Length - BlobHeaderSize)
        {
            result = fieldBytes[..length].ToArray();
        }
        else
        {
            if (_blob is null) return null;
            int baseOffset = fileLocation & unchecked((int)0xFFFFFF00);
            int index = fileLocation & 0xFF;
            long dataOffset;
            if (index == 0xFF)
            {
                dataOffset = (long)baseOffset + 9;
            }
            else
            {
                long indexOffset = (long)baseOffset + 12 + 5L * index;
                if (indexOffset < 0 || indexOffset + 5 > _blob.Length)
                    throw new ParadoxDataException("The .MB blob index is outside the blob file.");
                Span<byte> idx = stackalloc byte[5];
                _blob.Position = indexOffset;
                ReadExactly(_blob, idx);
                dataOffset = (long)baseOffset + 16L * idx[0];
            }
            if (dataOffset < 0 || dataOffset + length > _blob.Length)
                throw new ParadoxDataException($"Blob field '{field.Name}' points outside the .MB file.");
            result = new byte[length];
            _blob.Position = dataOffset;
            ReadExactly(_blob, result);
        }

        bool memo = field.Type is MemoBlob or FormattedMemoBlob;
        if (memo && EncodeMemo)
        {
            string text = GetMemoSourceEncoding().GetString(result);
            return TextEncoding.GetBytes(OnEncode is not null ? OnEncode(field, text) : text);
        }
        return result;
    }

    private Encoding GetMemoSourceEncoding()
    {
        int sourceCodePage = GetDetectedLanguageCodePage(DetectedLanguageId);
        return sourceCodePage == 0 ? GetTableSourceEncoding() : GetCodePageEncoding(sourceCodePage);
    }

    /// <summary>
    /// Resolves the compact detected-profile index to the profile's source code page.
    /// The Delphi unit indexes a much larger language table; this port retains only
    /// the five supported profiles, so their array positions must not stand in for
    /// their code pages.
    /// </summary>
    internal static int GetDetectedLanguageCodePage(int detectedLanguageId) =>
        detectedLanguageId > 0 && detectedLanguageId <= SupportedLanguageProfiles.Length
            ? SupportedLanguageProfiles[detectedLanguageId - 1].CodePage
            : 0;

    private Encoding GetTableSourceEncoding()
    {
        ushort codePage = DataHeader?.DosCodePage ?? 0;
        if (codePage == 0) return TextEncoding;
        return GetCodePageEncoding(codePage);
    }

    private static Encoding GetCodePageEncoding(int codePage)
    {
        try { return Encoding.GetEncoding(codePage); }
        catch (ArgumentException) { return Encoding.Latin1; }
    }

    public string CodepageName { get; set; } = "";

    private void ReadFieldDefinitions()
    {
        long metadataOffset = FileHeader.FileVersionId >= 5 ? 0x78 : 0x58;
        long metadataEnd = metadataOffset + FileHeader.FieldCount * 2L;
        EnsureRange(_table, metadataOffset, metadataEnd - metadataOffset, "field descriptors");
        _table.Position = metadataOffset;
        int fieldOffset = 0;
        for (int i = 0; i < FileHeader.FieldCount; i++)
        {
            int type = _table.ReadByte();
            int size = _table.ReadByte();
            if (type < 0 || size < 0) throw new ParadoxDataException("Truncated Paradox field descriptor.");
            _fields.Add(new ParadoxField(i + 1, "", (byte)type, (byte)size, fieldOffset));
            fieldOffset = checked(fieldOffset + size);
        }
        if (fieldOffset != FileHeader.RecordSize)
            throw new ParadoxDataException($"Field sizes ({fieldOffset}) do not match record size ({FileHeader.RecordSize}).");

        long namesOffset = metadataEnd + 4 + FileHeader.FieldCount * 4L
                         + (FileHeader.FileVersionId >= 0x0C ? 261 : 79);
        EnsureRange(_table, namesOffset, 1, "field names");
        _table.Position = namesOffset;
        var names = new List<string>(FileHeader.FieldCount);
        for (int i = 0; i < FileHeader.FieldCount; i++) names.Add(ReadNullTerminated(_table));
        for (int i = 0; i < _fields.Count; i++) _fields[i] = _fields[i] with { Name = names[i] };
        for (int i = 0; i < _fields.Count; i++)
        {
            string name = string.IsNullOrEmpty(_fields[i].Name) ? $"Field{i + 1}" : _fields[i].Name;
            _fields[i] = _fields[i] with { Name = name };
            _fieldNumbers[name] = i;
        }

        _table.Position = checked(_table.Position + FileHeader.FieldCount * 2L);
        SortOrderId = ReadNullTerminated(_table);
        DetectedLanguageId = DetectLanguageId(FileHeader.SortOrder, DataHeader?.DosCodePage ?? 0, SortOrderId, FileHeader.FileVersionId >= 5);
    }

    private static int DetectLanguageId(byte sortOrder, ushort codePage, string sortId, bool hasDataHeader)
    {
        for (int i = 0; i < SupportedLanguageProfiles.Length; i++)
        {
            var profile = SupportedLanguageProfiles[i];
            if (profile.SortOrder == sortOrder &&
                (!hasDataHeader || (profile.CodePage == codePage && profile.SortOrderId == sortId)))
                return i + 1;
        }
        return 0;
    }

    private void ReadBlockChain()
    {
        if (RecordCount == 0) return;
        ushort block = FileHeader.FirstBlock;
        int firstRecord = 1;
        var visited = new HashSet<ushort>();
        int maxBlocks = Math.Max((int)FileHeader.FileBlocks, 1);
        byte[] blockHeader = new byte[BlockHeaderSize];
        for (int i = 0; i < maxBlocks && firstRecord <= RecordCount; i++)
        {
            if (block < 1 || block > FileHeader.FileBlocks || !visited.Add(block))
                throw new ParadoxDataException($"Invalid or cyclic Paradox data block chain at block {block}.");
            long offset = FileHeader.HeaderSize + (long)(block - 1) * FileHeader.BlockSize;
            EnsureRange(_table, offset, BlockHeaderSize, "data block header");
            _table.Position = offset;
            Span<byte> header = blockHeader;
            ReadExactly(_table, header);
            ushort next = BinaryPrimitives.ReadUInt16LittleEndian(header);
            ushort blockNumber = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
            ushort addDataSize = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
            if (blockNumber != block)
                throw new ParadoxDataException($"Data block {block} reports block number {blockNumber}.");
            int recordsInBlock = checked(addDataSize / FileHeader.RecordSize + 1);
            recordsInBlock = Math.Min(recordsInBlock, RecordCount - firstRecord + 1);
            _blocks.Add(new BlockRange(block, firstRecord, recordsInBlock));
            firstRecord += recordsInBlock;
            if (firstRecord <= RecordCount) block = next;
        }
        if (firstRecord <= RecordCount)
            throw new ParadoxDataException("The Paradox data block chain ended before all declared records were found.");
    }

    private static ParadoxFileHeader ReadFileHeader(Stream stream)
    {
        if (stream.Length < FileHeaderSize) throw new ParadoxDataException("The Paradox file header is truncated.");
        stream.Position = 0;
        Span<byte> h = stackalloc byte[FileHeaderSize];
        ReadExactly(stream, h);
        return new ParadoxFileHeader(
            BinaryPrimitives.ReadUInt16LittleEndian(h), BinaryPrimitives.ReadUInt16LittleEndian(h[2..]),
            h[4], h[5], BinaryPrimitives.ReadInt32LittleEndian(h[6..]),
            BinaryPrimitives.ReadUInt16LittleEndian(h[10..]), BinaryPrimitives.ReadUInt16LittleEndian(h[12..]),
            BinaryPrimitives.ReadUInt16LittleEndian(h[14..]), BinaryPrimitives.ReadUInt16LittleEndian(h[16..]),
            BinaryPrimitives.ReadUInt16LittleEndian(h[18..]), BinaryPrimitives.ReadInt32LittleEndian(h[37..]),
            BinaryPrimitives.ReadUInt16LittleEndian(h[33..]), h[41], h[57],
            BinaryPrimitives.ReadUInt32LittleEndian(h[73..]));
    }

    private static ParadoxDataHeader ReadDataHeader(Stream stream)
    {
        Span<byte> h = stackalloc byte[DataHeaderSize];
        ReadExactly(stream, h);
        return new ParadoxDataHeader(
            BinaryPrimitives.ReadUInt16LittleEndian(h), BinaryPrimitives.ReadUInt16LittleEndian(h[2..]),
            BinaryPrimitives.ReadInt32LittleEndian(h[4..]), BinaryPrimitives.ReadInt32LittleEndian(h[8..]),
            BinaryPrimitives.ReadUInt16LittleEndian(h[12..]), BinaryPrimitives.ReadUInt16LittleEndian(h[14..]),
            BinaryPrimitives.ReadUInt16LittleEndian(h[16..]), BinaryPrimitives.ReadUInt16LittleEndian(h[18..]));
    }

    private static string ReadNullTerminated(Stream stream)
    {
        using var bytes = new MemoryStream();
        int value;
        while ((value = stream.ReadByte()) > 0)
        {
            if (bytes.Length >= 4096) throw new ParadoxDataException("Paradox field name exceeds 4096 bytes.");
            bytes.WriteByte((byte)value);
        }
        if (value < 0) throw new ParadoxDataException("Unterminated string in Paradox table header.");
        return Encoding.Latin1.GetString(bytes.ToArray());
    }

    private static string? FindBlobFile(string tableName)
    {
        string stem = Path.ChangeExtension(tableName, ".mb");
        if (File.Exists(stem)) return stem;
        string upper = Path.ChangeExtension(tableName, ".MB");
        return File.Exists(upper) ? upper : null;
    }

    private static void EnsureRange(Stream stream, long offset, long count, string label)
    {
        if (offset < 0 || count < 0 || offset > stream.Length - count)
            throw new ParadoxDataException($"Paradox {label} is outside the file.");
    }

    private static void ReadExactly(Stream stream, Span<byte> destination)
    {
        int read = 0;
        while (read < destination.Length)
        {
            int n = stream.Read(destination[read..]);
            if (n == 0) throw new EndOfStreamException("Unexpected end of Paradox file.");
            read += n;
        }
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _blob?.Dispose();
        _table.Dispose();
    }
}

public sealed record ParadoxField(int Number, string Name, byte Type, byte Size, int Offset);

public sealed record ParadoxFileHeader(ushort RecordSize, ushort HeaderSize, byte FileType,
    byte MaxTableSize, int RecordCount, ushort NextBlock, ushort FileBlocks, ushort FirstBlock,
    ushort LastBlock, ushort UnknownBlockCount, int Encryption, ushort FieldCount,
    byte SortOrder, byte FileVersionId, uint AutoIncrement)
{
    public int BlockSize => MaxTableSize * 1024;
}

public sealed record ParadoxDataHeader(ushort VersionId, ushort VersionId2, int Encryption,
    int UpdateTime, ushort HighFieldId, ushort HighFieldIdInfo, ushort SometimesFieldCount,
    ushort DosCodePage);

public sealed class ParadoxRecord
{
    private readonly IReadOnlyDictionary<string, object?> _values;
    internal ParadoxRecord(int number, Dictionary<string, object?> values)
    {
        Number = number;
        _values = new ReadOnlyDictionary<string, object?>(values);
    }
    public int Number { get; }
    public IReadOnlyDictionary<string, object?> Values => _values;
    public object? this[string fieldName] => _values[fieldName];
}

public sealed class ParadoxDataException : IOException
{
    public ParadoxDataException(string message) : base(message) { }
    public ParadoxDataException(string message, Exception inner) : base(message, inner) { }
}
