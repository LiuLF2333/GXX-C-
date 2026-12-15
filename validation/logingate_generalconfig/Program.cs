using System.Globalization;
using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException("FAILED: " + message);
}

var pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sources", "GeneralConfig.pas"));
var dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sources", "GeneralConfig.dfm"));
var candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "sources", "GeneralConfig.cs"));
Check(pas.Contains("if not m_Showed then", StringComparison.Ordinal) && pas.Contains("m_Showed := False", StringComparison.Ordinal), "Delphi guards config-bound edits while populating and switches index fields under a guard");
Check(dfm.Contains("MaxLength = 15", StringComparison.Ordinal) && dfm.Contains("MaxValue = 8", StringComparison.Ordinal) && dfm.Contains("MinValue = 1", StringComparison.Ordinal), "DFM caps address length and spin controls to source ranges");
Check(candidate.Contains("WinSock2.inet_addr(address) != WinSock2.INADDR_NONE", StringComparison.Ordinal) && candidate.Contains("HUtil32.Str_ToInt(DelphiTrim(ServerPortEditor.Text), -1)", StringComparison.Ordinal), "production edit handler uses inet_addr and Str_ToInt after Delphi Trim");

var ini = new MemoryIni();
using var config = new TConfigMgr(ini);
var initialGate = config.m_xGameGateList[1];
Check(initialGate.sServerAdress == "127.0.0.1" && initialGate.nServerPort == 5500 && initialGate.nGatePort == 7000, "LoginGate config supplies the initial gate defaults used by the form");
using var form = new GeneralConfigForm(config);

form.LogLevelTrackBar.Value = 4;
Check(config.m_nShowLogLevel == 4, "log-level handler writes even while m_Showed is false during form initialization");

config.m_szTitle = "Old";
config.m_nShowLogLevel = 3;
config.m_nGateCount = 2;
config.m_xGameGateList[1] = new TGameGateList("10.20.30.40", 5501, 7001);
config.m_xGameGateList[2] = new TGameGateList("10.20.30.41", 5502, 7002);
config.m_boCheckVersion = true;
config.m_sClientSoftVer = "2026-01";
form.LoadFromConfig();
Check(form.IsShowingConfiguration, "dialog turns source m_Showed guard on after loading fields");
Check(form.TitleEditor.Text == "Old" && form.GateCountEditor.Value == 2 && form.GateIndexEditor.Value == 1, "dialog loads title, gateway count, and first selected gateway");
Check(form.ServerAddressEditor.Text == "10.20.30.40" && form.ServerPortEditor.Text == "5501" && form.GatePortEditor.Text == "7001", "first gate fields load from the one-based array");
Check(form.CheckClientVersion.Checked && form.ClientVersionEditor.Text == "2026-01", "client-version fields load from config");
Check(form.ServerAddressEditor.MaxLength == 15 && form.ServerPortEditor.MaxLength == 5 && form.GatePortEditor.MaxLength == 5 && form.GateIndexEditor.Maximum == 8 && form.GateCountEditor.Maximum == 8, "managed editors retain DFM input limits");

form.GateIndexEditor.Value = 2;
Check(form.ServerAddressEditor.Text == "10.20.30.41" && form.ServerPortEditor.Text == "5502", "switching gateway displays its stored fields without changing them");
form.TitleEditor.Text = "New title";
Check(config.m_szTitle == "New title", "title edit mutates config immediately while the form is active");

form.ServerAddressEditor.Text = " 10.0.0.1 ";
Check(config.GetGate(2).sServerAdress == "10.0.0.1", "server address uses Delphi Trim before inet_addr and stores normalized value");
form.ServerAddressEditor.Text = "not-an-ip";
Check(config.GetGate(2).sServerAdress == "10.0.0.1", "invalid server address leaves the previous config value unchanged");
form.ServerAddressEditor.Text = "\u00A010.0.0.2\u00A0";
Check(config.GetGate(2).sServerAdress == "10.0.0.1", "NBSP is not stripped by Delphi Trim and makes the address invalid");
form.ServerPortEditor.Text = "65536";
Check(config.GetGate(2).nServerPort == 5502, "server port rejects 65536 without overwriting prior value");
form.ServerPortEditor.Text = "-5";
Check(config.GetGate(2).nServerPort == 5502, "server port rejects negative values");
form.ServerPortEditor.Text = " 5800 ";
Check(config.GetGate(2).nServerPort == 5800, "server port uses Delphi Str_ToInt after trimming controls/spaces");
form.ServerPortEditor.Text = "\u00A05802\u00A0";
Check(config.GetGate(2).nServerPort == 5800, "NBSP-wrapped port is rejected under Delphi Trim and Str_ToInt rules");
form.GatePortEditor.Text = "5801";
Check(config.GetGate(2).nGatePort == 5801, "gateway port updates immediately when valid");

