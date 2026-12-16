using System.Globalization;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Ordinal-compatible replacement for Delphi TIntervalType.</summary>
public enum TDropIntervalType { Day = 0, Hour = 1, Minute = 2 }

/// <summary>Mutable projection of the Delphi TDropItemRule record.</summary>
public sealed class TDropItemRule
{
    private string _mapName = string.Empty;
    private Encoding? _mapNameEncoding;

    public string MapName
    {
        get => _mapName;
        set => _mapName = _mapNameEncoding is null
            ? value ?? string.Empty
            : RecoveredSlices.Wave9_073_DropLimitMapShortStringPolicy.Store(value, _mapNameEncoding);
    }
    public int ClearInterval { get; set; }
    public int DropInterval { get; set; }
    public TDropIntervalType IntervalType { get; set; }
    public int LimitCount { get; set; }
    public int DropedCount { get; set; }
    public int AllDropedCount { get; set; }
    public DateTime LastClearDate { get; set; }
    public DateTime LastDropTime { get; set; }

    public TDropItemRule Copy() => (TDropItemRule)MemberwiseClone();

    internal void UseMapNameEncoding(Encoding encoding)
    {
        _mapNameEncoding = encoding ?? throw new ArgumentNullException(nameof(encoding));
        MapName = _mapName;
    }
}

/// <summary>The source environment fields used by ItemDropLimit.pas.</summary>
public interface IDropLimitEnvironment
{
    string MapName { get; }
    string MainMapName { get; }
    bool IsMirror { get; }
    bool IsFb { get; }
}

/// <summary>INI boundary matching the FastIniFile calls made by the Delphi manager.</summary>
public interface IDropLimitIni : IDisposable
{
    IReadOnlyList<string> ReadSections();
    string ReadString(string section, string key, string defaultValue = "");
    bool ReadBoolean(string section, string key, bool defaultValue = false);
    void WriteString(string section, string key, string value);
    void WriteBoolean(string section, string key, bool value);
    void ClearSection(string section);
    void EraseSection(string section);
    void UpdateFile();
}

public interface IDropLimitRuntime
{
    bool DropLimitEnabled { get; }
    string ConfigDirectory { get; }
    string LogDirectory { get; }
    DateTime Now { get; }
    Encoding LegacyEncoding { get; }
    IDropLimitIni OpenIni(string path);
    void WriteLogError(string message);
}

/// <summary>
/// Per-item rule set. Rule changes are deliberately saved through the owner, which
/// retains the Delphi feature switch, tab-separated key format, and error swallowing.
/// </summary>
public sealed class TDropLimitItem
{
    private static readonly DateTime DelphiZeroDate = DateTime.FromOADate(0);
    private readonly TDropLimitManager _owner;
    private readonly List<TDropItemRule> _rules = new();

    internal TDropLimitItem(TDropLimitManager owner, string name)
    {
        _owner = owner;
        Name = name;
    }

    public string Name { get; }
    public bool IsChanged { get; set; }
    public bool IsRecordLog { get; set; }
    public int Count => _rules.Count;
    public IReadOnlyList<TDropItemRule> Rules => _rules;
    public TDropItemRule? this[int index] => (uint)index < (uint)_rules.Count ? _rules[index] : null;

    public void Clear() => _rules.Clear();

    public TDropItemRule Add(TDropItemRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var copy = rule.Copy();
        copy.UseMapNameEncoding(_owner.LegacyEncoding);
        _rules.Add(copy);
        return copy;
    }

    public bool Remove(TDropItemRule? rule)
    {
        if (rule is null || !_rules.Remove(rule)) return false;
        Save();
        return true;
    }

    public void Save() => _owner.SaveItem(this);

    public void Load()
    {
        if (!_owner.DropLimitEnabled) return;
        Clear();
        if (_owner.Ini is null) return;
        IsRecordLog = _owner.Ini.ReadBoolean(Name, "RecordLog", false);
        for (int i = 0; i <= 1000; i++)
        {
            string value = _owner.Ini.ReadString(Name, i.ToString(CultureInfo.InvariantCulture));
            if (value.Length == 0) break;
            string[] fields = SplitLegacyFields(value, 10);
            if (fields[0].Length == 0) continue;

            int ordinal = DropLimitIniFile.ParseDelphiInteger(fields[7], 0);
            Add(new TDropItemRule
            {
                MapName = fields[0],
                ClearInterval = DropLimitIniFile.ParseDelphiInteger(fields[1], 0),
                LimitCount = DropLimitIniFile.ParseDelphiInteger(fields[2], 0),
                DropedCount = DropLimitIniFile.ParseDelphiInteger(fields[3], 0),
                LastClearDate = DecodeDateTime(DropLimitIniFile.ParseDelphiInteger(fields[4], 0), DropLimitIniFile.ParseDelphiInteger(fields[5], 0)),
                DropInterval = DropLimitIniFile.ParseDelphiInteger(fields[6], 0),
                IntervalType = ordinal is >= 0 and <= 2 ? (TDropIntervalType)ordinal : TDropIntervalType.Day,
                AllDropedCount = DropLimitIniFile.ParseDelphiInteger(fields[8], 0),
                LastDropTime = ParseFloatDate(fields[9])
            });
        }
    }

