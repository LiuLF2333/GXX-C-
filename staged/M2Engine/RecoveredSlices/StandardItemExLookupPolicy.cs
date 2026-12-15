namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>A stored sorted-name entry exposes its database item index separately from list position.</summary>
public interface IStandardItemExLookupHost<TItem> where TItem : class
{
    bool MultiThreadRun { get; }
    void EnterSortListReadLock();
    void ExitSortListReadLock();
    int IndexOf(string itemName);
    int GetStoredItemIndex(int sortedListPosition);
    TItem? GetStandardItem(int sortedListPosition);
}

/// <summary>
/// Ports TUserEngine.GetStdItemEx, including its var-parameter behavior: an empty or
/// missing name returns nil while leaving Idx exactly as the caller supplied it.
/// </summary>
public static class StandardItemExLookupPolicy
{
    public static TItem? Find<TItem>(string itemName, ref int index, IStandardItemExLookupHost<TItem> host)
        where TItem : class
    {
        ArgumentNullException.ThrowIfNull(host);
        if (itemName.Length == 0)
            return null;

        bool lockRequired = host.MultiThreadRun;
        try
        {
            if (lockRequired)
                host.EnterSortListReadLock();

            int position = host.IndexOf(itemName);
            if (position < 0)
                return null;

            // Delphi assigns the out value before reading and returning StdItem.
            index = unchecked(host.GetStoredItemIndex(position) + 1);
            return host.GetStandardItem(position);
        }
        finally
        {
            if (lockRequired)
                host.ExitSortListReadLock();
        }
    }
}
