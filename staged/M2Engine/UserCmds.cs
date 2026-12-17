// C# port of GameOfGeeM2/M2Engine/UserCmds.pas.
// UserCmd.txt stores one command per line: command name, a tab, then a nonnegative
// script index. RecordCount intentionally mirrors the Delphi mutation counter,
// including duplicate Add calls, rather than silently reconciling the list.

using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>Connects stored command aliases to the server's NPC script runtime.</summary>
public interface IUserCommandRuntime
{
    void ResetScriptGotoCount(object playObject);
    void GotoLabel(object playObject, string label, bool flag);
}

public readonly record struct UserCommand(string Name, int Index);

/// <summary>
/// Command alias list persisted in UserCmd.txt. Name lookup follows Delphi
/// CompareText semantics (ordinal, ASCII-only case-insensitive); index lookup
/// is exact. Operations remove only the first match.
/// </summary>
public sealed class TUserCmds
{
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);
    private readonly List<UserCommand> _commands = [];
    private readonly string _environmentDirectory;
    private readonly IUserCommandRuntime? _runtime;
    private readonly Encoding _encoding;
    private int _recordCount;

    public TUserCmds(string environmentDirectory, IUserCommandRuntime? runtime = null, Encoding? legacyEncoding = null)
    {
        _environmentDirectory = environmentDirectory ?? throw new ArgumentNullException(nameof(environmentDirectory));
        _runtime = runtime;
        _encoding = legacyEncoding ?? GetSystemAnsiEncoding();
    }

    public int Count => _commands.Count;
    public int RecordCount => _recordCount;
    public IReadOnlyList<UserCommand> Commands => _commands;
    public string GetStrings(int index) => _commands[index].Name;
    public int GetObjects(int index) => _commands[index].Index;
    public string FilePath => Path.Combine(_environmentDirectory, "UserCmd.txt");

    /// <summary>
    /// Clears the current list, then replaces it only after the complete file
    /// has been read and decoded. Read and decoding failures propagate while
    /// the list remains empty, matching the temporary LoadList in Delphi.
    /// </summary>
    public void LoadFromFile() => LoadFromFile(FilePath);

    public void LoadFromFile(string fileName)
    {
        _recordCount = 0;
        _commands.Clear();
        if (!File.Exists(fileName)) return;

        byte[] bytes = File.ReadAllBytes(fileName);
        string content = DecodeStringsFile(bytes);
        List<UserCommand> parsed = ParseCommands(content);
        _commands.AddRange(parsed);
        _recordCount = parsed.Count;
    }

    public void SaveToFile() => SaveToFile(FilePath);

    public void SaveToFile(string fileName)
    {
        var text = new StringBuilder();
        foreach (UserCommand command in _commands)
        {
            text.Append(command.Name);
            text.Append('\t');
            text.Append(command.Index.ToString(CultureInfo.InvariantCulture));
            text.Append("\r\n");
        }

        using var stream = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        byte[] buffer = _encoding.GetBytes(text.ToString());
        byte[] preamble = _encoding.GetPreamble();
        if (preamble.Length != 0) stream.Write(preamble);
        stream.Write(buffer);
    }

    public int Get(string? command)
    {
        foreach (UserCommand item in _commands)
            if (NameEquals(command, item.Name)) return item.Index;
        return -1;
    }

    public bool Find(string? command) => _commands.Any(item => NameEquals(command, item.Name));
    public bool Find(int index) => _commands.Any(item => item.Index == index);

    /// <remarks>The Delphi implementation permits duplicate entries; the form checks uniqueness before Add.</remarks>
    public bool Add(string? command, int index)
    {
        _commands.Add(new UserCommand(command ?? string.Empty, index));
        _recordCount++;
        return true;
    }

    public bool Delete(string? command)
    {
        for (int i = 0; i < _commands.Count; i++)
        {
            if (!NameEquals(command, _commands[i].Name)) continue;
            _commands.RemoveAt(i);
            _recordCount--;
            return true;
        }
        return false;
    }

    public bool Delete(int index)
    {
        for (int i = 0; i < _commands.Count; i++)
        {
            if (_commands[i].Index != index) continue;
            _commands.RemoveAt(i);
            _recordCount--;
            return true;
        }
        return false;
    }

    /// <summary>Runs the script label for an already-resolved script index.</summary>
    public void GotoLable(object playObject, int index)
    {
        if (index < 0 || _runtime is null) return;
        ArgumentNullException.ThrowIfNull(playObject);
        _runtime.ResetScriptGotoCount(playObject);
        _runtime.GotoLabel(playObject, "@UserCmd" + index.ToString(CultureInfo.InvariantCulture), false);
    }

    /// <summary>Resolves a command name and runs its script label if runtime is available.</summary>
    public bool GotoLable(object playObject, string? command)
    {
        int index = Get(command);
        if (index < 0 || _runtime is null) return false;
        ArgumentNullException.ThrowIfNull(playObject);
        _runtime.ResetScriptGotoCount(playObject);
        _runtime.GotoLabel(playObject, "@UserCmd" + index.ToString(CultureInfo.InvariantCulture), false);
        return true;
    }

    public bool GotoLabel(object playObject, int index) => RunIndex(playObject, index);
    public bool GotoLabel(object playObject, string? command) => GotoLable(playObject, command);

    private bool RunIndex(object playObject, int index)
    {
        if (index < 0 || _runtime is null) return false;
        GotoLable(playObject, index);
        return true;
    }

    private static bool NameEquals(string? left, string? right) =>
        Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(left ?? string.Empty, right ?? string.Empty);

    private string DecodeStringsFile(byte[] bytes)
    {
        // TEncoding.GetBufferEncoding recognizes exactly UTF-8, UTF-16LE, and
        // UTF-16BE, in that order. UTF-32LE therefore matches the UTF-16LE BOM
        // first, and UTF-32BE falls through to the default encoding.
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
            return StrictUtf8.GetString(bytes, 3, bytes.Length - 3);
        if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
            return DecodeUtf16(bytes.AsSpan(2), bigEndian: false);
        if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
            return DecodeUtf16(bytes.AsSpan(2), bigEndian: true);
        return _encoding.GetString(bytes);
    }

    private static string DecodeUtf16(ReadOnlySpan<byte> bytes, bool bigEndian)
    {
        if (bytes.Length == 0) return string.Empty;

        int charCount = bytes.Length / 2;
        // TEncoding.GetString throws when ByteCount > 0 but GetCharCount is 0.
        // For odd lengths with at least one complete code unit, Delphi copies
        // only the complete code units and ignores the final byte.
        if (charCount == 0)
            throw new DecoderFallbackException("A UTF-16 byte sequence contained no complete code unit.");

        var chars = new char[charCount];
        for (int i = 0; i < charCount; i++)
        {
            byte first = bytes[i * 2];
            byte second = bytes[(i * 2) + 1];
            chars[i] = bigEndian
                ? (char)((first << 8) | second)
                : (char)(first | (second << 8));
        }
        return new string(chars);
    }

    private static List<UserCommand> ParseCommands(string content)
    {
        var parsed = new List<UserCommand>();
        int position = 0;
        while (position < content.Length)
        {
            int lineStart = position;
            while (position < content.Length && content[position] != '\r' && content[position] != '\n')
                position++;
            string line = content[lineStart..position];
            if (position < content.Length && content[position] == '\r') position++;
            if (position < content.Length && content[position] == '\n') position++;

            if (line.Length == 0 || line[0] == ';') continue;
            string rest = TakeField(line, out string command);
            _ = TakeField(rest, out string indexText);
            int index = ParseStrToIntDef(indexText, -1);
            if (command.Length == 0 || index < 0) continue;
            parsed.Add(new UserCommand(command, index));
        }
        return parsed;
    }

    private static string TakeField(string text, out string field)
    {
        field = text;
        bool started = false;
        int startIndex = 0;
        for (int i = 0; i < text.Length; i++)
        {
            if (IsSeparator(text[i]))
            {
                if (started)
                {
                    field = text[startIndex..i];
                    return text[(i + 1)..];
                }
            }
            else if (!started)
            {
                started = true;
                startIndex = i;
            }
        }

        // HUtil32 leaves an all-separator value in Dest when no token starts.
        if (startIndex > 0) field = text[startIndex..];
        return string.Empty;
    }

    private static bool IsSeparator(char value) => value is ' ' or '\t';

    private static int ParseStrToIntDef(string text, int fallback)
    {
        // Mirrors System._ValLong used by SysUtils.StrToIntDef, including its
        // 32-bit wrapping hexadecimal result, decimal overflow rejection, and
        // embedded-NUL terminator after at least one digit.
        ReadOnlySpan<char> value = text.AsSpan();
        int position = 0;
        bool negative = false;
        bool empty = true;
        int result = 0;

        while (position < value.Length && value[position] == ' ')
            position++;

        if (position < value.Length)
        {
            if (value[position] == '-')
            {
                negative = true;
                position++;
            }
            else if (value[position] == '+')
            {
                position++;
            }
        }

        bool hexadecimal = position < value.Length &&
            (((value[position] == '0') && position + 1 < value.Length &&
              (value[position + 1] is 'x' or 'X')) ||
             (value[position] is '$' or 'x' or 'X'));

        if (hexadecimal)
        {
            if (value[position] == '0') position++;
            position++;
            while (position < value.Length)
            {
                int digit = HexDigit(value[position]);
                if (digit < 0) break;
                if (result < 0 || result > (int.MaxValue >> 3)) break;
                result = unchecked((result << 4) + digit);
                position++;
                empty = false;
            }

            if (negative) result = unchecked(-result);
        }
        else
        {
            while (position < value.Length)
            {
                int digit = value[position] - '0';
                if ((uint)digit > 9) break;
                if (result < 0 || result > int.MaxValue / 10) break;
                result = unchecked((result * 10) + digit);
                position++;
                empty = false;
            }

            if (negative) result = unchecked(-result);
            if (result != 0 && negative != (result < 0)) position--;
        }

        bool terminated = position == value.Length || value[position] == '\0';
        if (empty || !terminated) return fallback;
        return result;
    }

    private static int HexDigit(char value)
    {
        if (value is >= '0' and <= '9') return value - '0';
        if (value is >= 'A' and <= 'F') return value - 'A' + 10;
        if (value is >= 'a' and <= 'f') return value - 'a' + 10;
        return -1;
    }

    private static Encoding GetSystemAnsiEncoding()
    {
        if (OperatingSystem.IsWindows())
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            int codePage = GetACP();
            try { return Encoding.GetEncoding(codePage); }
            catch (ArgumentException) { }
        }
        // Latin-1 is a deterministic fallback for non-Windows test hosts. A
        // caller with a known Delphi code page can pass its Encoding explicitly.
        return Encoding.Latin1;
    }

    [DllImport("kernel32.dll")]
    private static extern int GetACP();
}
