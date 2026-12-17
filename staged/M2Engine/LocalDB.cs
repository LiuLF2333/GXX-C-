using System.Buffers.Binary;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Field kinds used by the SQLite schema-to-memory-table portion of LocalDB.pas.</summary>
public enum LocalDbFieldKind
{
    String,
    WideString,
    Float,
    Date,
    DateTime,
    Time,
    TimeStamp,
    Integer,
    Boolean,
    Currency,
    Blob,
    Graphic,
    Memo
}

/// <summary>
/// Parsed counterpart of Delphi GetFieldInfo. Size/precision values intentionally preserve
/// the original loader's conventions (including its unusual text and Unicode multipliers).
/// </summary>
public readonly record struct LocalDbFieldDefinition(
    LocalDbFieldKind Kind,
    int Size,
    int Precision);

/// <summary>Declared column metadata obtained from the SQLite provider/statement adapter.</summary>
public readonly record struct LocalDbColumnMetadata(string Name, string? DeclaredType);

/// <summary>
/// Host boundary for SQLite metadata. Delphi LocalDB owns a FireDAC SQLite statement; a C# host
/// can implement this contract with its selected SQLite provider without leaking provider types.
/// </summary>
public interface ILocalDbSchemaSource
{
    IReadOnlyList<LocalDbColumnMetadata> ReadColumns(string sql);
}

public static class LocalDbSchema
{
    /// <summary>Maps SQLite declared types to the Delphi memory-table field definition.</summary>
    public static LocalDbFieldDefinition ParseFieldInfo(string fieldInfo, bool includeTimestamp = false)
    {
        ArgumentNullException.ThrowIfNull(fieldInfo);

        var kind = LocalDbFieldKind.String;
        var size = 255;
        var precision = 0;
        var p1 = fieldInfo.IndexOf('(');

        if (p1 >= 0)
        {
            var p2 = fieldInfo.IndexOf(')');
            if (p2 >= 0)
            {
                var type = fieldInfo[..p1];
                var parameter = p2 <= p1 + 1 ? string.Empty : fieldInfo.Substring(p1 + 1, p2 - p1 - 1);

                if (Is(type, "varchar", "char", "varchar2", "text"))
                {
                    size = ParseDelphiInteger(parameter);
                    if (Is(type, "text"))
                        size = unchecked(size * 2);
                }
                else if (Is(type, "nvarchar", "nchar", "nvarchar2"))
                {
                    kind = LocalDbFieldKind.WideString;
                    size = unchecked(ParseDelphiInteger(parameter) * 2);
                }
                else if (Is(type, "numeric"))
                {
                    var separator = parameter.IndexOf('.');
                    if (separator < 0)
                        separator = parameter.IndexOf(',');

                    kind = LocalDbFieldKind.Float;
                    if (separator < 0)
                    {
                        size = ParseDelphiInteger(parameter);
                    }
                    else
                    {
                        size = ParseDelphiInteger(parameter[..separator]);
                        var decimalText = parameter.Substring(separator + 1, Math.Min(2, parameter.Length - separator - 1));
                        precision = ParseDelphiInteger(decimalText);
                    }
                }
            }
            else
            {
                // Delphi assigns FieldLen=256 for a type containing '(' without a closing ')'.
                size = 256;
            }

            return new LocalDbFieldDefinition(kind, size, precision);
        }

        var bareType = fieldInfo;
        if (Is(bareType, "date"))
        {
            kind = LocalDbFieldKind.Date;
            size = 10;
        }
        else if (Is(bareType, "datetime"))
        {
            kind = LocalDbFieldKind.DateTime;
            size = 24;
        }
        else if (Is(bareType, "time"))
        {
            kind = LocalDbFieldKind.Time;
            size = 12;
        }
        else if (includeTimestamp && Is(bareType, "timestamp"))
        {
            kind = LocalDbFieldKind.TimeStamp;
            size = 12;
        }
        else if (Is(bareType, "integer", "int"))
        {
            kind = LocalDbFieldKind.Integer;
            size = 12;
        }
        else if (Is(bareType, "float", "real"))
        {
            kind = LocalDbFieldKind.Float;
            size = 12;
        }
        else if (Is(bareType, "boolean", "logical"))
        {
            kind = LocalDbFieldKind.Boolean;
            size = 2;
        }
        else if (Is(bareType, "char", "byte"))
        {
            // Delphi 10.3's Char is UTF-16.
            size = 2;
        }
        else if (Is(bareType, "text", "shorttext", "string"))
        {
            size = 255;
        }
        else if (Is(bareType, "widetext", "widestring"))
        {
            kind = LocalDbFieldKind.WideString;
            size = 512;
        }
        else if (Is(bareType, "currency", "financial", "money"))
        {
            kind = LocalDbFieldKind.Currency;
            size = 10;
        }
        else if (Is(bareType, "blob"))
        {
            kind = LocalDbFieldKind.Blob;
            size = IntPtr.Size;
        }
        else if (Is(bareType, "graphic"))
        {
            kind = LocalDbFieldKind.Graphic;
            size = IntPtr.Size;
        }
        else if (Is(bareType, "clob", "memo", "text", "longtext"))
        {
            kind = LocalDbFieldKind.Memo;
            size = IntPtr.Size;
        }
        else if (Is(bareType, "nclob", "nmemo", "ntext", "nlongtext"))
        {
            kind = LocalDbFieldKind.WideString;
            size = IntPtr.Size;
        }

        return new LocalDbFieldDefinition(kind, size, precision);
    }

