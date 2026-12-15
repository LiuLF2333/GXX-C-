namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Exposes the global flag changed by the Delphi FilesConfig handler.</summary>
public interface ITFrmFilesDlgResourceLoadState
{
    bool ResourcesChanged { get; set; }
}

/// <summary>
/// Recovered translation of TFrmFilesDlg.rgLoadResourcesClick.
/// The original handler does nothing beyond setting gResourcesChanged to True;
/// resource selection, filesystem access, and radio-group contents are handled elsewhere.
/// </summary>
public static class TFrmFilesDlg_rgLoadResourcesClick
{
    public static void Execute(object? sender, ITFrmFilesDlgResourceLoadState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.ResourcesChanged = true;
    }
}
