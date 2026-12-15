namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// One WIN32_FIND_DATA entry projected by TBackUpTask.DoCopyDir before its recursive
/// directory call or CopyFile call. The host performs the filesystem operations.
/// </summary>
public readonly record struct DataBackupCopyEntryProjection(
    bool Skip,
    bool IsDirectory,
    string DestinationEntryPath,
    string? ChildSourceDirectory,
    string? ChildDestinationDirectory,
    string? CopySourceFileName,
    string? CopyDestinationFilePath);

/// <summary>
/// Exact path and branch projection for DataBackUp.pas DoCopyDir. Delphi compares
/// dwFileAttributes for equality with FILE_ATTRIBUTE_DIRECTORY (not as a bit mask),
/// and its recursive destination path omits a delimiter when the source already ends
/// in backslash. Those details are kept for compatibility.
/// </summary>
public static class DataBackupCopyDirectoryPolicy
{
    public const uint FileAttributeDirectory = 0x10;

    public static DataBackupCopyEntryProjection ProjectEntry(
        string sourceDirectory,
        string destinationDirectory,
        string fileName,
        uint fileAttributes)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(destinationDirectory);
        ArgumentNullException.ThrowIfNull(fileName);

        if (fileName is "." or "..")
            return new DataBackupCopyEntryProjection(true, false, string.Empty, null, null, null, null);

        string destinationEntry = destinationDirectory + "\\" + fileName;
        bool isDirectory = fileAttributes == FileAttributeDirectory;
        if (!isDirectory)
            return new DataBackupCopyEntryProjection(false, false, destinationEntry,
                null, null, fileName, destinationEntry);

        // Delphi SourceDirectory[Length(SourceDirectory)] yields #0 for an empty
        // ShortString/UnicodeString index 0; this therefore takes the non-backslash arm.
        char finalSourceCharacter = sourceDirectory.Length == 0 ? '\0' : sourceDirectory[^1];
        bool sourceEndsWithBackslash = finalSourceCharacter == '\\';
        string childSource = sourceEndsWithBackslash
            ? sourceDirectory + fileName
            : sourceDirectory + "\\" + fileName;
        string childDestination = sourceEndsWithBackslash
            ? destinationDirectory + fileName
            : destinationEntry;

        return new DataBackupCopyEntryProjection(false, true, destinationEntry,
            childSource, childDestination, null, null);
    }
}