    /// <summary>
    /// Reads statement metadata through an injected SQLite adapter and applies Delphi's fallback
    /// of treating an empty declared type as "string".
    /// </summary>
    public static IReadOnlyList<(string Name, LocalDbFieldDefinition Definition)> Inspect(
        ILocalDbSchemaSource source,
        string sql,
        bool includeTimestamp = false)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sql);

        return source.ReadColumns(sql)
            .Select(column => (
                column.Name,
                ParseFieldInfo(string.IsNullOrEmpty(column.DeclaredType) ? "string" : column.DeclaredType,
                    includeTimestamp)))
            .ToArray();
    }

    private static bool Is(string value, params string[] candidates) =>
        candidates.Any(candidate => LocalDbDelphiText.SameText(value, candidate));

    private static int ParseDelphiInteger(string value) => LocalDbDelphiText.StrToInt(value);
}

/// <summary>
/// Exact text and integer conversions used by LocalDB.pas. Delphi Trim removes only
/// UTF-16 code units through U+0020, and CompareText/SameText fold only ASCII a-z.
/// StrToInt/StrToIntDef delegate to System.Val, while HUtil32.Str_ToInt first
/// requires a digit or sign and then parses Int64 before assigning the low 32
/// bits to LongInt.
/// </summary>
public static class LocalDbDelphiText
{
    public static string Trim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        int first = 0;
        int last = value.Length - 1;
        while (first <= last && value[first] <= '\u0020') first++;
        while (last >= first && value[last] <= '\u0020') last--;
        return first > last ? string.Empty : value[first..(last + 1)];
    }

    public static bool SameText(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right))
            return string.IsNullOrEmpty(left) && string.IsNullOrEmpty(right);
        if (left.Length != right.Length) return false;

        for (int index = 0; index < left.Length; index++)
        {
            char leftChar = left[index];
            char rightChar = right[index];
            if (leftChar == rightChar) continue;

            if (leftChar is >= 'a' and <= 'z') leftChar = (char)(leftChar ^ 0x20);
            if (rightChar is >= 'a' and <= 'z') rightChar = (char)(rightChar ^ 0x20);
            if (leftChar != rightChar) return false;
        }

        return true;
    }

    public static bool TryStrToInt(string? value, out int result)
    {
        if (value is not null && TryParseVal(value.AsSpan(), 32, out long parsed))
        {
            result = unchecked((int)parsed);
            return true;
        }

        result = 0;
        return false;
    }

    public static int StrToInt(string? value)
    {
        if (TryStrToInt(value, out int result)) return result;
        throw new FormatException($"'{value}' is not a valid integer.");
    }

    public static int StrToIntDef(string? value, int defaultValue) =>
        TryStrToInt(value, out int result) ? result : defaultValue;

    public static int Str_ToInt(string? value, int defaultValue)
    {
        if (string.IsNullOrEmpty(value)) return defaultValue;

        char first = value[0];
        if (!(first is >= '0' and <= '9' or '+' or '-')) return defaultValue;
        return TryParseVal(value.AsSpan(), 64, out long parsed)
            ? unchecked((int)parsed)
            : defaultValue;
    }

    private static bool TryParseVal(ReadOnlySpan<char> source, int bitWidth, out long result)
    {
        result = 0;
        if (source.IsEmpty) return false;

        int index = 0;
        while (At(source, index) == ' ') index++;

        bool negative = false;
        char current = At(source, index);
        if (current == '-')
        {
            negative = true;
            index++;
        }
        else if (current == '+')
        {
            index++;
        }

        current = At(source, index);
        bool hexadecimal = current == '$' || current is 'x' or 'X' ||
            (current == '0' && At(source, index + 1) is 'x' or 'X');
        bool empty = true;
        ulong raw = 0;
        ulong mask = bitWidth == 32 ? uint.MaxValue : ulong.MaxValue;
        long positiveLimit = bitWidth == 32 ? int.MaxValue : long.MaxValue;

        if (hexadecimal)
        {
            if (At(source, index) == '0') index++;
            index++;

            while (true)
            {
                int digit = HexDigit(At(source, index));
                if (digit < 0) break;

                long signed = SignedFromRaw(raw, bitWidth);
                if (signed < 0 || signed > (positiveLimit >> 3)) break;
                raw = ((raw << 4) + (uint)digit) & mask;
                index++;
                empty = false;
            }

            long parsed = SignedFromRaw(raw, bitWidth);
            result = negative ? NegateWidth(parsed, bitWidth) : parsed;
        }
        else
        {
            while (true)
            {
                char digit = At(source, index);
                if (digit is < '0' or > '9') break;

                long signed = SignedFromRaw(raw, bitWidth);
                if (signed < 0 || signed > positiveLimit / 10) break;
                raw = ((raw * 10) + (uint)(digit - '0')) & mask;
                index++;
                empty = false;
            }

            long parsed = SignedFromRaw(raw, bitWidth);
            if (negative) parsed = NegateWidth(parsed, bitWidth);
            if (parsed != 0 && negative != (parsed < 0)) index--;
            result = parsed;
        }

        if (At(source, index) != '\0' || empty)
        {
            result = 0;
            return false;
        }

        return true;
    }

    private static char At(ReadOnlySpan<char> source, int index) =>
        (uint)index < (uint)source.Length ? source[index] : '\0';

    private static int HexDigit(char value) => value switch
    {
        >= '0' and <= '9' => value - '0',
        >= 'A' and <= 'F' => value - 'A' + 10,
        >= 'a' and <= 'f' => value - 'a' + 10,
        _ => -1
    };

    private static long SignedFromRaw(ulong raw, int bitWidth) =>
        bitWidth == 32
            ? unchecked((int)(uint)raw)
            : unchecked((long)raw);

    private static long NegateWidth(long value, int bitWidth) =>
        bitWidth == 32
            ? unchecked((int)(0u - (uint)value))
            : unchecked(0L - value);
}