    internal void SaveToIni(IDropLimitIni ini)
    {
        ini.ClearSection(Name);
        ini.WriteBoolean(Name, "RecordLog", IsRecordLog);
        for (int i = 0; i < _rules.Count; i++)
        {
            TDropItemRule rule = _rules[i];
            string value = string.Join('\t',
                rule.MapName,
                rule.ClearInterval.ToString(CultureInfo.InvariantCulture),
                rule.LimitCount.ToString(CultureInfo.InvariantCulture),
                rule.DropedCount.ToString(CultureInfo.InvariantCulture),
                EncodeDate(rule.LastClearDate).ToString(CultureInfo.InvariantCulture),
                EncodeTime(rule.LastClearDate).ToString(CultureInfo.InvariantCulture),
                rule.DropInterval.ToString(CultureInfo.InvariantCulture),
                ((int)rule.IntervalType).ToString(CultureInfo.InvariantCulture),
                rule.AllDropedCount.ToString(CultureInfo.InvariantCulture),
                EncodeFloatDate(rule.LastDropTime));
            ini.WriteString(Name, i.ToString(CultureInfo.InvariantCulture), value);
        }
    }

    private static string[] SplitLegacyFields(string input, int count)
    {
        // GetValidStr3_Ex skips leading separators on every iteration, so empty tab fields
        // collapse in the same way as the Delphi helper.
        var result = new string[count];
        string remaining = input;
        for (int i = 0; i < count - 1; i++)
        {
            int start = 0;
            while (start < remaining.Length && remaining[start] == '\t') start++;
            remaining = remaining[start..];
            int separator = remaining.IndexOf('\t');
            if (separator < 0)
            {
                result[i] = remaining;
                remaining = string.Empty;
            }
            else
            {
                result[i] = remaining[..separator];
                remaining = remaining[(separator + 1)..];
            }
        }
        int lastStart = 0;
        while (lastStart < remaining.Length && remaining[lastStart] == '\t') lastStart++;
        result[^1] = remaining[lastStart..];
        return result;
    }

    private static DateTime DecodeDateTime(int date, int time)
    {
        DateTime result = DelphiZeroDate;
        if (date > 10_000_000)
        {
            int year = date / 10_000;
            int month = (date - year * 10_000) / 100;
            int day = date % 100;
            if (year is >= 1 and <= 9999 && month is >= 1 and <= 12 && day is >= 1 and <= 31)
            {
                try { result = new DateTime(year, month, day); } catch (ArgumentOutOfRangeException) { }
            }
        }
        if (time > 0)
        {
            int hour = time / 10_000;
            int minute = (time - hour * 10_000) / 100;
            int second = time % 100;
            if (hour is >= 0 and <= 23 && minute is >= 0 and <= 59 && second is >= 0 and <= 59)
                result = result.Date.AddHours(hour).AddMinutes(minute).AddSeconds(second);
        }
        return result;
    }

    private static int EncodeDate(DateTime value) => value.Year * 10_000 + value.Month * 100 + value.Day;
    private static int EncodeTime(DateTime value) => value.Hour * 10_000 + value.Minute * 100 + value.Second;

    private static DateTime ParseFloatDate(string value)
    {
        if (double.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out double date))
        {
            try { return DateTime.FromOADate(date); } catch (ArgumentException) { }
        }
        return DelphiZeroDate;
    }

    private static string EncodeFloatDate(DateTime value) =>
        value.ToOADate().ToString("G", CultureInfo.CurrentCulture);
}

/// <summary>Thread-safe drop limiter and record-log writer.</summary>
public sealed class TDropLimitManager : IDisposable
{
    private readonly IDropLimitRuntime _runtime;
    private readonly object _gate = new();
    private readonly List<TDropLimitItem> _items = new();
    private readonly List<TDropLimitItem> _sorted = new();
    private IDropLimitIni? _ini;
    private bool _disposed;

