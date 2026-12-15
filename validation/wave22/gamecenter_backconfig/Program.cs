using System.Text;

string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../../"));
string pascal = File.ReadAllText(Path.Combine(root, "GameCenter", "GMain.pas"), Encoding.Default);
string csharp = File.ReadAllText(Path.Combine(root, "CSharpPort", "staged", "GameCenter", "GMain.cs"), Encoding.UTF8);

Require(pascal.Contains("Conini.ReadBool('Setup', 'AutoStart', False)", StringComparison.Ordinal),
    "Delphi reads Setup/AutoStart with false default");
Require(pascal.Contains("Conini.WriteBool('Setup', 'AutoStart', chkAutoStart.Checked)", StringComparison.Ordinal),
    "Delphi writes Setup/AutoStart immediately");
Require(csharp.Contains("ReadBool(\"Setup\", \"AutoStart\", false)", StringComparison.Ordinal),
    "C# reads Setup/AutoStart with false default");
Require(csharp.Contains("WriteBool(\"Setup\", \"AutoStart\", enabled)", StringComparison.Ordinal),
    "C# writes Setup/AutoStart immediately");
Require(csharp.Contains("Path.Combine(_host.ExecutableDirectory, \"BackConfig.txt\")", StringComparison.Ordinal),
    "C# resolves BackConfig beside the executable");
Require(csharp.Contains("if (AutoStartChecked) _host.StartBackupTasks();", StringComparison.Ordinal),
    "startup timer honors persisted auto-start state");

Console.WriteLine("GameCenter BackConfig AutoStart parity checks passed.");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}
