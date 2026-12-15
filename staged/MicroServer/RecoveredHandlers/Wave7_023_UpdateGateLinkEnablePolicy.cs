namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host operations corresponding to TFrmMain.chkEnableAllUpdateGateLinkClick.</summary>
public interface IUpdateGateLinkEnableHost
{
    void SetSettingsButtonEnabled(bool enabled);
    bool GetAllowAllUpdateGateLinkChecked();
    void SetUpdateGateListEnabled(bool enabled);
}

/// <summary>
/// Ports the event's two writes in Delphi statement order. The checked state is
/// read only after enabling the settings button; no other controls or dirty
/// state are touched by this handler.
/// </summary>
public static class UpdateGateLinkEnablePolicy
{
    public static void OnClick(IUpdateGateLinkEnableHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetSettingsButtonEnabled(true);
        host.SetUpdateGateListEnabled(!host.GetAllowAllUpdateGateLinkChecked());
    }
}
