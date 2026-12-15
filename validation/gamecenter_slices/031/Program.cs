using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var at = new DateTime(2026, 7, 9, 3, 4, 58, DateTimeKind.Local);
Check(DataBackupValidation.FormatTimestampDirectory(at) == "2026-7-9. 3- 4", "Delphi date/time width and spaces");
Check(DataBackupValidation.IncludeTrailingPathDelimiter("") == "", "empty directory stays empty");
Check(DataBackupValidation.IncludeTrailingPathDelimiter("D:\\Archives") == "D:\\Archives\\", "backslash suffix");
Check(DataBackupValidation.IncludeTrailingPathDelimiter("D:/Archives/") == "D:/Archives/", "slash suffix preserved");
Check(DataBackupValidation.GetLastDirectoryName("C:\\Realm\\Data\\", at) == "Data", "trailing delimiter ignored");
Check(DataBackupValidation.GetLastDirectoryName("C:/Realm/Data", at) == "Data", "forward slash delimiter");
Check(DataBackupValidation.GetLastDirectoryName("\\\\", at) == "2026-7-9. 3- 4", "root-only path fallback");
var zipped = DataBackupValidation.MapTarget("C:\\Realm\\Data\\", "D:\\Archives", at, true);
Check(zipped.TimestampDirectory == "D:\\Archives\\2026-7-9. 3- 4\\", "timestamp directory assembly");
Check(zipped.SourceLeaf == "Data" && zipped.OutputPath == "D:\\Archives\\2026-7-9. 3- 4\\Data.ZIP", "zip target");
Check(zipped.IsCompressed, "compressed flag");
var copied = DataBackupValidation.MapTarget("/srv/游戏/资料", "", at, false);
Check(copied.OutputPath == "2026-7-9. 3- 4\\资料", "copy target with empty destination and unicode leaf");
Check(!copied.IsCompressed, "copy flag");
Throws<ArgumentNullException>(() => DataBackupValidation.MapTarget(null!, "D:\\B", at, false));
Throws<ArgumentNullException>(() => DataBackupValidation.MapTarget("C:\\Data", null!, at, false));
Console.WriteLine("GameCenter DataBackUp naming checks passed.");

static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
static void Throws<T>(Action action) where T : Exception { try { action(); } catch (T) { return; } throw new Exception("Expected " + typeof(T).Name); }
