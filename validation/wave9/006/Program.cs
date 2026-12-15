using GameOfGeeM2.CSharp.MicroServer;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(ProtectFileManager.TryStrToInt("  $2A", out int hex) && hex == 42,
    "SysUtils.TryStrToInt accepts leading ordinary spaces and hexadecimal values");
Check(ProtectFileManager.TryStrToInt("0x2A", out int cHex) && cHex == 42
    && ProtectFileManager.TryStrToInt("x2B", out int bareXHex) && bareXHex == 43,
    "SysUtils.TryStrToInt accepts both 0x and bare x hexadecimal prefixes");
Check(ProtectFileManager.TryStrToInt("$80000000", out int signedMin) && signedMin == int.MinValue
    && ProtectFileManager.TryStrToInt("-$FFFFFFFF", out int negatedHex) && negatedHex == 1,
    "SysUtils.TryStrToInt preserves signed 32-bit hexadecimal conversion");
Check(!ProtectFileManager.TryStrToInt("$100000000", out _)
    && !ProtectFileManager.TryStrToInt("0$2A", out _),
    "SysUtils.TryStrToInt rejects hexadecimal overflow and the 0-dollar prefix");
Check(ProtectFileManager.TryStrToInt(" -12", out int signed) && signed == -12,
    "SysUtils.TryStrToInt accepts leading ordinary spaces");
Check(!ProtectFileManager.TryStrToInt("11 ", out _)
    && !ProtectFileManager.TryStrToInt("\t11", out _)
    && !ProtectFileManager.TryStrToInt("\u001F-12", out _)
    && !ProtectFileManager.TryStrToInt(" 11 ", out _),
    "SysUtils.TryStrToInt rejects trailing spaces and non-space control padding");
Check(!ProtectFileManager.TryStrToInt("\u00A011\u00A0", out _),
    "Delphi Trim does not remove non-breaking spaces");
Check(!ProtectFileManager.TryStrToInt("\u200311\u2003", out _),
    "Delphi Trim does not remove em spaces");
Check(!ProtectFileManager.TryStrToInt("\u00A0$2A", out _),
    "Unicode whitespace before a hexadecimal prefix remains invalid");

var ini = new MemoryIni();
ini.Values["setup"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["count"] = "1",
    ["file001"] = "images.dat"
};
ini.Values["file001"] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
{
    ["1"] = " 11",
    ["2"] = "\u00A022\u00A0",
    ["3"] = "$2A",
    ["4"] = "0x10",
    ["5"] = "x2B",
    ["6"] = "0$2A",
    ["7"] = "$FFFFFFFF",
    ["8"] = "$100000000",
    ["9"] = "11 ",
    ["10"] = "\t12"
};
var factory = new MemoryIniFactory(ini);
using var manager = new ProtectFileManager("C:\\Update", factory);
manager.Load();
Check(manager.Count == 1, "INI load creates the configured record");
Check(manager.Items(0).Indexes.SequenceEqual(new[] { -1, 11, 16, 42, 43 }),
    "production INI load parses Delphi hex forms and signed values, and rejects invalid padding");

Console.WriteLine("Wave9/006 SysUtils.TryStrToInt compatibility checks passed.");

sealed class MemoryIniFactory(MemoryIni ini) : IProtectFileIniFactory
{
    public bool FileExists(string path) => true;
    public IProtectFileIni Open(string path) => ini;
}

sealed class MemoryIni : IProtectFileIni
{
    public Dictionary<string, Dictionary<string, string>> Values { get; } = new(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<string> ReadSections() => Values.Keys.ToArray();
    public void EraseSection(string section) => Values.Remove(section);
    public int ReadInteger(string section, string key, int defaultValue) =>
        Values.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value)
        && int.TryParse(value, out int parsed) ? parsed : defaultValue;
    public string ReadString(string section, string key, string defaultValue) =>
        Values.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value) ? value : defaultValue;
    public IReadOnlyList<KeyValuePair<string, string>> ReadSectionValues(string section) =>
        Values.TryGetValue(section, out var values) ? values.ToArray() : Array.Empty<KeyValuePair<string, string>>();
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString());
    public void WriteString(string section, string key, string value)
    {
        if (!Values.TryGetValue(section, out var values))
            Values[section] = values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        values[key] = value;
    }
    public void Dispose() { }
}
