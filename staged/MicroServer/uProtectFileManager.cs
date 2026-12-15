using System.Globalization;
using System.Threading;

namespace GameOfGeeM2.CSharp.MicroServer;

/// <summary>INI operations required by the recovered ProtectFile.ini format.</summary>
public interface IProtectFileIni : IDisposable
{
    IReadOnlyList<string> ReadSections();
    void EraseSection(string section);
    int ReadInteger(string section, string key, int defaultValue);
    string ReadString(string section, string key, string defaultValue);
    IReadOnlyList<KeyValuePair<string, string>> ReadSectionValues(string section);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
}

public interface IProtectFileIniFactory
{
    bool FileExists(string path);
    IProtectFileIni Open(string path);
}

/// <summary>
/// A protected resource name and its sorted image/index numbers.
/// The source used a TList, whose indexes were sorted by integer value.
/// </summary>
public sealed class ProtectFile
{
    private readonly List<int> _indexes = new(200);

    public ProtectFile(string name) => Name = name ?? throw new ArgumentNullException(nameof(name));

    public string Name { get; }
    public int Count => _indexes.Count;
    public int Items(int index) => _indexes[index];
    public IReadOnlyList<int> Indexes => _indexes;

    /// <returns>true only when the value was inserted.</returns>
    public bool AddIndex(int value)
    {
        int position = FindIndexPosition(value, out bool found);
        if (found) return false;
        _indexes.Insert(position, value);
        return true;
    }

    public void DelIndex(int value)
    {
        int position = FindIndexPosition(value, out bool found);
        if (found) _indexes.RemoveAt(position);
    }

    public void ClearIndexes() => _indexes.Clear();

    private int FindIndexPosition(int value, out bool found)
    {
        int lo = 0, hi = _indexes.Count - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            // Delphi subtracts Integer values before checking the sign. Keep
            // unchecked Int32 wraparound for extreme values as in the source.
            int comparison = unchecked(_indexes[mid] - value);
            if (comparison == 0) { found = true; return mid; }
            if (comparison < 0) lo = mid + 1;
            else hi = mid - 1;
        }
        found = false;
        return lo;
    }
}

/// <summary>
/// C# port of the recovered TProtectFileManager. The list is kept in
/// case-insensitive name order and methods mirror the source's explicit Lock /
/// Unlock contract: callers that share it across threads must acquire the lock.
/// Persistence uses ProtectFile.ini and the setup/fileNNN plus fileNNN/index
/// sections documented by the original binary.
/// </summary>
public sealed class ProtectFileManager : IDisposable
{
    private readonly List<ProtectFile> _files = new();
    private readonly object _lock = new();
    private readonly IProtectFileIniFactory _iniFactory;
    private bool _disposed;

    public ProtectFileManager(string applicationDirectory, IProtectFileIniFactory iniFactory)
    {
        ArgumentNullException.ThrowIfNull(applicationDirectory);
        _iniFactory = iniFactory ?? throw new ArgumentNullException(nameof(iniFactory));
        IniFileName = Path.Combine(applicationDirectory, "ProtectFile.ini");
    }

    public string IniFileName { get; }

    public void Lock() { ThrowIfDisposed(); Monitor.Enter(_lock); }
    public void Unlock() { ThrowIfDisposed(); Monitor.Exit(_lock); }

