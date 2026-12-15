namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

public interface ITcpListRunStopHost
{
    bool IsRunning { get; }
    void StartServer();
    void StopServer();
    void TriggerAutoReadTimer(object? sender);
}

/// <summary>Behavioral port of TfrmMain.btnRunStopClick from the Delphi event fragment.</summary>
public static class RunStopButtonPolicy
{
    public static void Click(ITcpListRunStopHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.IsRunning)
        {
            host.StopServer();
            return;
        }

        host.StartServer();
        if (host.IsRunning)
            host.TriggerAutoReadTimer(null);
    }
}
