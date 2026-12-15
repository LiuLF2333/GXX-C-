namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the one-shot startup timer in MakeGameLogin's main form.
/// The Delphi DFM sets the timer interval to 1 ms; FormCreate enables it after
/// initial UI setup. This handler only disables it and runs the deferred load.
/// </summary>
public interface IMainStartupTimerHost
{
    bool TimerStartEnabled { get; set; }
    bool ResourcesChanged { get; set; }
    void InitAfterStart();
}

/// <summary>Behavior port of TFrmMain.TimerStartTimer.</summary>
public static class TFrmMainTimerStartTimer
{
    /// <remarks>
    /// The order is intentional: stop the 1 ms timer, initialize all startup
    /// configuration/UI state, then clear the shared dirty flag. If initialization
    /// throws, the timer remains stopped and the flag remains as it was, matching
    /// Delphi's sequential statements.
    /// </remarks>
    public static void Execute(IMainStartupTimerHost host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.TimerStartEnabled = false;
        host.InitAfterStart();
        host.ResourcesChanged = false;
    }
}
