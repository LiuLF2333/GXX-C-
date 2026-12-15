namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Minimal Delphi TSearchRec projection used by DataBackUp1.DoSearchFile.</summary>
public readonly record struct BackupSearchEntry(string Name, int Attributes);

/// <summary>Required filesystem/message-pump operations for the legacy recursive search.</summary>
public interface IBackupFileTraversalHost
{
    int FindFirst(string wildcardPath, int attributes, out BackupSearchEntry entry);
    int FindNext(ref BackupSearchEntry entry);
    void FindClose(ref BackupSearchEntry entry);
    void ProcessMessages();
    bool StopSearch { get; }
}

/// <summary>
/// Source-faithful behavior extraction of TBackUpObject.DoSearchFile in DataBackUp1.pas.
/// The host supplies FindFirst/FindNext because Delphi's faAnyFile enumeration order and
/// Windows file APIs belong to the application runtime.
/// </summary>
public static class BackupFileTraversalPolicy
{
    // Delphi faAnyFile is the low attribute mask accepted by FindFirst.
    public const int FaAnyFile = 0x3F;
    private const int FaDirectory = 0x10;

    public static void SearchFiles(string path, IList<string> fileList, IBackupFileTraversalHost host)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(fileList);
        ArgumentNullException.ThrowIfNull(host);

        path = IncludeTrailingBackslash(path);
        BackupSearchEntry info = default;
        try
        {
            if (host.FindFirst(path + "*.*", FaAnyFile, out info) == 0)
            {
                if (IsFile(info))
                    fileList.Add(path + info.Name);
                else if (IsDirectory(info))
                    SearchFiles(path + info.Name, fileList, host);
            }

            while (host.FindNext(ref info) == 0)
            {
                if (IsDirectory(info))
                    SearchFiles(path + info.Name, fileList, host);
                else if (IsFile(info))
                    fileList.Add(path + info.Name);

                host.ProcessMessages();
                if (host.StopSearch) break;
            }
        }
        finally
        {
            // The Pascal finally runs even when FindFirst reports no result. If FindClose
            // throws while another operation is failing, the close exception takes priority.
            host.FindClose(ref info);
        }
    }

    private static bool IsDirectory(BackupSearchEntry entry) =>
        entry.Name is not "." and not ".." && (entry.Attributes & FaDirectory) == FaDirectory;

    private static bool IsFile(BackupSearchEntry entry) =>
        (entry.Attributes & FaDirectory) != FaDirectory;

    private static string IncludeTrailingBackslash(string path) =>
        path.Length == 0 || path[^1] is '\\' or '/' ? path : path + "\\";
}
