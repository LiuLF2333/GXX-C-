using GameOfGeeM2.CSharp.GameCenter;

var config = new GameCenterConfig
{
    StopTimeout = 321,
    GameDirectory = @"X:\Mir\",
    UseSqliteDb = true,
    DataSaveDbPort = -1,
    RunGateCount = 6,
    RunGateDbPortMultiThread = 29999,
    DbServerDisableAutoGame = true,
    LoginGatePort = 8123,
    SelGatePort1 = 8124,
    LoginServerControlPort = 8125,
    LogServerPort = 8126
};
config.RunGates[7].GatePort = 9876;
var writer = new ProbeWriter();
GameCenterConfigPersistence.SaveCore(config, writer);
Expect(writer.Get("GameConf", "dwStopTimeOut") == "321", "stop timeout");
Expect(writer.Get("GameConf", "GameDirectory") == @"X:\Mir\", "game directory");
Expect(writer.Get("GameConf", "UseSqliteDB") == "1", "sqlite flag");
Expect(writer.Get("DataSaveDB", "DataSaveDBPort") == "65535", "Word port wrapping");
Expect(writer.Get("RunGate", "Count") == "6", "RunGate count");
Expect(writer.Get("RunGate", "GatePort8") == "9876", "eighth gate port");
Expect(writer.Get("RunGate", "DBPort_MulThread") == "29999", "multi-thread DB port");
Expect(writer.Get("DBServer", "DisableAutoGame") == "1", "DBServer disable-auto-game");
Expect(writer.Get("LoginGate", "GatePort") == "8123", "LoginGate port");
Expect(writer.Get("SelGate", "GatePort1") == "8124", "SelGate secondary port");
Expect(writer.Get("LoginServer", "ControlPort") == "8125", "LoginServer control port");
Expect(writer.Get("LogServer", "Port") == "8126", "LogServer port");

var pascal = File.ReadAllText(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "..", "GameCenter", "GMain.pas")));
Expect(pascal.Contains("WriteInteger('RunGate', 'GatePort8'", StringComparison.Ordinal), "Pascal GatePort8 anchor");
Expect(pascal.Contains("WriteBool('DBServer', 'DisableAutoGame'", StringComparison.Ordinal), "Pascal DisableAutoGame anchor");
Console.WriteLine("GShare persistence checks passed.");

static void Expect(bool condition, string name)
{
    if (!condition) throw new Exception("GShare persistence check failed: " + name);
}

sealed class ProbeWriter : IGShareIniWriter
{
    private readonly Dictionary<(string, string), string> _values = new();
    public void WriteString(string section, string key, string value) => _values[(section, key)] = value;
    public void WriteInteger(string section, string key, int value) => _values[(section, key)] = value.ToString(System.Globalization.CultureInfo.InvariantCulture);
    public void WriteBool(string section, string key, bool value) => _values[(section, key)] = value ? "1" : "0";
    public string? Get(string section, string key) => _values.TryGetValue((section, key), out var value) ? value : null;
}
