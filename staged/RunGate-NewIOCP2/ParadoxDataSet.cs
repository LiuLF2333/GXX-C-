using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using static GameOfGeeM2.CSharp.RunGateNewIocp2.ParadoxDataSet;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Read-only reader for Paradox .DB tables used by the old BDE-based tools.
/// It ports the file/block/field layout used by ParadoxDataSet.pas without
/// depending on VCL's TDataSet or the Borland Database Engine.
/// </summary>
public sealed class ParadoxDataSet : IDisposable
{
    private static readonly ParadoxLanguage[] Languages =
    [
        new("Access General", 161, 1252, "ACCGEN"),
        new("Access Greece", 53, 1253, "ACCGREEK"),
        new("Access Japanese", 49, 932, "ACCJAPAN"),
        new("Access Nord/Danish", 58, 1251, "ACCNRDAN"),
        new("Access Swed/Finnish", 78, 1252, "ACCSWFIN"),
        new("'ascii' ANSI", 76, 1252, "DBWINUS0"),
        new("Borland ANSI Arabic", 63, 1256, "BLWINAR0"),
        new("Borland DAN Latin-1", 20, 1252, "BLLT1DA0"),
        new("Borland DEU Latin-1", 24, 1252, "BLLT1DE0"),
        new("Borland ENG Latin-1", 47, 1252, "BLLT1UK0"),
        new("Borland ENU Latin-1", 55, 1252, "BLLT1US0"),
        new("Borland ESP Latin-1", 39, 1252, "BLLT1ES0"),
        new("Borland FIN Latin-1", 30, 1252, "BLLT1FI0"),
        new("Borland FRA Latin-1", 39, 1252, "BLLT1FR0"),
        new("Borland FRC Latin-1", 19, 1252, "BLLT1CA0"),
        new("Borland ISL Latin-1", 43, 1252, "BLLT1IS0"),
        new("Borland ITA Latin-1", 44, 1252, "BLLT1IT0"),
        new("Borland NLD Latin-1", 41, 1252, "BLLT1NL0"),
        new("Borland NOR Latin-1", 44, 1252, "BLLT1NO0"),
        new("Borland PTG Latin-1", 51, 1252, "BLLT1PT0"),
        new("Borland SVE Latin-1", 56, 1252, "BLLT1SV0"),
        new("DB2 SQL ANSI DEU", 5, 1252, "db2andeu"),
        new("dBASE BUL 868", 181, 868, "BGDB868"),
        new("dBASE CHS cp936", 233, 936, "DB936CN0"),
        new("dBASE CHT cp950", 255, 950, "DB950TW0"),
        new("dBASE CSY cp852", 242, 852, "DB852CZ0"),
        new("dBASE CSY cp867", 248, 867, "DB867CZ0"),
        new("dBASE DAN cp865", 222, 865, "DB865DA0"),
        new("dBASE DEU cp437", 221, 437, "DB437DE0"),
        new("dBASE DEU cp850", 220, 850, "DB850DE0"),
        new("dBASE ELL GR437", 109, 737, "db437gr0"),
        new("dBASE ENG cp437", 244, 437, "DB437UK0"),
        new("dBASE ENG cp850", 243, 850, "DB850UK0"),
        new("dBASE ENU cp437", 252, 437, "DB437US0"),
        new("dBASE ENU cp850", 251, 850, "DB850US0"),
        new("dBASE ESP cp437", 237, 437, "DB437ES1"),
        new("dBASE ESP cp850", 235, 850, "DB850ES0"),
        new("dBASE FIN cp437", 227, 437, "DB437FI0"),
        new("dBASE FRA cp437", 236, 437, "DB437FR0"),
        new("dBASE FRA cp850", 235, 850, "DB850FR0"),
        new("dBASE FRC cp850", 220, 850, "DB850CF0"),
        new("dBASE FRC cp863", 225, 863, "DB863CF1"),
        new("dBASE HUN cp852", 148, 852, "db852hdc"),
        new("dBASE ITA cp437", 241, 437, "DB437IT0"),
        new("dBASE ITA cp850", 241, 850, "DB850IT1"),
        new("dBASE JPN cp932", 238, 932, "DB932JP0"),
        new("dBASE JPN Dic932", 239, 932, "DB932JP1"),
        new("dBASE KOR cp949", 246, 949, "DB949KO0"),
        new("dBASE NLD cp437", 238, 437, "DB437NL0"),
        new("dBASE NLD cp850", 237, 850, "DB850NL0"),
        new("dBASE NOR cp865", 246, 865, "DB865NO0"),
        new("dBASE PLK cp852", 116, 852, "db852po0"),
        new("dBASE PTB cp850", 247, 850, "DB850PT0"),
        new("dBASE PTG cp860", 248, 860, "DB860PT0"),
        new("dBASE RUS cp866", 129, 866, "db866ru0"),
        new("dBASE SLO cp852", 116, 852, "db852sl0"),
        new("dBASE SVE cp437", 253, 437, "DB437SV0"),
        new("dBASE SVE cp850", 253, 850, "DB850SV1"),
        new("dBASE THA cp874", 117, 874, "db874th0"),
        new("dBASE TRK cp857", 0, 857, "DB857TR0"),
        new("FoxPro Czech 1250", 120, 1250, "FOXCZWIN"),
        new("FoxPro Czech DOS895", 48, 895, "FOXCZ895"),
        new("FoxPro German 1252", 100, 1252, "FOXDEWIN"),
        new("FoxPro German 437", 20, 437, "FOXDE437"),
        new("FoxPro Nordic 1252", 120, 1252, "FOXNOWIN"),
        new("FoxPro Nordic 437", 40, 437, "FOXNO437"),
        new("FoxPro Nordic 850", 39, 850, "FOXNO850"),
        new("Hebrew dBASE", 35, 862, "dbHebrew"),
        new("MSSQL ANSI Greek", 122, 1253, "MSSGRWIN"),
        new("Oracle SQL WE850", 27, 850, "ORAWE850"),
        new("Paradox ANSI HEBREW", 76, 1255, "ANHEBREW"),
        new("Paradox 'ascii'", 0, 437, "ascii"),
        new("Paradox BUL 868", 71, 868, "BULGARIA"),
        new("Paradox China 936", 3, 936, "china"),
        new("Paradox Cyrr 866", 192, 866, "cyrr"),
        new("Paradox Czech 852", 13, 852, "czech"),
        new("Paradox Czech 867", 226, 867, "cskamen"),
        new("Paradox ESP 437", 22, 437, "SPANISH"),
        new("Paradox Greek GR437", 74, 737, "grcp437"),
        new("Paradox 'hebrew'", 125, 862, "hebrew"),
        new("Paradox Hun 852 DC", 177, 852, "hun852dc"),
        new("Paradox 'intl'", 183, 437, "intl"),
        new("Paradox 'intl' 850", 84, 850, "intl850"),
        new("Paradox ISL 861", 208, 861, "iceland"),
        new("Paradox 'japan'", 10, 932, "japan"),
        new("Paradox Korea 949", 18, 949, "korea"),
        new("Paradox 'nordan'", 130, 865, "nordan"),
        new("Paradox 'nordan40'", 230, 865, "nordan40"),
        new("Paradox Polish 852", 143, 852, "polish"),
        new("Paradox Slovene 852", 252, 852, "slovene"),
        new("Paradox 'swedfin'", 240, 437, "swedfin"),
        new("Paradox Taiwan 950", 132, 950, "taiwan"),
        new("Paradox Thai 874", 166, 874, "thai"),
        new("Paradox 'turk'", 198, 857, "turk"),
        new("Pdox ANSI Bulgaria", 230, 1251, "BGPD1251"),
        new("Pdox ANSI Cyrillic", 143, 1251, "ancyrr"),
        new("Pdox ANSI Czech", 220, 1250, "anczech"),
        new("Pdox ANSI Greek", 14, 1253, "angreek1"),
        new("Pdox ANSI Hun. DC", 225, 1250, "anhundc"),
        new("Pdox ANSI Intl", 98, 1252, "ANSIINTL"),
        new("Pdox ANSI Intl850", 17, 1252, "ANSII850"),
        new("Pdox ANSI Nordan4", 78, 1252, "ANSINOR4"),
        new("Pdox ANSI Polish", 94, 1250, "anpolish"),
        new("Pdox ANSI Slovene", 111, 1250, "ansislov"),
        new("Pdox ANSI Spanish", 93, 1252, "ANSISPAN"),
        new("Pdox ANSI Swedfin", 105, 1252, "ANSISWFN"),
        new("Pdox ANSI Turkish", 213, 1254, "ANTURK"),
        new("Pdox 'ascii' Japan", 0, 437, "ascii"),
        new("pdx ANSI Czech 'CH'", 83, 1250, "anczechw"),
        new("pdx ANSI ISO L_2 CZ", 42, 1250, "anil2czw"),
        new("pdx Czech 852 'CH'", 132, 852, "czechw"),
        new("pdx Czech 867 'CH'", 89, 867, "cskamenw"),
        new("pdx ISO L_2 Czech", 91, 592, "il2czw"),
        new("'Spanish' ANSI", 60, 1252, "DBWINES0"),
        new("SQL Link ROMAN8", 20, 8, "BLROM800"),
        new("Sybase SQL Dic437", 209, 437, "SYDC437"),
        new("Sybase SQL Dic850", 208, 850, "SYDC850"),
        new("'WEurope' ANSI", 64, 1252, "DBWINWE0")
    ];
    public const byte Alpha = 0x01;
    public const byte Date = 0x02;
    public const byte Short = 0x03;
    public const byte Long = 0x04;
    public const byte Currency = 0x05;
    public const byte Number = 0x06;
    public const byte Logical = 0x09;
    public const byte MemoBlob = 0x0c;
    public const byte Blob = 0x0d;
    public const byte FormattedMemoBlob = 0x0e;
    public const byte Ole = 0x0f;
    public const byte Graphic = 0x10;
    public const byte Time = 0x14;
    public const byte Timestamp = 0x15;
    public const byte AutoIncrement = 0x16;
    public const byte Bcd = 0x17;
    public const byte Bytes = 0x18;