    public TDropLimitManager(IDropLimitRuntime runtime)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        // Delphi creates the configured rule directory and log directory regardless of
        // whether the feature key currently disables rule enforcement.
        Directory.CreateDirectory(runtime.ConfigDirectory);
        if (!Directory.Exists(runtime.LogDirectory))
        {
            // The Delphi constructor uses Win32 CreateDirectory (one level), not ForceDirectories.
            try
            {
                string? parent = Path.GetDirectoryName(runtime.LogDirectory);
                // Directory.CreateDirectory creates every missing ancestor. Avoid that
                // behavior when the immediate parent is absent, as CreateDirectoryW does.
                if (string.IsNullOrEmpty(parent) || Directory.Exists(parent))
                    Directory.CreateDirectory(runtime.LogDirectory);
            }
            catch { }
        }
    }

    internal bool DropLimitEnabled => _runtime.DropLimitEnabled;
    internal Encoding LegacyEncoding => _runtime.LegacyEncoding;
    internal IDropLimitIni? Ini => _ini;
    public int Count { get { lock (_gate) return _items.Count; } }
    public TDropLimitItem? this[int index] { get { lock (_gate) return (uint)index < (uint)_items.Count ? _items[index] : null; } }

    public void Clear()
    {
        lock (_gate)
        {
            foreach (TDropLimitItem item in _items) item.Clear();
            _items.Clear();
            _sorted.Clear();
        }
    }

    public TDropLimitItem? AddItem(string itemName)
    {
        if (!DropLimitEnabled) return null;
        ArgumentNullException.ThrowIfNull(itemName);
        lock (_gate)
        {
            int index = FindInsertIndex(itemName, out bool found);
            if (found) return _sorted[index];
            var item = new TDropLimitItem(this, itemName);
            _items.Add(item);
            _sorted.Insert(index, item);
            return item;
        }
    }

    public bool Remove(TDropLimitItem? item)
    {
        if (!DropLimitEnabled || item is null) return false;
        lock (_gate)
        {
            if (!_items.Remove(item)) return false;
            _sorted.Remove(item);
            item.Clear();
            if (_ini is not null)
            {
                _ini.ClearSection(item.Name);
                _ini.EraseSection(item.Name);
                _ini.UpdateFile();
            }
            return true;
        }
    }

    public bool Search(string itemName, out int index)
    {
        lock (_gate)
        {
            index = FindInsertIndex(itemName, out bool found);
            return found;
        }
    }

    public bool CanDropItem(IDropLimitEnvironment? environment, string itemName)
    {
        if (environment is null) return true;
        string map = GetRuleMap(environment);
        lock (_gate)
        {
            if (!SearchUnsafe(itemName, out int index)) return true;
            TDropLimitItem item = _sorted[index];
            foreach (TDropItemRule rule in item.Rules)
            {
                if (Matches(rule, map) && rule.LimitCount <= rule.DropedCount) return false;
            }
            return true;
        }
    }

    public bool DropItem(IDropLimitEnvironment? environment, string itemName, string dropMonsterName,
        string itemCreateName, Point dropPoint)
    {
        if (!DropLimitEnabled) return true;
        if (environment is null) return true;

        string map = GetRuleMap(environment);
        TDropLimitItem? item;
        bool changed = false;
        lock (_gate)
        {
            if (!SearchUnsafe(itemName, out int index)) return true;
            item = _sorted[index];

            DateTime now = _runtime.Now;
            foreach (TDropItemRule? rule in item.Rules)
            {
                if (rule is null || !Matches(rule, map)) continue;
                if (rule.LimitCount <= rule.DropedCount) return false;
                // DateUtils.MinutesBetween is an absolute whole-minute difference.
                if (rule.DropInterval > 0 && Math.Abs((now - rule.LastDropTime).TotalMinutes) < rule.DropInterval)
                    return false;
            }

            foreach (TDropItemRule rule in item.Rules)
            {
                if (!Matches(rule, map)) continue;
                rule.LastDropTime = now;
                rule.DropedCount++;
                rule.AllDropedCount++;
                changed = true;
            }
            if (changed) SaveItem(item);
        }

        if (item.IsRecordLog && item.Count > 0) WriteRecordLog(item, environment, map, itemCreateName, dropMonsterName, dropPoint);
        return true;
    }

    public void LoadConfig()
    {
        if (!DropLimitEnabled) return;
        lock (_gate)
        {
            _ini?.Dispose();
            _ini = null;
            _ini = _runtime.OpenIni(Path.Combine(_runtime.ConfigDirectory, "DropLimitConfig.ini"));
            ClearUnsafe();
            foreach (string section in _ini.ReadSections())
            {
                TDropLimitItem? item = AddItemUnsafe(section);
                item?.Load();
            }
        }
    }

    internal void SaveItem(TDropLimitItem item)
    {
        if (!DropLimitEnabled || _ini is null) return;
        try
        {
            lock (_gate)
            {
                item.SaveToIni(_ini);
                _ini.UpdateFile();
            }
        }
        catch (Exception e) { _runtime.WriteLogError($"DropLimit.Save: {e.Message}"); }
    }

    private void WriteRecordLog(TDropLimitItem item, IDropLimitEnvironment env, string map,
        string itemCreateName, string dropMonsterName, Point point)
    {
        try
        {
            string path = Path.Combine(_runtime.LogDirectory, item.Name + ".txt");
            string displayMap = env.IsMirror ? map + "(Mirror)" : env.IsFb ? map + "(FB)" : map;
            string line = string.Join('\t', _runtime.Now.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture),
                itemCreateName, dropMonsterName, displayMap, point.X.ToString(CultureInfo.InvariantCulture),
                point.Y.ToString(CultureInfo.InvariantCulture)) + Environment.NewLine;
            File.AppendAllText(path, line, _runtime.LegacyEncoding);
        }
        catch (Exception e) { _runtime.WriteLogError($"DropLimit.Log: {e.Message}"); }
    }

    private static bool Matches(TDropItemRule rule, string map) =>
        rule.MapName == "*" || SameText(rule.MapName, map);

    // SysUtils.SameText in this Delphi RTL performs ordinal ASCII-only case folding.
    // OrdinalIgnoreCase in .NET also folds non-ASCII letters (for example É/é), which
    // changes which map-specific drop rules apply.
    private static bool SameText(string left, string right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            char a = left[i], b = right[i];
            if (a is >= 'a' and <= 'z') a = (char)(a - ('a' - 'A'));
            if (b is >= 'a' and <= 'z') b = (char)(b - ('a' - 'A'));
            if (a != b) return false;
        }
        return true;
    }

    private static string GetRuleMap(IDropLimitEnvironment env) => env.IsMirror || env.IsFb ? env.MainMapName : env.MapName;

    private int FindInsertIndex(string name, out bool found)
    {
        int lo = 0, hi = _sorted.Count - 1, result = _sorted.Count;
        found = false;
        while (lo <= hi)
        {
            int mid = (lo + hi) >> 1;
            int compare = StringComparer.OrdinalIgnoreCase.Compare(_sorted[mid].Name, name);
            if (compare < 0) lo = mid + 1;
            else
            {
                hi = mid - 1;
                result = mid;
                if (compare == 0) found = true;
            }
        }
        return found ? result : lo;
    }

    private bool SearchUnsafe(string name, out int index)
    {
        index = FindInsertIndex(name, out bool found);
        return found;
    }

    private TDropLimitItem? AddItemUnsafe(string name)
    {
        int index = FindInsertIndex(name, out bool found);
        if (found) return _sorted[index];
        var item = new TDropLimitItem(this, name);
        _items.Add(item);
        _sorted.Insert(index, item);
        return item;
    }

    private void ClearUnsafe()
    {
        foreach (TDropLimitItem item in _items) item.Clear();
        _items.Clear();
        _sorted.Clear();
    }

    public void Dispose()
    {
        if (_disposed) return;
        Clear();
        _ini?.Dispose();
        _ini = null;
        _disposed = true;
    }
}

