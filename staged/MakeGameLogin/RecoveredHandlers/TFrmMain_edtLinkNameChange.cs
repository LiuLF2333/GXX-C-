namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for Main.gResourcesChanged.</summary>
public interface IMainResourceChangeState
{
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Port of TFrmMain.edtLinkNameChange. The recovered Delphi body performs only
/// one side effect: it sets the shared "generated config changed" flag to true.
/// Sender and edit text are intentionally unused; this event does no trimming,
/// path calculation, persistence, or other configuration work.
/// </summary>
public static class TFrmMainEdtLinkNameChange
{
    public static void Execute(object? sender, IMainResourceChangeState state)
    {
        state.ResourcesChanged = true;
    }
}
