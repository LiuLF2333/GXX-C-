using System.Collections;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// C# port of Common/MemoryIniFiles.pas. This deliberately keeps the source's
/// line parser (TrimLeft only, first '=' split, duplicate keys retained on load),
/// key/section lookup case rules, insertion ordering, comment pseudo-sections,
/// and typed conversion behavior. Legacy file bytes are caller-configurable.
/// </summary>
public sealed class TQuickSortList : IReadOnlyList<string>
{
    private readonly List<Entry> _entries = new();
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.SupportsRecursion);

    private sealed record Entry(string Text, object? Value);

    private bool _caseSensitive;
    private bool _sorted;
    public Action? OnChange { get; set; }
    public bool CaseSensitive { get => _caseSensitive; set => _caseSensitive = value; }
    public bool Sorted { get => _sorted; set { _sorted = value; if (value) SortString(0, _entries.Count - 1); } }
    public int Count => _entries.Count;
    public string this[int index] => _entries[index].Text;
    public object? GetObject(int index) => _entries[index].Value;
    public IReadOnlyList<string> Strings => _entries.Select(x => x.Text).ToArray();
    public IReadOnlyList<object?> Objects => _entries.Select(x => x.Value).ToArray();

    public IEnumerator<string> GetEnumerator() => _entries.Select(x => x.Text).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void Lock() => _lock.EnterWriteLock();
    public void UnLock() { if (_lock.IsWriteLockHeld) _lock.ExitWriteLock(); }

    public int GetIndex(string value)
    {
        if (_entries.Count == 0) return -1;
        if (_entries.Count == 1) return Compare(value, _entries[0].Text, Sorted) == 0 ? 0 : -1;
        int low = 0, high = _entries.Count - 1;
        while (true)
        {
            if (high - low == 1)
            {
                if (Compare(value, _entries[high].Text, Sorted) == 0) return high;
                if (Compare(value, _entries[low].Text, Sorted) == 0) return low;
                return -1;
            }
            int mid = (high - low) / 2 + low;
            int cmp = Compare(value, _entries[mid].Text, Sorted);
            if (cmp > 0) low = mid;
            else if (cmp < 0) high = mid;
            else return mid;
        }
    }

    public bool AddRecord(string value, object? data)
    {
        if (_entries.Count == 0) { _entries.Add(new Entry(value, data)); OnChange?.Invoke(); return true; }
        bool caseSensitive = Sorted && CaseSensitive;
        int cmp(int i) => Compare(value, _entries[i].Text, caseSensitive);
        if (_entries.Count == 1)
        {
            int c = cmp(0);
            if (c == 0) return false;
            if (c > 0) _entries.Add(new Entry(value, data)); else _entries.Insert(0, new Entry(value, data));
            OnChange?.Invoke();
            return true;
        }

        int low = 0, high = _entries.Count - 1;
        while (true)
        {
            if (high - low == 1)
            {
                int ch = cmp(high);
                if (ch > 0) { _entries.Insert(high + 1, new Entry(value, data)); OnChange?.Invoke(); return true; }
                int cl = cmp(low);
                if (cl > 0) { _entries.Insert(low + 1, new Entry(value, data)); OnChange?.Invoke(); return true; }
                if (cl < 0) { _entries.Insert(low, new Entry(value, data)); OnChange?.Invoke(); return true; }
                return false;
            }
            int mid = (high - low) / 2 + low;
            int c = cmp(mid);
            if (c > 0) low = mid;
            else if (c < 0) high = mid;
            else return false;
        }
    }

    public void AddLoaded(string value, object? data = null) { _entries.Add(new Entry(value, data)); OnChange?.Invoke(); }
    public void Clear() { if (_entries.Count == 0) return; _entries.Clear(); OnChange?.Invoke(); }
    public void SortString(int min, int max)
    {
        if (_entries.Count == 0 || max < min || min < 0 || max >= _entries.Count) return;
        QuickSort(min, max);
    }

    private void QuickSort(int left, int right)
    {
        int i = left, j = right;
        string pivot = _entries[(left + right) >> 1].Text;
        while (i <= j)
        {
            while (Compare(_entries[i].Text, pivot, false) < 0) i++;
            while (Compare(_entries[j].Text, pivot, false) > 0) j--;
            if (i <= j) { (_entries[i], _entries[j]) = (_entries[j], _entries[i]); i++; j--; }
        }
        if (left < j) QuickSort(left, j);
        if (i < right) QuickSort(i, right);
    }

    private static int Compare(string a, string b, bool sensitive) =>
        string.Compare(a, b, sensitive ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase);
}

