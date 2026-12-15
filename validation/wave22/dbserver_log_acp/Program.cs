using System;
using System.IO;

var root = FindRoot();
var source = File.ReadAllText(Path.Combine(root, "staged", "DBServer", "uFrmMain.cs"));
Require(source.Contains("File.AppendAllLines(_logFileName, lines, DbServerAnsiEncoding())"), "uFrmMain must persist log lines through ACP encoding");
Require(source.Contains("private static Encoding DbServerAnsiEncoding()"), "ACP helper missing");
Require(source.Contains("EntryPoint") && source.Contains("\"GetACP\""), "GetACP P/Invoke missing");
var append = source.IndexOf("File.AppendAllLines", StringComparison.Ordinal);
Require(append >= 0 && !source.Substring(append, Math.Min(120, source.Length - append)).Contains("Encoding.Default", StringComparison.Ordinal), "log append must not use Encoding.Default");
Console.WriteLine("DBServer log ACP checks passed");

static string FindRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir is not null)
    {
        var candidate = Path.Combine(dir.FullName, "staged", "DBServer", "uFrmMain.cs");
        if (File.Exists(candidate)) return Path.Combine(dir.FullName);
        dir = dir.Parent;
    }
    throw new DirectoryNotFoundException("CSharpPort root not found");
}
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
