namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The temporary-address list operations used by TFrmSafeFilter.mniTempDeleteClick.</summary>
public interface IWave7TemporaryAddressList
{
    int ItemIndex { get; }
    int ItemCount { get; }
    string GetItem(int index);
    void DeleteItem(int index);
}

/// <summary>The global address-list lock and text removal operations used by the handler.</summary>
public interface IWave7GlobalAddressList
{
    void Lock();
    void Remove(string address);
    void Unlock();
}

/// <summary>
/// Source-faithful port of TFrmSafeFilter.mniTempDeleteClick. ItemIndex is read
/// independently four times; the lock is released only on the normal path.
/// </summary>
public static class Wave7TemporaryAddressDelete
{
    public static void Execute(
        IWave7TemporaryAddressList temporaryList,
        IWave7GlobalAddressList globalList)
    {
        ArgumentNullException.ThrowIfNull(temporaryList);
        ArgumentNullException.ThrowIfNull(globalList);

        if (temporaryList.ItemIndex < 0)
            return;

        if (temporaryList.ItemIndex >= temporaryList.ItemCount)
            return;

        globalList.Lock();
        string temporaryAddress = temporaryList.GetItem(temporaryList.ItemIndex);
        string address = temporaryAddress;
        globalList.Remove(address);
        globalList.Unlock();
        temporaryList.DeleteItem(temporaryList.ItemIndex);
    }
}
