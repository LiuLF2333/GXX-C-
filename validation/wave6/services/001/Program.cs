using System.Text;
using GameOfGeeM2.CSharp.GameCenter;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new ProcessHost
{
    StartResult = 0xABCDEF01,
    StartInformation = new GameProcessInformation((nint)101, (nint)102, 103, 104),
    TerminateResult = true,
    LastError = 6
};
var program = new GameProgram
{
    Directory = @"D:\Games\RunGate\",
    ProgramFile = "RunGate.exe",
    MainFormX = -25,
    MainFormY = 300
};
uint started = GameCenterConfig.RunProgram(program, "0xA  B", 17, 2, host);
Check(started == 0xABCDEF01, "start returns host process result");
Check(host.CommandLine == @"D:\Games\RunGate\RunGate.exe 0xA  B -25 300 2", "command text preserves source concatenation and embedded spacing");
Check(host.CurrentDirectory == program.Directory, "current directory is passed verbatim");
Check(program.ProcessHandle == (nint)101 && program.ThreadHandle == (nint)102 && program.ProcessId == 103 && program.ThreadId == 104,
    "all out process fields are copied");
Check(host.Sleeps.SequenceEqual(new uint[] { 17 }), "start sleeps even when the process result is nonzero");

host.StartResult = 5;
host.StartInformation = new GameProcessInformation((nint)201, (nint)202, 203, 204);
uint failed = GameCenterConfig.RunProgram(program, "x", 0, 0, host);
Check(failed == 5 && program.ProcessHandle == (nint)201 && program.ThreadId == 204,
    "failed process creation still copies whatever out information the host returned");
Check(host.Sleeps.SequenceEqual(new uint[] { 17, 0 }), "failed start also waits");

host.TerminateResult = true;
host.LastError = 6;
Check(GameCenterConfig.StopProgram(program, 9, host) == 6, "successful termination returns the source GetLastError value");
host.TerminateResult = false;
host.LastError = 123;
Check(GameCenterConfig.StopProgram(program, 11, host) == 0, "failed termination leaves the initialized result at zero");
Check(host.TerminatedHandles.SequenceEqual(new nint[] { (nint)201, (nint)201 }), "stop uses the stored process handle");
Check(host.Sleeps.SequenceEqual(new uint[] { 17, 0, 9, 11 }), "stop sleeps regardless of termination result");

var messageHost = new MessageHost();
GameCenterConfig.SendProgramMsg(0x123456789UL, 0xBEEF, "A\0B", Encoding.Latin1, messageHost);
Check(messageHost.Window == 0x123456789UL && messageHost.Parameter == 0xBEEF0000U,
    "WM_COPYDATA destination and MakeLong(0, id) bit layout");
Check(messageHost.Bytes.SequenceEqual(new byte[] { 0x41, 0, 0x42, 0 }),
    "payload is legacy bytes with one additional trailing NUL, preserving embedded NUL");
Console.WriteLine("GameCenter process compatibility checks passed.");

sealed class ProcessHost : IGameCenterProcessHost
{
    public uint StartResult { get; set; }
    public GameProcessInformation StartInformation { get; set; }
    public bool TerminateResult { get; set; }
    public int LastError { get; set; }
    public string? CommandLine { get; private set; }
    public string? CurrentDirectory { get; private set; }
    public List<uint> Sleeps { get; } = [];
    public List<nint> TerminatedHandles { get; } = [];

    public uint Start(string commandLine, string currentDirectory, out GameProcessInformation processInformation)
    {
        CommandLine = commandLine;
        CurrentDirectory = currentDirectory;
        processInformation = StartInformation;
        return StartResult;
    }
    public bool Terminate(nint processHandle, out int lastError)
    {
        TerminatedHandles.Add(processHandle);
        lastError = LastError;
        return TerminateResult;
    }
    public void Sleep(uint milliseconds) => Sleeps.Add(milliseconds);
}

sealed class MessageHost : IGameCenterWindowMessageHost
{
    public ulong Window { get; private set; }
    public uint Parameter { get; private set; }
    public byte[] Bytes { get; private set; } = [];
    public void SendCopyData(ulong windowHandle, uint windowParameter, ReadOnlyMemory<byte> ansiPayload)
    {
        Window = windowHandle;
        Parameter = windowParameter;
        Bytes = ansiPayload.ToArray();
    }
}
