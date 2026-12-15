namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for MakeGameLogin's shared gResourcesChanged global. The
/// original click handler only assigns this flag; it does not write INI values,
/// change the refresh interval control, or branch on the checkbox state.
/// </summary>
public interface ITFrmMainChkAutoGetServerListClickHost
{
    void SetResourcesChanged(bool changed);
}

/// <summary>
/// Port of MakeGameLogin/ports/Main/TFrmMain.chkAutoGetServerListClick.pas.
/// The assignment is unconditional: checking and unchecking both mark the
/// generated-resource configuration as modified.
/// </summary>
public static class TFrmMain_chkAutoGetServerListClick
{
    public static void Handle(object? sender, ITFrmMainChkAutoGetServerListClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetResourcesChanged(true);
    }
}
