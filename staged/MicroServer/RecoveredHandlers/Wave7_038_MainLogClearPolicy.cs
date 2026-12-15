namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Host projection for Delphi TFrmMain.mmoMainLog.Clear.</summary>
public interface IMainLogClearHost
{
    void ClearMainLog();
}

/// <summary>Double-clicking the main log invokes exactly the log edit's Clear method.</summary>
public static class MainLogClearPolicy
{
    public static void OnDoubleClick(IMainLogClearHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.ClearMainLog();
    }
}
