using GameOfGeeM2.CSharp.ClientLifecycle;

var renderHost = new RenderHost { Tick = 8, Run = uint.MaxValue - 4 };
var loop = new ClientRenderLoop(renderHost);
Check(loop.PumpOnce(), "render loop should continue");
Check(renderHost.Events.SequenceEqual(new[] { "process", "timer-lock", "timer", "timer-unlock", "memory" }), "DWORD wrap should trigger 10ms timer");
Check(renderHost.Run == 8, "run tick should advance after timer");

renderHost = new RenderHost { Tick = 3, Run = 0 };
loop = new ClientRenderLoop(renderHost);
loop.PumpOnce();
Check(renderHost.Events.SequenceEqual(new[] { "process", "sleep:1" }), "under 10ms cadence should sleep");

renderHost = new RenderHost { Tick = 20, Run = 0, ProcessError = new InvalidOperationException("process failed"), MemoryError = new InvalidOperationException("memory failed") };
loop = new ClientRenderLoop(renderHost);
loop.PumpOnce();
Check(renderHost.Logs.SequenceEqual(new[] { "[Exception] ProcessEvent", "process failed", "[Exception] FreeMemorys", "memory failed" }), "render exceptions should be logged under source labels");

var exitHost = new ExitHost { HasPlayerValue = true, IsPlayingValue = true, TimerEnabledValue = true, IoCpValue = true, SocketActiveValue = true };
var exit = new ClientExitCoordinator(exitHost, multiThreadRender: true);
Check(exit.QueryClose() == ClientCloseDecision.CancelClose, "IOCP close should defer until server acknowledges");
Check(exitHost.WaitAppExit && exitHost.Events.SequenceEqual(new[] { "return", "confirm", "tick", "send-exit" }), "IOCP close ordering");

exitHost = new ExitHost { HasPlayerValue = true, IsPlayingValue = true, TimerEnabledValue = true, IoCpValue = false, SocketActiveValue = true };
exit = new ClientExitCoordinator(exitHost, multiThreadRender: false);
Check(exit.QueryClose() == ClientCloseDecision.AllowClose, "non-IOCP close should proceed");
Check(exitHost.Events.SequenceEqual(new[] { "return", "confirm", "tick", "send-exit", "anti", "save-bag", "close-windows", "timer-stop", "socket-close", "canvas-finalize" }), "non-IOCP close ordering");
exit.OnClose(testModeOpensExitUrl: true);
Check(exitHost.Events.TakeLast(10).SequenceEqual(new[] { "anti", "close-windows", "timer-stop", "socket-close", "sound-clear", "sound-disable", "main-timer-stop", "screen-restore", "canvas-finalize", "exit-url" }), "final close ordering");

exitHost = new ExitHost { HasPlayerValue = true, IsPlayingValue = true, TimerEnabledValue = true, ConfirmValue = false };
exit = new ClientExitCoordinator(exitHost, multiThreadRender: true);
Check(exit.QueryClose() == ClientCloseDecision.CancelClose, "declined close should be cancelled");
Check(exitHost.Events.SequenceEqual(new[] { "return", "confirm" }), "declined close must stop before exit message");

Console.WriteLine("ClMain lifecycle compatibility checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RenderHost : IClientRenderHost
{
    public bool ApplicationTerminated { get; set; }
    public bool AppExit { get; set; }
    public bool RenderThreadTerminated { get; set; }
    public uint Tick { get; set; }
    public uint Run { get; set; }
    public Exception? ProcessError { get; set; }
    public Exception? MemoryError { get; set; }
    public List<string> Events { get; } = new();
    public List<string> Logs { get; } = new();
    public uint TickCount => Tick;
    public uint RunTick { get => Run; set => Run = value; }
    public IDisposable? EnterTimerCriticalSection() { Events.Add("timer-lock"); return new Lease(Events); }
    public void ProcessEvent() { Events.Add("process"); if (ProcessError is not null) throw ProcessError; }
    public void TimerEvent() => Events.Add("timer");
    public void FreeMemory() { Events.Add("memory"); if (MemoryError is not null) throw MemoryError; }
    public void Sleep(int milliseconds) => Events.Add($"sleep:{milliseconds}");
    public void Log(string message) => Logs.Add(message);
    private sealed class Lease(List<string> events) : IDisposable { public void Dispose() => events.Add("timer-unlock"); }
}

sealed class ExitHost : IClientExitHost
{
    public bool HasPlayerValue { get; set; }
    public bool IsPlayingValue { get; set; }
    public bool TimerEnabledValue { get; set; }
    public bool IoCpValue { get; set; }
    public bool SocketActiveValue { get; set; }
    public bool ConfirmValue { get; set; } = true;
    public bool HasPlayer => HasPlayerValue;
    public bool IsPlaying => IsPlayingValue;
    public bool MainTimerEnabled => TimerEnabledValue;
    public bool AppExit { get; set; }
    public bool IoCpRunGate => IoCpValue;
    public bool MainSocketActive => SocketActiveValue;
    public bool WaitAppExit { get; set; }
    public List<string> Events { get; } = new();
    public void ReturnToGame() => Events.Add("return");
    public bool ConfirmQuit() { Events.Add("confirm"); return ConfirmValue; }
    public void RefreshReceiveTick() => Events.Add("tick");
    public void SendAppExitMessage() => Events.Add("send-exit");
    public void ClearAntiPlugCallback() => Events.Add("anti");
    public void SaveBagItems() => Events.Add("save-bag");
    public void CloseAllWindows() => Events.Add("close-windows");
    public void StopRenderThread() => Events.Add("thread-stop");
    public void DisableRenderTimer() => Events.Add("timer-stop");
    public void CloseMainSocket() => Events.Add("socket-close");
    public void FinalizeCanvas() => Events.Add("canvas-finalize");
    public void ClearSound() => Events.Add("sound-clear");
    public void DisableBackgroundAndEffectsSound() => Events.Add("sound-disable");
    public void DisableMainTimer() => Events.Add("main-timer-stop");
    public void RestoreScreenMode() => Events.Add("screen-restore");
    public void OpenExitUrlIfConfigured() => Events.Add("exit-url");
}