    private const int FileHeaderSize = 0x58;
    private const int ModernDataHeaderSize = 0x20;
    private const int DataBlockHeaderSize = 6;
    private const int BlobHeaderSize = 10;

    private readonly FileStream _table;
    private readonly FileStream? _blob;
    private readonly Encoding _textEncoding;
    private readonly ParadoxField[] _fields;
    private readonly int _recordSize;
    private readonly long _dataStart;
    private bool _disposed;

    private ParadoxDataSet(string path)
    {
        TableName = Path.GetFullPath(path);
        try
        {
            _table = new FileStream(TableName, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            throw new ParadoxDataSetException($"Unable to open database '{TableName}': {ex.Message}", ex);
        }

        try
        {
            if (_table.Length < FileHeaderSize)
                throw new ParadoxDataSetException("The file is shorter than a Paradox file header.");

            byte[] header = ReadAt(_table, 0, FileHeaderSize);
            RecordSize = U16(header, 0);
            HeaderSize = U16(header, 2);
            FileType = header[4];
            MaxTableSize = header[5];
            RecordCount = I32(header, 6);
            FileBlocks = U16(header, 12);
            FirstBlock = U16(header, 14);
            NumFields = U16(header, 33);
            Encryption1 = I32(header, 37);
            SortOrder = header[41];
            FileVersionId = header[57];

            if (FileType is not (0 or 2))
                throw new ParadoxDataSetException($"'{TableName}' is not a Paradox .DB data file (type {FileType}).");
            if (RecordSize <= 0 || HeaderSize < FileHeaderSize || MaxTableSize == 0)
                throw new ParadoxDataSetException("The Paradox header contains invalid record, block, or header sizes.");
            if (RecordCount < 0 || NumFields > 1024)
                throw new ParadoxDataSetException("The Paradox header contains an invalid record or field count.");
            if (FileVersionId >= 5 && _table.Length < FileHeaderSize + ModernDataHeaderSize)
                throw new ParadoxDataSetException("The file is missing its extended Paradox data header.");

            int sourceCodePage = 0;
            int dosCodePage = 0;
            int dataHeaderOffset = FileHeaderSize;
            bool encrypted = Encryption1 != 0;
            if (FileVersionId >= 5)
            {
                byte[] dataHeader = ReadAt(_table, dataHeaderOffset, ModernDataHeaderSize);
                Encryption2 = I32(dataHeader, 4);
                dosCodePage = U16(dataHeader, 18);
                encrypted = Encryption2 != 0;
                dataHeaderOffset += ModernDataHeaderSize;
            }
            IsEncrypted = encrypted;

            long fieldInfoOffset = FileVersionId >= 5 ? 0x78 : 0x58;
            var fieldInfos = new (byte Type, byte Size, int Offset)[NumFields];
            long fieldOffset = 0;
            for (int i = 0; i < fieldInfos.Length; i++)
            {
                byte[] info = ReadAt(_table, fieldInfoOffset + i * 2L, 2);
                fieldInfos[i] = (info[0], info[1], checked((int)fieldOffset));
                fieldOffset += info[1];
            }
            if (fieldOffset != RecordSize)
                throw new ParadoxDataSetException($"Field widths total {fieldOffset}, but the header declares record size {RecordSize}.");

            long namesOffset = fieldInfoOffset + NumFields * 2L + 4L + NumFields * 4L;
            namesOffset += FileVersionId >= 0x0c ? 261 : 79;
            var fields = new ParadoxField[fieldInfos.Length];
            long cursor = namesOffset;
            for (int i = 0; i < fields.Length; i++)
            {
                (string name, long next) = ReadNullTerminatedAnsi(_table, cursor, 1024);
                cursor = next;
                (byte type, byte size, int offset) = fieldInfos[i];
                fields[i] = new ParadoxField(i + 1, name, type, size, offset, ToFieldType(type));
            }
            _fields = fields;

            // The sort-order identifier follows a NumFields * 2 byte area in the source format.
            cursor += NumFields * 2L;
            (SortOrderId, _) = ReadNullTerminatedAnsi(_table, cursor, 32);

            LanguageId = DetectLanguage(FileVersionId, SortOrder, dosCodePage, SortOrderId);
            sourceCodePage = LanguageId == 0 ? 0 : Languages[LanguageId - 1].CodePage;
            SourceCodePage = sourceCodePage;
            _textEncoding = GetEncoding(sourceCodePage == 0 ? 1252 : sourceCodePage);
            // The component initializes FCodepage with ParadoxConv.GetCodepage:
            // Delphi returns the active Windows ACP (or LANG suffix on Unix).
            Codepage = ParadoxConv.GetCodepage();
            Language = sourceCodePage == 0 ? string.Empty : $"CP{sourceCodePage}";

            _recordSize = RecordSize;
            _dataStart = HeaderSize;
            string blobPath = Path.ChangeExtension(TableName, ".mb");
            if (!File.Exists(blobPath))
                blobPath = Path.ChangeExtension(TableName, ".MB");
            if (File.Exists(blobPath))
                _blob = new FileStream(blobPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch
        {
            _table.Dispose();
            throw;
        }
    }

    public static ParadoxDataSet Open(string path) => new(path);

    public string TableName { get; }
    public int RecordSize { get; }
    public int HeaderSize { get; }
    public byte FileType { get; }
    public int MaxTableSize { get; }
    public int RecordCount { get; }
    public int FileBlocks { get; }
    public int FirstBlock { get; }
    public int NumFields { get; }
    public int Encryption1 { get; }
    public int Encryption2 { get; }
    public byte SortOrder { get; }
    public byte FileVersionId { get; }
    public bool IsEncrypted { get; }
    public int SourceCodePage { get; }
    public string Language { get; }
    public int LanguageId { get; }
    /// <summary>Legacy target-codepage name used by the Delphi component for memo transcoding.</summary>
    public string Codepage { get; set; }
    public bool EncodingMemo { get; set; } = true;
    public Func<ParadoxField, ReadOnlyMemory<byte>, byte[]>? OnEncode { get; set; }
    public string SortOrderId { get; }
    public IReadOnlyList<ParadoxField> Fields => _fields;
    public Encoding TextEncoding => _textEncoding;

    /// <summary>Reads the one-based row index, matching the Delphi dataset's RecNo convention.</summary>
    public ParadoxRecord ReadRecord(int recordNumber)
    {
        ThrowIfDisposed();
        if (recordNumber < 1 || recordNumber > RecordCount)
            throw new ArgumentOutOfRangeException(nameof(recordNumber));

        int blockNumber = FirstBlock;
        int recordsBeforeBlock = 0;
        while (true)
        {
            ParadoxDataBlock block = ReadDataBlock(blockNumber);
            int recordsInBlock = block.AddDataSize / _recordSize + 1;
            if (recordNumber <= recordsBeforeBlock + recordsInBlock)
            {
                long offset = _dataStart + (blockNumber - 1L) * MaxTableSize * 1024L
                    + DataBlockHeaderSize
                    + (recordNumber - recordsBeforeBlock - 1L) * _recordSize;
                byte[] data = ReadAt(_table, offset, _recordSize);
                return new ParadoxRecord(recordNumber, _fields, data, _textEncoding, this);
            }

            recordsBeforeBlock += recordsInBlock;
            blockNumber = block.NextBlock;
            if (blockNumber < 1 || blockNumber > FileBlocks)
                throw new ParadoxDataSetException($"Could not find record {recordNumber} in the Paradox data blocks.");
        }
    }

    public IEnumerable<ParadoxRecord> ReadRecords()
    {
        for (int i = 1; i <= RecordCount; i++)
            yield return ReadRecord(i);
    }

    internal byte[] ReadBlob(ParadoxField field, byte[] fieldBytes)
    {
        ThrowIfDisposed();
        if (fieldBytes.Length < BlobHeaderSize)
            throw new ParadoxDataSetException($"Blob field '{field.Name}' is smaller than its 10-byte descriptor.");

        int desc = fieldBytes.Length - BlobHeaderSize;
        int fileLoc = I32(fieldBytes, desc);
        int length = I32(fieldBytes, desc + 4);
        if (length <= 0)
            return Array.Empty<byte>();

        int inlineCapacity = fieldBytes.Length - BlobHeaderSize;
        if (length <= inlineCapacity)
            return fieldBytes.AsSpan(0, length).ToArray();

        if (_blob is null)
            return Array.Empty<byte>();

        int index = fileLoc & 0xff;
        long location = fileLoc & unchecked((int)0xffffff00);
        long payloadOffset;
        if (index == 0xff)
        {
            payloadOffset = location + 9;
        }
        else
        {
            byte[] blobIndex = ReadAt(_blob, location + 12 + 5L * index, 5);
            int entryOffset = blobIndex[0];
            payloadOffset = location + 16L * entryOffset;
        }

        return ReadAt(_blob, payloadOffset, length);
    }

    private ParadoxDataBlock ReadDataBlock(int blockNumber)
    {
        if (blockNumber < 1 || blockNumber > FileBlocks)
            throw new ParadoxDataSetException($"Block {blockNumber} read error.");
        long offset = _dataStart + (blockNumber - 1L) * MaxTableSize * 1024L;
        byte[] header = ReadAt(_table, offset, DataBlockHeaderSize);
        return new ParadoxDataBlock(U16(header, 0), U16(header, 2), U16(header, 4));
    }

    private static int DetectLanguage(byte fileVersion, byte sortOrder, int dosCodePage, string sortOrderId)
    {
        for (int i = 0; i < Languages.Length; i++)
        {
            ParadoxLanguage lang = Languages[i];
            if (fileVersion >= 5)
            {
                if (lang.SortOrder == sortOrder && lang.CodePage == dosCodePage && lang.SortOrderId == sortOrderId)
                    return i + 1;
            }
            else if (lang.SortOrder == sortOrder)
            {
                return i + 1;
            }
        }
        return 0;
    }

    private static string ToFieldType(byte type) => type switch
    {
        Alpha => "String", Date => "Date", Short => "SmallInt", Long => "Integer",
        Currency => "Currency", Number => "Float", Logical => "Boolean",
        MemoBlob => "Memo", Blob => "Blob", FormattedMemoBlob => "FormattedMemo",
        Ole => "ParadoxOle", Graphic => "Graphic", Time => "Time", Timestamp => "DateTime",
        AutoIncrement => "AutoIncrement", Bcd => "BCD", Bytes => "Bytes", _ => "Unknown"
    };

    private static (string Value, long NextOffset) ReadNullTerminatedAnsi(FileStream stream, long offset, int maxBytes)
    {
        var bytes = new List<byte>();
        stream.Position = offset;
        for (int i = 0; i < maxBytes; i++)
        {
            int b = stream.ReadByte();
            if (b < 0)
                throw new ParadoxDataSetException("Unexpected end of file while reading a Paradox string.");
            if (b == 0)
                return (Encoding.Latin1.GetString(CollectionsMarshal.AsSpan(bytes)), stream.Position);
            bytes.Add((byte)b);
        }
        throw new ParadoxDataSetException("A Paradox header string exceeds its expected maximum length.");
    }

    internal static Encoding GetEncoding(int codePage)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try { return Encoding.GetEncoding(codePage, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback); }
        catch (ArgumentException) { return Encoding.Latin1; }
    }

    private static byte[] ReadAt(FileStream stream, long offset, int count)
    {
        if (offset < 0 || count < 0 || offset > stream.Length - count)
            throw new ParadoxDataSetException($"Read at {offset} for {count} bytes exceeds file bounds.");
        byte[] buffer = new byte[count];
        stream.Position = offset;
        stream.ReadExactly(buffer);
        return buffer;
    }

    private static ushort U16(byte[] data, int offset) => BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(offset, 2));
    private static int I32(byte[] data, int offset) => BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(offset, 4));

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ParadoxDataSet));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _blob?.Dispose();
        _table.Dispose();
    }
}

