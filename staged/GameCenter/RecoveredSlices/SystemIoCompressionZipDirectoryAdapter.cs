using System.IO.Compression;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// Adds a System.IO.Compression implementation of the active backup task's ZIP boundary.
/// The other filesystem operations remain host supplied and are forwarded unchanged.
/// </summary>
/// <remarks>
/// DataBackUp.pas supplies concrete file paths to TVCLZip with StorePaths disabled by
/// default and does not add directory entries. This adapter therefore writes only file
/// basenames. VCLZip rejects duplicate archive names, so two source files with the same
/// basename make the ZIP operation fail.
/// Existing archives are updated: an existing entry is replaced only when the source file
/// is newer, matching TVCLZip's default zaUpdate action.
/// </remarks>
public sealed class SystemIoCompressionZipDirectoryAdapter : IActiveDataBackupOperations
{
    private readonly IActiveDataBackupOperations _otherOperations;

    public SystemIoCompressionZipDirectoryAdapter(IActiveDataBackupOperations otherOperations)
    {
        _otherOperations = otherOperations ?? throw new ArgumentNullException(nameof(otherOperations));
    }

    public bool DirectoryExists(string path) => _otherOperations.DirectoryExists(path);

    public bool CreateDirectories(string path) => _otherOperations.CreateDirectories(path);

    public bool CopyDirectory(string sourceDirectory, string destinationDirectory) =>
        _otherOperations.CopyDirectory(sourceDirectory, destinationDirectory);

    public bool ZipDirectory(string sourceDirectory, string zipFilePath)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(zipFilePath);

        // Delphi's SearchFiles runs before the try/except around VCLZip.Zip. Keep path
        // normalization and source enumeration outside the archive exception boundary.
        string fullZipFilePath = Path.GetFullPath(zipFilePath);
        List<SourceFile> sourceFiles = EnumerateSourceFiles(sourceDirectory, fullZipFilePath);

        try
        {
            WriteArchive(sourceFiles, fullZipFilePath);
            return true;
        }
        catch (Exception)
        {
            // TBackUpTask.ZipFile catches every exception raised by VCLZip.Zip and returns
            // False. Setup and file-list construction failures above still propagate.
            return false;
        }
    }

    private static List<SourceFile> EnumerateSourceFiles(string sourceDirectory, string zipFilePath)
    {
        var files = new List<SourceFile>();
        if (!Directory.Exists(sourceDirectory))
            return files;

        Visit(sourceDirectory);
        return files;

        void Visit(string directory)
        {
            // Walk each directory immediately when encountered, as SearchFiles does.
            // Directory enumeration errors occur on the host/search side of the Delphi
            // exception boundary, so they are allowed to propagate.
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
            {
                FileAttributes attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.Directory) != 0)
                {
                    Visit(entry);
                    continue;
                }

                if (StringComparer.OrdinalIgnoreCase.Equals(Path.GetFullPath(entry), zipFilePath))
                    continue;

                string name = Path.GetFileName(entry);
                files.Add(new SourceFile(entry, name));
            }
        }
    }

    private static void WriteArchive(IReadOnlyList<SourceFile> sourceFiles, string zipFilePath)
    {
        string parentDirectory = Path.GetDirectoryName(zipFilePath) ?? Directory.GetCurrentDirectory();
        string tempPath = Path.Combine(parentDirectory,
            Path.GetFileName(zipFilePath) + "." + Guid.NewGuid().ToString("N") + ".tmp");

        try
        {
            bool updateExisting = File.Exists(zipFilePath);
            if (updateExisting)
                File.Copy(zipFilePath, tempPath);

            using (var archiveStream = new FileStream(
                tempPath,
                updateExisting ? FileMode.Open : FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.None))
            using (var archive = new ZipArchive(
                archiveStream,
                updateExisting ? ZipArchiveMode.Update : ZipArchiveMode.Create,
                leaveOpen: false))
            {
                var seenSourceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (SourceFile sourceFile in sourceFiles)
                {
                    if (!seenSourceNames.Add(sourceFile.EntryName))
                    {
                        // VCLZip's archive index uses duplicate-error handling. Since all
                        // source paths are flattened by its defaults, repeated basenames
                        // fail the Zip operation and are caught by ZipDirectory above.
                        throw new InvalidDataException("Duplicate ZIP entry name: " + sourceFile.EntryName);
                    }

                    AddOrUpdateFile(archive, sourceFile, updateExisting);
                }
            }

            File.Move(tempPath, zipFilePath, overwrite: true);
        }
        finally
        {
            try
            {
                File.Delete(tempPath);
            }
            catch (IOException)
            {
                // Preserve the ZIP operation's original result, like VCLZip's temporary
                // archive cleanup after it has reported the operation outcome.
            }
            catch (UnauthorizedAccessException)
            {
                // Cleanup is best effort; the archive operation itself determines success.
            }
        }
    }

    private static void AddOrUpdateFile(ZipArchive archive, SourceFile sourceFile, bool updateExisting)
    {
        ZipArchiveEntry? existing = updateExisting
            ? archive.Entries.FirstOrDefault(
                entry => StringComparer.OrdinalIgnoreCase.Equals(entry.FullName, sourceFile.EntryName))
            : null;

        DateTime sourceWriteTime = File.GetLastWriteTime(sourceFile.FullPath);
        if (existing is not null && existing.LastWriteTime.LocalDateTime >= sourceWriteTime)
            return;

        // TVCLZip skips a listed file that disappears or cannot be opened after SearchFiles
        // collected it; keep that behavior local to this item. Errors while reading or
        // writing an opened file remain inside the caught Zip boundary.
        FileStream input;
        try
        {
            input = new FileStream(sourceFile.FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        }
        catch (IOException)
        {
            return;
        }
        catch (UnauthorizedAccessException)
        {
            return;
        }

        existing?.Delete();
        using (input)
        {
            ZipArchiveEntry entry = archive.CreateEntry(sourceFile.EntryName, CompressionLevel.Optimal);
            entry.LastWriteTime = new DateTimeOffset(sourceWriteTime);
            using Stream output = entry.Open();
            input.CopyTo(output);
        }
    }

    private readonly record struct SourceFile(string FullPath, string EntryName);
}
