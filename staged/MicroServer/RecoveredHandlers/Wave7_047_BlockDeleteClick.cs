namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL/list/address-table operations used by the recovered event.</summary>
public interface IWave7BlockDeleteHost
{
    int ItemIndex { get; }
    int ItemCount { get; }
    string GetItemText(int index);
    void DeleteItem(int index);
    void LockAddressList();
    string CopyAddressText(string selectedText);
    void DeleteAddressByText(string addressText);
    void UnlockAddressList();
}

/// <summary>
/// Behavioral port of TFrmSafeFilter.mniBlockDeleteClick. The source removes the
/// visible row before locking/removing the address record, and has no try/finally.
/// </summary>
public static class Wave7_047_BlockDeleteClick
{
    public static void OnClick(object? sender, IWave7BlockDeleteHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.ItemIndex < 0)
            return;

        if (host.ItemIndex >= host.ItemCount)
            return;

        string selected = host.GetItemText(host.ItemIndex);
        host.DeleteItem(host.ItemIndex);
        host.LockAddressList();
        string addressText = host.CopyAddressText(selected);
        host.DeleteAddressByText(addressText);
        host.UnlockAddressList();
    }
}
