namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Adapter for StorageEx_GetAllHumans' prepared statement.</summary>
public interface IStorageHumanStatement
{
    void Reset();
    int Step();
    int GetStorageId();
    string GetHumanName();
}

/// <summary>Caller-owned TStringList-like result collection.</summary>
public interface IStorageHumanList
{
    void Clear();
    void AddObject(string humanName, object storageId);
}

/// <summary>
/// The ordered row-reading portion of TSqliteStorageDB.DoGetAllHumans. This deliberately
/// does not put statement reset in a finally block: Delphi resets after a normal scan only.
/// The surrounding TStorageDB wrapper is responsible for reporting exceptions and unlocking.
/// </summary>
public static class StorageHumanEnumerationPolicy
{
    public const int SqliteRow = 100;

    public static void ReadAll(IStorageHumanStatement statement, IStorageHumanList destination)
    {
        ArgumentNullException.ThrowIfNull(statement);
        ArgumentNullException.ThrowIfNull(destination);

        destination.Clear();
        statement.Reset();
        int result = statement.Step();
        while (result == SqliteRow)
        {
            int storageId = statement.GetStorageId();
            string humanName = statement.GetHumanName();
            destination.AddObject(humanName, storageId);
            result = statement.Step();
        }
        statement.Reset();
    }
}
