namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

public interface ITempToBlockHost
{
    int TempItemCount { get; }
    int TempItemIndex { get; }
    string GetTempItem(int index);
    void AddBlockedItem(string value);
    void RegisterPermanentAddress(string value);
    void ClearGlobalTemporaryAddressList();
    void ClearTempItems();
    void SavePermanentBlockList();
}

public static class Wave7_053_TempAddAllToBlock
{
    public static void Execute(ITempToBlockHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int upperBound = unchecked(host.TempItemCount - 1);
        for (int i = 0; i <= upperBound; i = unchecked(i + 1))
        {
            int selectedIndex = host.TempItemIndex;
            string value = host.GetTempItem(selectedIndex);
            host.AddBlockedItem(value);
            host.RegisterPermanentAddress(value);
        }
        host.ClearGlobalTemporaryAddressList();
        host.ClearTempItems();
        host.SavePermanentBlockList();
    }
}
