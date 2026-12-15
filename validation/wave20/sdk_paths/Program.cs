using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "SDK.pas"));
Check(source.Contains("sBase := ChangeFileExt(ExtractFileName(AName), '');", StringComparison.Ordinal) &&
      source.Contains("sDir := ExtractFileDir(AName);", StringComparison.Ordinal) &&
      source.Contains("sDir := IncludeTrailingPathDelimiter(sDir);", StringComparison.Ordinal) &&
      source.Contains("sExt := ExtractFileExt(AName);", StringComparison.Ordinal),
    "SDK TryLoadUIFile uses the covered SysUtils path helpers");

Check(ClientSdkPathHelpers.ExtractFilePath(@"C:\Gui\Mir.UI") == @"C:\Gui\", "path keeps trailing delimiter");
Check(ClientSdkPathHelpers.ExtractFileDir(@"C:\Gui\Mir.UI") == @"C:\Gui", "directory omits trailing delimiter");
Check(ClientSdkPathHelpers.ExtractFileDir(@"C:Mir.UI") == "C:", "drive-relative directory component");
Check(ClientSdkPathHelpers.ExtractFileName(@"C:\Gui\Mir.UI") == "Mir.UI", "file name after path delimiter");
Check(ClientSdkPathHelpers.ExtractFileName(@"C:Mir.UI") == "Mir.UI", "file name after drive delimiter");
Check(ClientSdkPathHelpers.ExtractFileExt(@"C:\Gui\.ui") == ".ui", "dotfile extension retained");
Check(ClientSdkPathHelpers.ExtractFileExt(@"C:\Gui\Mir") == string.Empty, "extension omitted when no dot exists");
Check(ClientSdkPathHelpers.ChangeFileExt(@"C:\Gui.v2\Mir", ".UI") == @"C:\Gui.v2\Mir.UI", "dot in directory is not an extension");
Check(ClientSdkPathHelpers.ChangeFileExt(@"C:\Gui\Mir.UI", ".GUI") == @"C:\Gui\Mir.GUI", "existing extension replaced");
Check(ClientSdkPathHelpers.IncludeTrailingPathDelimiter(@"C:\Gui") == @"C:\Gui\", "include trailing path delimiter");
Check(ClientSdkPathHelpers.IncludeTrailingPathDelimiter(@"C:/Gui/") == @"C:/Gui/\", "Windows PathDelim is appended after a forward slash");
Check(ClientSdkPathHelpers.ExtractFilePath(@"C:/Gui/Mir.UI") == "C:", "drive delimiter remains recognized with forward slash text");
Check(ClientSdkPathHelpers.ExtractFileDir(@"C:/Gui/Mir.UI") == "C:", "drive-relative directory extraction follows Delphi delimiter rules");

Console.WriteLine("Client SDK SysUtils path helper checks passed.");