form.GateCountEditor.Value = 1;
Check(config.m_nGateCount == 1 && form.GateIndexEditor.Value == 1, "reducing gateway count stores the new count and clamps selected index");
form.GateCountEditor.Value = 2;
Check(config.m_nGateCount == 2, "gateway count edit writes through immediately");
form.CheckClientVersion.Checked = false;
form.ClientVersionEditor.Text = "2027-05";
Check(!config.m_boCheckVersion && config.m_sClientSoftVer == "2027-05", "version checkbox/text mutate config immediately");

var previousLogLevel = config.m_nShowLogLevel;
form.LogLevelTrackBar.Value = previousLogLevel == 4 ? 5 : 4;
Check(config.m_nShowLogLevel == form.LogLevelTrackBar.Value && form.LogLevelCaption.Text.EndsWith(config.m_nShowLogLevel.ToString(CultureInfo.CurrentCulture), StringComparison.Ordinal), "log-level change is intentionally not guarded by m_Showed");

config.m_szTitle = "Persisted";
config.SaveConfig(0);
Check(ini.GetString("LoginGate", "Title") == "Persisted" && ini.GetInt("LoginGate", "Count") == 2, "SaveConfig(0) persists the general title and gateway count");
Check(ini.GetString("LoginGate", "ServerAddr2") == config.GetGate(2).sServerAdress, "SaveConfig(0) persists each numbered gate");
Check(ini.GetString("LoginGate", "ServerAddr") == config.GetGate(1).sServerAdress, "SaveConfig(0) keeps the legacy unnumbered alias for gate one");
Check(ini.GetString("LoginGate", "ClientSoftVer") == "2027-05" && ini.GetInt("LoginGate", "CheckClientSoft") == 0, "SaveConfig(0) persists version check and version string");

var untouched = ini.Writes.Count;
config.SaveConfig(2);
config.SaveConfig(99);
Check(ini.Writes.Count == untouched, "Delphi type 2 and unknown SaveConfig types are no-ops");

Console.WriteLine("LoginGate GeneralConfig compatibility checks passed.");

sealed class MemoryIni : ILoginGateIniFile
{
    private readonly Dictionary<(string Section, string Name), string> _values = new();
    public List<string> Writes { get; } = [];

    public string ReadString(string section, string ident, string defaultValue) =>
        _values.TryGetValue((section, ident), out string? value) ? value : defaultValue;

    public void WriteString(string section, string ident, string value)
    {
        _values[(section, ident)] = value;
        Writes.Add($"S:{section}:{ident}");
    }

    public int ReadInteger(string section, string ident, int defaultValue) =>
        _values.TryGetValue((section, ident), out string? value) && int.TryParse(value, out int parsed) ? parsed : defaultValue;

    public void WriteInteger(string section, string ident, int value)
    {
        _values[(section, ident)] = value.ToString(CultureInfo.InvariantCulture);
        Writes.Add($"I:{section}:{ident}");
    }

    public bool ReadBool(string section, string ident, bool defaultValue) =>
        _values.TryGetValue((section, ident), out string? value) ? value == "1" : defaultValue;

    public void WriteBool(string section, string ident, bool value)
    {
        _values[(section, ident)] = value ? "1" : "0";
        Writes.Add($"B:{section}:{ident}");
    }

    public double ReadFloat(string section, string ident, double defaultValue) =>
        _values.TryGetValue((section, ident), out string? value) && double.TryParse(value, CultureInfo.InvariantCulture, out double parsed) ? parsed : defaultValue;

    public void WriteFloat(string section, string ident, double value)
    {
        _values[(section, ident)] = value.ToString("R", CultureInfo.InvariantCulture);
        Writes.Add($"F:{section}:{ident}");
    }

    public string GetString(string section, string ident) => _values[(section, ident)];
    public int GetInt(string section, string ident) => int.Parse(_values[(section, ident)], CultureInfo.InvariantCulture);
    public void Dispose() { }
}
