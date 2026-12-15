namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the shared MakeGameLogin resource-changed flag.</summary>
public interface ITFrmMainCheckBoxCheckWGListClickHost
{
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Port of TFrmMain.CheckBoxCheckWGListClick. The source handler does not inspect
/// the sender or checkbox value; its only side effect is to set the shared dirty
/// flag to true.
/// </summary>
public static class TFrmMain_CheckBoxCheckWGListClick
{
    public static void Handle(object? sender, ITFrmMainCheckBoxCheckWGListClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;
        host.ResourcesChanged = true;
    }
}