public sealed record ParadoxField(int FieldNumber, string Name, byte NativeType, int Size, int Offset, string FieldType);
internal readonly record struct ParadoxDataBlock(ushort NextBlock, ushort BlockNumber, ushort AddDataSize);

public sealed class ParadoxRecord
{
    private readonly byte[] _data;
    private readonly ParadoxField[] _fields;
    private readonly Encoding _encoding;
    private readonly ParadoxDataSet _owner;

    internal ParadoxRecord(int recordNumber, ParadoxField[] fields, byte[] data, Encoding encoding, ParadoxDataSet owner)
    {
        RecordNumber = recordNumber;
        _fields = fields;
        _data = data;
        _encoding = encoding;
        _owner = owner;
    }

    public int RecordNumber { get; }
    public IReadOnlyList<ParadoxField> Fields => _fields;
    public byte[] GetRawField(string fieldName) => GetFieldBytes(FindField(fieldName));

    public object? GetValue(string fieldName)
    {
        ParadoxField field = FindField(fieldName);
        byte[] bytes = GetFieldBytes(field);
        if (field.NativeType is Date or Short or Long or Currency or Number or Time or Timestamp or AutoIncrement)
        {
            if (bytes.All(static b => b == 0)) return null;
            ReverseAndUnsign(bytes);
        }

