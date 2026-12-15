using System.Text;
using GameOfGeeM2.CSharp.GameCenter;

var ini = new FakeIni(new Dictionary<(string Section, string Key), string>
{
    [("GameConf", "GameDirectory")] = @"E:\Games\",
    [("RunGate", "Count")] = "5",
    [("RunGate", "GatePort8")] = "9876",
    [("RunGate", "DBPort_MulThread")] = "27888",
    [("DBServer", "GatePort")] = "5510"
});
var config = new GameCenterConfig();
config.LoadConfig(ini);
if (config.GameName != "BmM2" || config.GameDirectory != @"E:\Games\" ||
    config.RunGates[0].GateAddress != "0.0.0.0" || !config.RunGates[4].GetStart ||
    config.RunGates[5].GetStart || config.RunGates[7].GatePort != 9876 ||
    config.RunGateDbPortMultiThread != 27888 || config.DbServerGateAddress != "0.0.0.0")
    throw new Exception("GShare LoadConfig compatibility smoke failed.");

var processHost = new FakeProcessHost();
var program = new GameProgram { ProgramFile = "test.exe", Directory = @"C:\Games\", MainFormX = 10, MainFormY = 20 };
if (GameCenterConfig.RunProgram(program, "0x123", 3, 1, processHost) != 0 ||
    processHost.LastCommand != @"C:\Games\test.exe 0x123 10 20 1" || processHost.SleepCalls != 1)
    throw new Exception("RunProgram compatibility smoke failed.");
if (GameCenterConfig.StopProgram(program, 5, processHost) != 6 || processHost.SleepCalls != 2)
    throw new Exception("StopProgram compatibility smoke failed.");

var messageHost = new FakeWindowHost();
GameCenterConfig.SendProgramMsg(42, 0x1234, "Hi", Encoding.ASCII, messageHost);
if (messageHost.Handle != 42 || messageHost.WParam != 0x12340000 ||
    !messageHost.Payload.SequenceEqual(new byte[] { (byte)'H', (byte)'i', 0 }))
    throw new Exception("SendProgramMsg compatibility smoke failed.");

Console.WriteLine("GShare smoke passed.");

sealed class FakeIni(Dictionary<(string Section, string Key), string> values) : IGShareIniReader
{
    public string ReadString(string section, string key, string defaultValue) =>
        values.TryGetValue((section, key), out var value) ? value : defaultValue;
    public int ReadInteger(string section, string key, int defaultValue) =>
        int.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
    public bool ReadBool(string section, string key, bool defaultValue) =>
        bool.TryParse(ReadString(section, key, defaultValue.ToString()), out var value) ? value : defaultValue;
}

sealed class FakeProcessHost : IGameCenterProcessHost
{
    public string? LastCommand { get; private set; }
    public int SleepCalls { get; private set; }
    public uint Start(string commandLine, string currentDirectory, out GameProcessInformation processInformation)
    {
        LastCommand = commandLine;
        processInformation = new GameProcessInformation((nint)1, (nint)2, 3, 4);
        return 0;
    }
    public bool Terminate(nint processHandle, out int lastError) { lastError = 6; return true; }
    public void Sleep(uint milliseconds) => SleepCalls++;
}

sealed class FakeWindowHost : IGameCenterWindowMessageHost
{
    public ulong Handle { get; private set; }
    public uint WParam { get; private set; }
    public byte[] Payload { get; private set; } = [];
    public void SendCopyData(ulong windowHandle, uint windowParameter, ReadOnlyMemory<byte> ansiPayload)
    { Handle = windowHandle; WParam = windowParameter; Payload = ansiPayload.ToArray(); }
}
