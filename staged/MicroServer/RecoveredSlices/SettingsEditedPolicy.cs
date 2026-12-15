namespace GameOfGeeM2.CSharp.MicroServer.RecoveredSlices;

/// <summary>The one control mutation performed by TFrmMain.edtServerIPaddrChange.</summary>
public interface ISettingsEditedHost
{
    void SetSettingsButtonEnabled(bool enabled);
}

/// <summary>
/// Mirrors the recovered Delphi handler: every attached edit/change/click event enables
/// the settings button. The source does not compare values or update a separate dirty flag.
/// </summary>
public static class SettingsEditedPolicy
{
    public static void OnAnySettingEdited(ISettingsEditedHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.SetSettingsButtonEnabled(true);
    }
}
