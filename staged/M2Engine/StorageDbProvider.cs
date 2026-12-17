namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Structured projection of one row returned by TStorageDB.GetAllHumans. Delphi stores the
/// same pair in a TStringList: the name is the string and TObject(StorageID) is held in the
/// matching Objects slot. UnknownStorageId marks the fallback for name-only legacy adapters.
/// </summary>
public readonly record struct TStorageHuman(int StorageId, string HumanName)
{
    public const int UnknownStorageId = 0;
}

/// <summary>
/// Common storage operations implemented by provider-neutral MySQL and SQLite storage slices.
/// Enumeration providers clear the destination before querying and append rows in scan order.
/// The method retains the Delphi TStringList.Objects StorageID projection.
/// </summary>
public interface IStorageDbProvider
{
    void Initialize();
    void Shutdown();
    void LoadStorageItems(string humanName, IList<object> destination, ref int storageId);
    void SaveStorageItems(string humanName, IList<object> source, int storageId);
    bool AddStorageItem(int storageId, string humanName, object userItem);
    bool DeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex);
    bool ClearStorageItem(int storageId, string humanName);
    void RenameHumanName(string oldName, string newName);
    void GetAllHumans(IList<TStorageHuman> destination);
}
