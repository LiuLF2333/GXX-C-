using System.Collections;
using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>Optional file boundary for hosts that need native profile APIs or a virtual filesystem.</summary>
public interface IIniFileStorage
{
    bool Exists(string path);
    byte[] ReadAllBytes(string path);
    void WriteAllBytes(string path, ReadOnlySpan<byte> bytes);
}

public sealed class ManagedIniFileStorage : IIniFileStorage
{
    public bool Exists(string path) => File.Exists(path);
    public byte[] ReadAllBytes(string path) => File.ReadAllBytes(path);
    public void WriteAllBytes(string path, ReadOnlySpan<byte> bytes) => File.WriteAllBytes(path, bytes.ToArray());
}

public sealed class EIniFileExceptionEx : Exception
{
    public EIniFileExceptionEx(string message) : base(message) { }
    public EIniFileExceptionEx(string message, Exception innerException) : base(message, innerException) { }
}

/// <summary>
/// Managed counterpart of TCustomIniFileEx. Parsing and formatting use the current
/// culture to match Delphi's StrTo*/DateTo* RTL calls. String and section matching
/// follows the CaseSensitive setting on TMemIniFileEx.
/// </summary>
public abstract class TCustomIniFileEx : IDisposable
{
    protected TCustomIniFileEx(string fileName) => FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));

    public string FileName { get; protected set; }

    public virtual bool SectionExists(string section)
    {
        var names = new List<string>();
        ReadSection(section, names);
        return names.Count > 0;
    }

    public abstract string ReadString(string section, string ident, string defaultValue);
    public abstract void WriteString(string section, string ident, string value);
    public abstract void ReadSection(string section, IList<string> strings);
    public abstract void ReadSections(IList<string> strings);
    public abstract void ReadSectionValues(string section, IList<string> strings);
    public abstract void EraseSection(string section);
    public abstract void DeleteKey(string section, string ident);
    public abstract void UpdateFile();

    public virtual int ReadInteger(string section, string ident, int defaultValue)
    {
        string text = ReadString(section, ident, string.Empty);
        if (text.Length > 2 && text[0] == '0' && (text[1] is 'x' or 'X'))
            text = "$" + text[2..];
        return TryDelphiInteger(text, out int result) ? result : defaultValue;
    }

    public virtual void WriteInteger(string section, string ident, int value) =>
        WriteString(section, ident, value.ToString(CultureInfo.CurrentCulture));

    public virtual bool ReadBool(string section, string ident, bool defaultValue) =>
        ReadInteger(section, ident, defaultValue ? 1 : 0) != 0;

    public virtual void WriteBool(string section, string ident, bool value) =>
        WriteString(section, ident, value ? "1" : "0");

    public virtual double ReadFloat(string section, string ident, double defaultValue)
    {
        string text = ReadString(section, ident, string.Empty);
        return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double value)
            ? value : defaultValue;
    }

    public virtual void WriteFloat(string section, string ident, double value) =>
        WriteString(section, ident, value.ToString("G", CultureInfo.CurrentCulture));

    public virtual DateTime ReadDate(string section, string ident, DateTime defaultValue) =>
        ReadDateValue(section, ident, defaultValue, DateTimeStyles.AllowWhiteSpaces, dateOnly: true, timeOnly: false);

    public virtual DateTime ReadDateTime(string section, string ident, DateTime defaultValue) =>
        ReadDateValue(section, ident, defaultValue, DateTimeStyles.AllowWhiteSpaces, dateOnly: false, timeOnly: false);

    public virtual DateTime ReadTime(string section, string ident, DateTime defaultValue) =>
        ReadDateValue(section, ident, defaultValue, DateTimeStyles.AllowWhiteSpaces, dateOnly: false, timeOnly: true);

    public virtual void WriteDate(string section, string ident, DateTime value) =>
        WriteString(section, ident, value.ToString("d", CultureInfo.CurrentCulture));

    public virtual void WriteDateTime(string section, string ident, DateTime value) =>
        WriteString(section, ident, value.ToString("g", CultureInfo.CurrentCulture));

    public virtual void WriteTime(string section, string ident, DateTime value) =>
        WriteString(section, ident, value.ToString("t", CultureInfo.CurrentCulture));

    /// <summary>Reads pairs of hexadecimal characters from the configured value into a stream.</summary>
    public virtual int ReadBinaryStream(string section, string name, Stream value)
    {
        ArgumentNullException.ThrowIfNull(value);
        string text = ReadString(section, name, string.Empty);
        int byteCount = text.Length / 2;
        if (byteCount == 0) return 0;
        byte[] bytes = DecodeHex(text.AsSpan(0, byteCount * 2));
        if (value is MemoryStream memory)
        {
            long position = memory.Position;
            memory.SetLength(checked(memory.Length + bytes.Length));
            memory.Position = position;
            memory.Write(bytes);
            memory.Position = position;
        }
        else
        {
            value.Write(bytes);
        }
        return bytes.Length;
    }

    /// <summary>Writes the remaining bytes of a stream as upper-case hexadecimal text.</summary>
    public virtual void WriteBinaryStream(string section, string name, Stream value)
    {
        ArgumentNullException.ThrowIfNull(value);
        long position = value.Position;
        long remaining = Math.Max(0, value.Length - position);
        if (remaining > int.MaxValue / 2) throw new IOException("Binary INI value is too large.");
        byte[] bytes = new byte[(int)remaining];
        int read = 0;
        while (read < bytes.Length)
        {
            int count = value.Read(bytes, read, bytes.Length - read);
            if (count == 0) break;
            read += count;
        }
        if (read != bytes.Length) Array.Resize(ref bytes, read);
        if (value is MemoryStream) value.Position = position;
        WriteString(section, name, Convert.ToHexString(bytes));
    }

    public virtual bool ValueExists(string section, string ident)
    {
        var values = new List<string>();
        ReadSectionValues(section, values);
        foreach (string entry in values)
        {
            int p = entry.IndexOf('=');
            if (p >= 0 && string.Equals(entry[..p], ident, StringComparison.CurrentCultureIgnoreCase)) return true;
        }
        return false;
    }

    public virtual void Dispose() { }

    private DateTime ReadDateValue(string section, string ident, DateTime defaultValue,
        DateTimeStyles styles, bool dateOnly, bool timeOnly)
    {
        string text = ReadString(section, ident, string.Empty);
        if (text.Length == 0) return defaultValue;
        if (DateTime.TryParse(text, CultureInfo.CurrentCulture, styles, out DateTime value))
        {
            if (dateOnly) return value.Date;
            if (timeOnly) return new DateTime(1899, 12, 30).Add(value.TimeOfDay);
            return value;
        }
        return defaultValue;
    }

    private static bool TryDelphiInteger(string text, out int value)
    {
        text = text.Trim();
        bool negative = false;
        if (text.StartsWith("-", StringComparison.Ordinal)) { negative = true; text = text[1..]; }
        else if (text.StartsWith("+", StringComparison.Ordinal)) text = text[1..];
        if (text.StartsWith("$", StringComparison.Ordinal))
        {
            if (int.TryParse(text[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
            {
                if (negative) value = unchecked(-value);
                return true;
            }
            value = 0; return false;
        }
        if (int.TryParse((negative ? "-" : string.Empty) + text, NumberStyles.Integer,
                CultureInfo.CurrentCulture, out value)) return true;
        value = 0; return false;
    }

    private static byte[] DecodeHex(ReadOnlySpan<char> hex)
    {
        byte[] result = new byte[hex.Length / 2];
        for (int i = 0; i < result.Length; i++)
        {
            int hi = HexValue(hex[i * 2]);
            int lo = HexValue(hex[i * 2 + 1]);
            if (hi < 0 || lo < 0) throw new FormatException("Invalid hexadecimal INI stream value.");
            result[i] = (byte)((hi << 4) | lo);
        }
        return result;
    }

    private static int HexValue(char c) => c is >= '0' and <= '9' ? c - '0' :
        c is >= 'A' and <= 'F' ? c - 'A' + 10 : c is >= 'a' and <= 'f' ? c - 'a' + 10 : -1;
}

/// <summary>Chained-bucket string hash matching Delphi's rotate-left-by-two/XOR hash.</summary>
public sealed class TStringHashEx
{
    private sealed class Item(string key, int value, Item? next)
    {
        public string Key = key;
        public int Value = value;
        public Item? Next = next;
    }

    private readonly Item?[] _buckets;
    public TStringHashEx(uint size = 256)
    {
        if (size == 0 || size > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(size));
        _buckets = new Item?[(int)size];
    }

    public uint HashOf(string key)
    {
        uint result = 0;
        foreach (char ch in key) result = BitOperations.RotateLeft(result, 2) ^ ch;
        return result;
    }

    public void Add(string key, int value)
    {
        int bucket = (int)(HashOf(key) % (uint)_buckets.Length);
        _buckets[bucket] = new Item(key, value, _buckets[bucket]);
    }

    public bool Modify(string key, int value)
    {
        Item? item = Find(key);
        if (item is null) return false;
        item.Value = value; return true;
    }

    public int ValueOf(string key) => Find(key)?.Value ?? -1;

    public void Remove(string key)
    {
        int bucket = (int)(HashOf(key) % (uint)_buckets.Length);
        Item? previous = null;
        Item? current = _buckets[bucket];
        while (current is not null)
        {
            if (current.Key == key)
            {
                if (previous is null) _buckets[bucket] = current.Next;
                else previous.Next = current.Next;
                return;
            }
            previous = current; current = current.Next;
        }
    }

    public void Clear() => Array.Clear(_buckets);

    private Item? Find(string key)
    {
        int bucket = (int)(HashOf(key) % (uint)_buckets.Length);
        for (Item? item = _buckets[bucket]; item is not null; item = item.Next)
            if (item.Key == key) return item;
        return null;
    }
}

/// <summary>String list with lazily rebuilt value and name hashes, mirroring Delphi THashedStringList.</summary>
public sealed class THashedStringListEx : IList<string>
{
    private readonly List<string> _items = new();
    private TStringHashEx? _valueHash;
    private TStringHashEx? _nameHash;
    private bool _valueHashValid;
    private bool _nameHashValid;
    private bool _caseSensitive;

    public bool CaseSensitive
    {
        get => _caseSensitive;
        set { if (_caseSensitive != value) { _caseSensitive = value; Changed(); } }
    }
    public char NameValueSeparator { get; set; } = '=';
    public string this[int index] { get => _items[index]; set { _items[index] = value; Changed(); } }
    public int Count => _items.Count;
    public bool IsReadOnly => false;
    public void Add(string item) { _items.Add(item); Changed(); }
    public void Clear() { _items.Clear(); Changed(); }
    public bool Contains(string item) => IndexOf(item) >= 0;
    public void CopyTo(string[] array, int arrayIndex) => _items.CopyTo(array, arrayIndex);
    public IEnumerator<string> GetEnumerator() => _items.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    public int IndexOf(string item)
    {
        UpdateValueHash();
        return _valueHash!.ValueOf(Normalize(item));
    }
    public int IndexOfName(string name)
    {
        UpdateNameHash();
        return _nameHash!.ValueOf(Normalize(name));
    }
    public void Insert(int index, string item) { _items.Insert(index, item); Changed(); }
    public bool Remove(string item)
    {
        int index = IndexOf(item);
        if (index < 0) return false;
        RemoveAt(index); return true;
    }
    public void RemoveAt(int index) { _items.RemoveAt(index); Changed(); }
    public string GetName(int index)
    {
        string item = _items[index]; int p = item.IndexOf(NameValueSeparator);
        return p < 0 ? string.Empty : item[..p];
    }
    public string GetValue(int index)
    {
        string item = _items[index]; int p = item.IndexOf(NameValueSeparator);
        return p < 0 ? string.Empty : item[(p + 1)..];
    }
    public void Changed() { _valueHashValid = false; _nameHashValid = false; }
    private string Normalize(string s) => CaseSensitive ? s : s.ToUpper(CultureInfo.CurrentCulture);
    private void UpdateValueHash()
    {
        if (_valueHashValid) return;
        _valueHash ??= new TStringHashEx(); _valueHash.Clear();
        for (int i = 0; i < Count; i++) _valueHash.Add(Normalize(_items[i]), i);
        _valueHashValid = true;
    }
    private void UpdateNameHash()
    {
        if (_nameHashValid) return;
        _nameHash ??= new TStringHashEx(); _nameHash.Clear();
        for (int i = 0; i < Count; i++)
        {
            int p = _items[i].IndexOf(NameValueSeparator);
            if (p >= 0) _nameHash.Add(Normalize(_items[i][..p]), i);
        }
        _nameHashValid = true;
    }
}

/// <summary>
/// TMemIniFileEx keeps sections and entries in insertion order. Duplicate keys loaded
/// from files are retained; the hashed name list returns the most recently added matching
/// key because entries are prepended to each hash bucket, matching TStringHashEx.
/// </summary>
public class TMemIniFileEx : TCustomIniFileEx
{
    private sealed class Section(string name, THashedStringListEx values)
    {
        public string Name = name;
        public THashedStringListEx Values = values;
    }

    private readonly List<Section> _sections = new();
    private readonly IIniFileStorage _storage;
    public Encoding LegacyEncoding { get; set; }
    private bool _caseSensitive;
    public bool CaseSensitive
    {
        get => _caseSensitive;
        set
        {
            if (_caseSensitive == value) return;
            _caseSensitive = value;
            foreach (Section section in _sections) section.Values.CaseSensitive = value;
        }
    }

    public TMemIniFileEx(string fileName, IIniFileStorage? storage = null, Encoding? encoding = null)
        : base(fileName)
    {
        _storage = storage ?? new ManagedIniFileStorage();
        LegacyEncoding = encoding ?? GetDefaultLegacyEncoding();
        CaseSensitive = OperatingSystem.IsLinux();
        LoadValues();
    }

    private static Encoding GetDefaultLegacyEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    public void Clear()
    {
        foreach (Section s in _sections) s.Values.Clear();
        _sections.Clear();
    }

    public override void DeleteKey(string section, string ident)
    {
        Section? s = FindSection(section);
        if (s is null) return;
        int index = s.Values.IndexOfName(ident);
        if (index >= 0) s.Values.RemoveAt(index);
    }

    public override void EraseSection(string section)
    {
        int index = FindSectionIndex(section);
        if (index >= 0) _sections.RemoveAt(index);
    }

    public void GetStrings(IList<string> list)
    {
        foreach (Section section in _sections)
        {
            list.Add("[" + section.Name + "]");
            foreach (string value in section.Values) list.Add(value);
            list.Add(string.Empty);
        }
    }

    public override void ReadSection(string section, IList<string> strings)
    {
        strings.Clear();
        Section? value = FindSection(section);
        if (value is null) return;
        for (int i = 0; i < value.Values.Count; i++) strings.Add(value.Values.GetName(i));
    }

    public override void ReadSections(IList<string> strings)
    {
        strings.Clear();
        foreach (Section section in _sections) strings.Add(section.Name);
    }

    public override void ReadSectionValues(string section, IList<string> strings)
    {
        strings.Clear();
        Section? value = FindSection(section);
        if (value is null) return;
        foreach (string entry in value.Values) strings.Add(entry);
    }

    public override string ReadString(string section, string ident, string defaultValue)
    {
        Section? s = FindSection(section);
        if (s is null) return defaultValue;
        int index = s.Values.IndexOfName(ident);
        return index < 0 ? defaultValue : s.Values.GetValue(index);
    }

    public void Rename(string fileName, bool reload)
    {
        FileName = fileName ?? throw new ArgumentNullException(nameof(fileName));
        if (reload) LoadValues();
    }

    public void SetStrings(IEnumerable<string> list)
    {
        Clear();
        Section? current = null;
        foreach (string raw in list)
        {
            string line = DelphiTrim(raw);
            if (line.Length == 0 || line[0] == ';') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                string name = DelphiTrim(line[1..^1]);
                current = AddSection(name);
            }
            else if (current is not null)
            {
                int p = line.IndexOf('=');
                current.Values.Add(p > 0
                    ? DelphiTrim(line[..p]) + "=" + DelphiTrim(line[(p + 1)..])
                    : line);
            }
        }
    }

    // Delphi SysUtils.Trim removes edge UTF-16 code units through U+0020 only;
    // string.Trim() also removes Unicode separators such as U+00A0.
    private static string DelphiTrim(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return value.Substring(start, end - start + 1);
    }

    public override void UpdateFile()
    {
        var lines = new List<string>();
        GetStrings(lines);
        using var stream = new MemoryStream();
        using (var writer = new StreamWriter(stream, LegacyEncoding, 1024, leaveOpen: true))
        {
            foreach (string line in lines) writer.WriteLine(line);
        }
        _storage.WriteAllBytes(FileName, stream.ToArray());
    }

    public override void WriteString(string section, string ident, string value)
    {
        Section s = FindSection(section) ?? AddSection(section);
        string entry = ident + "=" + value;
        int index = s.Values.IndexOfName(ident);
        if (index >= 0) s.Values[index] = entry;
        else s.Values.Add(entry);
    }

    private void LoadValues()
    {
        if (FileName.Length == 0 || !_storage.Exists(FileName)) { Clear(); return; }
        byte[] bytes = _storage.ReadAllBytes(FileName);
        using var stream = new MemoryStream(bytes, writable: false);
        using var reader = new StreamReader(stream, LegacyEncoding, detectEncodingFromByteOrderMarks: true);
        var lines = new List<string>();
        string? line;
        while ((line = reader.ReadLine()) is not null) lines.Add(line);
        SetStrings(lines);
    }

    private Section AddSection(string name)
    {
        Section? found = FindSection(name);
        if (found is not null) return found;
        var values = new THashedStringListEx { CaseSensitive = CaseSensitive };
        var section = new Section(name, values);
        _sections.Add(section);
        return section;
    }

    private Section? FindSection(string name)
    {
        int index = FindSectionIndex(name);
        return index < 0 ? null : _sections[index];
    }

    private int FindSectionIndex(string name)
    {
        StringComparison comparison = CaseSensitive ? StringComparison.Ordinal : StringComparison.CurrentCultureIgnoreCase;
        for (int i = 0; i < _sections.Count; i++)
            if (string.Equals(_sections[i].Name, name, comparison)) return i;
        return -1;
    }
}

/// <summary>INI file whose Dispose mirrors TIniFileEx.Destroy by flushing the memory image.</summary>
public sealed class TIniFileEx : TMemIniFileEx
{
    private bool _disposed;
    public TIniFileEx(string fileName, IIniFileStorage? storage = null, Encoding? encoding = null)
        : base(fileName, storage, encoding) { }
    public override void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UpdateFile();
    }
}