/// <summary>Small file-backed INI adapter for hosts not using TFastIniFile.</summary>
public sealed class DropLimitIniFile : IDropLimitIni
{
    private readonly string _path;
    private readonly Encoding _encoding;
    private readonly Dictionary<string, Dictionary<string, string>> _sections = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _sectionOrder = new();

    public DropLimitIniFile(string path, Encoding? encoding = null)
    {
        _path = path;
        _encoding = encoding ?? CreateDefaultAnsiEncoding();
        Load();
    }

    public IReadOnlyList<string> ReadSections() => _sectionOrder.ToArray();
    public string ReadString(string section, string key, string defaultValue = "") =>
        _sections.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value)
            ? ReadFastIniValue(value)
            : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue = false)
    {
        int defaultInteger = defaultValue ? 1 : 0;
        string value = ReadString(section, key, defaultInteger.ToString(CultureInfo.InvariantCulture));
        return ParseDelphiInteger(value, defaultInteger) != 0;
    }
    public void WriteString(string section, string key, string value) => GetSection(section)[key] = value;
    public void WriteBoolean(string section, string key, bool value) => WriteString(section, key, value ? "1" : "0");
    public void ClearSection(string section)
    {
        if (_sections.TryGetValue(section, out var values)) values.Clear();
    }
    public void EraseSection(string section)
    {
        if (!_sections.Remove(section)) return;
        _sectionOrder.RemoveAll(existing => StringComparer.OrdinalIgnoreCase.Equals(existing, section));
    }

    public void UpdateFile()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path) ?? ".");
        var builder = new StringBuilder();
        foreach (var section in _sections)
        {
            builder.Append('[').Append(section.Key).AppendLine("]");
            foreach (var pair in section.Value) builder.Append(pair.Key).Append('=').AppendLine(pair.Value);
            builder.AppendLine();
        }
        File.WriteAllText(_path, builder.ToString(), _encoding);
    }

    private Dictionary<string, string> GetSection(string name)
    {
        if (!_sections.TryGetValue(name, out var values))
        {
            _sections[name] = values = new(StringComparer.OrdinalIgnoreCase);
            _sectionOrder.Add(name);
        }
        return values;
    }

    private static string ReadFastIniValue(string value)
    {
        int comment = FindFirstComment(value);
        if (comment >= 0)
            value = TrimDelphiWhitespace(value[..comment]);

        if (value.Length >= 2 && (value[0] is '\'' or '"') && value[0] == value[^1])
            value = value[1..^1];
        return value;
    }

    private static int FindFirstComment(string value)
    {
        bool inDoubleQuotes = false;
        for (int i = 0; i < value.Length; i++)
        {
            if (value[i] == '"')
                inDoubleQuotes = !inDoubleQuotes;
            else if (value[i] == ';' && !inDoubleQuotes)
                return i;
        }
        return -1;
    }

    internal static int ParseDelphiInteger(string value, int defaultValue)
    {
        ReadOnlySpan<char> numeric = value.AsSpan();
        int leadingSpaces = 0;
        while (leadingSpaces < numeric.Length && numeric[leadingSpaces] == ' ') leadingSpaces++;
        numeric = numeric[leadingSpaces..];
        if (numeric.IsEmpty) return defaultValue;

        int sign = 1;
        if (numeric[0] is '+' or '-')
        {
            if (numeric[0] == '-') sign = -1;
            numeric = numeric[1..];
        }
        if (numeric.IsEmpty) return defaultValue;

        if (numeric[0] == '$')
            numeric = numeric[1..];
        else if (numeric.Length >= 2 && numeric[0] == '0' && (numeric[1] is 'x' or 'X'))
            numeric = numeric[2..];
        else if (numeric[0] is 'x' or 'X')
            numeric = numeric[1..];
        else
        {
            string decimalValue = sign < 0 ? "-" + numeric.ToString() : numeric.ToString();
            return int.TryParse(decimalValue, NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out int result) ? result : defaultValue;
        }

        if (numeric.IsEmpty || !uint.TryParse(numeric, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out uint hex)) return defaultValue;
        int signedBits = unchecked((int)hex);
        return sign < 0 ? unchecked(-signedBits) : signedBits;
    }

    private static Encoding CreateDefaultAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Default;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(checked((int)GetACP()), EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    private void Load()
    {
        if (!File.Exists(_path)) return;
        string? current = null;
        foreach (string raw in File.ReadAllLines(_path, _encoding))
        {
            string line = TrimFastIniWhitespace(raw);
            if (line.Length == 0 || line[0] == ';') continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                current = TrimFastIniWhitespace(line[1..^1]);
                if (_sections.ContainsKey(current))
                {
                    _sections[current] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    _sectionOrder.Add(current);
                }
                else
                    GetSection(current);
                continue;
            }
            int equals = line.IndexOf('=');
            if (equals >= 0 && current is not null)
            {
                Dictionary<string, string> values = GetSection(current);
                values.TryAdd(TrimFastIniWhitespace(line[..equals]), TrimFastIniWhitespace(line[(equals + 1)..]));
            }
        }
    }

    // Common/FastIniFile parses line edges, section names, and INI name/value
    // edges using Win32 character comparisons against ASCII space. .NET Trim()
    // additionally removes Unicode separators such as NBSP and changes names.
    private static string TrimFastIniWhitespace(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] is >= '\u0001' and <= '\u0020') start++;
        while (end > start && value[end - 1] is >= '\u0001' and <= '\u0020') end--;
        return value[start..end];
    }

    private static string TrimDelphiWhitespace(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value[start..end];
    }

    public void Dispose() { }
}
