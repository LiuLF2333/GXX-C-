namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Operations performed by the reconstructed permanent-block clear handler.</summary>
public interface IWave7BlockClearHost
{
    void LockPermanentAddressList();
    int ReadPermanentAddressCount();
    void FreePermanentAddressAt(int index);
    void ClearPermanentAddressList();
    void UnlockPermanentAddressList();
    void ClearPermanentBlockListBox();
}

/// <summary>
/// Ports TFrmSafeFilter.mniBlockClearClick and its confirmed Method_728CB0 effect.
/// The global address records are freed and the list unlocked before the UI list is cleared.
/// The source has no try/finally: a failed free/clear skips unlock and later UI work.
/// </summary>
public static class Wave7_046_BlockClearClick
{
    public static void OnClick(object? sender, IWave7BlockClearHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.LockPermanentAddressList();
        int count = host.ReadPermanentAddressCount();
        for (int index = 0; index < count; index++)
            host.FreePermanentAddressAt(index);

        host.ClearPermanentAddressList();
        host.UnlockPermanentAddressList();
        host.ClearPermanentBlockListBox();
    }
}
