using System.Reflection;
using GameOfGeeM2.CSharp.ClientHge;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ClMain.pas"));
Require(source.Contains(
        "if (g_MySelf <> nil) and (g_ConnectionStep = cnsPlay){$IF TESTMODE = 0} and Timer1.Enabled{$IFEND} then begin",
        StringComparison.Ordinal),
    "Delphi production close query includes Timer1.Enabled in TESTMODE=0");

IClientMainHost timerDisabledHost = DispatchProxy.Create<IClientMainHost, FakeHost>();
FakeHost disabledRecorder = (FakeHost)(object)timerDisabledHost;
disabledRecorder.Playing = true;
disabledRecorder.MainTimerEnabled = false;
disabledRecorder.ConfirmQuit = false;
using (var client = new ClMain(timerDisabledHost))
{
    Require(client.FormCloseQuery(), "playing client with disabled main timer follows the non-playing close path");
}
Require(!disabledRecorder.Calls.Contains(nameof(IClientMainHost.ConfirmQuitToDesktop)),
    "disabled main timer must bypass the playing-session quit prompt");
Require(!disabledRecorder.Calls.Contains(nameof(IClientMainHost.SendIocpApplicationExit)),
    "disabled main timer must bypass the IOCP exit message");

IClientMainHost activeHost = DispatchProxy.Create<IClientMainHost, FakeHost>();
FakeHost activeRecorder = (FakeHost)(object)activeHost;
activeRecorder.Playing = true;
activeRecorder.MainTimerEnabled = true;
activeRecorder.ConfirmQuit = false;
using (var client = new ClMain(activeHost))
{
    Require(!client.FormCloseQuery(), "playing client with active main timer honors a declined quit prompt");
}
Require(activeRecorder.Calls.Contains(nameof(IClientMainHost.ConfirmQuitToDesktop)),
    "active main timer preserves the playing-session quit prompt");
Require(!activeRecorder.Calls.Contains(nameof(IClientMainHost.SendIocpApplicationExit)),
    "declined quit must stop before sending IOCP exit");

IClientMainHost exitingHost = DispatchProxy.Create<IClientMainHost, FakeHost>();
FakeHost exitingRecorder = (FakeHost)(object)exitingHost;
exitingRecorder.Playing = true;
exitingRecorder.MainTimerEnabled = true;
exitingRecorder.ExitRequested = true;
exitingRecorder.ConfirmQuit = false;
using (var client = new ClMain(exitingHost))
{
    Require(client.FormCloseQuery(), "application exit already underway bypasses the quit prompt");
    Require(!exitingRecorder.Calls.Contains(nameof(IClientMainHost.ConfirmQuitToDesktop)),
        "an already-requested application exit does not show a second quit prompt");
    Require(exitingRecorder.Calls.IndexOf("get_TickCount64") < exitingRecorder.Calls.IndexOf(nameof(IClientMainHost.SendIocpApplicationExit)),
        "the receive timeout tick is sampled before the IOCP exit message is sent");
    Require(!exitingRecorder.Calls.Contains(nameof(IClientMainHost.StopClientTimers)) &&
            !exitingRecorder.Calls.Contains(nameof(IClientMainHost.ClearAudioState)) &&
            !exitingRecorder.Calls.Contains(nameof(IClientMainHost.RestoreScreenMode)),
        "FormCloseQuery leaves application-wide timers, audio and display cleanup to FormClose");

    client.FormClose();
    Require(exitingRecorder.Calls.Contains(nameof(IClientMainHost.StopClientTimers)) &&
            exitingRecorder.Calls.Contains(nameof(IClientMainHost.ClearAudioState)) &&
            exitingRecorder.Calls.Contains(nameof(IClientMainHost.RestoreScreenMode)),
        "FormClose performs the deferred timer, audio and display cleanup");
}

Console.WriteLine("Manifest 003 ClMain close gate checks passed.");

public class FakeHost : DispatchProxy
{
    public List<string> Calls { get; } = new();
    public bool Playing { get; set; }
    public bool MainTimerEnabled { get; set; }
    public bool ExitRequested { get; set; }
    public bool ConfirmQuit { get; set; }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        ArgumentNullException.ThrowIfNull(targetMethod);
        string name = targetMethod.Name;
        Calls.Add(name);
        if (name == "get_IsPlaying") return Playing;
        if (name == "get_IsMainTimerEnabled") return MainTimerEnabled;
        if (name == "get_IsApplicationExitRequested") return ExitRequested;
        if (name == "get_TickCount64") return 1234L;
        if (name == nameof(IClientMainHost.ConfirmQuitToDesktop)) return ConfirmQuit;
        if (name.StartsWith("get_", StringComparison.Ordinal))
            return targetMethod.ReturnType == typeof(string) ? string.Empty :
                targetMethod.ReturnType.IsValueType ? Activator.CreateInstance(targetMethod.ReturnType) : null;
        if (name == nameof(IClientMainHost.LoadAndInitializeGameUi) && args is { Length: 2 })
        {
            args[0] = string.Empty;
            args[1] = string.Empty;
            return false;
        }
        return null;
    }
}