/// <summary>The encoding selected by a TStringList-compatible load and its decoded lines.</summary>
public sealed record LocalDbTextDocument(Encoding SelectedEncoding, IReadOnlyList<string> Lines);

/// <summary>
/// Text-file boundary for LocalDB.pas. Loads use Delphi's fmShareDenyWrite sharing,
/// BOM/legacy-UTF-8 probing, strict UTF-8 decode, and ANSI fallback. Saves use the
/// exclusive fmCreate sharing and TStrings' default BOM-enabled, CRLF-terminated text.
/// </summary>
public static class LocalDbTextFile
{
    private const uint MbErrInvalidChars = 0x00000008;
    private const int ErrorInvalidParameter = 87;

    private static readonly Encoding Utf8WithPreamble =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
    private static readonly Encoding Utf8WithoutPreamble =
        new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    public static LocalDbTextDocument Read(
        string fileName,
        Encoding? encoding = null,
        Encoding? defaultEncoding = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);

        byte[] buffer;
        using (var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            long remaining = stream.Length - stream.Position;
            if (remaining < 0 || remaining > int.MaxValue)
                throw new IOException("The file length is outside Delphi's Integer range.");

            buffer = new byte[(int)remaining];
            // StringListHelper performs one Read call and decodes what it received.
            _ = stream.Read(buffer, 0, buffer.Length);
        }

