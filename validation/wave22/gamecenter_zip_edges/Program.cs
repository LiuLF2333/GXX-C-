using System.IO.Compression;
using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

DuplicateBasenamesFailWithoutPublishingArchive();
OlderSourceLeavesExistingEntryUntouched();
NewerSourceReplacesExistingEntry();
EmptySourceDoesNotCreateDirectoryEntries();
MissingSourceIsASetupSuccessWithEmptyArchive();
Console.WriteLine("GameCenter ZIP edge checks passed.");

static void DuplicateBasenamesFailWithoutPublishingArchive()
{
    string root = Temp();
    try
    {
        string source = Path.Combine(root, "source");
        Directory.CreateDirectory(Path.Combine(source, "a"));
        Directory.CreateDirectory(Path.Combine(source, "b"));
        File.WriteAllText(Path.Combine(source, "a", "same.txt"), "a");
        File.WriteAllText(Path.Combine(source, "b", "same.txt"), "b");
        string zip = Path.Combine(root, "archive.zip");
        Check(!Adapter().ZipDirectory(source, zip), "duplicate flattened names fail");
        Check(!File.Exists(zip), "failed duplicate archive is not published");
    }
    finally { Directory.Delete(root, true); }
}

static void OlderSourceLeavesExistingEntryUntouched()
{
    string root = Temp();
    try
    {
        string source = Path.Combine(root, "source");
        Directory.CreateDirectory(source);
        string file = Path.Combine(source, "same.txt");
        File.WriteAllText(file, "old-source");
        File.SetLastWriteTime(file, DateTime.Now.AddMinutes(-10));
        string zip = Path.Combine(root, "archive.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            ZipArchiveEntry entry = archive.CreateEntry("same.txt");
            entry.LastWriteTime = new DateTimeOffset(DateTime.Now.AddMinutes(-1));
            using var writer = new StreamWriter(entry.Open());
            writer.Write("newer-archive");
        }
        Check(Adapter().ZipDirectory(source, zip), "older source update succeeds");
        Check(Read(zip, "same.txt") == "newer-archive", "older source does not overwrite archive");
    }
    finally { Directory.Delete(root, true); }
}

static void NewerSourceReplacesExistingEntry()
{
    string root = Temp();
    try
    {
        string source = Path.Combine(root, "source");
        Directory.CreateDirectory(source);
        string file = Path.Combine(source, "same.txt");
        File.WriteAllText(file, "new-source");
        File.SetLastWriteTime(file, DateTime.Now.AddMinutes(1));
        string zip = Path.Combine(root, "archive.zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            ZipArchiveEntry entry = archive.CreateEntry("same.txt");
            entry.LastWriteTime = new DateTimeOffset(DateTime.Now.AddMinutes(-1));
            using var writer = new StreamWriter(entry.Open());
            writer.Write("old-archive");
        }
        Check(Adapter().ZipDirectory(source, zip), "newer source update succeeds");
        Check(Read(zip, "same.txt") == "new-source", "newer source replaces archive");
    }
    finally { Directory.Delete(root, true); }
}

static void EmptySourceDoesNotCreateDirectoryEntries()
{
    string root = Temp();
    try
    {
        string source = Path.Combine(root, "empty");
        Directory.CreateDirectory(Path.Combine(source, "nested"));
        string zip = Path.Combine(root, "empty.zip");
        Check(Adapter().ZipDirectory(source, zip), "empty source succeeds");
        using ZipArchive archive = ZipFile.OpenRead(zip);
        Check(archive.Entries.Count == 0, "empty source has no directory entries");
    }
    finally { Directory.Delete(root, true); }
}

static void MissingSourceIsASetupSuccessWithEmptyArchive()
{
    string root = Temp();
    try
    {
        string zip = Path.Combine(root, "missing.zip");
        Check(Adapter().ZipDirectory(Path.Combine(root, "does-not-exist"), zip), "missing source produces empty archive");
        using ZipArchive archive = ZipFile.OpenRead(zip);
        Check(archive.Entries.Count == 0, "missing source archive is empty");
    }
    finally { Directory.Delete(root, true); }
}

static SystemIoCompressionZipDirectoryAdapter Adapter() =>
    new(new NoopOperations());

static string Temp()
{
    string path = Path.Combine(Path.GetTempPath(), "gamecenter-zip-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(path);
    return path;
}

static string Read(string zip, string name)
{
    using ZipArchive archive = ZipFile.OpenRead(zip);
    using StreamReader reader = new((archive.GetEntry(name) ?? throw new InvalidOperationException("entry missing")).Open());
    return reader.ReadToEnd();
}

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

sealed class NoopOperations : IActiveDataBackupOperations
{
    public bool DirectoryExists(string path) => Directory.Exists(path);
    public bool CreateDirectories(string path) { Directory.CreateDirectory(path); return true; }
    public bool CopyDirectory(string sourceDirectory, string destinationDirectory) => true;
    public bool ZipDirectory(string sourceDirectory, string zipFilePath) => true;
}
