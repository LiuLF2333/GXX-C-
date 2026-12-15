using System.Globalization;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var ini = new MemoryIni();
ini.Set("LoginGate", "Count", "0");
ini.Set("Method", "BlockIPMethod", "300");
using (var config = new TConfigMgr(ini))
{
    config.LoadConfig();
    Check(config.m_nGateCount == 1, "zero gate count falls back to one");
    Check((int)config.m_tBlockIPMethod == 300,
        "Delphi direct enum cast preserves values outside the current enum members");
    Check(config.GetGate(2).nGatePort == config.GetGate(1).nGatePort + 1,
        "remaining gate ports inherit the first gate with one-based offset");
}

var source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sources", "ConfigManager.pas"));
Check(source.Contains("m_tBlockIPMethod := TBlockIPMethod(ReadInteger", StringComparison.Ordinal),
    "validator is anchored to Delphi direct enum cast");
Console.WriteLine("LoginGate config boundary checks passed.");

sealed class MemoryIni : ILoginGateIniFile
{
    private readonly Dictionary<(string, string), string> values = new();
    private static (string, string) Key(string section, string ident) =>
        (section.ToUpperInvariant(), ident.ToUpperInvariant());
    public void Set(string section, string ident, string value) => values[Key(section, ident)] = value;
    public string ReadString(string section, string ident, string defaultValue) =>
        values.TryGetValue(Key(section, ident), out var value) ? value : defaultValue;
    public void WriteString(string section, string ident, string value) => values[Key(section, ident)] = value;
    public int ReadInteger(string section, string ident, int defaultValue) =>
        int.TryParse(ReadString(section, ident, ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : defaultValue;
    public void WriteInteger(string section, string ident, int value) => WriteString(section, ident, value.ToString(CultureInfo.InvariantCulture));
    public bool ReadBool(string section, string ident, bool defaultValue) => ReadInteger(section, ident, defaultValue ? 1 : 0) != 0;
    public void WriteBool(string section, string ident, bool value) => WriteInteger(section, ident, value ? 1 : 0);
    public double ReadFloat(string section, string ident, double defaultValue) => defaultValue;
    public void WriteFloat(string section, string ident, double value) { }
    public void Dispose() { }
}
