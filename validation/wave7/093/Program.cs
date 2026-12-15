using System.Text.RegularExpressions;

string root = AppContext.BaseDirectory;
string delphi = File.ReadAllText(Path.Combine(root, "DelphiHandler.pas"));
string csharp = File.ReadAllText(Path.Combine(root, "StagedForm.cs"));

string pasBody = Slice(delphi, "procedure TfrmMain.chkAutoRunClick(Sender: TObject);", "// ---------------------------------------------------------------------------");
pasBody = Regex.Replace(pasBody, "\\{.*?\\}", "", RegexOptions.Singleline);
pasBody = Regex.Replace(pasBody, "//[^\\r\\n]*", "");

string[] pasOps =
[
    "if Method_6C372C <> chkAutoRun.Checked then",
    "Reg := TRegistry.Create",
    "Reg.RootKey := HKEY_CURRENT_USER",
    "Reg.OpenKey('SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run', True)",
    "if chkAutoRun.Checked then",
    "Reg.WriteString('GxxTcpListService'",
    "Application.ExeName + ' -start'",
    "Reg.DeleteValue('GxxTcpListService')",
    "Reg.Free"
];
int previous = -1;
foreach (string op in pasOps)
{
    int current = pasBody.IndexOf(op, StringComparison.Ordinal);
    Check(current > previous, $"Delphi operation order: {op}");
    previous = current;
}
Check(!Regex.IsMatch(pasBody, @"\\btry\\b|\\bfinally\\b|\\bexcept\\b", RegexOptions.IgnoreCase),
    "Delphi click handler has no try/finally/except around registry ownership");

string csBody = Slice(csharp, "private void chkAutoRunClick", "private bool IsAutoRunRegistered");
string[] csOps =
[
    "if (IsAutoRunRegistered() == chkAutoRun.Checked) return;",
    "try",
    "using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(AutoRunKey)",
    "if (chkAutoRun.Checked) key.SetValue",
    "else key.DeleteValue",
    "catch (Exception ex)",
    "AddLog($\"自启动设置失败: {ex.Message}\")"
];
previous = -1;
foreach (string op in csOps)
{
    int current = csBody.IndexOf(op, StringComparison.Ordinal);
    Check(current > previous, $"C# operation order: {op}");
    previous = current;
}
Check(csBody.Contains("using var key", StringComparison.Ordinal),
    "C# disposes registry key on exceptions unlike the Delphi handler");
Check(csBody.Contains("catch (Exception ex)", StringComparison.Ordinal),
    "C# catches and logs failures whereas Delphi propagates them");

string predicate = Slice(csharp, "private bool IsAutoRunRegistered()", "private void LvServerListData");
Check(predicate.Contains("catch { return false; }", StringComparison.Ordinal),
    "C# registration probe converts registry errors to false");
Check(delphi.Contains("Method_6C372C", StringComparison.Ordinal),
    "Delphi registration probe is an external method call, not this handler's fallback");

Console.WriteLine("AutoRun handler source differential checks passed; two exception/ownership divergences are explicitly detected.");

static string Slice(string text, string start, string end)
{
    int from = text.IndexOf(start, StringComparison.Ordinal);
    if (from < 0) throw new InvalidOperationException($"Missing source marker: {start}");
    int to = text.IndexOf(end, from + start.Length, StringComparison.Ordinal);
    if (to < 0) throw new InvalidOperationException($"Missing end marker: {end}");
    return text[from..to];
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
