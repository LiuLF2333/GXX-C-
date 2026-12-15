namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Host boundary for the two operations in TFrmMain.seClientSendBlockSizeChange.</summary>
public interface IClientSendBlockSizeChangedHost
{
    void RefreshPreAllocatedMemoryHint();
    void SetSettingsButtonEnabled(bool enabled);
}

/// <summary>
/// Ports the recovered 43-byte Delphi event handler. The private refresh is called first;
/// the settings button is enabled only after it returns, so an exception prevents the
/// second call exactly as in the source.
/// </summary>
public static class ClientSendBlockSizeChangedPolicy
{
    public static void Apply(IClientSendBlockSizeChangedHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.RefreshPreAllocatedMemoryHint();
        host.SetSettingsButtonEnabled(true);
    }
}
