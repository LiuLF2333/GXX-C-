namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Explicit VCL/list and global address-list operations for the block-to-temp click.</summary>
public interface IWave7BlockAddToTempHost
{
    int ReadBlockItemIndex();
    int ReadBlockItemCount();
    string ReadBlockItem(int index);
    void DeleteBlockItem(int index);
    void LockGlobalAddressList();
    string CopyAddressString(string value);
    void RemoveGlobalAddress(string value);
    void AddTempItem(string value);
    void AddGlobalAddress(string value);
    void UnlockGlobalAddressList();
    void SavePermanentFilter();
}

/// <summary>
/// Ports TFrmSafeFilter.mniBlockAddToTempClick. The selected text is first removed
/// from the block UI list, then one locked helper removes it from the global list;
/// the original text is appended to the temporary list, a second independent locked
/// helper adds it back globally, and the permanent filter is saved last. The source
/// has no try/finally around either lock or the later mutations.
/// </summary>
public static class Wave7_045_BlockAddToTemp
{
    public static void OnClick(object? sender, IWave7BlockAddToTempHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.ReadBlockItemIndex() < 0)
            return;
        if (host.ReadBlockItemIndex() >= host.ReadBlockItemCount())
            return;

        string selected = host.ReadBlockItem(host.ReadBlockItemIndex());
        host.DeleteBlockItem(host.ReadBlockItemIndex());

        host.LockGlobalAddressList();
        string removalValue = host.CopyAddressString(selected);
        host.RemoveGlobalAddress(removalValue);
        host.UnlockGlobalAddressList();

        host.AddTempItem(selected);

        host.LockGlobalAddressList();
        string additionValue = host.CopyAddressString(selected);
        host.AddGlobalAddress(additionValue);
        host.UnlockGlobalAddressList();

        host.SavePermanentFilter();
    }
}
