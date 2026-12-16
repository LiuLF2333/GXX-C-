using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
string fastIniSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "FastIniFile.pas"));
string managerSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ItemDropLimit.pas"));
Check(fastIniSource.Contains("InlineCommentsEnabled := True", StringComparison.Ordinal) &&
      fastIniSource.Contains("FStripQuotes := True", StringComparison.Ordinal) &&
      fastIniSource.Contains("FindFirstComment(Result)", StringComparison.Ordinal) &&
      fastIniSource.Contains("Trim(Copy(Result, 1, CommentPos - 1))", StringComparison.Ordinal) &&
      fastIniSource.Contains("""Result[1] in ['''', '"']""", StringComparison.Ordinal),
    "TFastIniFile enables inline comments and quote stripping on ReadString");
Check(fastIniSource.Contains("FSections.Add(FIdentStr, Succ(Index))", StringComparison.Ordinal) &&
      fastIniSource.Contains("FSections.Find(Section)", StringComparison.Ordinal) &&
      fastIniSource.Contains("FCompareFunc(Ident, FIdentStr)", StringComparison.Ordinal),
    "TFastIniFile section and identifier lookup follows its source order and case rules");
Check(managerSource.Contains("ReadBoolean(FName, 'RecordLog', False)", StringComparison.Ordinal) &&
      managerSource.Contains("WriteBoolean(FName, 'RecordLog', FIsRecordLog)", StringComparison.Ordinal),
    "The drop-limit manager reads and writes RecordLog through the INI Boolean API");

string root = Path.Combine(Path.GetTempPath(), "wave37-droplimit-fastini-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
try
{
    string duplicatePath = Path.Combine(root, "duplicate.ini");
    string duplicateIni = "[Rule]\r\n" +
        "PriorOnly=old\r\n" +
        "RecordLog=1 ; the boolean is numeric\r\n" +
        "Number=42 ; inline comment\r\n" +
        "InvalidBoolean=True\r\n" +
        "[Rule]\r\n" +
        "Number=7\r\n" +
        "Number=8\r\n" +
        "Quoted=\"left;inside\" ; inline comment after quoted value\r\n" +
        "QuotedBoolean=\"1\" ; on\r\n" +
        "#ActualKey=kept\r\n" +
        "Tail=last\r\n";
    File.WriteAllText(duplicatePath, duplicateIni, new UTF8Encoding(false));
    using (var ini = new DropLimitIniFile(duplicatePath, new UTF8Encoding(false)))
    {
        Check(ini.ReadSections().SequenceEqual(new[] { "Rule", "Rule" }),
            "ReadSections preserves duplicate section entries");
        Check(ini.ReadString("Rule", "Number") == "7",
            "the last duplicate section is selected and its first duplicate key wins");
        Check(ini.ReadString("Rule", "PriorOnly", "missing") == "missing",
            "keys from an earlier duplicate section are not merged into the last section");
        Check(ini.ReadString("Rule", "Tail") == "last", "keys in the selected section remain readable");
        Check(ini.ReadString("Rule", "Quoted") == "left;inside",
            "quoted semicolons are retained and paired quotes are stripped");
        Check(ini.ReadString("Rule", "QuotedBoolean") == "1",
            "quoted string values are unwrapped before typed reads");
        Check(ini.ReadString("Rule", "#ActualKey") == "kept",
            "a leading hash is not a FastIniFile comment marker");
        ini.WriteString("Rule", "DelphiTrim", "\0 value\u001F ; note");
        Check(ini.ReadString("Rule", "DelphiTrim") == "value",
            "inline-comment cleanup uses Delphi Trim's U+0000 through U+0020 boundary");
        Check(!ini.ReadBoolean("Rule", "RecordLog"),
            "RecordLog is read from the last duplicate section, where it is absent");
        Check(!ini.ReadBoolean("Rule", "InvalidBoolean", false) &&
              ini.ReadBoolean("Rule", "InvalidBoolean", true),
            "invalid integer Boolean text preserves the caller's default");
    }

    string typedPath = Path.Combine(root, "typed.ini");
    File.WriteAllText(typedPath,
        "[Rule]\r\nRecordLog=1 ; enabled\r\nZero=0\r\nNonzero=-2\r\nQuoted=\"1\"\r\nInvalid=True\r\n",
        new UTF8Encoding(false));
    using (var ini = new DropLimitIniFile(typedPath, new UTF8Encoding(false)))
    {
        Check(ini.ReadBoolean("Rule", "RecordLog"), "numeric one reads as true after inline-comment removal");
        Check(!ini.ReadBoolean("Rule", "Zero", true), "numeric zero reads as false");
        Check(ini.ReadBoolean("Rule", "Nonzero"), "any nonzero integer reads as true");
        Check(ini.ReadBoolean("Rule", "Quoted"), "quotes are stripped before integer Boolean parsing");
        Check(!ini.ReadBoolean("Rule", "Invalid", false) && ini.ReadBoolean("Rule", "Invalid", true),
            "non-numeric text returns the supplied default");
        Check(!ini.ReadBoolean("Rule", "Missing") && ini.ReadBoolean("Rule", "Missing", true),
            "a missing key returns the supplied default");
        ini.WriteBoolean("Rule", "WrittenTrue", true);
        ini.WriteBoolean("Rule", "WrittenFalse", false);
        ini.UpdateFile();
    }
    string persisted = File.ReadAllText(typedPath, new UTF8Encoding(false));
    Check(persisted.Contains("WrittenTrue=1", StringComparison.Ordinal) &&
          persisted.Contains("WrittenFalse=0", StringComparison.Ordinal) &&
          !persisted.Contains("WrittenTrue=True", StringComparison.Ordinal),
        "WriteBoolean persists Delphi's numeric 1/0 representation");

    uint ansiCodePage = GetACP();
    Encoding ansi = Encoding.GetEncoding(checked((int)ansiCodePage),
        EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    string ansiPath = Path.Combine(root, "ansi.ini");
    string ansiText = "[Maps]\r\nName=龙门\r\n";
    File.WriteAllBytes(ansiPath, ansi.GetBytes(ansiText));
    using (var ini = new DropLimitIniFile(ansiPath))
        Check(ini.ReadString("Maps", "Name") == "龙门",
            "the implicit file encoding uses the current Windows ANSI code page");

    string newSectionPath = Path.Combine(root, "new-section.ini");
    using (var ini = new DropLimitIniFile(newSectionPath, new UTF8Encoding(false)))
    {
        ini.ClearSection("Missing");
        Check(!ini.ReadSections().Contains("Missing", StringComparer.OrdinalIgnoreCase),
            "clearing a missing section does not create it");
        ini.WriteString("Created", "Key", "value");
        Check(ini.ReadSections().SequenceEqual(new[] { "Created" }),
            "writing a new section makes it visible to ReadSections");
        ini.EraseSection("Created");
        Check(ini.ReadSections().Count == 0, "erasing a section removes it from section enumeration");
    }

    Console.WriteLine("DropLimitIni and TFastIniFile typed-value and lookup parity checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
