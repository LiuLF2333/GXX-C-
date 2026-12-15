using GameOfGeeM2.CSharp.GameCenter;

var ini = new ProbeIni(new Dictionary<(string, string), string>
{
    [("DataSaveDB", "DataSaveDBPort")] = "65536",
    [("RunGate", "Count")] = "-1",
    [("RunGate", "GatePort8")] = "9123",
    [("RunGate", "DBPort8")] = "28123",
});
var config = new GameCenterConfig { AllIpAddress = "10.20.30.40" };
config.LoadConfig(ini);
Check(config.DataSaveDbPort == 0, "Delphi Word cast wraps DataSaveDBPort");
Check(config.RunGates.All(g => !g.GetStart), "negative RunGate count disables every gate");
Check(config.RunGates[0].GatePort == 7200 && config.RunGates[0].DbPort == 27201, "missing first gate keys use Delphi defaults");
Check(config.RunGates[7].GatePort == 9123 && config.RunGates[7].DbPort == 28123, "eighth gate keys map to index seven");
Check(config.RunGates.All(g => g.GateAddress == "0.0.0.0"), "LoadConfig resets gate addresses");
Check(config.DbServerGateAddress == "10.20.30.40", "DB server gate address follows all-IP global");

var source = File.ReadAllText(FindPascalSource());
Check(source.Contains("g_RunGateInfo[7].nGatePort := g_IniConf.ReadInteger('RunGate', 'GatePort8'"), "Pascal GatePort8 source anchor");
Check(source.Contains("g_wDataSaveDBPort := g_IniConf.ReadInteger('DataSaveDB', 'DataSaveDBPort'"), "Pascal DataSaveDBPort source anchor");
Console.WriteLine("GShare Wave21 config checks passed.");

static string FindPascalSource()
{
    var directory = new DirectoryInfo(AppContext.BaseDirectory);
    while (directory is not null)
    {
        var candidate = Path.Combine(directory.FullName, "GameCenter", "GShare.pas");
        if (File.Exists(candidate)) return candidate;
        directory = directory.Parent;
    }
    throw new FileNotFoundException("GameCenter/GShare.pas");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ProbeIni(Dictionary<(string Section, string Key), string> values) : IGShareIniReader
{
    public string ReadString(string section, string key, string defaultValue) =>
        values.TryGetValue((section, key), out var value) ? value : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString(System.Globalization.CultureInfo.InvariantCulture)), out var value) ? value : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) =>
        bool.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
}
