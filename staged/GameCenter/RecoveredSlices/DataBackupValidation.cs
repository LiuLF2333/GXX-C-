using System.Globalization;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>Names and target paths produced by the recovered GameCenter DataBackUp unit.</summary>
public readonly record struct DataBackupTarget(string TimestampDirectory, string SourceLeaf, string OutputPath, bool IsCompressed);

/// <summary>
/// Pure port of DataBackUp.pas's SaveFilePath/GetLastDirName and the target-name assembly in
/// BackUp1/BackUp2. Filesystem traversal, copy, and VCLZip remain explicit host operations.
/// </summary>
public static class DataBackupValidation
{
    /// <summary>
    /// Delphi Format('%d-%d-%d.%2d-%2d', ...) uses unpadded date fields and width-2, space-padded
    /// hour/minute fields. This intentionally does not use a conventional zero-padded timestamp.
    /// </summary>
    public static string FormatTimestampDirectory(DateTime localTime)
    {
        return string.Format(CultureInfo.InvariantCulture, "{0}-{1}-{2}.{3,2}-{4,2}",
            localTime.Year, localTime.Month, localTime.Day, localTime.Hour, localTime.Minute);
    }

    /// <summary>Matches Delphi IncludeTrailingPathDelimiter for the accepted Win32 delimiters.</summary>
    public static string IncludeTrailingPathDelimiter(string directory)
    {
        ArgumentNullException.ThrowIfNull(directory);
        if (directory.Length == 0 || directory[^1] is '\\' or '/') return directory;
        return directory + "\\";
    }

    /// <summary>
    /// Delphi ExtractStrings skips empty tokens and splits on either slash. If no nonempty token
    /// remains (empty/root-only source), the current timestamp string is used as the leaf.
    /// </summary>
    public static string GetLastDirectoryName(string sourceDirectory, DateTime localTime)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        string? last = null;
        int tokenStart = 0;
        for (int i = 0; i <= sourceDirectory.Length; i++)
        {
            if (i != sourceDirectory.Length && sourceDirectory[i] is not ('\\' or '/')) continue;
            if (i > tokenStart) last = sourceDirectory[tokenStart..i];
            tokenStart = i + 1;
        }
        return last ?? FormatTimestampDirectory(localTime);
    }

    /// <summary>
    /// Maps a backup task to its timestamp directory and leaf target. Compressed jobs append the
    /// literal Delphi extension <c>.ZIP</c>; directory-copy jobs target the leaf directory itself.
    /// </summary>
    public static DataBackupTarget MapTarget(
        string sourceDirectory,
        string destinationDirectory,
        DateTime localTime,
        bool isCompressed)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(destinationDirectory);

        string timestamp = FormatTimestampDirectory(localTime);
        string leaf = GetLastDirectoryName(sourceDirectory, localTime);
        string root = IncludeTrailingPathDelimiter(destinationDirectory);
        string timestampDirectory = root + timestamp + "\\";
        string target = timestampDirectory + leaf + (isCompressed ? ".ZIP" : string.Empty);
        return new DataBackupTarget(timestampDirectory, leaf, target, isCompressed);
    }
}
