namespace GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

/// <summary>
/// Parameter-free Windows filesystem/archive provider for active backup tasks. Paths remain
/// supplied by the GameCenter host/configuration; this provider adds no defaults or settings.
/// The Delphi-compatible ZIP adapter is composed over the same filesystem provider.
/// </summary>
public sealed class SystemActiveDataBackupOperations : IActiveDataBackupOperations
{
    private readonly SystemActiveDataBackupFileSystem _fileSystem = new();
    private readonly ActiveDataBackupFileCopyAdapter _copyAdapter;
    private readonly SystemIoCompressionZipDirectoryAdapter _zipAdapter;

    public SystemActiveDataBackupOperations()
    {
        _copyAdapter = new ActiveDataBackupFileCopyAdapter(_fileSystem);
        _zipAdapter = new SystemIoCompressionZipDirectoryAdapter(new NonZipOperations(_fileSystem, _copyAdapter));
    }

    public bool DirectoryExists(string path) => _fileSystem.DirectoryExists(path);

    public bool CreateDirectories(string path) => _fileSystem.CreateDirectories(path);

    public bool CopyDirectory(string sourceDirectory, string destinationDirectory) =>
        _copyAdapter.CopyDirectory(sourceDirectory, destinationDirectory);

    public bool ZipDirectory(string sourceDirectory, string zipFilePath) =>
        _zipAdapter.ZipDirectory(sourceDirectory, zipFilePath);

    private sealed class NonZipOperations : IActiveDataBackupOperations
    {
        private readonly IActiveDataBackupFileSystem _fileSystem;
        private readonly ActiveDataBackupFileCopyAdapter _copy;

        public NonZipOperations(IActiveDataBackupFileSystem fileSystem, ActiveDataBackupFileCopyAdapter copy)
        {
            _fileSystem = fileSystem;
            _copy = copy;
        }

        public bool DirectoryExists(string path) => _fileSystem.DirectoryExists(path);
        public bool CreateDirectories(string path) => _fileSystem.CreateDirectories(path);
        public bool CopyDirectory(string sourceDirectory, string destinationDirectory) =>
            _copy.CopyDirectory(sourceDirectory, destinationDirectory);
        public bool ZipDirectory(string sourceDirectory, string zipFilePath) =>
            throw new InvalidOperationException("The ZIP boundary is provided by the outer adapter.");
    }
}
