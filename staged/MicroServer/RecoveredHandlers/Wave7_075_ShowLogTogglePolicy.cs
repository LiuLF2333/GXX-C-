namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host access to the checkbox and global log flag used by TfrmMain.chkShowLogClick.</summary>
public interface IShowLogToggleHost
{
    bool ReadChecked();
    void WriteShowLog(bool value);
}

/// <summary>Ports TfrmMain.chkShowLogClick: read Checked once, then assign the global ShowLog flag.</summary>
public static class Wave7ShowLogTogglePolicy
{
    public static void OnClick(IShowLogToggleHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        bool checkedValue = host.ReadChecked();
        host.WriteShowLog(checkedValue);
    }
}
