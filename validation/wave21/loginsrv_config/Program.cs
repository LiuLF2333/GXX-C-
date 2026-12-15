using GameOfGeeM2.CSharp.LoginSrv;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

var store = new ProbeIni();
var loader = new LoginSrvConfigLoader();
loader.Initialize(@"C:\Games\Logsrv.ini", store);
Check(loader.IsInitialized && loader.ConfigPath == @"C:\Games\Logsrv.ini", "Initialize uses explicit path and owns store");
var config = new LSShare.TConfig();
loader.Load(config);
Check(config.sDBServer == "127.0.0.1" && config.nGatePort == 5500 && config.sServerName == "", "Delphi defaults loaded");
Check(config.boTestServer && config.boEnableMakingID && config.boEnableGetbackPassword && config.boUnLockAccount, "boolean defaults loaded");
Check(store.Writes.Contains(("Server", "DBServer", "127.0.0.1")), "missing string is persisted");
Check(store.Writes.Contains(("Server", "GatePort", "5500")), "missing integer is persisted");
Check(store.Writes.Contains(("Server", "TestServer", "True")), "missing bool uses Delphi WriteBool");

store.Values[("Server", "DBServer")] = "db.example";
store.Values[("Server", "GatePort")] = "6000";
store.Values[("Server", "TestServer")] = "0";
store.Values[("Server", "EnabledL2Password")] = "2";
loader.Load(config);
Check(config.sDBServer == "db.example" && config.nGatePort == 6000, "existing values retained");
Check(!config.boTestServer, "boolean integer 0 is false");
Check(config.boEnabledL2Password, "EnabledL2Password uses nonzero integer semantics");
// Keep the focused validator portable: the in-memory probe exercises the
// same ReadInteger contract used by the Windows profile implementation.
store.Values[("Server", "GatePort")] = "$15";
loader.Load(config);
Check(config.nGatePort == 0x15, "Delphi $ hexadecimal integer semantics");
loader.Uninitialize();
Check(!loader.IsInitialized && store.Disposed, "Uninitialize disposes store");
Console.WriteLine("LoginSrv config loader checks passed.");

sealed class ProbeIni : ILoginSrvIniStore
{
    public Dictionary<(string Section, string Key), string> Values { get; } = new();
    public List<(string Section, string Key, string Value)> Writes { get; } = new();
    public bool Disposed { get; private set; }
    public string ReadString(string section, string key, string defaultValue) => Values.TryGetValue((section, key), out var v) ? v : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue)
    {
        string raw = ReadString(section, key, "").Trim();
        if (raw.StartsWith("$", StringComparison.Ordinal) && int.TryParse(raw[1..], System.Globalization.NumberStyles.HexNumber, null, out var hex)) return hex;
        return int.TryParse(raw, out var v) ? v : defaultValue;
    }
    public void WriteString(string section, string key, string value) { Values[(section, key)] = value; Writes.Add((section, key, value)); }
    public void WriteInteger(string section, string key, int value) => WriteString(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public void WriteBool(string section, string key, bool value) => WriteString(section, key, value ? "True" : "False");
    public void Dispose() => Disposed = true;
}



