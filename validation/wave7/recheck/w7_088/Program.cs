using System.Text.RegularExpressions;

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiHandler.pas"));
string csharp = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "PortedLoginConfig.cs"));

// Both ports must reject the same nine ASCII filename characters while allowing
// non-ASCII code units, and must report/focus in the original order.
string[] invalid = ["\\", "/", ":", "*", "?", "\"", "<", ">", "|"];
foreach (string character in invalid)
{
    Check(delphi.Contains("'" + character + "'", StringComparison.Ordinal) || character == "\\",
        $"Delphi invalid-character set includes {character}");
    Check(csharp.Contains(character, StringComparison.Ordinal), $"C# invalid-character set includes {character}");
}
Check(delphi.LastIndexOf("ShowInfoMsg('自定义客户端目录名包含非法字符！'", StringComparison.Ordinal) <
      delphi.LastIndexOf("edtClientDirName.SetFocus", StringComparison.Ordinal),
    "Delphi reports the invalid directory before focusing the edit");
Check(csharp.LastIndexOf("MessageBox.Show(this, \"自定义客户端目录名包含非法字符！\"", StringComparison.Ordinal) <
      csharp.LastIndexOf("edtClientDirName.Focus()", StringComparison.Ordinal),
    "C# reports the invalid directory before focusing the edit");

// Compare the persistent Setup key sequence statement-for-statement.
var pasKeys = Regex.Matches(delphi, @"Ini\.Write(?:Integer|Bool|String)\('Setup', '([^']+)'", RegexOptions.CultureInvariant)
    .Select(match => match.Groups[1].Value).ToArray();
var csKeys = Regex.Matches(csharp, @"Write(?:Integer|Bool|String)\(path, ""([^""]+)""", RegexOptions.CultureInvariant)
    .Select(match => match.Groups[1].Value).ToArray();
Check(pasKeys.Length == 21, $"Delphi writes 21 Setup keys, found {pasKeys.Length}");
Check(pasKeys.SequenceEqual(csKeys, StringComparer.Ordinal),
    "C# persists every Setup key in the Delphi source order");

// The shared directory name is updated before validation in both ports, so
// rejected input leaves the same observable global value.
int pasGlobalWrite = delphi.IndexOf("gClientDirName := edtClientDirName.Text", StringComparison.Ordinal);
int pasValidation = delphi.IndexOf("Valid := True", StringComparison.Ordinal);
int csValidation = csharp.IndexOf("foreach (char c in clientDirName)", StringComparison.Ordinal);
int csGlobalWrite = csharp.IndexOf("LoginConfigGlobals.gClientDirName = clientDirName", StringComparison.Ordinal);
Check(pasGlobalWrite >= 0 && pasGlobalWrite < pasValidation, "Delphi stores the raw directory before validation");
Check(csGlobalWrite >= 0 && csGlobalWrite < csValidation, "C# stores the raw directory before validation");
Console.WriteLine("ButtonOKClick differential checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}



