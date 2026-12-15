using System.Globalization;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Windows profile-API implementation for the GameCenter <c>TIniFile</c> boundary.
/// The Delphi unit uses <c>IniFiles.TIniFile</c>; on Windows that adapter delegates
/// string/integer persistence to the profile APIs. Calling the Unicode entry points
/// preserves Win32's legacy INI conversion rules without routing text through .NET's
/// UTF-8 default or the current thread culture.
/// </summary>
public sealed class GameCenterWindowsProfileIni : IGameCenterMainIni, IGShareIniReader, IGShareIniWriter, IGameCenterSectionKeyReader, IDisposable
{
    private const int InitialBufferSize = 512;
    private const int MaximumBufferSize = 32_768;
    private readonly string _fileName;
    private bool _disposed;

    public GameCenterWindowsProfileIni(string fileName)
    {
        ArgumentException.ThrowIfNullOrEmpty(fileName);
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("GameCenter TIniFile persistence requires Windows profile APIs.");
        _fileName = Path.GetFullPath(fileName);
    }

    public string ReadString(string section, string key, string defaultValue)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(defaultValue);

        int capacity = InitialBufferSize;
        while (true)
        {
            var buffer = new StringBuilder(capacity);
            uint copied = GetPrivateProfileStringW(section, key, defaultValue, buffer, (uint)capacity, _fileName);
            if (copied < capacity - 1 || capacity >= MaximumBufferSize)
                return buffer.ToString();
            capacity = Math.Min(capacity * 2, MaximumBufferSize);
        }
    }

    public int ReadInteger(string section, string key, int defaultValue)
    {
        ThrowIfDisposed();
        // TIniFile.ReadInteger delegates to StrToIntDef.  The profile API's
        // GetPrivateProfileIntW only accepts decimal text, so read the text
        // and preserve Delphi's signed/$-hex forms instead of silently
        // changing malformed values to a Win32 decimal parse.
        string raw = ReadString(section, key, string.Empty);
        return TryParseDelphiInteger(raw, out int value) ? value : defaultValue;
    }

    public bool ReadBool(string section, string key, bool defaultValue) =>
        ReadInteger(section, key, defaultValue ? 1 : 0) != 0;

    public IReadOnlyList<string> ReadSections()
    {
        ThrowIfDisposed();
        int capacity = InitialBufferSize;
        while (true)
        {
            var buffer = new StringBuilder(capacity);
            uint copied = GetPrivateProfileSectionNamesW(buffer, (uint)capacity, _fileName);
            if (copied < capacity - 2 || capacity >= MaximumBufferSize)
            {
                string multiString = buffer.ToString();
                return multiString.Split('\0', StringSplitOptions.RemoveEmptyEntries);
            }
            capacity = Math.Min(capacity * 2, MaximumBufferSize);
        }
    }

    public IReadOnlyList<string> ReadSectionKeys(string section)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(section);
        int capacity = InitialBufferSize;
        while (true)
        {
            var buffer = new StringBuilder(capacity);
            uint copied = GetPrivateProfileSectionW(section, buffer, (uint)capacity, _fileName);
            if (copied < capacity - 2 || capacity >= MaximumBufferSize)
            {
                return buffer.ToString().Split('\0', StringSplitOptions.RemoveEmptyEntries)
                    .Select(static pair => pair.IndexOf('=') >= 0 ? pair[..pair.IndexOf('=')] : pair)
                    .ToArray();
            }
            capacity = Math.Min(capacity * 2, MaximumBufferSize);
        }
    }

    public void WriteString(string section, string key, string value)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        if (!WritePrivateProfileStringW(section, key, value, _fileName))
            ThrowWriteError(section, key);
    }

    public void WriteInteger(string section, string key, int value) =>
        WriteString(section, key, value.ToString(CultureInfo.InvariantCulture));

    public void WriteBool(string section, string key, bool value) =>
        WriteString(section, key, value ? "1" : "0");

    private static bool TryParseDelphiInteger(string? text, out int value)
    {
        value = 0;
        if (text is null) return false;
        int start = 0, end = text.Length;
        while (start < end && text[start] <= '\u0020') start++;
        while (end > start && text[end - 1] <= '\u0020') end--;
        if (start == end) return false;
        ReadOnlySpan<char> token = text.AsSpan(start, end - start);
        bool negative = false;
        if (token[0] is '+' or '-')
        {
            negative = token[0] == '-';
            token = token[1..];
            if (token.IsEmpty) return false;
        }
        if (token[0] == '$')
        {
            token = token[1..];
            if (token.IsEmpty || !ulong.TryParse(token, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out ulong hex)) return false;
            long signed = negative ? -(long)hex : (long)hex;
            if (signed < int.MinValue || signed > int.MaxValue) return false;
            value = (int)signed;
            return true;
        }
        if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            return false;
        value = negative ? -parsed : parsed;
        return true;
    }

    /// <summary>Forces buffered profile-API writes to the backing INI file.</summary>
    public void Flush()
    {
        ThrowIfDisposed();
        // The profile API persists each WritePrivateProfileString call.  The
        // explicit NULL/NULL/NULL flush is best-effort and reports ERROR_FILE_NOT_FOUND
        // for a newly-created path on some Windows versions; that condition is not a
        // failed configuration write.
        if (!WritePrivateProfileStringW(null, null, null, _fileName) &&
            Marshal.GetLastWin32Error() != 2)
            ThrowWriteError("", "");
    }

    public void Dispose()
    {
        if (_disposed) return;
        Flush();
        _disposed = true;
    }

    private void ThrowWriteError(string section, string key)
    {
        int error = Marshal.GetLastWin32Error();
        throw new IOException($"Could not write [{section}] {key} to {_fileName}.",
            error == 0 ? null : new Win32Exception(error));
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileStringW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileStringW(string section, string key, string defaultValue,
        StringBuilder returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileSectionNamesW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileSectionNamesW(StringBuilder returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", EntryPoint = "GetPrivateProfileSectionW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetPrivateProfileSectionW(string section, StringBuilder returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", EntryPoint = "WritePrivateProfileStringW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileStringW(string? section, string? key, string? value, string fileName);
}
