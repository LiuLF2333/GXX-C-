namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Explicit access to the launcher-wide resource-changed flag.</summary>
public interface IResourcesChangedHost
{
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Port of TFrmMain.CheckBoxPlugIn1Click. The original handler ignores Sender and the
/// checkbox value; its only side effect is setting gResourcesChanged to true.
/// </summary>
public static class TFrmMain_CheckBoxPlugIn1Click
{
    public static void Handle(object? sender, IResourcesChangedHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ResourcesChanged = true;
    }
}
