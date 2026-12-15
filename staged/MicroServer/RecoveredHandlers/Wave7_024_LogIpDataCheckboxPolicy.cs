namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Host surface for Delphi TFrmMain.chkLogIPDataClick. Each control operation is
/// explicit so repeated Checked reads and assignment order remain observable.
/// </summary>
public interface ILogIpDataCheckboxHost
{
    bool ReadLogIpDataChecked();
    void SetLogDataIpEnabled(bool enabled);
    void SetLogDataFileTypeEnabled(bool enabled);
    void SetLogDataImageTypeEnabled(bool enabled);
    void SetLogDataIndexTypeEnabled(bool enabled);
    void SetLogDataFilterFileEnabled(bool enabled);
    void SetSettingsButtonEnabled(bool enabled);
}

/// <summary>Exact UI-only behavior of TFrmMain.chkLogIPDataClick.</summary>
public static class Wave7_024_LogIpDataCheckboxPolicy
{
    public static void OnClick(ILogIpDataCheckboxHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.SetLogDataIpEnabled(host.ReadLogIpDataChecked());
        host.SetLogDataFileTypeEnabled(host.ReadLogIpDataChecked());
        host.SetLogDataImageTypeEnabled(host.ReadLogIpDataChecked());
        host.SetLogDataIndexTypeEnabled(host.ReadLogIpDataChecked());
        host.SetLogDataFilterFileEnabled(host.ReadLogIpDataChecked());
        host.SetSettingsButtonEnabled(true);
    }
}