        Encoding? selected = encoding;
        Encoding fallback = defaultEncoding ?? GetWindowsAnsiEncoding();
        int preambleLength = GetBufferEncoding(buffer, ref selected, fallback);
        Encoding actual = selected ?? fallback;
        string text = Decode(buffer, preambleLength, buffer.Length - preambleLength, actual);
        return new LocalDbTextDocument(actual, SplitText(text));
    }

    public static void Write(
        string fileName,
        IEnumerable<string> lines,
        Encoding? encoding = null,
        bool writeBom = true,
        bool trailingLineBreak = true,
        string lineBreak = "\r\n")
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(lineBreak);

        Encoding actual = encoding ?? GetWindowsAnsiEncoding();
        var text = new StringBuilder();
        foreach (string line in lines)
        {
            text.Append(line);
            text.Append(lineBreak);
        }

        if (!trailingLineBreak && text.Length >= lineBreak.Length)
            text.Length -= lineBreak.Length;

        // TStrings.SaveToFile creates/truncates the target before encoding its text.
        // FileCreate requests read/write access and no sharing.
        using var stream = new FileStream(
            fileName, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        byte[] payload = actual.GetBytes(text.ToString());
        if (writeBom)
        {
            byte[] preamble = actual.GetPreamble();
            if (preamble.Length > 0) stream.Write(preamble);
        }
        stream.Write(payload);
    }

    public static Encoding GetWindowsAnsiEncoding()
    {
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        if (codePage <= 0) return Encoding.Latin1;

        try
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            return Encoding.GetEncoding(codePage);
        }
        catch (ArgumentException)
        {
            return Encoding.Latin1;
        }
        catch (NotSupportedException)
        {
            return Encoding.Latin1;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    [DllImport("kernel32.dll", EntryPoint = "MultiByteToWideChar", ExactSpelling = true, SetLastError = true)]
    private static extern int MultiByteToWideChar(
        uint codePage,
        uint flags,
        IntPtr bytes,
        int byteCount,
        IntPtr chars,
        int charCount);

    private static int GetBufferEncoding(
        ReadOnlySpan<byte> buffer,
        ref Encoding? encoding,
        Encoding defaultEncoding)
    {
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

    private static bool HasPrefix(ReadOnlySpan<byte> buffer, ReadOnlySpan<byte> prefix) =>
        prefix.Length <= buffer.Length && buffer[..prefix.Length].SequenceEqual(prefix);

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
            for (int continuation = 1; continuation < length; continuation++)
            {
                if (bytes[index + continuation] is < 0x80 or > 0xbf) return false;
            }
            index += length;
        }

        return true;
    }

    private static string Decode(byte[] buffer, int offset, int count, Encoding encoding)
    {
        if (count == 0) return string.Empty;

        int codePage = encoding.CodePage;
        if (codePage == Encoding.Unicode.CodePage)
            return DecodeUtf16(buffer, offset, count, bigEndian: false);
        if (codePage == Encoding.BigEndianUnicode.CodePage)
            return DecodeUtf16(buffer, offset, count, bigEndian: true);
        if (codePage == Encoding.UTF8.CodePage)
            return Utf8WithoutPreamble.GetString(buffer, offset, count);
        if (OperatingSystem.IsWindows() && codePage > 0)
            return DecodeWindowsCodePage(buffer, offset, count, codePage, encoding);
        return encoding.GetString(buffer, offset, count);
    }

    private static string DecodeUtf16(byte[] buffer, int offset, int count, bool bigEndian)
    {
        int charCount = count / 2;
        if (charCount == 0)
            throw new DecoderFallbackException("The UTF-16 payload has no complete code unit.");

        char[] chars = new char[charCount];
        for (int index = 0; index < charCount; index++)
        {
            int byteIndex = offset + (index * 2);
            chars[index] = bigEndian
                ? (char)((buffer[byteIndex] << 8) | buffer[byteIndex + 1])
                : (char)(buffer[byteIndex] | (buffer[byteIndex + 1] << 8));
        }
        return new string(chars);
    }

    private static string DecodeWindowsCodePage(
        byte[] buffer,
        int offset,
        int count,
        int codePage,
        Encoding encoding)
    {
        GCHandle inputHandle = GCHandle.Alloc(buffer, GCHandleType.Pinned);
        try
        {
            IntPtr source = IntPtr.Add(inputHandle.AddrOfPinnedObject(), offset);
            int charCount = MultiByteToWideChar(
                (uint)codePage, 0, source, count, IntPtr.Zero, 0);
            if (charCount <= 0)
            {
                if (Marshal.GetLastPInvokeError() == ErrorInvalidParameter)
                    return encoding.GetString(buffer, offset, count);
                throw new DecoderFallbackException(
                    $"The byte sequence is invalid for {encoding.WebName}.");
            }

            char[] chars = new char[charCount];
            GCHandle outputHandle = GCHandle.Alloc(chars, GCHandleType.Pinned);
            try
            {
                int written = MultiByteToWideChar(
                    (uint)codePage,
                    0,
                    source,
                    count,
                    outputHandle.AddrOfPinnedObject(),
                    charCount);
                if (written <= 0)
                {
                    throw new DecoderFallbackException(
                        $"The byte sequence is invalid for {encoding.WebName}.");
                }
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

    private static IReadOnlyList<string> SplitText(string text)
    {
        var lines = new List<string>();
        int start = 0;
        for (int index = 0; index < text.Length; index++)
        {
            char value = text[index];
            if (value is not ('\r' or '\n')) continue;

            lines.Add(text[start..index]);
            if (value == '\r' && index + 1 < text.Length && text[index + 1] == '\n') index++;
            start = index + 1;
        }

        if (start < text.Length) lines.Add(text[start..]);
        return lines;
    }
}

/// <summary>Verbatim path concatenations used by LocalDB.pas.</summary>
public static class LocalDbPathConventions
{
    public const string GoodRecordDirectory = @".\Envir\Market_Saved\";
    public const string GoodPriceDirectory = @".\Envir\Market_Prices\";
    public const string UpgradeWeaponDirectory = @".\Envir\Market_Upg\";

    public static string GetGoodRecordPath(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return GoodRecordDirectory + file + ".sav";
    }

    public static string GetGoodPricePath(string file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return GoodPriceDirectory + file + ".prc";
    }

    public static string GetUpgradeWeaponPath(string npcName)
    {
        ArgumentNullException.ThrowIfNull(npcName);
        return UpgradeWeaponDirectory + npcName + ".upg";
    }
}

/// <summary>
/// Injected byte representation for records whose native layout belongs to the caller.
/// Implementations must fill the complete destination span in <see cref="Write"/>.
/// </summary>
public interface ILocalDbRecordCodec<T>
{
    int RecordSize { get; }
    void Write(T value, Span<byte> destination);
    T Read(ReadOnlySpan<byte> source);
}

/// <summary>Managed counterpart of ObjNpc.TItemPrice (Word, two padding bytes, Integer).</summary>
public readonly record struct LocalDbItemPrice(ushort Index, int Price);

/// <summary>Little-endian, 8-byte ObjNpc.TItemPrice layout.</summary>
public sealed class LocalDbItemPriceCodec : ILocalDbRecordCodec<LocalDbItemPrice>
{
    public int RecordSize => LocalDbMarketRecords.ItemPriceRecordSize;

    public void Write(LocalDbItemPrice value, Span<byte> destination)
    {
        if (destination.Length != RecordSize)
            throw new ArgumentException("TItemPrice requires exactly eight bytes.", nameof(destination));

        destination.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(destination, value.Index);
        BinaryPrimitives.WriteInt32LittleEndian(destination[4..], value.Price);
    }

    public LocalDbItemPrice Read(ReadOnlySpan<byte> source)
    {
        if (source.Length != RecordSize)
            throw new ArgumentException("TItemPrice requires exactly eight bytes.", nameof(source));

        return new LocalDbItemPrice(
            BinaryPrimitives.ReadUInt16LittleEndian(source),
            BinaryPrimitives.ReadInt32LittleEndian(source[4..]));
    }
}

/// <summary>
/// Source-compatible loading/saving for the three market record files. Existing
/// files are opened at offset zero without truncation and with share-deny-none,
/// matching FileOpen(fmOpenWrite or fmShareDenyNone). Direct writes intentionally
/// retain Delphi's non-transactional and non-atomic behavior.
/// </summary>
public static class LocalDbMarketRecords
{
    public const int GoodFileHeaderSize = 1012;
    public const int GoodFileHeaderReservedIntegerCount = 252;
    public const int ItemPriceRecordSize = 8;
    public const int UpgradeFileCountSize = 4;

    public static int SaveGoodRecord<T>(
        string file,
        IReadOnlyList<IReadOnlyList<T>> groups,
        ILocalDbRecordCodec<T> codec)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(codec);

        int recordSize = ValidateRecordSize(codec);
        int totalCount = 0;
        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            IReadOnlyList<T> group = groups[groupIndex] ??
                throw new ArgumentException("Goods groups cannot contain null.", nameof(groups));
            totalCount = unchecked(totalCount + group.Count);
        }

        using FileStream? stream = OpenForLegacyWrite(
            LocalDbPathConventions.GetGoodRecordPath(file));
        if (stream is null) return -1;

        byte[] header = new byte[GoodFileHeaderSize];
        BinaryPrimitives.WriteInt32LittleEndian(header, totalCount);
        stream.Write(header);

        byte[] buffer = new byte[recordSize];
        for (int groupIndex = 0; groupIndex < groups.Count; groupIndex++)
        {
            IReadOnlyList<T> group = groups[groupIndex];
            for (int itemIndex = 0; itemIndex < group.Count; itemIndex++)
                WriteRecord(stream, codec, buffer, group[itemIndex]);
        }

        return 1;
    }

    public static int SaveGoodPriceRecord<T>(
        string file,
        IReadOnlyList<T> items,
        ILocalDbRecordCodec<T> codec)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(codec);

        int recordSize = ValidateRecordSize(codec);
        using FileStream? stream = OpenForLegacyWrite(
            LocalDbPathConventions.GetGoodPricePath(file));
        if (stream is null) return -1;

        byte[] header = new byte[GoodFileHeaderSize];
        BinaryPrimitives.WriteInt32LittleEndian(header, items.Count);
        stream.Write(header);

        byte[] buffer = new byte[recordSize];
        for (int index = 0; index < items.Count; index++)
            WriteRecord(stream, codec, buffer, items[index]);

        return 1;
    }

    public static int SaveUpgradeWeaponRecord<T>(
        string npcName,
        IReadOnlyList<T> items,
        ILocalDbRecordCodec<T> codec)
    {
        ArgumentNullException.ThrowIfNull(npcName);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(codec);

        int recordSize = ValidateRecordSize(codec);
        using FileStream? stream = OpenForLegacyWrite(
            LocalDbPathConventions.GetUpgradeWeaponPath(npcName));
        if (stream is null) return -1;

        Span<byte> count = stackalloc byte[UpgradeFileCountSize];
        BinaryPrimitives.WriteInt32LittleEndian(count, items.Count);
        stream.Write(count);

        byte[] buffer = new byte[recordSize];
        for (int index = 0; index < items.Count; index++)
            WriteRecord(stream, codec, buffer, items[index]);

        return 1;
    }

    public static int LoadGoodRecord<T>(
        string file,
        IList<List<T>> destinationGroups,
        ILocalDbRecordCodec<T> codec,
        Func<T, ushort> itemIndexSelector)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(destinationGroups);
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(itemIndexSelector);

        int recordSize = ValidateRecordSize(codec);
        using FileStream? stream = OpenForLegacyRead(
            LocalDbPathConventions.GetGoodRecordPath(file));
        if (stream is null) return -1;

        byte[] header = new byte[GoodFileHeaderSize];
        if (!TryReadExactly(stream, header)) return -1;
        int itemCount = BinaryPrimitives.ReadInt32LittleEndian(header);

        byte[] buffer = new byte[recordSize];
        List<T>? currentGroup = null;
        for (long index = 0; index < itemCount; index++)
        {
            if (!TryReadExactly(stream, buffer)) break;

            T item = codec.Read(buffer);
            if (currentGroup is null)
            {
                currentGroup = [item];
            }
            else if (itemIndexSelector(currentGroup[0]) == itemIndexSelector(item))
            {
                currentGroup.Add(item);
            }
            else
            {
                destinationGroups.Add(currentGroup);
                currentGroup = [item];
            }
        }

        if (currentGroup is not null) destinationGroups.Add(currentGroup);
        return 1;
    }

    public static int LoadGoodPriceRecord<T>(
        string file,
        IList<T> destination,
        ILocalDbRecordCodec<T> codec)
    {
        ArgumentNullException.ThrowIfNull(file);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(codec);

        int recordSize = ValidateRecordSize(codec);
        using FileStream? stream = OpenForLegacyRead(
            LocalDbPathConventions.GetGoodPricePath(file));
        if (stream is null) return -1;

        byte[] header = new byte[GoodFileHeaderSize];
        if (!TryReadExactly(stream, header))
        {
            // LoadGoodPriceRecord assigns Result := 1 after its header check.
            return 1;
        }
        int itemCount = BinaryPrimitives.ReadInt32LittleEndian(header);

        byte[] buffer = new byte[recordSize];
        for (long index = 0; index < itemCount; index++)
        {
            if (!TryReadExactly(stream, buffer)) break;
            destination.Add(codec.Read(buffer));
        }

        return 1;
    }

    public static int LoadUpgradeWeaponRecord<T>(
        string npcName,
        IList<T> destination,
        ILocalDbRecordCodec<T> codec,
        Action<T>? onLoaded = null)
    {
        ArgumentNullException.ThrowIfNull(npcName);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(codec);

        int recordSize = ValidateRecordSize(codec);
        using FileStream? stream = OpenForLegacyRead(
            LocalDbPathConventions.GetUpgradeWeaponPath(npcName));
        if (stream is null) return -1;

        Span<byte> countBytes = stackalloc byte[UpgradeFileCountSize];
        if (!TryReadExactly(stream, countBytes)) return 1;
        int itemCount = BinaryPrimitives.ReadInt32LittleEndian(countBytes);

        byte[] buffer = new byte[recordSize];
        for (long index = 0; index < itemCount; index++)
        {
            if (!TryReadExactly(stream, buffer)) break;

            T item = codec.Read(buffer);
            onLoaded?.Invoke(item);
            destination.Add(item);
        }

        return 1;
    }

    private static int ValidateRecordSize<T>(ILocalDbRecordCodec<T> codec)
    {
        int recordSize = codec.RecordSize;
        if (recordSize <= 0)
            throw new InvalidOperationException("A record codec must have a positive record size.");
        return recordSize;
    }

    private static FileStream? OpenForLegacyWrite(string fileName)
    {
        try
        {
            if (File.Exists(fileName))
            {
                return new FileStream(
                    fileName, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
            }

            string? directory = Path.GetDirectoryName(fileName);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
                Directory.CreateDirectory(directory);
            // FileCreate requests GENERIC_READ | GENERIC_WRITE with no sharing.
            return new FileStream(
                fileName, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception exception) when (IsOpenFailure(exception))
        {
            return null;
        }
    }

    private static FileStream? OpenForLegacyRead(string fileName)
    {
        try
        {
            return new FileStream(
                fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (Exception exception) when (IsOpenFailure(exception))
        {
            return null;
        }
    }

    private static bool IsOpenFailure(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or ArgumentException or
            NotSupportedException or System.Security.SecurityException;

    private static void WriteRecord<T>(
        FileStream stream,
        ILocalDbRecordCodec<T> codec,
        byte[] buffer,
        T value)
    {
        Array.Clear(buffer);
        codec.Write(value, buffer);
        stream.Write(buffer);
    }

    private static bool TryReadExactly(Stream stream, Span<byte> destination)
    {
        int read = 0;
        while (read < destination.Length)
        {
            int current = stream.Read(destination[read..]);
            if (current == 0) return false;
            read += current;
        }
        return true;
    }
}

/// <summary>
/// Filename-change token from TFrmDB.GetScriptFileCRC. Delphi hashes the 16-byte
/// creation/last-write FILETIME pair with CheckCrc.Crc32; file contents are not read.
/// </summary>
public static class LocalDbScriptFile
{
    private const uint InitialSeed = 0xDBC66688;
    private static readonly uint[] CrcTable = BuildCrcTable();

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetFileTime(
        SafeFileHandle fileHandle,
        out FileTime creationTime,
        out FileTime lastAccessTime,
        out FileTime lastWriteTime);

    public static uint GetTimestampCrc(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (!File.Exists(fileName)) return 0;

        using var stream = new FileStream(
            fileName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);

        FileTime creationTime;
        FileTime lastWriteTime;
        if (OperatingSystem.IsWindows())
        {
            if (!GetFileTime(
                    stream.SafeFileHandle,
                    out creationTime,
                    out _,
                    out lastWriteTime))
            {
                return 0;
            }
        }
        else
        {
            ulong creation = unchecked((ulong)File.GetCreationTimeUtc(fileName).ToFileTimeUtc());
            ulong lastWrite = unchecked((ulong)File.GetLastWriteTimeUtc(fileName).ToFileTimeUtc());
            creationTime = new FileTime
            {
                LowDateTime = (uint)creation,
                HighDateTime = (uint)(creation >> 32)
            };
            lastWriteTime = new FileTime
            {
                LowDateTime = (uint)lastWrite,
                HighDateTime = (uint)(lastWrite >> 32)
            };
        }

        Span<byte> timestampBytes = stackalloc byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian(timestampBytes, creationTime.LowDateTime);
        BinaryPrimitives.WriteUInt32LittleEndian(timestampBytes[4..], creationTime.HighDateTime);
        BinaryPrimitives.WriteUInt32LittleEndian(timestampBytes[8..], lastWriteTime.LowDateTime);
        BinaryPrimitives.WriteUInt32LittleEndian(timestampBytes[12..], lastWriteTime.HighDateTime);
        return ComputeCrc32(timestampBytes);
    }

    private static uint ComputeCrc32(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return 0;

        uint crc = InitialSeed ^ 0xFFFFFFFFu;
        foreach (byte value in data)
            crc = CrcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            uint value = index;
            for (int bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0
                    ? 0xEDB88320u ^ (value >> 1)
                    : value >> 1;
            }
            table[index] = value;
        }
        return table;
    }
}

/// <summary>
/// Thread-safe state boundary for TNormNpc script CRC fields. The comparison logic
/// matches CheckScriptFileChanged: a missing main file is changed; call-file names
/// use Delphi SameText's ASCII-only folding; only existing call files are registered,
/// and deleting one after registration changes its current CRC to zero.
/// </summary>
public sealed class LocalDbScriptCache
{
    private sealed record CallFileEntry(string FileName, uint Crc);

    private readonly object _sync = new();
    private readonly List<CallFileEntry> _callFiles = [];
    private uint _mainCrc;

    public uint MainCrc
    {
        get
        {
            lock (_sync) return _mainCrc;
        }
    }

    public int CallFileCount
    {
        get
        {
            lock (_sync) return _callFiles.Count;
        }
    }

    public void ClearCallFiles()
    {
        lock (_sync) _callFiles.Clear();
    }

    public uint RememberMainFile(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        lock (_sync)
        {
            _mainCrc = LocalDbScriptFile.GetTimestampCrc(fileName);
            return _mainCrc;
        }
    }

    public bool EnsureCallFileRegistered(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        lock (_sync)
        {
            if (!File.Exists(fileName)) return false;
            if (FindCallFile(fileName) >= 0) return false;

            _callFiles.Add(new CallFileEntry(
                fileName, LocalDbScriptFile.GetTimestampCrc(fileName)));
            return true;
        }
    }

    public bool CheckScriptFileChanged(string mainFileName, bool stopRun = false)
    {
        ArgumentException.ThrowIfNullOrEmpty(mainFileName);
        if (stopRun) return false;

        lock (_sync)
        {
            if (!File.Exists(mainFileName)) return true;
            if (LocalDbScriptFile.GetTimestampCrc(mainFileName) != _mainCrc) return true;

            for (int index = 0; index < _callFiles.Count; index++)
            {
                CallFileEntry entry = _callFiles[index];
                if (LocalDbScriptFile.GetTimestampCrc(entry.FileName) != entry.Crc)
                    return true;
            }
            return false;
        }
    }

    private int FindCallFile(string fileName)
    {
        for (int index = 0; index < _callFiles.Count; index++)
        {
            if (LocalDbDelphiText.SameText(_callFiles[index].FileName, fileName))
            {
                return index;
            }
        }
        return -1;
    }
}

/// <summary>
/// Same-key serialization for managed file workflows. This is a managed hardening
/// boundary; LocalDB.pas serializes list access but does not own per-path file locks.
/// </summary>
public static class LocalDbKeyedLock
{
    internal sealed class Gate
    {
        public readonly SemaphoreSlim Semaphore = new(1, 1);
        public int Users;
    }

    private static readonly object SyncRoot = new();
    private static readonly Dictionary<string, Gate> Gates =
        new(StringComparer.OrdinalIgnoreCase);

    public static LocalDbLockHandle Acquire(
        string key,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrEmpty(key);

        Gate gate;
        lock (SyncRoot)
        {
            if (!Gates.TryGetValue(key, out gate!))
            {
                gate = new Gate();
                Gates.Add(key, gate);
            }
            gate.Users++;
        }

        try
        {
            gate.Semaphore.Wait(cancellationToken);
            return new LocalDbLockHandle(key, gate);
        }
        catch
        {
            Release(key, gate, acquired: false);
            throw;
        }
    }

    internal static void Release(string key, Gate gate, bool acquired)
    {
        if (acquired) gate.Semaphore.Release();

        lock (SyncRoot)
        {
            gate.Users--;
            if (gate.Users != 0) return;

            if (Gates.TryGetValue(key, out Gate? current) &&
                ReferenceEquals(current, gate))
            {
                Gates.Remove(key);
            }
            gate.Semaphore.Dispose();
        }
    }
}

/// <summary>Idempotent ownership handle returned by <see cref="LocalDbKeyedLock"/>.</summary>
public sealed class LocalDbLockHandle : IDisposable
{
    private readonly string _key;
    private LocalDbKeyedLock.Gate? _gate;

    internal LocalDbLockHandle(string key, LocalDbKeyedLock.Gate gate)
    {
        _key = key;
        _gate = gate;
    }

    public void Dispose()
    {
        LocalDbKeyedLock.Gate? gate = Interlocked.Exchange(ref _gate, null);
        if (gate is not null)
            LocalDbKeyedLock.Release(_key, gate, acquired: true);
    }
}

/// <summary>
/// Opt-in managed atomic writer. It creates the directory and a temporary file in
/// the destination directory, flushes the complete payload, then replaces/moves
/// the target. LocalDB.pas itself has no equivalent atomic or rollback behavior.
/// </summary>
public static class LocalDbAtomicFile
{
    public static void Write(string fileName, ReadOnlySpan<byte> content)
    {
        byte[] buffer = content.ToArray();
        Write(fileName, stream => stream.Write(buffer));
    }

    public static void Write(string fileName, Action<Stream> write)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        ArgumentNullException.ThrowIfNull(write);

        string fullPath = Path.GetFullPath(fileName);
        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory))
            throw new InvalidOperationException("The destination must have a directory.");

        using LocalDbLockHandle pathLock = LocalDbKeyedLock.Acquire(fullPath);
        Directory.CreateDirectory(directory);

        string tempPath = Path.Combine(
            directory,
            "." + Path.GetFileName(fullPath) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        string backupPath = tempPath + ".bak";
        try
        {
            using (var stream = new FileStream(
                tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                write(stream);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(fullPath))
            {
                try
                {
                    File.Replace(tempPath, fullPath, backupPath, ignoreMetadataErrors: true);
                }
                finally
                {
                    TryDelete(backupPath);
                }
            }
            else
            {
                File.Move(tempPath, fullPath);
            }
        }
        finally
        {
            TryDelete(tempPath);
            TryDelete(backupPath);
        }
    }

    private static void TryDelete(string fileName)
    {
        try
        {
            if (File.Exists(fileName)) File.Delete(fileName);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
