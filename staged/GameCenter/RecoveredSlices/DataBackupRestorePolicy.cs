using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Explicit subset of the Win32 SHFILEOPSTRUCT flags used by DataBackUp1.CopyFile.</summary>
[Flags]
public enum BackupShellCopyFlags : uint
{
    NoConfirmation = 0x0010,
    NoErrorUi = 0x0400
}

/// <summary>
/// Filesystem boundary for the recovered per-file copy path. The Windows host
/// should implement CopyFile with FO_COPY and a double-NUL source/destination
/// list, passing the flags supplied here. Delphi ignored its integer result.
/// </summary>
public interface IDataBackupCopyHost
{
    bool DirectoryExists(string path);
    bool CreateDirectories(string path);
    int ShellCopyFile(string sourceFile, string destinationFile, BackupShellCopyFlags flags);
}

/// <summary>Per-file map result matching DataBackUp1's AnsiReplaceText + GetDirName path.</summary>
public readonly record struct DataBackupFileTarget(string SourcePath, string DestinationPath, string ParentDirectory);

/// <summary>
/// Small exact behavior slice from DataBackUp1.pas for the non-ZIP backup path.
/// The source replaces every case-insensitive occurrence of the normalized
/// source directory in each enumerated path, creates the resulting parent
/// directory when missing, then invokes FO_COPY with no confirmation/error UI.
/// The source ignores ForceDirectories' Boolean and ShFileOperation's result.
/// Its outer Run catches exceptions without rolling back earlier copies.
/// </summary>
public static class DataBackupRestorePolicy
{
    public const BackupShellCopyFlags SourceCopyFlags =
        BackupShellCopyFlags.NoConfirmation | BackupShellCopyFlags.NoErrorUi;

    /// <summary>
    /// Replaces all matches using the current locale's case-insensitive
    /// comparison, as Delphi AnsiReplaceText does for the active ANSI locale.
    /// No path canonicalization or containment check is performed by the source.
    /// </summary>
    public static string MapFilePath(string sourceFile, string sourceDirectory, string destinationPrefix)
    {
        ArgumentNullException.ThrowIfNull(sourceFile);
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(destinationPrefix);
        if (sourceDirectory.Length == 0) return sourceFile;

        CompareInfo compare = CultureInfo.CurrentCulture.CompareInfo;
        var result = new System.Text.StringBuilder(sourceFile.Length);
        int cursor = 0;
        while (cursor < sourceFile.Length)
        {
            int match = compare.IndexOf(sourceFile, sourceDirectory, cursor, CompareOptions.IgnoreCase);
            if (match < 0)
            {
                result.Append(sourceFile, cursor, sourceFile.Length - cursor);
                break;
            }
            result.Append(sourceFile, cursor, match - cursor);
            result.Append(destinationPrefix);
            cursor = match + sourceDirectory.Length;
        }
        return result.ToString();
    }

    /// <summary>
    /// Matches the source helper GetDirName: it scans backward for a literal
    /// backslash only, returning the prefix through that delimiter. Forward
    /// slashes are not treated as parent separators by this Delphi routine.
    /// </summary>
    public static string GetParentDirectory(string fileName)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        int separator = fileName.LastIndexOf('\\');
        if (separator >= 0) return fileName[..(separator + 1)];
        // The Pascal loop increments its counter before it discovers I < 1,
        // so a nonempty path with no backslash yields Copy(..., 1), one char.
        return fileName.Length == 0 ? string.Empty : fileName[..1];
    }

    public static DataBackupFileTarget MapCopyTarget(string sourceFile, string sourceDirectory, string destinationPrefix)
    {
        string destination = MapFilePath(sourceFile, sourceDirectory, destinationPrefix);
        return new DataBackupFileTarget(sourceFile, destination, GetParentDirectory(destination));
    }

    /// <summary>
    /// Executes the source's ordered per-file side effects. stopSearch is
    /// checked before each file. Directory-creation false results and shell
    /// copy return codes are ignored. Thrown exceptions abort this pass and
    /// propagate to the caller; already completed filesystem changes remain.
    /// The enclosing Delphi Run catches such exceptions and performs no rollback.
    /// </summary>
    public static int CopyFiles(
        IEnumerable<string> sourceFiles,
        string sourceDirectory,
        string destinationPrefix,
        Func<bool> stopSearch,
        IDataBackupCopyHost host)
    {
        ArgumentNullException.ThrowIfNull(sourceFiles);
        ArgumentNullException.ThrowIfNull(stopSearch);
        ArgumentNullException.ThrowIfNull(host);

        int attempted = 0;
        foreach (string sourceFile in sourceFiles)
        {
            if (stopSearch()) break;
            DataBackupFileTarget target = MapCopyTarget(sourceFile, sourceDirectory, destinationPrefix);
            if (!host.DirectoryExists(target.ParentDirectory))
                _ = host.CreateDirectories(target.ParentDirectory);
            _ = host.ShellCopyFile(target.SourcePath, target.DestinationPath, SourceCopyFlags);
            attempted++;
        }
        return attempted;
    }

    /// <summary>
    /// Mirrors DataBackUp1.Run's blanket exception handler. It returns false
    /// when an exception interrupted processing, but leaves all earlier host
    /// effects intact and does not increment the source's ZIP error counter.
    /// </summary>
    public static bool RunCopyPassSafely(
        IEnumerable<string> sourceFiles,
        string sourceDirectory,
        string destinationPrefix,
        Func<bool> stopSearch,
        IDataBackupCopyHost host)
    {
        try
        {
            _ = CopyFiles(sourceFiles, sourceDirectory, destinationPrefix, stopSearch, host);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
