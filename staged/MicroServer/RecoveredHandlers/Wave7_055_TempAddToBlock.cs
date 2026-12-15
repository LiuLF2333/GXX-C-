namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

public interface IWave7TempAddToBlockHost
{
    int ReadTempItemIndex();
    int ReadTempItemCount();
    string ReadTempItem(int index);
    void LockTempAddressList();
    string CopyAddressString(string value);
    void RemoveTempAddress(string value);
    void UnlockTempAddressList();
    void DeleteTempItem(int index);
    void AddBlockItem(string value);
    void AddPermanentAddress(string value);
    void SavePermanentAddressList();
}

public static class Wave7TempAddToBlock
{
    public static void OnClick(object? sender, IWave7TempAddToBlockHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (host.ReadTempItemIndex() < 0)
            return;
        if (host.ReadTempItemIndex() >= host.ReadTempItemCount())
            return;

        string selected = host.ReadTempItem(host.ReadTempItemIndex());
        host.LockTempAddressList();
        string removalValue = host.CopyAddressString(selected);
        host.RemoveTempAddress(removalValue);
        host.UnlockTempAddressList();

        host.DeleteTempItem(host.ReadTempItemIndex());
        host.AddBlockItem(selected);
        host.AddPermanentAddress(selected);
        host.SavePermanentAddressList();
    }
}
