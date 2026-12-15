using GameOfGeeM2.CSharp.Launcher;

string gameRoot = FindGameRoot();
string delphi = File.ReadAllText(Path.Combine(gameRoot, "Launcher", "uLauncherMain.pas"));
if (!delphi.Contains("Font.Charset := GB2312_CHARSET;", StringComparison.Ordinal) ||
    !delphi.Contains("Font.Name := '宋体';", StringComparison.Ordinal) ||
    !delphi.Contains("Font.Size := 9;", StringComparison.Ordinal))
    throw new InvalidOperationException("Delphi launcher font defaults changed. Re-evaluate the parity assertion.");

using var form = new LauncherForm();
if (!string.Equals(form.Font.Name, "宋体", StringComparison.OrdinalIgnoreCase) ||
    form.Font.Size != 9F || form.Font.GdiCharSet != 134)
    throw new InvalidOperationException($"Launcher form font mismatch. Expected 宋体 9pt, GB2312 charset 134. Got {form.Font.Name} {form.Font.Size}pt, charset {form.Font.GdiCharSet}.");

Console.WriteLine("Wave28 Launcher designer font parity passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
    {
        if (File.Exists(Path.Combine(directory.FullName, "Launcher", "uLauncherMain.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;
    }

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}
