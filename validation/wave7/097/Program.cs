using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var skippedDot = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", ".", 0x10);
var skippedDotDot = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", "..", 0x10);
Check(skippedDot.Skip && skippedDotDot.Skip, "dot and dot-dot entries skip before attribute projection");

var folder = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", "child", 0x10);
Check(!folder.Skip && folder.IsDirectory, "exact directory attribute enters directory branch");
Check(folder.DestinationEntryPath == "D:\\dst\\child", "directory creation path always adds a backslash");
Check(folder.ChildSourceDirectory == "C:\\src\\child" && folder.ChildDestinationDirectory == folder.DestinationEntryPath,
    "non-trailing source path adds a delimiter to child source and uses destination entry path");
Check(folder.CopySourceFileName is null && folder.CopyDestinationFilePath is null,
    "directory branch does not call file copy");

var trailing = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src\\", "D:\\dst\\", "child", 0x10);
Check(trailing.DestinationEntryPath == "D:\\dst\\\\child", "entry path appends a literal backslash even if destination already has one");
Check(trailing.ChildSourceDirectory == "C:\\src\\child", "trailing backslash source is concatenated directly");
Check(trailing.ChildDestinationDirectory == "D:\\dst\\child",
    "recursive destination uses direct concatenation and omits the delimiter when source ends in backslash");

var forwardSlash = DataBackupCopyDirectoryPolicy.ProjectEntry("C:/src/", "D:/dst/", "child", 0x10);
Check(forwardSlash.ChildSourceDirectory == "C:/src/\\child" &&
      forwardSlash.ChildDestinationDirectory == "D:/dst/\\child",
    "forward slash is not treated as the source trailing-backslash special case");

var emptySource = DataBackupCopyDirectoryPolicy.ProjectEntry("", "D:\\dst", "child", 0x10);
Check(emptySource.ChildSourceDirectory == "\\child" && emptySource.ChildDestinationDirectory == "D:\\dst\\child",
    "empty source follows the Delphi index-zero non-backslash branch");

var file = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", "a.dat", 0x80);
Check(!file.Skip && !file.IsDirectory && file.CopySourceFileName == "a.dat" &&
      file.CopyDestinationFilePath == "D:\\dst\\a.dat", "non-directory entries call CopyFile with name and destination path");
var combinedDirectoryFlags = DataBackupCopyDirectoryPolicy.ProjectEntry("C:\\src", "D:\\dst", "special", 0x10 | 0x20);
Check(!combinedDirectoryFlags.IsDirectory && combinedDirectoryFlags.CopySourceFileName == "special",
    "directory test is equality, not a bitmask check");

Console.WriteLine("DataBackUp DoCopyDir entry projection checks passed.");
