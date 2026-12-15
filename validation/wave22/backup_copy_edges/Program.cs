using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

DirectoryEntryAttributesMustMatchDelphiEquality();
DirectoryPathProjectionPreservesTrailingSeparatorQuirk();
EmptySourcePathUsesDelphiNonTrailingBranch();
DotEntriesAreSkippedWithoutPathConstruction();

Console.WriteLine("GameCenter backup copy edge checks passed.");

static void DirectoryEntryAttributesMustMatchDelphiEquality()
{
    DataBackupCopyEntryProjection exact = DataBackupCopyDirectoryPolicy.ProjectEntry(
        "C:\\src", "D:\\dst", "folder", DataBackupCopyDirectoryPolicy.FileAttributeDirectory);
    Check(exact.IsDirectory && exact.ChildSourceDirectory == "C:\\src\\folder",
        "FILE_ATTRIBUTE_DIRECTORY is projected as a recursive directory");

    // Delphi compares dwFileAttributes for equality, rather than masking the directory bit.
    DataBackupCopyEntryProjection hiddenDirectory = DataBackupCopyDirectoryPolicy.ProjectEntry(
        "C:\\src", "D:\\dst", "folder", DataBackupCopyDirectoryPolicy.FileAttributeDirectory | 0x2);
    Check(!hiddenDirectory.IsDirectory && hiddenDirectory.CopySourceFileName == "folder",
        "directory-bit combinations are treated as files to match Delphi equality");
}

static void DirectoryPathProjectionPreservesTrailingSeparatorQuirk()
{
    DataBackupCopyEntryProjection projected = DataBackupCopyDirectoryPolicy.ProjectEntry(
        "C:\\src\\", "D:\\dst\\", "child", DataBackupCopyDirectoryPolicy.FileAttributeDirectory);
    Check(projected.ChildSourceDirectory == "C:\\src\\child",
        "source trailing separator avoids a duplicate delimiter");
    Check(projected.ChildDestinationDirectory == "D:\\dst\\child",
        "destination trailing separator follows Delphi recursive concatenation");
}

static void EmptySourcePathUsesDelphiNonTrailingBranch()
{
    DataBackupCopyEntryProjection projected = DataBackupCopyDirectoryPolicy.ProjectEntry(
        string.Empty, "D:\\dst", "child", DataBackupCopyDirectoryPolicy.FileAttributeDirectory);
    Check(projected.ChildSourceDirectory == "\\child",
        "an empty source uses the non-trailing branch (index 0 is not a backslash)");
    Check(projected.ChildDestinationDirectory == "D:\\dst\\child",
        "an empty source still uses the normal destination separator");
}

static void DotEntriesAreSkippedWithoutPathConstruction()
{
    foreach (string name in new[] { ".", ".." })
    {
        DataBackupCopyEntryProjection projected = DataBackupCopyDirectoryPolicy.ProjectEntry(
            "C:\\src", "D:\\dst", name, 0);
        Check(projected.Skip && projected.DestinationEntryPath.Length == 0,
            $"{name} entries are skipped before destination path construction");
    }
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
