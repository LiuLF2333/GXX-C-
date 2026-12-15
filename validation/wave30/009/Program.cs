using GameOfGeeM2.CSharp.ClientLifecycle;

var debugHost = new ExitHost
{
    HasPlayerValue = true,
    IsPlayingValue = true,
    TimerEnabledValue = false,
    IoCpValue = false,
    SocketActiveValue = true
};
var debugCoordinator = new ClientExitCoordinator(
    debugHost,
    multiThreadRender: true,
    requireMainTimerEnabled: false);

Check(debugCoordinator.QueryClose() == ClientCloseDecision.AllowClose,
    "debug mode must use the playing-client close path when Timer1 is disabled");
Check(debugHost.Events.SequenceEqual(new[]
{
    "return", "confirm", "tick", "send-exit", "anti", "save-bag",
    "close-windows", "thread-stop", "socket-close", "canvas-finalize"
}), "debug-mode close ordering");

var releaseHost = new ExitHost
{
    HasPlayerValue = true,
    IsPlayingValue = true,
    TimerEnabledValue = false
};
var releaseCoordinator = new ClientExitCoordinator(
    releaseHost,
    multiThreadRender: true,
    requireMainTimerEnabled: true);

Check(releaseCoordinator.QueryClose() == ClientCloseDecision.AllowClose,
    "release mode should allow closing when the main timer is disabled");
Check(releaseHost.Events.SequenceEqual(new[]
{
    "anti", "thread-stop", "canvas-finalize"
}), "release-mode disabled-timer close ordering");

Console.WriteLine("ClMain lifecycle parity OK");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

sealed class ExitHost : IClientExitHost
{
    public bool HasPlayerValue { get; init; }
    public bool IsPlayingValue { get; init; }
    public bool TimerEnabledValue { get; init; }
    public bool IoCpValue { get; init; }
    public bool SocketActiveValue { get; init; }
    public bool AppExit { get; set; }
    public bool WaitAppExit { get; set; }
    public List<string> Events { get; } = new();

    public bool HasPlayer => HasPlayerValue;
    public bool IsPlaying => IsPlayingValue;
    public bool MainTimerEnabled => TimerEnabledValue;
    public bool IoCpRunGate => IoCpValue;
    public bool MainSocketActive => SocketActiveValue;

    public void ReturnToGame() => Events.Add("return");
    public bool ConfirmQuit() { Events.Add("confirm"); return true; }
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
