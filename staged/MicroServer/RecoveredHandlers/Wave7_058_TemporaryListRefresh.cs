namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Observed contents of one 16-byte g_AddrList1 item.</summary>
public sealed record TemporaryAddressRecord(int FirstDword);

/// <summary>Required VCL and global-address-list operations for the temporary-list refresh event.</summary>
public interface ITemporaryListRefreshHost
{
    void ClearTemporaryListBox();
    void LockGlobalTemporaryAddressList();
    int GlobalTemporaryAddressCount { get; }
    TemporaryAddressRecord? GetGlobalTemporaryAddressRecord(int index);
    string Method74DC00(int value);
    void AddTemporaryListItem(string value);
    void UnlockGlobalTemporaryAddressList();
}

/// <summary>Rebuilds only the temporary-list UI from its backing IPv4 address list.</summary>
public static class TemporaryListRefreshPolicy
{
    public static void Handle(object? sender, ITemporaryListRefreshHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Source order is observable: clear UI before acquiring the global-list lock.
        host.ClearTemporaryListBox();
        host.LockGlobalTemporaryAddressList();
        int count = host.GlobalTemporaryAddressCount;
        for (int index = 0; index < count; index++)
        {
            TemporaryAddressRecord? record = host.GetGlobalTemporaryAddressRecord(index);
            string temporaryText = host.Method74DC00(record!.FirstDword);
            string itemText = temporaryText;
            host.AddTemporaryListItem(itemText);
        }
        // The Delphi event has no finally block. Earlier exceptions leave the lock held.
        host.UnlockGlobalTemporaryAddressList();
    }
}