public sealed class TIniValueList : IReadOnlyList<string>
{
    private readonly List<Entry> _items = new();
    private readonly Action? _changed;
    private sealed record Entry(string Name, string Value, object? Data);

    internal TIniValueList(Action? changed = null) => _changed = changed;
    public int Count => _items.Count;
    public string this[int index] { get => _items[index].Value; set { var e = _items[index]; _items[index] = e with { Value = value }; _changed?.Invoke(); } }
    public string GetName(int index) => _items[index].Name;
    public object? GetObject(int index) => _items[index].Data;
    public string NameValue(int index) => _items[index].Name + "=" + _items[index].Value;
    public IReadOnlyList<string> Names => _items.Select(x => x.Name).ToArray();
    public IEnumerator<string> GetEnumerator() => _items.Select(x => x.Value).GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    // TIniValueList.GetIndex in Pascal uses CompareStr, not CompareText.
    public int GetIndex(string name)
    {
        for (int i = 0; i < _items.Count; i++)
            if (string.Equals(name, _items[i].Name, StringComparison.Ordinal)) return i;
        return -1;
    }

    public bool AddRecord(string name, string value, object? data = null)
    {
        // TValueList.AddRecord performs case-insensitive duplicate comparison when
        // Sorted=false; it reports false for duplicates and does not replace value.
        int duplicate = _items.FindIndex(e => string.Equals(name, e.Name, StringComparison.OrdinalIgnoreCase));
        if (duplicate >= 0) return false;
        _items.Add(new Entry(name, value, data));
        _changed?.Invoke();
        return true;
    }

    public void AddLoaded(string name, string value, object? data = null)
    {
        _items.Add(new Entry(name, value, data));
        _changed?.Invoke();
    }

    public void AddStrings(TIniValueList other)
    {
        foreach (var e in other._items) AddLoaded(e.Name, e.Value, e.Data);
    }

    internal IEnumerable<(string Name, string Value)> Entries => _items.Select(e => (e.Name, e.Value));
}

public sealed class TMemoryIniFile : IDisposable
{
    private bool _loadOK;
    private bool _changed;

    public TQuickSortList Sections { get; } = new();
    public bool LoadOK => _loadOK;
    public bool Changed => _changed;
    public Encoding LegacyEncoding { get; set; } = GetDefaultLegacyEncoding();
    public Action<TMemoryIniFile>? OnChange { get; set; }

    public TMemoryIniFile() { Sections.OnChange = SignalChanged; }
    public TMemoryIniFile(IEnumerable<string> lines) { Sections.OnChange = SignalChanged; Parse(lines); }
    public TMemoryIniFile(string text) { Sections.OnChange = SignalChanged; Parse(SplitLines(text)); }
    public TMemoryIniFile(byte[] data, Encoding? encoding = null)
    {
        Sections.OnChange = SignalChanged;
        if (encoding is not null) LegacyEncoding = encoding;
        Parse(SplitLines(DecodeText(data, LegacyEncoding)));
    }

