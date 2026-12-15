using System.IO;

namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>One entry returned by the active backup's Win32-style FindFirstFile search.</summary>
public readonly record struct ActiveDataBackupFileEntry(string Name, uint Attributes);

/// <summary>
/// Injectable boundary for the stateful filesystem calls made by DataBackUp.pas
/// DoCopyDir. FindFirstFile returns null for INVALID_HANDLE_VALUE; MoveNext returns false
/// for either normal completion or a FindNextFile failure.
/// </summary>
public interface IActiveDataBackupFileSearch : IDisposable
{
    ActiveDataBackupFileEntry Current { get; }
    bool MoveNext();
}

public interface IActiveDataBackupFileSystem
{
    string GetCurrentDirectory();
    void SetCurrentDirectory(string path);
    IActiveDataBackupFileSearch? FindFirstFile(string searchPattern);
    bool DirectoryExists(string path);
    bool CreateDirectories(string path);
    bool CopyFile(string sourceFileName, string destinationPath, bool failIfExists);
}

/// <summary>
/// Real filesystem implementation of the calls needed by DoCopyDir. Win32-style failures
/// that Delphi receives as false/INVALID_HANDLE_VALUE are reported as false/null here.
/// SetCurrentDirectory retains its exception boundary, as does Delphi ChDir.
/// </summary>
public sealed class SystemActiveDataBackupFileSystem : IActiveDataBackupFileSystem
{
    public string GetCurrentDirectory() => Directory.GetCurrentDirectory();

    public void SetCurrentDirectory(string path) => Directory.SetCurrentDirectory(path);

    public IActiveDataBackupFileSearch? FindFirstFile(string searchPattern)
    {
        IEnumerator<string>? entries = null;
        try
        {
            entries = Directory.EnumerateFileSystemEntries(
                Directory.GetCurrentDirectory(), searchPattern == "*.*" ? "*" : searchPattern,
                new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = false })
                .GetEnumerator();

            if (entries.MoveNext())
                return new SystemFileSearch(entries);

            entries.Dispose();
            entries = null;
            // FindFirstFile("*.*") returns the synthetic dot entries for an empty
            // directory, so an existing empty directory is a successful search.
            return Directory.Exists(Directory.GetCurrentDirectory())
                ? new EmptyFileSearch()
                : null;
        }
        catch (IOException)
        {
            entries?.Dispose();
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            entries?.Dispose();
            return null;
        }
        catch (ArgumentException)
        {
            entries?.Dispose();
            return null;
        }
    }

    public bool DirectoryExists(string path)
    {
        try { return Directory.Exists(path); }
        catch (Exception) { return false; }
    }

    public bool CreateDirectories(string path)
    {
        try
        {
            Directory.CreateDirectory(path);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public bool CopyFile(string sourceFileName, string destinationPath, bool failIfExists)
    {
        try
        {
            File.Copy(sourceFileName, destinationPath, overwrite: !failIfExists);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private sealed class EmptyFileSearch : IActiveDataBackupFileSearch
    {
        public ActiveDataBackupFileEntry Current => throw new InvalidOperationException("The search is empty.");
        public bool MoveNext() => false;
        public void Dispose() { }
    }

    private sealed class SystemFileSearch : IActiveDataBackupFileSearch
    {
        private readonly IEnumerator<string> _entries;
        private ActiveDataBackupFileEntry _current;

        public SystemFileSearch(IEnumerator<string> entries)
        {
            _entries = entries;
            SetCurrent();
        }

        public ActiveDataBackupFileEntry Current => _current;

        public bool MoveNext()
        {
            try
            {
                if (!_entries.MoveNext()) return false;
                SetCurrent();
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public void Dispose() => _entries.Dispose();

        private void SetCurrent()
        {
            string path = _entries.Current;
            _current = new ActiveDataBackupFileEntry(
                Path.GetFileName(path), unchecked((uint)File.GetAttributes(path)));
        }
    }
}

/// <summary>
/// Adapter for the active Delphi DoCopyDir implementation. It deliberately preserves its
/// observable return/error behavior: an invalid root search returns false; recursive
/// failures, ForceDirectories results, and CopyFile results are ignored; and a successful
/// root search returns true even if some entries were not copied. The process current
/// directory is changed around each traversal, as in the source routine.
/// </summary>
public sealed class ActiveDataBackupFileCopyAdapter
{
    private static readonly object CurrentDirectoryGate = new();
    private readonly IActiveDataBackupFileSystem _fileSystem;

    public ActiveDataBackupFileCopyAdapter(IActiveDataBackupFileSystem fileSystem) =>
        _fileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));

    public bool CopyDirectory(string sourceDirectory, string destinationDirectory)
    {
        ArgumentNullException.ThrowIfNull(sourceDirectory);
        ArgumentNullException.ThrowIfNull(destinationDirectory);

        // CurrentDirectory is process-wide. Serialize this adapter's own copy operations
        // while preserving the re-entrant recursive calls from DoCopyDir.
        lock (CurrentDirectoryGate)
            return CopyDirectoryCore(sourceDirectory, destinationDirectory);
    }

    private bool CopyDirectoryCore(string sourceDirectory, string destinationDirectory)
    {
        // DataBackUp.pas stores GetCurrentDir in string[255], so a long path is truncated.
        string previousDirectory = _fileSystem.GetCurrentDirectory();
        if (previousDirectory.Length > 255)
            previousDirectory = previousDirectory[..255];

        _fileSystem.SetCurrentDirectory(sourceDirectory);
        IActiveDataBackupFileSearch? search = _fileSystem.FindFirstFile("*.*");
        if (search is null)
        {
            _fileSystem.SetCurrentDirectory(previousDirectory);
            return false;
        }

        using (search)
        {
            if (!_fileSystem.DirectoryExists(destinationDirectory))
                _ = _fileSystem.CreateDirectories(destinationDirectory);

            do
            {
                ActiveDataBackupFileEntry entry = search.Current;
                string fileName = entry.Name;
                if (fileName is "." or "..") continue;

                DataBackupCopyEntryProjection projection = DataBackupCopyDirectoryPolicy.ProjectEntry(
                    sourceDirectory, destinationDirectory, fileName, entry.Attributes);
                if (projection.IsDirectory)
                {
                    string childDestination = projection.ChildDestinationDirectory!;
                    if (!_fileSystem.DirectoryExists(childDestination))
                        _ = _fileSystem.CreateDirectories(childDestination);
                    _ = CopyDirectoryCore(
                        projection.ChildSourceDirectory!, childDestination);
                }
                else
                {
                    // CopyFile in Delphi receives a relative source name because the
                    // current directory was changed to sourceDirectory above.
                    _ = _fileSystem.CopyFile(fileName,
                        projection.CopyDestinationFilePath!, failIfExists: true);
                }
            }
            while (search.MoveNext());
        }

        _fileSystem.SetCurrentDirectory(previousDirectory);
        return true;
    }
}
