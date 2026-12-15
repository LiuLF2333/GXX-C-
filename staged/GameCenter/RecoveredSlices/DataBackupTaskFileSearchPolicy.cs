namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>One TSearchRec projection used by DataBackUp.pas TBackUpTask.SearchFiles.</summary>
public readonly record struct DataBackupSearchEntry(string Name, int Attributes, object? SearchContext = null);

/// <summary>Filesystem enumeration boundary for the ZIP source-file collection path.</summary>
public interface IDataBackupSearchHost
{
    int FindFirst(string wildcardPath, int attributes, out DataBackupSearchEntry entry);
    int FindNext(ref DataBackupSearchEntry entry);
    void FindClose(ref DataBackupSearchEntry entry);
}

/// <summary>
/// Source-faithful port of DataBackUp.pas TBackUpTask.SearchFiles. Enumeration stays host-owned;
/// this policy preserves recursive depth-first order, attribute masking, and FindClose in finally.
/// </summary>
public static class DataBackupTaskFileSearchPolicy
{
    public const int FaAnyFile = 0x3F;
    public const int FaDirectory = 0x10;

    public static void SearchFiles(
        string sourceDirectory,
        bool recursive,
        IList<string> fileList,
        IDataBackupSearchHost host)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(fileList);
        ArgumentNullException.ThrowIfNull(host);

        SearchDirectory(string.Empty);

        void SearchDirectory(string subdirectory)
        {
            DataBackupSearchEntry entry = default;
            int result = host.FindFirst(sourceDirectory + subdirectory + "*.*", FaAnyFile, out entry);
            try
            {
                while (result == 0)
                {
                    if (entry.Name is not "." and not "..")
                    {
                        if ((entry.Attributes & FaDirectory) == 0)
                        {
                            fileList.Add(sourceDirectory + subdirectory + entry.Name);
                        }
                        else if (recursive)
                        {
                            SearchDirectory(subdirectory + entry.Name + "\\");
                        }
                    }

                    result = host.FindNext(ref entry);
                }
            }
            finally
            {
                host.FindClose(ref entry);
            }
        }
    }
}
