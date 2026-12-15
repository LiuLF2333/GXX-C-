namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>VCL/runtime state needed by the recovered update-gate close handler.</summary>
public interface IUpdateGateFormCloseHost
{
    bool IsServerSocketActive { get; }
    void SetServerSocketActive(bool active);
    IUpdateGateServerManager? ServerManager { get; }
}

/// <summary>Represents the global manager's TObject.Free operation.</summary>
public interface IUpdateGateServerManager
{
    void Free();
}

/// <summary>
/// Source-backed port of TfrmMain.FormClose. Stop the listener before releasing the
/// manager. The close-action var parameter is intentionally left untouched, matching
/// the recovered machine code, and a nil manager is safe like Delphi TObject.Free.
/// </summary>
public static class Wave7_078_FormClosePolicy
{
    public static void OnFormClose(IUpdateGateFormCloseHost host, ref int action)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.IsServerSocketActive)
            host.SetServerSocketActive(false);

        host.ServerManager?.Free();
    }
}
