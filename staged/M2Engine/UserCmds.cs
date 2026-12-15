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
/// CompareText semantics (current-culture case-insensitive); index lookup is
/// exact. Operations remove only the first match.
/// </summary>
public sealed class TUserCmds
{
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

    /// <summary>Clears the current list and loads valid, non-comment records.</summary>
    public void LoadFromFile() => LoadFromFile(FilePath);

    public void LoadFromFile(string fileName)
    {
        _recordCount = 0;
        _commands.Clear();
        if (!File.Exists(fileName)) return;

        // Read with BOM detection while retaining the target machine's ANSI
        // code page for legacy files without a Unicode marker.
        using var reader = new StreamReader(fileName, _encoding, detectEncodingFromByteOrderMarks: true);
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0 || line[0] == ';') continue;
            string rest = TakeField(line, out string command);
            rest = TakeField(rest, out string indexText);
            int index = ParseStrToIntDef(indexText, -1);
            if (command.Length == 0 || index < 0) continue;

            _commands.Add(new UserCommand(command, index));
            _recordCount++;
        }
    }

    public void SaveToFile() => SaveToFile(FilePath);

    public void SaveToFile(string fileName)
    {
        string? directory = Path.GetDirectoryName(Path.GetFullPath(fileName));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        using var writer = new StreamWriter(fileName, append: false, _encoding);
        writer.NewLine = "\r\n";
        foreach (UserCommand command in _commands)
            writer.WriteLine(command.Name + "\t" + command.Index.ToString(CultureInfo.InvariantCulture));
    }

    public int Get(string command)
    {
        foreach (UserCommand item in _commands)
            if (NameEquals(command, item.Name)) return item.Index;
        return -1;
    }

    public bool Find(string command) => _commands.Any(item => NameEquals(command, item.Name));
    public bool Find(int index) => _commands.Any(item => item.Index == index);

    /// <remarks>The Delphi implementation permits duplicate entries; the form checks uniqueness before Add.</remarks>
    public bool Add(string command, int index)
    {
        _commands.Add(new UserCommand(command ?? throw new ArgumentNullException(nameof(command)), index));
        _recordCount++;
        return true;
    }

    public bool Delete(string command)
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
    public bool GotoLable(object playObject, string command)
    {
        int index = Get(command);
        if (index < 0 || _runtime is null) return false;
        ArgumentNullException.ThrowIfNull(playObject);
        _runtime.ResetScriptGotoCount(playObject);
        _runtime.GotoLabel(playObject, "@UserCmd" + index.ToString(CultureInfo.InvariantCulture), false);
        return true;
    }

    public bool GotoLabel(object playObject, int index) => RunIndex(playObject, index);
    public bool GotoLabel(object playObject, string command) => GotoLable(playObject, command);

    private bool RunIndex(object playObject, int index)
    {
        if (index < 0 || _runtime is null) return false;
        GotoLable(playObject, index);
        return true;
    }

    private static bool NameEquals(string left, string right) =>
        Wave9_083_GroupItemNameComparisonPolicy.NamesEqual(left, right);

    private static string TakeField(string text, out string field)
    {
        int start = 0;
        while (start < text.Length && IsSeparator(text[start])) start++;
        if (start == text.Length)
        {
            field = string.Empty;
            return string.Empty;
        }

        int end = start;
        while (end < text.Length && !IsSeparator(text[end])) end++;
        field = text[start..end];
        return end < text.Length ? text[(end + 1)..] : string.Empty;
    }

    private static bool IsSeparator(char value) => value is ' ' or '\t';

    private static int ParseStrToIntDef(string text, int fallback)
    {
        if (int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int value)) return value;
        // SysUtils.StrToInt accepts an optional sign before Delphi's $ hex prefix.
        int sign = 1;
        int prefix = 0;
        if (text.Length > 0 && text[0] is '+' or '-')
        {
            if (text[0] == '-') sign = -1;
            prefix = 1;
        }
        if (text.Length > prefix + 1 && text[prefix] == '$' &&
            int.TryParse(text.AsSpan(prefix + 1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
            return sign == 1 ? value : unchecked(-value);
        return fallback;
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
