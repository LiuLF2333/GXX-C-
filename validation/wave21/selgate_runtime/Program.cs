using System;
using System.Collections.Generic;
using GameOfGeeM2.CSharp.SelGate;

sealed class Config : ISelGateConfig
{
    public string Title => "check";
    public int GateCount => 0;
    public int MaxClientPacketCount => 20;
    public SelGateAddress GetGate(int index) => new("127.0.0.1", 5100, 7100);
    public void LoadConfig() { }
}
sealed class Log : ISelGateLog
{
    public event Action<string>? MessageWritten;
    public bool CheckLevel(int level) => true;
    public void Write(string message) => MessageWritten?.Invoke(message);
}
sealed class Session : ISelGateSession
{
    public int SessionId { get; private set; }
    public ISelGateGameServerConnection? LastGameServer { get; set; }
    public void Attach(TUserObj user, TIOCPWriter? writer, uint sessionId) => SessionId = unchecked((int)sessionId);
    public void Recreate() { }
    public void UserEnter() { }
    public void UserLeave() { }
    public void ProcessServerData(ISelGateGameServerConnection server, ReadOnlySpan<byte> data) { }
    public void ProcessClientData(ReadOnlySpan<byte> data, ref bool succeed) => succeed = true;
}

sealed class Program
{
    static void Main()
    {
        var events = new List<string>();
        var hooks = new SelGateRuntimeHooks
        {
            InitializeLoggingDirectory = s => events.Add("log:" + s),
            InitializeGlobalLogLock = () => events.Add("lock"),
            SetNetworkCompatibilityMode = b => events.Add("compat:" + b),
            CreateConfigAndLog = _ => events.Add("config")
        };
        using var runtime = new SelGateRuntimeComposition(new Config(), new Log(), () => new Session(), hooks);
        runtime.InitializeLoggingDirectory("logs");
        runtime.InitializeGlobalLogLock();
        runtime.SetNetworkCompatibilityMode(true);
        runtime.CreateConfigAndLog(IntPtr.Zero);
        if (string.Join("|", events) != "log:logs|lock|compat:True|config") throw new Exception("hook order mismatch");
        var session = runtime.CreateSession();
        runtime.RegisterSession(7, session);
        if (!runtime.TryGetSession(7, out var found) || !ReferenceEquals(found, session)) throw new Exception("session registration failed");
        runtime.UnregisterSession(7, session);
        if (runtime.TryGetSession(7, out _)) throw new Exception("session removal failed");
        runtime.CreateServerManagers();
        if (runtime.ServerStack is null || runtime.GameServerManager is null || runtime.RunServerManager is null) throw new Exception("transport composition missing");
        runtime.DestroyRunServerManager();
        if (runtime.ServerStack is not null) throw new Exception("transport was not destroyed");
        Console.WriteLine("SelGate runtime composition checks passed");
    }
}
