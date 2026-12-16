using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string iniSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FastIniFile.pas"));
string listSource = iniSource[iniSource.IndexOf("procedure TIniItems.SetTextStr", StringComparison.Ordinal)..];
Check(listSource.Contains("while (Start^ in [#1..' '])", StringComparison.Ordinal) &&
      listSource.Contains("while (C^ in [#1..' '])", StringComparison.Ordinal),
    "FastIniFile trims only ASCII control/space characters at physical line edges");
Check(iniSource.Contains("while (P1^ <= ' ') do Inc(P1)", StringComparison.Ordinal) &&
      iniSource.Contains("until not (P^ in [#1..' ']) or (P <= S)", StringComparison.Ordinal),
    "FastIniFile trims section and name/value edges using the Win32 space range");

string root = Path.Combine(Path.GetTempPath(), "wave35-droplimit-ini-trim-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
string path = Path.Combine(root, "DropLimitConfig.ini");
try
{
    // NBSP is not in FastIniFile's [#1..' '] whitespace range. It must remain
    // significant around physical lines, section names, identifiers and values.
    string content = "\u00A0[IgnoredByFastIni]\u00A0\r\n" +
        "\t[  KeptSection  ]\u001F\r\n" +
        "\u001F\u00A0KeptKey\u00A0 \t= \u00A0Value\u00A0\u001F\r\n" +
        "PlainKey=\u001F 42 \t\u001F\r\n";
    File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    using var ini = new DropLimitIniFile(path, new UTF8Encoding(false));
    string[] sections = ini.ReadSections().ToArray();
    Check(sections.SequenceEqual(new[] { "KeptSection" }),
        "ASCII controls trim around sections, while NBSP before a section line prevents parsing it");
    Check(ini.ReadString("KeptSection", "\u00A0KeptKey\u00A0") == "\u00A0Value\u00A0",
        "NBSP remains significant in identifiers and values");
    Check(ini.ReadString("KeptSection", "PlainKey") == "42",
        "ASCII control/space characters are removed from line, key, and value edges");
}
finally
{
    Directory.Delete(root, recursive: true);
}

Console.WriteLine("DropLimitIni FastIniFile whitespace parity checks passed.");
