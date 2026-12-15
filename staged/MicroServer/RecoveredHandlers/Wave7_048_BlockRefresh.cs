namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Observed contents of one 16-byte g_AddrList2 item.</summary>
public sealed record BlockAddressRecord(int FirstDword);

/// <summary>
/// Required VCL/global-list operations used by TFrmSafeFilter.mniBlockRefreshClick.
/// Exceptions are allowed to propagate; the Delphi handler has no finally block.
/// </summary>
public interface IBlockRefreshHost
{
    void ClearBlockListBox();
    void LockPermanentAddressList();
    int PermanentAddressCount { get; }
    BlockAddressRecord? GetPermanentAddressRecord(int index);
    string Method74DC00(int value);
    void AddBlockListItem(string value);
    void UnlockPermanentAddressList();
}

/// <summary>Rebuilds the block list UI from the in-memory permanent address list.</summary>
public static class BlockRefreshPolicy
{
    public static void Handle(object? sender, IBlockRefreshHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.ClearBlockListBox();
        host.LockPermanentAddressList();
        int count = host.PermanentAddressCount;
        for (int index = 0; index < count; index++)
        {
            BlockAddressRecord? record = host.GetPermanentAddressRecord(index);
            string first = host.Method74DC00(record!.FirstDword);
            string second = first;
            host.AddBlockListItem(second);
        }
        host.UnlockPermanentAddressList();
    }
}
