using GameOfGeeM2.CSharp.LogDataServer;
using System.Globalization;

var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../"));
var source = File.ReadAllText(Path.Combine(root, "staged", "LogDataServer", "LogDataMain.cs"));
var pascal = File.ReadAllText(Path.Combine(root, "..", "LogDataServer", "LogDataMain.pas"));
Assert(source.Contains("line.StartsWith(';')", StringComparison.Ordinal), "INI parser must retain Delphi semicolon comments");
Assert(!source.Contains("line.StartsWith('#')", StringComparison.Ordinal), "INI parser must not treat # as a comment");
Assert(source.Contains("EnumerateFiles(folder, \"*.nlf\")", StringComparison.Ordinal), "search must enumerate .nlf files");
Assert(source.Contains("Path.GetFileName(path).StartsWith(\"log-\", StringComparison.OrdinalIgnoreCase)", StringComparison.Ordinal),
    "remote search must only process files whose names start with log-");
Assert(pascal.Contains("FindFirst(sLogDir + '\\*.nlf'", StringComparison.Ordinal), "Pascal source anchor missing");
Assert(pascal.Contains("SameText(Copy(SR.Name, 1, 4), 'log-')", StringComparison.Ordinal), "Pascal log filename filter anchor missing");

var ini = Path.GetTempFileName();
try
{
    File.WriteAllText(ini, "[Setup]\r\nPort=$2710\r\nControlPort=$2AF8\r\n#Caption=HashName\r\n");
    var options = LogDataServerOptions.LoadFromIni(ini, ansiEncoding: System.Text.Encoding.ASCII);
    Assert(options.UdpPort == 0x2710, "$ hex UDP port was not parsed");
    Assert(options.ControlPort == 0x2AF8, "$ hex control port was not parsed");
}
finally { File.Delete(ini); }
Console.WriteLine("LogDataServer semantics checks passed");
static void Assert(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