    private static Encoding GetDefaultLegacyEncoding()
    {
        try
        {
            // Delphi's default string/file encoding follows the active ANSI code
            // page. .NET Core does not expose legacy code pages unless registered.
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            int codePage = OperatingSystem.IsWindows()
                ? checked((int)GetACP())
                : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
                DecoderFallback.ReplacementFallback);
        }
        catch { return Encoding.Latin1; }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private static string DecodeText(byte[] data, Encoding fallbackEncoding)
    {
        // TStringList.LoadFromFile strips a recognized Unicode BOM. Match that
        // behavior for byte[] input while retaining the configured legacy encoding
        // for files without a BOM.
        if (data.AsSpan().StartsWith(new byte[] { 0x00, 0x00, 0xFE, 0xFF }))
            return new UTF32Encoding(bigEndian: true, byteOrderMark: false).GetString(data, 4, data.Length - 4);
        if (data.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }))
            return new UTF32Encoding(bigEndian: false, byteOrderMark: false).GetString(data, 4, data.Length - 4);
        if (data.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }))
            return Encoding.UTF8.GetString(data, 3, data.Length - 3);
        if (data.AsSpan().StartsWith(new byte[] { 0xFE, 0xFF }))
            return new UnicodeEncoding(bigEndian: true, byteOrderMark: false).GetString(data, 2, data.Length - 2);
        if (data.AsSpan().StartsWith(new byte[] { 0xFF, 0xFE }))
            return new UnicodeEncoding(bigEndian: false, byteOrderMark: false).GetString(data, 2, data.Length - 2);
        return fallbackEncoding.GetString(data);
    }

    private static IEnumerable<string> SplitLines(string text)
    {
        if (text.Length == 0) return Array.Empty<string>();
        string normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        string[] lines = normalized.Split('\n');
        if (normalized.EndsWith('\n')) Array.Resize(ref lines, lines.Length - 1);
        return lines;
    }

    private void SignalChanged()
    {
        _changed = true;
        OnChange?.Invoke(this);
    }

    private void Parse(IEnumerable<string> lines)
    {
        TIniValueList? current = null;
        foreach (string original in lines)
        {
            string line = original.TrimStart(); // Delphi TrimLeft only.
            int close = line.IndexOf(']');
            if (line.Length > 0 && line[0] == '[' && close >= 0)
            {
                current = new TIniValueList(SignalChanged);
                string section = line.Substring(1, close - 1);
                Sections.AddLoaded(section, current);
                continue;
            }

            if (current is not null && line.Length > 0)
            {
                int equals = line.IndexOf('=');
                if (equals >= 0)
                    current.AddLoaded(line[..equals], line[(equals + 1)..]);
            }
        }
        Sections.SortString(0, Sections.Count - 1);
        _loadOK = true;
    }

    private TIniValueList? GetSectionValues(int index) => Sections.GetObject(index) as TIniValueList;
    private TIniValueList? GetSectionValues(string section) { int ix = Sections.GetIndex(section); return ix >= 0 ? GetSectionValues(ix) : null; }

    public void LoadFromFile(string fileName)
    {
        _changed = false;
        Sections.Clear(); _loadOK = false;
        string text;
        try { text = DecodeText(File.ReadAllBytes(fileName), LegacyEncoding); }
        catch { text = string.Empty; }
        Parse(SplitLines(text));
    }

    public void SaveToList(IList<string> saveList)
    {
        _changed = false;
        for (int i = 0; i < Sections.Count; i++)
        {
            string section = Sections[i];
            if (section.Length > 0 && section[0] != ';')
            {
                saveList.Add("[" + section + "]");
                if (GetSectionValues(i) is { } values)
                    foreach (var (name, value) in values.Entries) saveList.Add(name + "=" + value);
            }
            else saveList.Add(section);
        }
    }

    public void SaveToFile(string fileName)
    {
        var lines = new List<string>();
        SaveToList(lines);
        try { File.WriteAllText(fileName, string.Join(Environment.NewLine, lines) + (lines.Count > 0 ? Environment.NewLine : string.Empty), LegacyEncoding); }
        catch { /* source swallows SaveToFile I/O failures */ }
    }

    public void ReadSection(string section, IList<string> strings)
    {
        var values = GetSectionValues(section);
        if (values is not null) foreach (string value in values) strings.Add(value);
    }

    public string ReadString(string section, string ident, string @default = "")
    {
        var values = GetSectionValues(section);
        int index = values?.GetIndex(ident) ?? -1;
        return index >= 0 ? values![index] : @default;
    }

    public void WriteString(string section, string ident, string value)
    {
        _changed = true;
        var values = GetSectionValues(section);
        if (values is null)
        {
            values = new TIniValueList(SignalChanged);
            if (!Sections.AddRecord(section, values)) return;
        }
        int index = values.GetIndex(ident);
        if (index >= 0) values[index] = value;
        else values.AddRecord(ident, value);
    }

    public string ReadString(int section, string ident, string @default) => section >= 0 && section < Sections.Count && GetSectionValues(section) is { } values && values.GetIndex(ident) is int ix && ix >= 0 ? values[ix] : @default;

    public int ReadInteger(string section, string ident, int @default)
    {
        string value = ReadString(section, ident, "");
        if (value.Length > 2 && value[0] == '0' && (value[1] is 'x' or 'X')) value = "$" + value[2..];
        if (value.StartsWith('$')) return int.TryParse(value[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex) ? hex : @default;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var n) ? n : @default;
    }
    public void WriteInteger(string section, string ident, int value) => WriteString(section, ident, value.ToString(CultureInfo.InvariantCulture));
    public bool ReadBool(string section, string ident, bool @default) => ReadInteger(section, ident, @default ? 1 : 0) != 0;
    public void WriteBool(string section, string ident, bool value) => WriteString(section, ident, value ? "1" : "0");

    public int ReadInteger(int section, string ident, int @default) => ParseInt(ReadString(section, ident, @default.ToString(CultureInfo.InvariantCulture)), @default);
    public void WriteInteger(int section, string ident, int value) => WriteString(section, ident, value.ToString(CultureInfo.InvariantCulture));
    public bool ReadBool(int section, string ident, bool @default) => ReadInteger(section, ident, @default ? 1 : 0) != 0;
    public void WriteBool(int section, string ident, bool value) => WriteString(section, ident, value ? "1" : "0");
    public void WriteString(int section, string ident, string value)
    {
        if (section < 0 || section >= Sections.Count || GetSectionValues(section) is not { } values) return;
        int index = values.GetIndex(ident);
        if (index >= 0) values[index] = value; else values.AddRecord(ident, value);
    }

    private static int ParseInt(string value, int @default)
    {
        if (value.Length > 2 && value[0] == '0' && (value[1] is 'x' or 'X')) value = "$" + value[2..];
        if (value.StartsWith('$')) return int.TryParse(value[1..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var h) ? h : @default;
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out var n) ? n : @default;
    }

    private T ReadTyped<T>(string section, string key, T @default, Func<string, T> parse)
    {
        string text = ReadString(section, key, "");
        if (text.Length == 0) return @default;
        try { return parse(text); } catch (FormatException) { return @default; } catch (ArgumentException) { return @default; }
    }
    private T ReadTyped<T>(int section, string key, T @default, Func<string, T> parse)
    {
        string text = ReadString(section, key, "");
        if (text.Length == 0) return @default;
        try { return parse(text); } catch (FormatException) { return @default; } catch (ArgumentException) { return @default; }
    }
    public DateTime ReadDate(string section, string name, DateTime @default) => ReadTyped(section, name, @default, s => DateTime.Parse(s, CultureInfo.CurrentCulture).Date);
    public DateTime ReadDateTime(string section, string name, DateTime @default) => ReadTyped(section, name, @default, s => DateTime.Parse(s, CultureInfo.CurrentCulture));
    public double ReadFloat(string section, string name, double @default) => ReadTyped(section, name, @default, s => double.Parse(s, CultureInfo.CurrentCulture));
    public DateTime ReadTime(string section, string name, DateTime @default) => ReadTyped(section, name, @default, s => new DateTime(1899, 12, 30).Add(DateTime.Parse(s, CultureInfo.CurrentCulture).TimeOfDay));
    public DateTime ReadDate(int section, string name, DateTime @default) => ReadTyped(section, name, @default, s => DateTime.Parse(s, CultureInfo.CurrentCulture).Date);
    public DateTime ReadDateTime(int section, string name, DateTime @default) => ReadTyped(section, name, @default, s => DateTime.Parse(s, CultureInfo.CurrentCulture));
    public double ReadFloat(int section, string name, double @default) => ReadTyped(section, name, @default, s => double.Parse(s, CultureInfo.CurrentCulture));
    public DateTime ReadTime(int section, string name, DateTime @default) => ReadTyped(section, name, @default, s => new DateTime(1899, 12, 30).Add(DateTime.Parse(s, CultureInfo.CurrentCulture).TimeOfDay));

    public void Dispose() { Sections.Clear(); }
}