        return field.NativeType switch
        {
            Alpha => DecodeNullTerminated(bytes),
            // The source passes Paradox's 32-bit date payload directly to ftDate.
            // Return that exact decoded integer instead of guessing a calendar epoch.
            Date when bytes.Length >= 4 => BinaryPrimitives.ReadInt32LittleEndian(bytes),
            Short when bytes.Length >= 2 => BinaryPrimitives.ReadInt16LittleEndian(bytes),
            Long when bytes.Length >= 4 => BinaryPrimitives.ReadInt32LittleEndian(bytes),
            Currency when bytes.Length >= 8 => BinaryPrimitives.ReadDoubleLittleEndian(bytes),
            Number when bytes.Length >= 8 => BinaryPrimitives.ReadDoubleLittleEndian(bytes),
            Logical => bytes.Length > 0 && bytes[0] == 0x80,
            Time when bytes.Length >= 8 => DateTime.FromOADate(BinaryPrimitives.ReadDoubleLittleEndian(bytes)),
            Timestamp when bytes.Length >= 8 => DateTime.FromOADate(BinaryPrimitives.ReadDoubleLittleEndian(bytes)),
            AutoIncrement when bytes.Length >= 4 => BinaryPrimitives.ReadInt32LittleEndian(bytes),
            MemoBlob or Blob or FormattedMemoBlob or Ole or Graphic => _owner.ReadBlob(field, bytes),
            _ => bytes
        };
    }

