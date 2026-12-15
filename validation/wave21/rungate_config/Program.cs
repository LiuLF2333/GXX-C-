using GameOfGeeM2.CSharp.RunGateNewIocp2.RecoveredSlices;

sealed class MemoryIni : IRunGateCoreConfigIni
{
    readonly Dictionary<(string, string), string> values = new();
    public string ReadString(string s, string k, string d) => values.TryGetValue((s, k), out var v) ? v : d;
    public int ReadInteger(string s, string k, int d) => int.TryParse(ReadString(s, k, d.ToString()), out var v) ? v : d;
    public bool ReadBool(string s, string k, bool d) => bool.TryParse(ReadString(s, k, d ? "True" : "False"), out var v) ? v : d;
    public void WriteString(string s, string k, string v) => values[(s, k)] = v;
    public void WriteInteger(string s, string k, int v) => values[(s, k)] = v.ToString();
    public void WriteBool(string s, string k, bool v) => values[(s, k)] = v ? "True" : "False";
}

static class Program
{
    static void Main()
    {
        var ini = new MemoryIni();
        ini.WriteString("GameGate", "Server1", "10.0.0.9");
        ini.WriteInteger("GameGate", "ServerPort", 7000);
        ini.WriteInteger("GameGate", "GatePort", -1); // Delphi casts the INI integer to Word unchecked
        ini.WriteInteger("GameGate", "DBPort", 65537);
        ini.WriteInteger("GameGate", "ShowLogLevel", 99); // Delphi clamps to item count
        ini.WriteString("GameGate", "ClientPassWord", string.Empty); // Delphi restores BmM2
        ini.WriteInteger("GameGate", "CheckM2ServerTimeOut", 2); // spin range 60..600
        ini.WriteInteger("GameGate", "ClientSendBlockSize", 12); // retain default
        var defaults = new RunGateCoreConfig { Title = "RunGate", ShowLogLevel = 3, GatePort = 7200, CheckServerTimeoutSeconds = 300, ClientSendBlockSize = 5 };
        var loaded = RunGateCoreConfigPolicy.Load(ini, defaults, showLogLevelItemCount: 3);
        Check(loaded.ServerAddress == "10.0.0.9" && loaded.ServerPort == 7000, "server fields");
        Check(loaded.GatePort == ushort.MaxValue && loaded.DatabasePort == 1 && loaded.ShowLogLevel == 3, "Word wrap and log clamp");
        Check(loaded.ClientPassword == "BmM2" && loaded.CheckServerTimeoutSeconds == 60, "password/timeout guards");
        Check(loaded.ClientSendBlockSize == 5, "block-size guard retains configured default");

        loaded.GateAddress = "127.0.0.1";
        loaded.GatePort = 7300;
        RunGateCoreConfigPolicy.Save(ini, loaded);
        Check(ini.ReadString("GameGate", "GateAddr", "") == "127.0.0.1" && ini.ReadInteger("GameGate", "GatePort", 0) == 7300, "save fields");
        Check(ini.ReadBool("GameGate", "CheckClientPassword", true) == loaded.CheckClientPassword, "save password flag casing");
        Check(ini.ReadInteger("GameGate", "DBPort", 0) == loaded.DatabasePort, "database port persistence");
        Console.WriteLine("RunGate core config checks passed");
    }

    static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }
}
