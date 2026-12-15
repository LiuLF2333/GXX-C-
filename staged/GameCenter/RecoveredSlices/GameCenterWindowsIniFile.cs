using System.Runtime.InteropServices;
using System.Text;
using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>
/// Win32 profile-file adapter used by the GameCenter host.  Delphi's
/// <c>TIniFile</c> calls the Unicode profile APIs on Windows; keeping this
/// boundary explicit avoids accidentally routing Config.ini/BackConfig.txt
/// through a culture-dependent managed parser.
/// </summary>
public sealed class GameCenterWindowsIniFile : IGameCenterMainIni, IGShareIniReader, IGShareIniWriter, IGameCenterSectionKeyReader
{
    private readonly string _path;

    public GameCenterWindowsIniFile(string path)
    {
        _path = string.IsNullOrWhiteSpace(path)
            ? throw new ArgumentException("INI path is required.", nameof(path))
            : path;
    }

    public string Path => _path;

    public string ReadString(string section, string key, string defaultValue)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(defaultValue);
        var capacity = 256;
        while (capacity <= 32 * 1024)
        {
            var buffer = new StringBuilder(capacity);
            uint copied = GetPrivateProfileStringW(section, key, defaultValue, buffer,
                (uint)buffer.Capacity, _path);
            // A return equal to capacity-1 indicates truncation for a value.
            if (copied < (uint)buffer.Capacity - 1) return buffer.ToString();
            capacity *= 2;
        }
        return ReadStringFinal(section, key, defaultValue);
    }

    private string ReadStringFinal(string section, string key, string defaultValue)
    {
        var buffer = new StringBuilder(32 * 1024);
        GetPrivateProfileStringW(section, key, defaultValue, buffer,
            (uint)buffer.Capacity, _path);
        return buffer.ToString();
    }

    /// <summary>
    /// Reads an integer with Delphi <c>TIniFile.ReadInteger</c> semantics.
    /// The Win32 profile integer API only understands decimal text, while
    /// Delphi delegates to <c>StrToIntDef</c> and therefore also accepts
    /// signed values and <c>$</c>-prefixed hexadecimal values.
    /// </summary>
    public int ReadInteger(string section, string key, int defaultValue)
    {
        string raw = ReadString(section, key, string.Empty);
        return TryParseDelphiInteger(raw, out int value) ? value : defaultValue;
    }

    public bool ReadBool(string section, string key, bool defaultValue) =>
        ReadInteger(section, key, defaultValue ? 1 : 0) != 0;

    public IReadOnlyList<string> ReadSections()
    {
        var buffer = new char[256];
        while (buffer.Length <= 32 * 1024)
        {
            uint copied = GetPrivateProfileStringW(null, null, string.Empty,
                buffer, (uint)buffer.Length, _path);
            // Section enumeration is double-NUL terminated.  A copied length
            // below capacity-2 means the full list was returned.
            if (copied < (uint)buffer.Length - 2)
                return SplitMultiString(buffer, (int)copied);
            buffer = new char[buffer.Length * 2];
        }
        return SplitMultiString(buffer, buffer.Length);
    }

    public IReadOnlyList<string> ReadSectionKeys(string section)
    {
        ArgumentNullException.ThrowIfNull(section);
        var buffer = new char[256];
        while (buffer.Length <= 32 * 1024)
        {
            uint copied = GetPrivateProfileStringW(section, null, string.Empty,
                buffer, (uint)buffer.Length, _path);
            if (copied < (uint)buffer.Length - 2)
            {
                return SplitMultiString(buffer, (int)copied)
                    .Select(static entry =>
                    {
                        int separator = entry.IndexOf('=');
                        return separator < 0 ? entry : entry[..separator];
                    })
                    .ToArray();
            }
            buffer = new char[buffer.Length * 2];
        }

        return SplitMultiString(buffer, buffer.Length)
            .Select(static entry =>
            {
                int separator = entry.IndexOf('=');
                return separator < 0 ? entry : entry[..separator];
            })
            .ToArray();
    }

    private static IReadOnlyList<string> SplitMultiString(char[] buffer, int length)
    {
        var result = new List<string>();
        int start = 0;
        int end = Math.Min(length, buffer.Length);
        for (int i = 0; i < end; i++)
        {
            if (buffer[i] != '\0') continue;
            if (i == start) break;
            result.Add(new string(buffer, start, i - start));
            start = i + 1;
        }
        return result;
    }

    public void WriteString(string section, string key, string value)
    {
        ArgumentNullException.ThrowIfNull(section);
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        if (!WritePrivateProfileStringW(section, key, value, _path))
            throw new IOException($"Unable to write INI value '{section}/{key}'.");
    }

    public void WriteInteger(string section, string key, int value) =>
        WriteString(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public void WriteBool(string section, string key, bool value) =>
        WriteString(section, key, value ? "1" : "0");

    private static bool TryParseDelphiInteger(string? text, out int value)
    {
        value = 0;
        if (text is null) return false;

        int start = 0;
        int end = text.Length;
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
            if (token.IsEmpty) return false;
            if (!ulong.TryParse(token, NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out ulong hex)) return false;
            ulong limit = negative ? 2_147_483_648UL : int.MaxValue;
            if (hex > limit) return false;
            value = negative ? unchecked((int)-(long)hex) : (int)hex;
            return true;
        }

        if (!long.TryParse(token, NumberStyles.None,
                CultureInfo.InvariantCulture, out long magnitude)) return false;
        long signedDecimal = negative ? -magnitude : magnitude;
        if (signedDecimal < int.MinValue || signedDecimal > int.MaxValue) return false;
        value = (int)signedDecimal;
        return true;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileStringW", SetLastError = true)]
    private static extern uint GetPrivateProfileStringW(string? section, string? key,
        string? defaultValue, StringBuilder returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileStringW", SetLastError = true)]
    private static extern uint GetPrivateProfileStringW(string? section, string? key,
        string? defaultValue, [Out] char[] returnedString, uint size, string fileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetPrivateProfileIntW", SetLastError = true)]
    private static extern uint GetPrivateProfileIntW(string section, string key,
        uint defaultValue, string fileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "WritePrivateProfileStringW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WritePrivateProfileStringW(string section, string key,
        string? value, string fileName);
}