    public string? GetString(string fieldName)
    {
        object? value = GetValue(fieldName);
        return value switch
        {
            null => null,
            string text => text,
            byte[] bytes => _encoding.GetString(bytes),
            DateTime dt => dt.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            _ => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)
        };
    }

    public byte[] GetBlobBytes(string fieldName)
    {
        ParadoxField field = FindField(fieldName);
        if (field.NativeType is not (MemoBlob or Blob or FormattedMemoBlob or Ole or Graphic))
            throw new InvalidOperationException($"Field '{field.Name}' is not a Paradox blob field.");
        return _owner.ReadBlob(field, GetFieldBytes(field));
    }

    public string GetMemoText(string fieldName)
    {
        ParadoxField field = FindField(fieldName);
        if (field.NativeType is not (MemoBlob or FormattedMemoBlob))
            throw new InvalidOperationException($"Field '{field.Name}' is not a Paradox memo field.");
        byte[] bytes = GetBlobBytes(fieldName);
        return GetOutputEncoding().GetString(_owner.EncodingMemo ? EncodeMemo(field, bytes) : bytes);
    }

    private ParadoxField FindField(string fieldName) =>
        _fields.FirstOrDefault(f => string.Equals(f.Name, fieldName, StringComparison.OrdinalIgnoreCase))
        ?? throw new KeyNotFoundException($"No Paradox field named '{fieldName}'.");

    private byte[] GetFieldBytes(ParadoxField field) => _data.AsSpan(field.Offset, field.Size).ToArray();

    private byte[] EncodeMemo(ParadoxField field, byte[] bytes)
    {
        if (_owner.OnEncode is not null)
            return _owner.OnEncode(field, bytes);

        int targetCodePage = ParseCodepage(_owner.Codepage);
        if (_owner.SourceCodePage is not (1251 or 866) || targetCodePage == 0 || targetCodePage == _owner.SourceCodePage)
            return bytes;

        try
        {
            string text = GetEncoding(_owner.SourceCodePage).GetString(bytes);
            return GetEncoding(targetCodePage).GetBytes(text);
        }
        catch (DecoderFallbackException ex)
        {
            throw new ParadoxDataSetException($"Memo text in '{field.Name}' contains invalid source-codepage bytes.", ex);
        }
        catch (EncoderFallbackException ex)
        {
            throw new ParadoxDataSetException($"Memo text in '{field.Name}' contains characters unavailable in the target codepage.", ex);
        }
    }

    private Encoding GetOutputEncoding()
    {
        int target = ParseCodepage(_owner.Codepage);
        return target == 0 ? _encoding : GetEncoding(target);
    }

    private static int ParseCodepage(string codepage)
    {
        if (string.Equals(codepage, "UTF-8", StringComparison.OrdinalIgnoreCase) || string.Equals(codepage, "UTF8", StringComparison.OrdinalIgnoreCase)) return 65001;
        if (string.Equals(codepage, "KOI8R", StringComparison.OrdinalIgnoreCase) || string.Equals(codepage, "KOI8-R", StringComparison.OrdinalIgnoreCase)) return 20866;
        if (string.Equals(codepage, "CP1251", StringComparison.OrdinalIgnoreCase)) return 1251;
        if (string.Equals(codepage, "CP866", StringComparison.OrdinalIgnoreCase)) return 866;
        if (codepage.StartsWith("CP", StringComparison.OrdinalIgnoreCase) && int.TryParse(codepage.AsSpan(2), out int parsed)) return parsed;
        return 0;
    }
    private string DecodeNullTerminated(byte[] bytes)
    {
        int end = Array.IndexOf(bytes, (byte)0);
        if (end < 0) end = bytes.Length;
        return _encoding.GetString(bytes, 0, end);
    }

    private static void ReverseAndUnsign(byte[] bytes)
    {
        Array.Reverse(bytes);
        bytes[^1] ^= 0x80;
    }
}

public sealed class ParadoxDataSetException : IOException
{
    public ParadoxDataSetException(string message) : base(message) { }
    public ParadoxDataSetException(string message, Exception innerException) : base(message, innerException) { }
}

public sealed record ParadoxLanguage(string Name, byte SortOrder, int CodePage, string SortOrderId);


