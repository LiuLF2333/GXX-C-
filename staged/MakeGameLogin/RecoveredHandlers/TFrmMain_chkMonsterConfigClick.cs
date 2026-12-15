namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Host boundary for the launcher-wide gResourcesChanged flag.</summary>
public interface ITFrmMainChkMonsterConfigClickHost
{
    void SetResourcesChanged(bool changed);
}

/// <summary>
/// Port of TFrmMain.chkMonsterConfigClick. The original event handler ignores
/// Sender and performs exactly one assignment: gResourcesChanged := True.
/// It does not inspect checkbox state or read/write configuration or files.
/// </summary>
public static class TFrmMain_chkMonsterConfigClick
{
    public static void Handle(object? sender, ITFrmMainChkMonsterConfigClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
