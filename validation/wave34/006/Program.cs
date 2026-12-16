using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "UserCmds.pas"));
int saveStart = pas.IndexOf("procedure TUserCmds.SaveToFile;", StringComparison.Ordinal);
int saveEnd = pas.IndexOf("function TUserCmds.Add(", saveStart, StringComparison.Ordinal);
Check(saveStart >= 0 && saveEnd > saveStart, "Delphi save method source range exists");
string saveSource = pas[saveStart..saveEnd];
Check(saveSource.Contains("SaveList.SaveToFile(sFileName)", StringComparison.Ordinal) &&
      !saveSource.Contains("ForceDirectories", StringComparison.Ordinal) &&
      !saveSource.Contains("CreateDir", StringComparison.Ordinal),
    "Delphi writes UserCmd.txt without creating its environment directory");

string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "UserCmds.candidate.cs"));
Check(!candidate.Contains("Directory.CreateDirectory", StringComparison.Ordinal),
    "the C# adapter does not create a missing directory before saving");

string root = Path.Combine(Path.GetTempPath(), "wave34-usercmd-save-directory-" + Guid.NewGuid().ToString("N"));
try
{
    Directory.CreateDirectory(root);
    string absentEnvironment = Path.Combine(root, "not-created-by-usercmds");
    var commands = new TUserCmds(absentEnvironment, legacyEncoding: Encoding.ASCII);
    commands.Add("help", 7);

    bool saveFailed = false;
    try { commands.SaveToFile(); }
    catch (DirectoryNotFoundException) { saveFailed = true; }
    Check(saveFailed, "save propagates a missing environment-directory error");
    Check(!Directory.Exists(absentEnvironment), "save leaves the missing directory absent");

    Directory.CreateDirectory(absentEnvironment);
    commands.SaveToFile();
    Check(File.ReadAllText(commands.FilePath, Encoding.ASCII) == "help\t7\r\n",
        "save writes tab-separated rows with Windows line endings once the environment exists");
}
finally
{
    if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
}

Console.WriteLine("UserCmds missing-directory save parity checks passed.");
