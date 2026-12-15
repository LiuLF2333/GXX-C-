namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host boundary for the shared MakeGameLogin gResourcesChanged flag.</summary>
public interface ITFrmMainSeAutoGetServerListTimeChangeHost
{
    void SetResourcesChanged(bool changed);
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.seAutoGetServerListTimeChange.pas.
/// The recovered handler consists only of an unconditional gResourcesChanged := True assignment.
/// It does not inspect Sender, convert or clamp the spin-edit value, change UI state, or persist settings.
/// </summary>
public static class TFrmMain_seAutoGetServerListTimeChange
{
    public static void Handle(object? sender, ITFrmMainSeAutoGetServerListTimeChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