    /// <summary>Returns a binary-search match or insertion position.</summary>
    public bool FindIndex(string name, out int index)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(name);
        int lo = 0, hi = _files.Count - 1;
        while (lo <= hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            int comparison = CultureInfo.CurrentCulture.CompareInfo.Compare(_files[mid].Name, name, CompareOptions.IgnoreCase);
            if (comparison == 0) { index = mid; return true; }
            if (comparison < 0) lo = mid + 1;
            else hi = mid - 1;
        }
        index = lo;
        return false;
    }

    /// <summary>Returns null for a case-insensitive duplicate.</summary>
    public ProtectFile? Add(string name)
    {
        ThrowIfDisposed();
        if (!FindIndex(name, out int index))
        {
            var file = new ProtectFile(name);
            _files.Insert(index, file);
            return file;
        }
        return null;
    }

    public void Clear()
    {
        ThrowIfDisposed();
        _files.Clear();
    }

    public void Remove(ProtectFile? file)
    {
        ThrowIfDisposed();
        if (file is not null && FindIndex(file.Name, out int index))
            _files.RemoveAt(index);
    }

    public int Count { get { ThrowIfDisposed(); return _files.Count; } }
    public ProtectFile Items(int index) { ThrowIfDisposed(); return _files[index]; }
    public void Method_73AE90() => Save();

    public void Save()
    {
        ThrowIfDisposed();
        using IProtectFileIni ini = _iniFactory.Open(IniFileName);
        // The Delphi implementation erases every existing section before
        // writing this manager's sections, including sections it does not own.
        foreach (string section in ini.ReadSections().ToArray()) ini.EraseSection(section);
        ini.WriteInteger("setup", "count", _files.Count);
        for (int i = 0; i < _files.Count; i++)
        {
            ProtectFile file = _files[i];
            string key = FileKey(i + 1);
            ini.WriteString("setup", key, file.Name);
            for (int j = 0; j < file.Count; j++)
                ini.WriteInteger(key, (j + 1).ToString(CultureInfo.InvariantCulture), file.Items(j));
        }
    }

    public void Load()
    {
        ThrowIfDisposed();
        if (!_iniFactory.FileExists(IniFileName)) return;
        using IProtectFileIni ini = _iniFactory.Open(IniFileName);
        _ = ini.ReadSections();
        Clear();
        int count = ini.ReadInteger("setup", "count", 0);
        for (int i = 0; i < count; i++)
        {
            string key = FileKey(i + 1);
            string name = ini.ReadString("setup", key, string.Empty);
            if (name.Length == 0) continue;
            ProtectFile? file = Add(name);
            if (file is null) continue;

            foreach (KeyValuePair<string, string> pair in ini.ReadSectionValues(key))
                if (TryStrToInt(pair.Value, out int index)) file.AddIndex(index);
        }
    }

    /// <summary>Delphi SysUtils.TryStrToInt-compatible decimal and hexadecimal parsing.</summary>
    public static bool TryStrToInt(string? text, out int value)
    {
        value = 0;
        if (text is null) return false;
        // Delphi accepts leading ordinary spaces, but rejects trailing spaces,
        // tabs and other control characters. Do not use Trim() here.
        ReadOnlySpan<char> input = text.AsSpan();
        while (!input.IsEmpty && input[0] == ' ') input = input[1..];
        if (input.IsEmpty) return false;

        bool negative = false;
        if (input[0] is '+' or '-')
        {
            negative = input[0] == '-';
            input = input[1..];
            if (input.IsEmpty || input[0] is '+' or '-') return false;
        }

        bool hexadecimal = false;
        if (input[0] == '$')
        {
            hexadecimal = true;
            input = input[1..];
        }
        else if (input.Length >= 2 && input[0] == '0' && input[1] is 'x' or 'X')
        {
            hexadecimal = true;
            input = input[2..];
        }
        else if (input[0] is 'x' or 'X')
        {
            hexadecimal = true;
            input = input[1..];
        }

        if (input.IsEmpty) return false;
        if (hexadecimal)
        {
            if (!uint.TryParse(input, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint raw))
                return false;
            int signed = unchecked((int)raw);
            value = negative ? unchecked(-signed) : signed;
            return true;
        }

        if (!uint.TryParse(input, NumberStyles.None, CultureInfo.InvariantCulture, out uint magnitude))
            return false;
        if (negative)
        {
            if (magnitude > 0x80000000u) return false;
            value = unchecked((int)-(long)magnitude);
        }
        else
        {
            if (magnitude > int.MaxValue) return false;
            value = (int)magnitude;
        }
        return true;
    }

    private static string FileKey(int number) => "file" + number.ToString("D3", CultureInfo.InvariantCulture);

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ProtectFileManager));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _files.Clear();
        _disposed = true;
    }
}

