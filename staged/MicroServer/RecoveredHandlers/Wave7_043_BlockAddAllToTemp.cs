namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The source and destination string-list operations used by the block-to-temp transfer.</summary>
public interface IBlockToTempHost
{
    int BlockCount { get; }
    string GetBlockItem(int index);
    void AddTempItem(string value);
    void RegisterTemporaryAddress(string value);
    void ClearGlobalBlockAddressList();
    void ClearBlockItems();
    void SavePermanentFilter();
}

/// <summary>
/// Ports TFrmSafeFilter.mniBlockAddAllToTempClick. The transfer appends each source item
/// to the temporary UI list and registers it globally, then clears the global block list,
/// the source UI list, and finally persists the permanent filter. The source loop's upper
/// bound is captured once, and there is no finally block in the Delphi handler.
/// </summary>
public static class Wave7_043_BlockAddAllToTemp
{
    public static void Execute(IBlockToTempHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        int upperBound = unchecked(host.BlockCount - 1);
        for (int index = 0; index <= upperBound; index = unchecked(index + 1))
        {
            string value = host.GetBlockItem(index);
            host.AddTempItem(value);
            host.RegisterTemporaryAddress(value);
        }

        host.ClearGlobalBlockAddressList();
        host.ClearBlockItems();
        host.SavePermanentFilter();
    }
}
